using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Server.CrossCutting.Configuration;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.PlayerManagement.Authentication.Verification;
using Vertigo.Server.PlayerManagement.Registration.Security;
using Vertigo.Server.PlayerManagement.Verification;

namespace Vertigo.Server.Host.Email.Configuration;

internal static class EmailVerificationRegistration
{
    internal const string SectionName = "Email:Verification";

    internal static void AddEmailVerification(this IServiceCollection services, IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection(SectionName);
        if (section.Exists())
        {
            EmailVerificationPolicy policy = ReadPolicy(section);
            EmailVerificationCode codes = ReadKey(section);
            if (!services.Any(service => service.ServiceType == typeof(IEmailSender)))
            {
                throw StartupConfigurationError.Create("Email verification requires an SMTP sender.");
            }

            services.AddSingleton(policy);
            services.AddSingleton(codes);
            services.AddScoped<EmailVerificationRepository>();
            services.AddTransient<EmailVerificationDelivery>();
            services.AddTransient<EmailVerificationService>();
            services.AddScoped<VerifiedAccessRepository>();
            services.AddScoped<AccessChallengeFlow>();
            services.AddScoped<AccessCredentials>();
            services.AddScoped<VerifiedSessionIssuer>();
            services.AddScoped<VerifiedAccessService>();
            services.AddScoped<AccountSecurityAuthorization>();
            services.AddScoped<SecurityChangeNotices>();
            services.AddScoped<AccountSecurityService>();
            services.AddHostedService<EmailVerificationCleanupWorker>();
        }
    }

    private static EmailVerificationPolicy ReadPolicy(IConfigurationSection section)
    {
        EmailVerificationPolicy policy;
        try
        {
            policy = section.Get<EmailVerificationPolicy>() ?? new EmailVerificationPolicy();
        }
        catch (InvalidOperationException)
        {
            throw StartupConfigurationError.Create("Email verification limits must be integers.");
        }

        if (!policy.IsValid)
        {
            throw StartupConfigurationError.Create("Email verification limits are outside the supported range.");
        }

        return policy;
    }

    private static EmailVerificationCode ReadKey(IConfigurationSection section)
    {
        string encoded = section["HmacKey"] ?? string.Empty;
        Span<byte> key = stackalloc byte[EmailVerificationPolicy.DigestLength];
        if (!Convert.TryFromBase64String(encoded, key, out int length) || length != key.Length)
        {
            throw StartupConfigurationError.Create(
                "Email:Verification:HmacKey must be a dedicated 32-byte Base64 key.");
        }

        return new EmailVerificationCode(key.ToArray());
    }
}
