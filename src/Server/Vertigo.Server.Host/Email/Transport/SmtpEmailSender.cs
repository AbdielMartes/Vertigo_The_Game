using System.Diagnostics;
using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using MimeKit;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.Host.Email.Configuration;
using Vertigo.Server.Host.Logging;

namespace Vertigo.Server.Host.Email.Transport;

internal sealed class SmtpEmailSender : IEmailSender
{
    private const int DeliveryFailedEventId = 2401;
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);
    private static readonly Action<ILogger, EmailDeliveryFailure, int?, string, string, Exception?> LogFailure =
        LoggerMessage.Define<EmailDeliveryFailure, int?, string, string>(
            LogLevel.Warning,
            new EventId(DeliveryFailedEventId, "EmailDeliveryFailed"),
            "SMTP operation failed with {Failure}. Status: {SmtpStatusCode}. Cause: {ExceptionType}. Stack: {Stack}");

    private readonly SmtpSettings _settings;
    private readonly ILogger<SmtpEmailSender> _logger;
    private readonly TimeProvider _clock;
    private ConnectionOutage? _outage;

    public SmtpEmailSender(SmtpSettings settings, bool isDevelopment, ILogger<SmtpEmailSender> logger,
        TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(logger);
        settings.Validate(isDevelopment);
        _settings = settings;
        _logger = logger;
        _clock = clock ?? TimeProvider.System;
    }

    public void Send(EmailMessage message, CancellationToken cancellationToken = default)
    {
        Send(message, null, cancellationToken);
    }

    internal void Send(EmailMessage message, Action<TimeSpan>? reportAuthentication,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();

        ConnectionOutage? outage = Volatile.Read(ref _outage);
        if (outage is not null && _clock.GetUtcNow() < outage.RetryAt)
        {
            throw new EmailDeliveryException(outage.Failure);
        }

        SendWithDeadline(BuildMessage(message), reportAuthentication, cancellationToken);
    }

    private void SendWithDeadline(MimeMessage mimeMessage, Action<TimeSpan>? reportAuthentication,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        TimeSpan timeout = TimeSpan.FromSeconds(_settings.TimeoutSeconds);
        deadline.CancelAfter(timeout);
        EmailDeliveryFailure phase = EmailDeliveryFailure.Connection;

        try
        {
            using Socket socket = new(SocketType.Stream, ProtocolType.Tcp);
            using CancellationTokenRegistration registration = deadline.Token.Register(socket.Dispose);
            socket.Connect(_settings.Host, _settings.Port);
            deadline.Token.ThrowIfCancellationRequested();
            using SmtpClient client = new() { Timeout = (int)timeout.TotalMilliseconds };
            ConfigureServerCertificateValidation(client, _settings, deadline.Token);
            client.Connect(socket, _settings.Host, _settings.Port, GetSecurity(), deadline.Token);
            if (_settings.Security != SmtpTransportSecurity.DevelopmentLoopback)
            {
                phase = EmailDeliveryFailure.Authentication;
                long authStarted = Stopwatch.GetTimestamp();
                client.Authenticate(_settings.Username, _settings.Password, deadline.Token);
                reportAuthentication?.Invoke(Stopwatch.GetElapsedTime(authStarted));
            }

            Volatile.Write(ref _outage, null);
            phase = EmailDeliveryFailure.Send;
            client.Send(mimeMessage, deadline.Token);
        }
        catch (Exception ex) when (deadline.IsCancellationRequested
            && ex is (OperationCanceledException or ObjectDisposedException
                or ArgumentException { ParamName: "socket" }))
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw CreateFailure(phase, EmailDeliveryFailure.Timeout, ex);
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            cancellationToken.ThrowIfCancellationRequested();
            EmailDeliveryFailure failure = ClassifyFailure(phase, ex, deadline.IsCancellationRequested);
            throw CreateFailure(phase, failure, ex);
        }
    }

    internal static void ConfigureServerCertificateValidation(SmtpClient client, SmtpSettings settings,
        CancellationToken deadline)
    {
        if (GmailCertificateRevocation.IsApplicable(settings, OperatingSystem.IsMacOS()))
        {
            client.ServerCertificateValidationCallback = (_, certificate, chain, errors) =>
                GmailCertificateRevocation.Validate((certificate, chain, errors), deadline);
        }
    }

    private MimeMessage BuildMessage(EmailMessage message)
    {
        MimeMessage mimeMessage = new();
        mimeMessage.From.Add(new MailboxAddress(_settings.SenderName, _settings.SenderAddress));
        mimeMessage.To.Add(new MailboxAddress(string.Empty, message.Recipient));
        mimeMessage.Subject = message.Content.Subject;

        BodyBuilder body = new()
        {
            TextBody = message.Content.PlainText,
            HtmlBody = message.Content.Html
        };
        if (message.Content.HasBrandIllustration)
        {
            AddBrandIllustration(body);
        }

        mimeMessage.Body = body.ToMessageBody();
        return mimeMessage;
    }

    private static void AddBrandIllustration(BodyBuilder body)
    {
        const string FileName = "VerificationBlueprint.png";
        const string ResourceName = "Vertigo.Server.Host.Email.Transport." + FileName;
        using Stream illustration = typeof(SmtpEmailSender).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The email illustration resource is unavailable.");
        MimeEntity image = body.LinkedResources.Add(FileName, illustration, new ContentType("image", "png"));
        image.ContentId = EmailContent.BrandIllustrationContentId;
    }

    private SecureSocketOptions GetSecurity()
    {
        SecureSocketOptions options = _settings.Security switch
        {
            SmtpTransportSecurity.StartTls => SecureSocketOptions.StartTls,
            SmtpTransportSecurity.TlsOnConnect => SecureSocketOptions.SslOnConnect,
            SmtpTransportSecurity.DevelopmentLoopback => SecureSocketOptions.None,
            _ => throw new InvalidOperationException("The SMTP security mode was not validated.")
        };
        return options;
    }

    private EmailDeliveryException CreateFailure(EmailDeliveryFailure phase, EmailDeliveryFailure failure,
        Exception cause)
    {
        int? statusCode = null;
        if (cause is SmtpCommandException command)
        {
            statusCode = (int)command.StatusCode;
        }

        if (phase == EmailDeliveryFailure.Connection)
        {
            Volatile.Write(ref _outage, new ConnectionOutage(failure, _clock.GetUtcNow() + RetryInterval));
        }

        if (_logger.IsEnabled(LogLevel.Warning))
        {
            string stack = SafeServerLogSink.DescribeTrace(cause);
            LogFailure(_logger, failure, statusCode, cause.GetType().Name, stack, null);
        }
        return new EmailDeliveryException(failure, statusCode);
    }

    private sealed record ConnectionOutage(EmailDeliveryFailure Failure, DateTimeOffset RetryAt);

    private static bool IsTransportFailure(Exception cause)
    {
        return cause is IOException or SocketException or TimeoutException or SslHandshakeException
            or SmtpCommandException or AuthenticationException or ServiceNotAuthenticatedException
            or ServiceNotConnectedException or SmtpUtf8AddressException or NotSupportedException;
    }

    private static EmailDeliveryFailure ClassifyFailure(EmailDeliveryFailure phase, Exception cause, bool hasExpired)
    {
        EmailDeliveryFailure failure = phase;
        if (hasExpired || cause is TimeoutException or SocketException { SocketErrorCode: SocketError.TimedOut })
        {
            failure = EmailDeliveryFailure.Timeout;
        }
        else if (cause is SmtpCommandException { ErrorCode: SmtpErrorCode.RecipientNotAccepted })
        {
            failure = EmailDeliveryFailure.RecipientRejected;
        }
        else if (cause is AuthenticationException or ServiceNotAuthenticatedException)
        {
            failure = EmailDeliveryFailure.Authentication;
        }

        return failure;
    }
}
