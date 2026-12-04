using System.Globalization;
using System.Resources;
using Vertigo.Server.CrossCutting.Email.Models;

namespace Vertigo.Server.CrossCutting.Email.Templates;

public sealed class EmailTemplates
{
    private readonly ResourceManager _resources = new(
        "Vertigo.Server.CrossCutting.Email.Templates.Strings", typeof(EmailTemplates).Assembly);

    public EmailContent Render(EmailTemplate template, CultureInfo culture, string? verificationCode = null)
    {
        return RenderContent(template, culture, (verificationCode, null));
    }

    public EmailContent RenderVerification(EmailTemplate template, CultureInfo culture,
        (string Code, int ValidityMinutes) verification)
    {
        return RenderContent(template, culture, (verification.Code, verification.ValidityMinutes));
    }

    private EmailContent RenderContent(EmailTemplate template, CultureInfo culture,
        (string? Code, int? ValidityMinutes) verification)
    {
        ArgumentNullException.ThrowIfNull(culture);
        string? verificationCode = verification.Code;
        ValidateCode(template, verificationCode);

        string subject = GetText($"{template}.Subject", culture);
        string description = GetText($"{template}.Description", culture);
        string label = GetText(verificationCode is null ? "Email.SecurityNotice" : "Email.Verification", culture);
        string signOff = GetText("Email.SignOff", culture);
        string footer = GetText("Email.Footer", culture);
        string language = culture.TwoLetterISOLanguageName == "en" ? "en" : "es";
        string plainText = $"{EmailLayout.Brand}\n\n{subject}\n\n{description}";
        string htmlBody = EmailLayout.Description(description);

        if (verificationCode is not null)
        {
            (string PlainText, string Html) proof = BuildVerificationContent(
                (verificationCode, verification.ValidityMinutes), culture);
            plainText += proof.PlainText;
            htmlBody += proof.Html;
        }

        plainText += $"\n\n{signOff}\n{footer}\n\n{EmailLayout.Brand}\n";
        htmlBody += EmailLayout.SignOff(signOff, footer);
        string html = EmailLayout.Render((language, label, subject), htmlBody);
        return new EmailContent(subject, plainText, html) { IncludesBrandIllustration = true };
    }

    private (string PlainText, string Html) BuildVerificationContent(
        (string Code, int? ValidityMinutes) verification, CultureInfo culture)
    {
        string label = GetText("Verification.CodeLabel", culture);
        string warning = GetText("Verification.Warning", culture);
        string? duration = verification.ValidityMinutes is int minutes
            ? string.Format(culture, GetText("Verification.Expiry", culture), minutes) : null;
        string plainDuration = duration is null ? string.Empty : $"\n\n{duration}";
        return ($"\n\n{label}\n{verification.Code}{plainDuration}\n\n{warning}",
            EmailLayout.Verification((label, verification.Code, duration), warning));
    }

    private static void ValidateCode(EmailTemplate template, string? verificationCode)
    {
        if (template == EmailTemplate.None || !Enum.IsDefined(template))
        {
            throw new ArgumentOutOfRangeException(nameof(template), "Select a supported email template.");
        }

        bool requiresCode = template is not (EmailTemplate.PasswordChanged or EmailTemplate.EmailChanged);
        if (requiresCode)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(verificationCode);
            if (verificationCode.Any(char.IsControl))
            {
                throw new ArgumentException("The verification code must be a single line.", nameof(verificationCode));
            }
        }
        else if (verificationCode is not null)
        {
            throw new ArgumentException("A notification must not contain a verification code.",
                nameof(verificationCode));
        }
    }

    public string ResolveVerificationText(string messageKey, CultureInfo culture)
    {
        if (!messageKey.StartsWith("Verification.Outcome.", StringComparison.Ordinal))
        {
            throw new ArgumentException("A verification outcome key is required.", nameof(messageKey));
        }

        return GetText(messageKey, culture);
    }

    private string GetText(string key, CultureInfo culture)
    {
        return _resources.GetString(key, culture)
            ?? throw new InvalidOperationException($"Missing email resource {key}.");
    }
}
