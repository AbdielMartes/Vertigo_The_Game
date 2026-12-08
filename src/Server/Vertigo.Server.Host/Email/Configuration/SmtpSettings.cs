using System.Net;
using Vertigo.Server.CrossCutting.Configuration;
using Vertigo.Server.CrossCutting.Email.Models;

namespace Vertigo.Server.Host.Email.Configuration;

internal sealed class SmtpSettings
{
    public const string SectionName = "Email:Smtp";
    private const int DefaultTimeoutSeconds = 15;
    private const int MaximumTimeoutSeconds = 120;

    public string Host { get; init; } = string.Empty;
    public int Port { get; init; }
    public string Username { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string SenderAddress { get; init; } = string.Empty;
    public string SenderName { get; init; } = string.Empty;
    public SmtpTransportSecurity Security { get; init; }
    public int TimeoutSeconds { get; init; } = DefaultTimeoutSeconds;

    public void Validate(bool isDevelopment)
    {
        if (string.IsNullOrWhiteSpace(Host) || Uri.CheckHostName(Host) == UriHostNameType.Unknown)
        {
            throw InvalidSetting(nameof(Host), "specify a DNS name or IP address");
        }

        if (Port <= IPEndPoint.MinPort || Port > IPEndPoint.MaxPort)
        {
            throw InvalidSetting(nameof(Port), "specify a valid TCP port");
        }

        if (!EmailMessage.IsMailboxAddress(SenderAddress))
        {
            throw InvalidSetting(nameof(SenderAddress), "specify a single sender mailbox address");
        }

        if (string.IsNullOrWhiteSpace(SenderName) || SenderName.Any(char.IsControl))
        {
            throw InvalidSetting(nameof(SenderName), "specify a sender display name on a single line");
        }

        if (TimeoutSeconds <= 0 || TimeoutSeconds > MaximumTimeoutSeconds)
        {
            throw InvalidSetting(nameof(TimeoutSeconds), $"specify 1 through {MaximumTimeoutSeconds} seconds");
        }

        ValidateSecurity(isDevelopment);
    }

    private void ValidateSecurity(bool isDevelopment)
    {
        switch (Security)
        {
            case SmtpTransportSecurity.StartTls:
            case SmtpTransportSecurity.TlsOnConnect:
                ValidateCredentials();
                break;
            case SmtpTransportSecurity.DevelopmentLoopback:
                ValidateDevelopment(isDevelopment);
                break;
            default:
                throw InvalidSetting(nameof(Security), "select StartTls, TlsOnConnect or DevelopmentLoopback");
        }
    }

    private void ValidateCredentials()
    {
        if (string.IsNullOrWhiteSpace(Username))
        {
            throw InvalidSetting(nameof(Username), "specify the SMTP username");
        }

        if (string.IsNullOrWhiteSpace(Password))
        {
            throw InvalidSetting(nameof(Password), "specify the SMTP password");
        }
    }

    private void ValidateDevelopment(bool isDevelopment)
    {
        if (!isDevelopment || !IPAddress.TryParse(Host, out IPAddress? address) || !IPAddress.IsLoopback(address))
        {
            throw InvalidSetting(nameof(Security), "cleartext requires Development and a literal loopback IP address");
        }

        if (!string.IsNullOrEmpty(Username) || !string.IsNullOrEmpty(Password))
        {
            throw InvalidSetting(nameof(Security), "cleartext SMTP must have no credentials");
        }
    }

    private static InvalidOperationException InvalidSetting(string key, string requirement)
    {
        return StartupConfigurationError.Create($"Invalid SMTP configuration ({SectionName}:{key}): {requirement}.");
    }
}
