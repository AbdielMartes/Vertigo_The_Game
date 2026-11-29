using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.Host.Email.Transport;

namespace Vertigo.Server.Host.Email.Configuration;

internal static class EmailServiceRegistration
{
    internal static void AddEmailServices(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddSingleton<EmailTemplates>();
        IConfigurationSection section = configuration.GetSection(SmtpSettings.SectionName);

        if (section.Exists())
        {
            SmtpSettings settings = ReadSettings(section);
            bool isDevelopment = environment.IsDevelopment();
            settings.Validate(isDevelopment);
            services.AddSingleton<IEmailSender>(provider =>
                new SmtpEmailSender(settings, isDevelopment, provider.GetRequiredService<ILogger<SmtpEmailSender>>()));
        }
    }

    private static SmtpSettings ReadSettings(IConfigurationSection section)
    {
        SmtpSettings settings;
        try
        {
            settings = section.Get<SmtpSettings>() ?? new SmtpSettings();
        }
        catch (InvalidOperationException)
        {
            // The binder may include the configured value in nested exception messages.
            throw new InvalidOperationException(
                $"Invalid SMTP configuration ({SmtpSettings.SectionName}). "
                + "Check the port, security and timeout values.");
        }

        return settings;
    }
}
