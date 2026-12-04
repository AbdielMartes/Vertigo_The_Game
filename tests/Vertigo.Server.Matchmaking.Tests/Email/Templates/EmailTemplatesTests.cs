using System.Globalization;
using System.Net;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.CrossCutting.Email.Templates;

namespace Vertigo.Server.Matchmaking.Tests.Email.Templates;

public sealed class EmailTemplatesTests
{
    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification, "Verifica tu correo para registrarte",
        "Verify your email to complete registration")]
    [InlineData(EmailTemplate.SignInVerification, "Verifica tu inicio de sesión", "Verify your sign-in")]
    [InlineData(EmailTemplate.PasswordChange, "Autoriza el cambio de contraseña", "Authorize your password change")]
    [InlineData(EmailTemplate.PasswordRecovery, "Recupera el acceso a tu cuenta", "Recover access to your account")]
    [InlineData(EmailTemplate.PreviousEmailAuthorization, "Autoriza el cambio desde tu correo actual",
        "Authorize the change from your current email")]
    [InlineData(EmailTemplate.NewEmailVerification, "Verifica tu nueva dirección de correo",
        "Verify your new email address")]
    public void Render_VerificationInBothLanguages_RendersAndEscapesBothBodies(
        EmailTemplate template, string spanishSubject, string englishSubject)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);

        AssertVerification(spanish, spanishSubject, Code);
        AssertVerification(english, englishSubject, Code);
        Assert.Contains("No compartas este código", spanish.PlainText);
        Assert.Contains("Do not share this code", english.PlainText);
        Assert.Contains("lang=\"es\"", spanish.Html);
        Assert.Contains("lang=\"en\"", english.Html);
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged, "Se modificó tu contraseña", "Your password was changed")]
    [InlineData(EmailTemplate.EmailChanged, "Se modificó tu dirección de correo", "Your email address was changed")]
    public void Render_SecurityNotification_RendersBothLanguagesWithoutVerification(
        EmailTemplate template, string spanishSubject, string englishSubject)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));

        Assert.Equal(spanishSubject, spanish.Subject);
        Assert.Equal(englishSubject, english.Subject);
        Assert.Contains(spanishSubject, WebUtility.HtmlDecode(spanish.Html));
        Assert.Contains(englishSubject, WebUtility.HtmlDecode(english.Html));
        Assert.Contains("contacta al equipo de soporte", spanish.PlainText);
        Assert.Contains("contact support", english.PlainText);
        Assert.DoesNotContain("Código de verificación", spanish.PlainText);
        Assert.DoesNotContain("Verification code", english.Html);
        Assert.Contains("Nos vemos en las alturas.", spanish.PlainText);
        Assert.Contains("See you at the top.", english.PlainText);
        Assert.Contains("Aviso de seguridad", spanish.Html);
        Assert.Contains("Security notice", english.Html);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification, null)]
    [InlineData(EmailTemplate.PasswordRecovery, "code\nnext")]
    [InlineData(EmailTemplate.PasswordChanged, "TEST-ONLY")]
    public void Render_InvalidCodeForTemplate_RejectsTheInput(EmailTemplate template, string? code)
    {
        EmailTemplates templates = new();

        ArgumentException error = Assert.ThrowsAny<ArgumentException>(
            () => templates.Render(template, CultureInfo.InvariantCulture, code));

        Assert.Equal("verificationCode", error.ParamName);
    }

    private static void AssertVerification(EmailContent content, string subject, string code)
    {
        Assert.Equal(subject, content.Subject);
        Assert.Contains(subject, content.PlainText);
        Assert.Contains(code, content.PlainText);
        Assert.Contains("Vértigo", content.PlainText);
        Assert.Contains(subject, WebUtility.HtmlDecode(content.Html));
        Assert.Contains(WebUtility.HtmlEncode(code), content.Html);
        Assert.DoesNotContain(code, content.Html);
    }
}
