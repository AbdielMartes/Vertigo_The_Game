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
    public void Send_RecipientRejected_ThrowsEmailDeliveryException()
    {
        using LoopbackSmtpServer relay = new(RejectRecipient);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 10), true, logger);

        EmailDeliveryException error = Assert.Throws<EmailDeliveryException>(() => sender.Send(CreateMessage()));
    }

    [Fact]
    public void Send_RecipientRejected_MatchesFailure()
    {
        using LoopbackSmtpServer relay = new(RejectRecipient);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 10), true, logger);

        EmailDeliveryException error = (EmailDeliveryException)(Record.Exception(() => sender.Send(CreateMessage())))!;
        relay.AssertCompleted();

        Assert.Equal(EmailDeliveryFailure.RecipientRejected, error.Failure);
    }

    [Fact]
    public void Send_RecipientRejected_MatchesSmtpStatusCode()
    {
        using LoopbackSmtpServer relay = new(RejectRecipient);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 10), true, logger);

        EmailDeliveryException error = (EmailDeliveryException)(Record.Exception(() => sender.Send(CreateMessage())))!;
        relay.AssertCompleted();

        Assert.Equal(550, error.SmtpStatusCode);
    }

    [Fact]
    public void Send_RecipientRejected_LeavesUnsetInnerException()
    {
        using LoopbackSmtpServer relay = new(RejectRecipient);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 10), true, logger);

        EmailDeliveryException error = (EmailDeliveryException)(Record.Exception(() => sender.Send(CreateMessage())))!;
        relay.AssertCompleted();

        Assert.Null(error.InnerException);
    }

    [Fact]
    public void Send_RecipientRejected_HasOneEvents()
    {
        using LoopbackSmtpServer relay = new(RejectRecipient);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 10), true, logger);

        _ = (EmailDeliveryException)(Record.Exception(() => sender.Send(CreateMessage())))!;
        relay.AssertCompleted();
        LogEvent logEvent = Assert.Single(sink.Events);
    }

    [Fact]
    public void Send_RecipientRejected_LeavesUnsetException()
    {
        using LoopbackSmtpServer relay = new(RejectRecipient);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 10), true, logger);

        _ = (EmailDeliveryException)(Record.Exception(() => sender.Send(CreateMessage())))!;
        relay.AssertCompleted();
        LogEvent logEvent = sink.Events.First();

        Assert.Null(logEvent.Exception);
    }

    [Fact]
    public void Send_RecipientRejected_EntryReportsOutcome()
    {
        using LoopbackSmtpServer relay = new(RejectRecipient);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 10), true, logger);

        _ = (EmailDeliveryException)(Record.Exception(() => sender.Send(CreateMessage())))!;
        relay.AssertCompleted();
        LogEvent logEvent = sink.Events.First();
        string entry = logEvent.RenderMessage();

        Assert.Contains("RecipientRejected", entry);
    }

    [Fact]
    public void Send_RecipientRejected_ExcludesPrivateValues()
    {
        using LoopbackSmtpServer relay = new(RejectRecipient);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 10), true, logger);

        EmailDeliveryException error = (EmailDeliveryException)(Record.Exception(() => sender.Send(CreateMessage())))!;
        relay.AssertCompleted();
        LogEvent logEvent = sink.Events.First();
        string entry = logEvent.RenderMessage();

        Assert.DoesNotContain(PrivateValues, value => (entry + error).Contains(value, StringComparison.Ordinal));
    }

    [Fact]
    public void Send_StartTlsUnavailable_ReturnsDeliveryException()
    {
        using LoopbackSmtpServer relay = new(WithholdStartTls);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, useTls: true, timeoutSeconds: 10), false, logger);

        Assert.Throws<EmailDeliveryException>(() => sender.Send(CreateMessage()));
        relay.AssertCompleted();
    }

    [Fact]
    public void Send_StartTlsUnavailable_ReportsConnectionFailure()
    {
        using LoopbackSmtpServer relay = new(WithholdStartTls);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, useTls: true, timeoutSeconds: 10), false, logger);


        Exception? failure = Record.Exception(() => sender.Send(CreateMessage()));
        relay.AssertCompleted();

        Assert.Equal(EmailDeliveryFailure.Connection, (failure as EmailDeliveryException)?.Failure);
    }

    [Fact]
    public void Send_StartTlsUnavailable_WritesOneDiagnostic()
    {
        using LoopbackSmtpServer relay = new(WithholdStartTls);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, useTls: true, timeoutSeconds: 10), false, logger);

        _ = Record.Exception(() => sender.Send(CreateMessage()));
        relay.AssertCompleted();

        Assert.Single(sink.Events);
    }

    [Fact]
    public void Send_StartTlsUnavailable_RedactsPrivateValues()
    {
        using LoopbackSmtpServer relay = new(WithholdStartTls);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, useTls: true, timeoutSeconds: 10), false, logger);


        Exception? failure = Record.Exception(() => sender.Send(CreateMessage()));
        relay.AssertCompleted();

        string diagnostic = sink.Events.First().RenderMessage() + failure;
        Assert.DoesNotContain(PrivateValues, value => diagnostic.Contains(value, StringComparison.Ordinal));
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
    public void Send_ImmediatelyAfterConfirmedConnectionFailure_MatchesFailure()
    {
        using TcpListener endpoint = new(IPAddress.Loopback, IPEndPoint.MinPort);
        endpoint.Start();
        int port = ((IPEndPoint)endpoint.LocalEndpoint).Port;
        endpoint.Stop();
        SmtpEmailSender sender = new(CreateSettings(port, timeoutSeconds: 1), true,
            NullLogger<SmtpEmailSender>.Instance);
        Record.Exception(() => sender.Send(CreateMessage()));
        using TcpListener relay = new(IPAddress.Loopback, port);
        relay.Start();

        var failure = Record.Exception(() => sender.Send(CreateMessage())) as EmailDeliveryException;

        Assert.Equal(EmailDeliveryFailure.Connection, failure?.Failure);
    }

    [Fact]
    public void Send_ImmediatelyAfterConfirmedConnectionFailure_MatchesPending()
    {
        using TcpListener endpoint = new(IPAddress.Loopback, IPEndPoint.MinPort);
        endpoint.Start();
        int port = ((IPEndPoint)endpoint.LocalEndpoint).Port;
        endpoint.Stop();
        SmtpEmailSender sender = new(CreateSettings(port, timeoutSeconds: 1), true,
            NullLogger<SmtpEmailSender>.Instance);
        Record.Exception(() => sender.Send(CreateMessage()));
        using TcpListener relay = new(IPAddress.Loopback, port);
        relay.Start();

        _ = Record.Exception(() => sender.Send(CreateMessage())) as EmailDeliveryException;

        Assert.False(relay.Pending());
    }

    [Fact]
    public void Send_NoGreetingBeforeDeadline_ThrowsEmailDeliveryException()
    {
        using TcpListener listener = new(IPAddress.Loopback, IPEndPoint.MinPort);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        SmtpEmailSender sender = new(CreateSettings(port), true, NullLogger<SmtpEmailSender>.Instance);

        EmailDeliveryException error = Assert.Throws<EmailDeliveryException>(() => sender.Send(CreateMessage()));
    }

    [Fact]
    public void Send_NoGreetingBeforeDeadline_MatchesFailure()
    {
        using TcpListener listener = new(IPAddress.Loopback, IPEndPoint.MinPort);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        SmtpEmailSender sender = new(CreateSettings(port), true, NullLogger<SmtpEmailSender>.Instance);

        EmailDeliveryException error = (EmailDeliveryException)(Record.Exception(() => sender.Send(CreateMessage())))!;

        Assert.Equal(EmailDeliveryFailure.Timeout, error.Failure);
    }

    [Fact]
    public void Send_CallerCancelsAfterTcpConnect_ThrowsOperationCanceledException()
    {
        using CancellationTokenSource caller = new();
        using LoopbackSmtpServer relay = new(CancelSend);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 15), true, logger);

        Assert.ThrowsAny<OperationCanceledException>(() => sender.Send(CreateMessage(), caller.Token));

        void CancelSend(TcpClient connection)
        {
            caller.Cancel();
        }
    }

    [Fact]
    public void Send_CallerCancelsAfterTcpConnect_LeavesEmptyEvents()
    {
        using CancellationTokenSource caller = new();
        using LoopbackSmtpServer relay = new(CancelSend);
        EmailTestLogSink sink = new();
        using ILoggerFactory logging = CreateLoggerFactory(sink);
        ILogger<SmtpEmailSender> logger = logging.CreateLogger<SmtpEmailSender>();
        SmtpEmailSender sender = new(CreateSettings(relay.Port, timeoutSeconds: 15), true, logger);

        Record.Exception(() => sender.Send(CreateMessage(), caller.Token));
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
    public void CreateMessage_RecipientIsNotABareMailbox_ThrowsArgumentException(string recipient)
    {
        EmailContent content = new(Subject, SampleCode, SampleCode);

        ArgumentException error = Assert.Throws<ArgumentException>(() => new EmailMessage(recipient, content));
    }

    [Theory]
    [InlineData("Name <recipient@example.test>")]
    [InlineData("first@example.test, second@example.test")]
    [InlineData("recipient@example.test\r\nBcc: copy@example.test")]
    public void CreateMessage_RecipientIsNotABareMailbox_MatchesParamName(string recipient)
    {
        EmailContent content = new(Subject, SampleCode, SampleCode);

        ArgumentException error = (ArgumentException)(Record.Exception(() => new EmailMessage(recipient, content)))!;

        Assert.Equal("recipient", error.ParamName);
    }

    [Theory]
    [InlineData("Name <recipient@example.test>")]
    [InlineData("first@example.test, second@example.test")]
    [InlineData("recipient@example.test\r\nBcc: copy@example.test")]
    public void CreateMessage_RecipientIsNotABareMailbox_ExcludesRecipient(string recipient)
    {
        EmailContent content = new(Subject, SampleCode, SampleCode);

        ArgumentException error = (ArgumentException)(Record.Exception(() => new EmailMessage(recipient, content)))!;

        Assert.DoesNotContain(recipient, error.Message);
    }

    private static SerilogLoggerFactory CreateLoggerFactory(EmailTestLogSink sink)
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

    private static readonly string[] PrivateValues = [PrivateReply, Recipient, Subject, SampleCode, SamplePassword];
}
