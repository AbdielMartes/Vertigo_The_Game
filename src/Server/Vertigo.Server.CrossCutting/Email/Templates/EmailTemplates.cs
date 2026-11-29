using System.Globalization;
using System.Net;
using System.Resources;
using Vertigo.Server.CrossCutting.Email.Models;

namespace Vertigo.Server.CrossCutting.Email.Templates;

public sealed class EmailTemplates
{
    private const string Brand = "Vértigo";
    private static readonly ResourceManager Resources = new(
        "Vertigo.Server.CrossCutting.Email.Templates.Strings", typeof(EmailTemplates).Assembly);

    public EmailContent Render(EmailTemplate template, CultureInfo culture, string? verificationCode = null)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ValidateCode(template, verificationCode);

        string subject = GetText($"{template}.Subject", culture);
        string description = GetText($"{template}.Description", culture);
        string footer = GetText("Email.Footer", culture);
        string plainText = $"{Brand}\n\n{subject}\n\n{description}";
        string htmlBody = $"<p>{WebUtility.HtmlEncode(description)}</p>";

        if (verificationCode is not null)
        {
            string codeLabel = GetText("Verification.CodeLabel", culture);
            string warning = GetText("Verification.Warning", culture);
            plainText += $"\n\n{codeLabel}\n{verificationCode}\n\n{warning}";
            htmlBody += BuildVerificationBlock(codeLabel, verificationCode, warning);
        }

        plainText += $"\n\n{footer}\n";
        htmlBody += $"""<p style="margin:24px 0 0;color:#1E1F22">{WebUtility.HtmlEncode(footer)}</p>""";
        string language = culture.TwoLetterISOLanguageName == "en" ? "en" : "es";
        string html = BuildLayout(language, subject, htmlBody);
        return new EmailContent(subject, plainText, html);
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

    private static string GetText(string key, CultureInfo culture)
    {
        return Resources.GetString(key, culture)
            ?? throw new InvalidOperationException($"Missing email resource {key}.");
    }

    private static string BuildVerificationBlock(string codeLabel, string verificationCode, string warning)
    {
        return $"""
            <p>{WebUtility.HtmlEncode(codeLabel)}<br>
            <strong style="color:#2B6CB0;font-size:24px">{WebUtility.HtmlEncode(verificationCode)}</strong></p>
            <p>{WebUtility.HtmlEncode(warning)}</p>
            """;
    }

    private static string BuildLayout(string language, string subject, string htmlBody)
    {
        return $"""
            <!doctype html>
            <html lang="{language}"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{WebUtility.HtmlEncode(subject)}</title></head>
            <body style="background:#D3D3D8;color:#1E1F22;font-family:Arial,sans-serif;padding:16px">
            <table role="presentation" align="center" width="100%"
                style="max-width:560px;background:#FFFFFF;border-collapse:collapse">
            <tr><td style="background:#1E1F22;color:#FFFFFF;padding:20px;font-size:22px">
            <strong>{WebUtility.HtmlEncode(Brand)}</strong></td></tr>
            <tr><td style="padding:24px;line-height:1.5">
            <h1 style="margin:0;font-size:24px">{WebUtility.HtmlEncode(subject)}</h1>
            {htmlBody}
            </td></tr></table></body></html>
            """;
    }
}
