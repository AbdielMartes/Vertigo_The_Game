using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.Host.Email.Configuration;
using Vertigo.Server.Host.Email.Transport;

namespace Vertigo.Server.Matchmaking.Tests.Email.Integration;

public sealed class MailpitEmailTests
{
    private const string MailpitHttpAddress = "http://127.0.0.1:8025";
    private const int MailpitSmtpPort = 1025;
    private const string SenderAddress = "vertigo@example.test";
    private const string SenderName = "Vértigo";
    private const string SampleCode = "TEST-ÁÉ";

    [MailpitFact]
    public void Send_WithLocalMailpit_CapturesSenderRecipientAndBothUtf8Bodies()
    {
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(15));
        using HttpClient mailpit = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        SmtpEmailSender sender = CreateSender();
        EmailTemplates templates = new();
        EmailContent content = templates.Render(EmailTemplate.SignInVerification, CultureInfo.GetCultureInfo("es-MX"),
            SampleCode);
        EmailMessage message = new($"player-{Guid.NewGuid():N}@example.test", content);

        sender.Send(message, deadline.Token);
        using JsonDocument stored = ReadCaptured(mailpit, message.Recipient, deadline.Token);

        AssertCaptured(stored.RootElement, message);
    }

    private static SmtpEmailSender CreateSender()
    {
        SmtpSettings settings = new()
        {
            Host = IPAddress.Loopback.ToString(),
            Port = MailpitSmtpPort,
            Security = SmtpTransportSecurity.DevelopmentLoopback,
            SenderAddress = SenderAddress,
            SenderName = SenderName
        };
        return new SmtpEmailSender(settings, true, NullLogger<SmtpEmailSender>.Instance);
    }

    private static JsonDocument ReadCaptured(HttpClient mailpit, string recipient,
        CancellationToken cancellationToken)
    {
        string query = Uri.EscapeDataString($"to:{recipient}");
        using JsonDocument matches = ReadJson(mailpit, $"/api/v1/search?query={query}", cancellationToken);
        JsonElement messages = matches.RootElement.GetProperty("messages");
        JsonElement match = Assert.Single(messages.EnumerateArray());
        string? messageId = match.GetProperty("ID").GetString();
        Assert.NotNull(messageId);
        return ReadJson(mailpit, $"/api/v1/message/{messageId}", cancellationToken);
    }

    private static JsonDocument ReadJson(HttpClient mailpit, string path, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, path);
        using HttpResponseMessage response = mailpit.Send(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        using Stream body = response.Content.ReadAsStream(cancellationToken);
        return JsonDocument.Parse(body);
    }

    private static void AssertCaptured(JsonElement stored, EmailMessage message)
    {
        JsonElement from = stored.GetProperty("From");
        JsonElement recipients = stored.GetProperty("To");
        JsonElement to = Assert.Single(recipients.EnumerateArray());
        Assert.Equal(SenderAddress, from.GetProperty("Address").GetString());
        Assert.Equal(SenderName, from.GetProperty("Name").GetString());
        Assert.Equal(message.Recipient, to.GetProperty("Address").GetString());
        Assert.Equal(message.Content.Subject, stored.GetProperty("Subject").GetString());
        Assert.Contains(SampleCode, stored.GetProperty("Text").GetString());
        Assert.Contains(WebUtility.HtmlEncode(SampleCode), stored.GetProperty("HTML").GetString());
    }
}
