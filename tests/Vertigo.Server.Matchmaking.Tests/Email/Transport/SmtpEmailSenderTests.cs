using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Serilog;
using Serilog.Events;
using Serilog.Extensions.Logging;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.Host.Email.Configuration;
using Vertigo.Server.Host.Email.Transport;
using Vertigo.Server.Matchmaking.Tests.Email.Fakes;

namespace Vertigo.Server.Matchmaking.Tests.Email.Transport;

public sealed class SmtpEmailSenderTests
{
    private const string Recipient = "private-recipient@example.test";
    private const string Sender = "sender@example.test";
    private const string Subject = "Private subject";
    private const string SampleCode = "test-code-not-for-logs";
    private const string SamplePassword = "test-password-not-for-logs";
    private const string PrivateReply = "provider reply containing sensitive data";

    [Fact]
    public void Send_RecipientRejected_RedactsProviderResponseAndMessageData()
    {
        using LoopbackSmtpServer relay = new(RejectRecipient);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 10), true, logger);

        EmailDeliveryException error = Assert.Throws<EmailDeliveryException>(() => sender.Send(CreateMessage()));
        relay.AssertCompleted();

        Assert.Equal(EmailDeliveryFailure.RecipientRejected, error.Failure);
        Assert.Equal(550, error.SmtpStatusCode);
        Assert.Null(error.InnerException);
        LogEvent logEvent = Assert.Single(sink.Events);
        Assert.Null(logEvent.Exception);
        string entry = logEvent.RenderMessage();
        Assert.Contains("RecipientRejected", entry);
        AssertRedacted(entry + error);
    }

    [Fact]
    public void Send_StartTlsUnavailable_FailsBeforeSendingCredentials()
    {
        using LoopbackSmtpServer relay = new(WithholdStartTls);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, useTls: true, timeoutSeconds: 10), false, logger);

        EmailDeliveryException error = Assert.Throws<EmailDeliveryException>(() => sender.Send(CreateMessage()));
        relay.AssertCompleted();

        Assert.Equal(EmailDeliveryFailure.Connection, error.Failure);
        AssertRedacted(Assert.Single(sink.Events).RenderMessage() + error);
    }

    [Fact]
    public void Send_ClosedLocalPort_ReportsConnectionFailure()
    {
        using TcpListener listener = new(IPAddress.Loopback, IPEndPoint.MinPort);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        SmtpEmailSender sender = new(CreateSettings(port), true, NullLogger<SmtpEmailSender>.Instance);

        Exception? error = Record.Exception(() => sender.Send(CreateMessage()));

        Assert.Equal(EmailDeliveryFailure.Connection, (error as EmailDeliveryException)?.Failure);
    }

    [Fact]
    public void Send_NoGreetingBeforeDeadline_ReportsTimeout()
    {
        using TcpListener listener = new(IPAddress.Loopback, IPEndPoint.MinPort);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        SmtpEmailSender sender = new(CreateSettings(port), true, NullLogger<SmtpEmailSender>.Instance);

        EmailDeliveryException error = Assert.Throws<EmailDeliveryException>(() => sender.Send(CreateMessage()));

        Assert.Equal(EmailDeliveryFailure.Timeout, error.Failure);
    }

    [Fact]
    public void Send_CallerCancelsAfterTcpConnect_PropagatesCancellation()
    {
        using CancellationTokenSource caller = new();
        using LoopbackSmtpServer relay = new(CancelSend);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 15), true, logger);

        Assert.ThrowsAny<OperationCanceledException>(() => sender.Send(CreateMessage(), caller.Token));
        relay.AssertCompleted();

        Assert.Empty(sink.Events);

        void CancelSend(TcpClient connection)
        {
            caller.Cancel();
        }
    }

    [Theory]
    [InlineData("Name <recipient@example.test>")]
    [InlineData("first@example.test, second@example.test")]
    [InlineData("recipient@example.test\r\nBcc: copy@example.test")]
    public void CreateMessage_RecipientIsNotABareMailbox_RejectsTheInput(string recipient)
    {
        EmailContent content = new(Subject, SampleCode, SampleCode);

        ArgumentException error = Assert.Throws<ArgumentException>(() => new EmailMessage(recipient, content));

        Assert.Equal("recipient", error.ParamName);
        Assert.DoesNotContain(recipient, error.Message);
    }

    private static ILoggerFactory CreateLoggerFactory(EmailTestLogSink sink)
    {
        LoggerConfiguration configuration = new();
        configuration.WriteTo.Sink(sink);
        Serilog.Core.Logger logger = configuration.CreateLogger();
        return new SerilogLoggerFactory(logger, dispose: true);
    }

    private static SmtpSettings CreateSettings(int port, bool useTls = false, int timeoutSeconds = 1)
    {
        SmtpTransportSecurity security = SmtpTransportSecurity.DevelopmentLoopback;
        if (useTls)
        {
            security = SmtpTransportSecurity.StartTls;
        }

        return new SmtpSettings
        {
            Host = IPAddress.Loopback.ToString(),
            Port = port,
            Security = security,
            SenderAddress = Sender,
            SenderName = "Vértigo",
            TimeoutSeconds = timeoutSeconds,
            Username = useTls ? "test-user" : string.Empty,
            Password = useTls ? SamplePassword : string.Empty
        };
    }

    private static EmailMessage CreateMessage()
    {
        return new EmailMessage(Recipient, new EmailContent(Subject, SampleCode, $"<p>{SampleCode}</p>"));
    }

    private static void RejectRecipient(TcpClient connection)
    {
        NetworkStream stream = connection.GetStream();
        using StreamReader reader = new(stream);
        using StreamWriter writer = new(stream) { NewLine = "\r\n", AutoFlush = true };
        Greet(reader, writer);
        Assert.Equal($"MAIL FROM:<{Sender}>", reader.ReadLine());
        writer.WriteLine("250 Sender OK");
        Assert.Equal($"RCPT TO:<{Recipient}>", reader.ReadLine());
        writer.WriteLine($"550 {PrivateReply}");

        Assert.Equal("RSET", reader.ReadLine());
        writer.WriteLine("250 Reset OK");
        Assert.Null(reader.ReadLine());
    }

    private static void WithholdStartTls(TcpClient connection)
    {
        NetworkStream stream = connection.GetStream();
        using StreamReader reader = new(stream);
        using StreamWriter writer = new(stream) { NewLine = "\r\n", AutoFlush = true };
        Greet(reader, writer);
        Assert.Null(reader.ReadLine());
    }

    private static void Greet(StreamReader reader, StreamWriter writer)
    {
        writer.WriteLine("220 local.test ESMTP");
        Assert.StartsWith("EHLO ", reader.ReadLine());
        writer.WriteLine("250 local.test");
    }

    private static void AssertRedacted(string diagnostic)
    {
        Assert.DoesNotContain(PrivateReply, diagnostic);
        Assert.DoesNotContain(Recipient, diagnostic);
        Assert.DoesNotContain(Subject, diagnostic);
        Assert.DoesNotContain(SampleCode, diagnostic);
        Assert.DoesNotContain(SamplePassword, diagnostic);
    }
}
