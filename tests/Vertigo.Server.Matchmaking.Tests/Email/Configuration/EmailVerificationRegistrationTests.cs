using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.Host.Email.Configuration;
using Vertigo.Server.Matchmaking.Tests.Email.Fakes;
using Vertigo.Server.PlayerManagement.Verification;

namespace Vertigo.Server.Matchmaking.Tests.Email.Configuration;

public sealed class EmailVerificationRegistrationTests
{
    private const string Prefix = "Email:Verification:";

    [Fact]
    public void Register_SectionAbsent_KeepsVerificationDisabled()
    {
        ServiceCollection services = new();
        services.AddEmailVerification(new ConfigurationBuilder().Build());
        Assert.Empty(services);
    }

    [Theory]
    [InlineData("MaximumAttempts", "6", "outside the supported range")]
    [InlineData("ValidityMinutes", "0", "outside the supported range")]
    [InlineData("ResendSeconds", "29", "outside the supported range")]
    [InlineData("HourlySendLimit", "11", "outside the supported range")]
    [InlineData("SourceHourlyLimit", "61", "outside the supported range")]
    [InlineData("ValidityMinutes", "abc", "must be integers")]
    [InlineData("ValidityMinutes", "5", "must be a dedicated")]
    public void Register_IncompleteOrInvalidValues_ReturnsSanitizedDiagnostic(
        string setting, string value, string diagnostic)
    {
        ServiceCollection services = new();
        IConfiguration configuration = Configure((setting, value));
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => services.AddEmailVerification(configuration));
        Assert.Contains(diagnostic, error.Message);
        Assert.Null(error.InnerException);
    }

    [Fact]
    public void Register_InvalidKeyAndMissingTransport_FailWithoutLeakingKey()
    {
        ServiceCollection services = new();
        string invalidKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(31));
        InvalidOperationException invalid = Assert.Throws<InvalidOperationException>(
            () => services.AddEmailVerification(Configure(("HmacKey", invalidKey))));
        Assert.False(invalid.Message.Contains(invalidKey, StringComparison.Ordinal));

        string key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        IConfiguration ready = Configure(("HmacKey", key));
        InvalidOperationException noSender = Assert.Throws<InvalidOperationException>(
            () => services.AddEmailVerification(ready));
        Assert.Contains("requires an SMTP sender", noSender.Message);
        Assert.False(noSender.Message.Contains(key, StringComparison.Ordinal));

        services.AddSingleton<IEmailSender, FakeEmailSender>();
        services.AddEmailVerification(ready);
        Assert.Contains(services, service => service.ServiceType == typeof(EmailVerificationService));
        Assert.Contains(services, service => service.ImplementationType == typeof(EmailVerificationRepository));
        Assert.Contains(services, service => service.ServiceType == typeof(IHostedService)
            && service.ImplementationType == typeof(EmailVerificationCleanupWorker));
    }

    [Fact]
    public void ResolveVerificationText_EveryOutcome_HasSpanishAndEnglishResources()
    {
        EmailTemplates templates = new();
        CultureInfo spanish = CultureInfo.GetCultureInfo("es-MX");
        CultureInfo english = CultureInfo.GetCultureInfo("en-GB");
        foreach (EmailVerificationOutcome outcome in Enum.GetValues<EmailVerificationOutcome>())
        {
            string key = new EmailVerificationResult(outcome).MessageKey;
            Assert.NotEqual(templates.ResolveVerificationText(key, spanish),
                templates.ResolveVerificationText(key, english));
        }

        Assert.Throws<ArgumentException>(() => templates.ResolveVerificationText("Email.Footer", spanish));
    }

    private static IConfiguration Configure((string Key, string Value) setting)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                [Prefix + setting.Key] = setting.Value
            }).Build();
    }
}
