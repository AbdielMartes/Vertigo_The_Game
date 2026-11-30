using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.Host.Email.Configuration;
using Vertigo.Server.Host.Email.Transport;
using Vertigo.Server.Host.Logging;

namespace Vertigo.Server.Host.Email.Diagnostics;

internal static class EmailProbe
{
    internal const string Command = "--send-email-probe";
    private const int FailureExitCode = 1;
    private const string SampleCode = "TEST-ONLY";

    internal static int Run(string[] args)
    {
        int result = FailureExitCode;
        if (args is [Command, string recipient] && EmailMessage.IsMailboxAddress(recipient))
        {
            try
            {
                result = RunWithConfiguration(recipient);
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or FormatException
                                       or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Unable to configure the email probe ({ex.GetType().Name}).");
            }
        }
        else
        {
            Console.Error.WriteLine($"Usage: {Command} <recipient>");
        }

        return result;
    }

    private static int RunWithConfiguration(string recipient)
    {
        HostApplicationBuilder builder = new(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.Logging.ClearProviders();
        using Serilog.Core.Logger logger = ServerLoggingConfiguration.CreateLogger(
            builder.Configuration, builder.Environment);
        builder.Services.AddSerilog(logger, dispose: false);
        builder.Services.AddEmailServices(builder.Configuration, builder.Environment);
        using IHost host = builder.Build();

        IEmailSender sender = host.Services.GetService<IEmailSender>()
            ?? throw new InvalidOperationException($"Configure {SmtpSettings.SectionName} to send a test email.");
        EmailTemplates templates = host.Services.GetRequiredService<EmailTemplates>();
        CultureInfo culture = CultureInfo.GetCultureInfo("es");
        EmailContent content = templates.Render(EmailTemplate.RegistrationVerification, culture, SampleCode);
        EmailMessage message = new(recipient, content);
        return Send(sender, message);
    }

    private static int Send(IEmailSender sender, EmailMessage message)
    {
        int result = 0;
        long started = Stopwatch.GetTimestamp();

        try
        {
            SendProbe(sender, message);
            Console.WriteLine("The SMTP server accepted the test email.");
        }
        catch (EmailDeliveryException ex)
        {
            if (ex.SmtpStatusCode is int statusCode)
            {
                Console.Error.WriteLine($"SMTP status code: {statusCode}.");
            }

            Console.Error.WriteLine($"The test email failed: {ex.Failure}.");
            result = FailureExitCode;
        }

        TimeSpan elapsed = Stopwatch.GetElapsedTime(started);
        Console.WriteLine($"Total SMTP time: {elapsed.TotalMilliseconds:F0} ms.");
        return result;
    }

    private static void SendProbe(IEmailSender sender, EmailMessage message)
    {
        if (sender is SmtpEmailSender smtpSender)
        {
            smtpSender.Send(message, ReportAuthentication);
        }
        else
        {
            sender.Send(message);
        }
    }

    private static void ReportAuthentication(TimeSpan elapsed)
    {
        Console.WriteLine($"SMTP authentication succeeded in {elapsed.TotalMilliseconds:F0} ms.");
    }
}
