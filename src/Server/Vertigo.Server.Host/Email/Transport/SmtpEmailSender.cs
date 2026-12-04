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

namespace Vertigo.Server.Host.Email.Transport;

internal sealed class SmtpEmailSender : IEmailSender
{
    private const int DeliveryFailedEventId = 2401;
    private static readonly Action<ILogger, EmailDeliveryFailure, int?, string, Exception?> LogFailure =
        LoggerMessage.Define<EmailDeliveryFailure, int?, string>(
            LogLevel.Warning,
            new EventId(DeliveryFailedEventId, "EmailDeliveryFailed"),
            "SMTP operation failed with {Failure}. Status: {SmtpStatusCode}. Cause: {ExceptionType}.");

    private readonly SmtpSettings _settings;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(SmtpSettings settings, bool isDevelopment, ILogger<SmtpEmailSender> logger)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(logger);
        settings.Validate(isDevelopment);
        _settings = settings;
        _logger = logger;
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

        MimeMessage mimeMessage = BuildMessage(message);
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        TimeSpan timeout = TimeSpan.FromSeconds(_settings.TimeoutSeconds);
        deadline.CancelAfter(timeout);
        EmailDeliveryFailure phase = EmailDeliveryFailure.Connection;

        try
        {
            using Socket socket = new(SocketType.Stream, ProtocolType.Tcp);
            // Closing the owned socket interrupts synchronous network I/O, including TLS reads.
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

            phase = EmailDeliveryFailure.Send;
            client.Send(mimeMessage, deadline.Token);
            // Disposal closes the socket without another round trip after the server accepts the message.
        }
        catch (Exception ex) when (deadline.IsCancellationRequested
            && ex is (OperationCanceledException or ObjectDisposedException
                or ArgumentException { ParamName: "socket" }))
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw CreateFailure(EmailDeliveryFailure.Timeout, ex);
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            cancellationToken.ThrowIfCancellationRequested();
            EmailDeliveryFailure failure = ClassifyFailure(phase, ex, deadline.IsCancellationRequested);
            throw CreateFailure(failure, ex);
        }
    }

    internal static void ConfigureServerCertificateValidation(SmtpClient client, SmtpSettings settings,
        CancellationToken deadline)
    {
        if (GmailCertificateRevocation.AppliesTo(settings, OperatingSystem.IsMacOS()))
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
        if (message.Content.IncludesBrandIllustration)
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

    private EmailDeliveryException CreateFailure(EmailDeliveryFailure failure, Exception cause)
    {
        int? statusCode = null;
        if (cause is SmtpCommandException command)
        {
            statusCode = (int)command.StatusCode;
        }

        LogFailure(_logger, failure, statusCode, cause.GetType().Name, null);
        return new EmailDeliveryException(failure, statusCode);
    }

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
