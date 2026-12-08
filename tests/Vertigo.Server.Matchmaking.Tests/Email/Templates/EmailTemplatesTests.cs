using System.Globalization;
using System.Net;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.CrossCutting.Email.Templates;

namespace Vertigo.Server.Matchmaking.Tests.Email.Templates;

public sealed class EmailTemplatesTests
{
    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification, "Verifica tu correo para registrarte")]
    [InlineData(EmailTemplate.SignInVerification, "Verifica tu inicio de sesión")]
    [InlineData(EmailTemplate.PasswordChange, "Autoriza el cambio de contraseña")]
    [InlineData(EmailTemplate.PasswordRecovery, "Recupera el acceso a tu cuenta")]
    [InlineData(EmailTemplate.PreviousEmailAuthorization, "Autoriza el cambio desde tu correo actual")]
    [InlineData(EmailTemplate.NewEmailVerification, "Verifica tu nueva dirección de correo")]
    public void Render_VerificationInBothLanguages_MatchesSubject(
        EmailTemplate template, string spanishSubject)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        _ = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);

        Assert.Equal(spanishSubject, spanish.Subject);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification, "Verifica tu correo para registrarte")]
    [InlineData(EmailTemplate.SignInVerification, "Verifica tu inicio de sesión")]
    [InlineData(EmailTemplate.PasswordChange, "Autoriza el cambio de contraseña")]
    [InlineData(EmailTemplate.PasswordRecovery, "Recupera el acceso a tu cuenta")]
    [InlineData(EmailTemplate.PreviousEmailAuthorization, "Autoriza el cambio desde tu correo actual")]
    [InlineData(EmailTemplate.NewEmailVerification, "Verifica tu nueva dirección de correo")]
    public void Render_VerificationInBothLanguages_IncludesSpanishSubject(
        EmailTemplate template, string spanishSubject)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        _ = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);

        Assert.Contains(spanishSubject, spanish.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_IncludesCode(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        _ = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);

        Assert.Contains(Code, spanish.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_EnglishReportsOutcome(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        _ = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);

        Assert.Contains("Vértigo", spanish.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification, "Verifica tu correo para registrarte")]
    [InlineData(EmailTemplate.SignInVerification, "Verifica tu inicio de sesión")]
    [InlineData(EmailTemplate.PasswordChange, "Autoriza el cambio de contraseña")]
    [InlineData(EmailTemplate.PasswordRecovery, "Recupera el acceso a tu cuenta")]
    [InlineData(EmailTemplate.PreviousEmailAuthorization, "Autoriza el cambio desde tu correo actual")]
    [InlineData(EmailTemplate.NewEmailVerification, "Verifica tu nueva dirección de correo")]
    public void Render_VerificationInBothLanguages_IncludesSpanishSubjectSpanishSubject(
        EmailTemplate template, string spanishSubject)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        _ = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);

        Assert.Contains(spanishSubject, WebUtility.HtmlDecode(spanish.Html));
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_IncludesHtmlEncode(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        _ = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);

        Assert.Contains(WebUtility.HtmlEncode(Code), spanish.Html);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_ExcludesCode(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        _ = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);

        Assert.DoesNotContain(Code, spanish.Html);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification,         "Verify your email to complete registration")]
    [InlineData(EmailTemplate.SignInVerification, "Verify your sign-in")]
    [InlineData(EmailTemplate.PasswordChange, "Authorize your password change")]
    [InlineData(EmailTemplate.PasswordRecovery, "Recover access to your account")]
    [InlineData(EmailTemplate.PreviousEmailAuthorization,         "Authorize the change from your current email")]
    [InlineData(EmailTemplate.NewEmailVerification,         "Verify your new email address")]
    public void Render_VerificationInBothLanguages_MatchesEnglishSubject(
        EmailTemplate template, string englishSubject)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);

        Assert.Equal(englishSubject, english.Subject);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification,         "Verify your email to complete registration")]
    [InlineData(EmailTemplate.SignInVerification, "Verify your sign-in")]
    [InlineData(EmailTemplate.PasswordChange, "Authorize your password change")]
    [InlineData(EmailTemplate.PasswordRecovery, "Recover access to your account")]
    [InlineData(EmailTemplate.PreviousEmailAuthorization,         "Authorize the change from your current email")]
    [InlineData(EmailTemplate.NewEmailVerification,         "Verify your new email address")]
    public void Render_VerificationInBothLanguages_IncludesEnglishSubject(
        EmailTemplate template, string englishSubject)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);

        Assert.Contains(englishSubject, english.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_IncludesCodeCode(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);

        Assert.Contains(Code, english.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_EnglishReportsOutcome11(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);

        Assert.Contains("Vértigo", english.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification,         "Verify your email to complete registration")]
    [InlineData(EmailTemplate.SignInVerification, "Verify your sign-in")]
    [InlineData(EmailTemplate.PasswordChange, "Authorize your password change")]
    [InlineData(EmailTemplate.PasswordRecovery, "Recover access to your account")]
    [InlineData(EmailTemplate.PreviousEmailAuthorization,         "Authorize the change from your current email")]
    [InlineData(EmailTemplate.NewEmailVerification,         "Verify your new email address")]
    public void Render_VerificationInBothLanguages_IncludesEnglishSubjectEnglishSubject(
        EmailTemplate template, string englishSubject)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);

        Assert.Contains(englishSubject, WebUtility.HtmlDecode(english.Html));
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_IncludesWebUtilityHtmlEncode(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);
        _ = WebUtility.HtmlDecode(english.Html);

        Assert.Contains(WebUtility.HtmlEncode(Code), english.Html);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_ExcludesCodeCode(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);
        _ = WebUtility.HtmlDecode(english.Html);
        _ = WebUtility.HtmlEncode(Code);

        Assert.DoesNotContain(Code, english.Html);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_EnglishReportsOutcome15(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);
        _ = WebUtility.HtmlDecode(english.Html);
        _ = WebUtility.HtmlEncode(Code);

        Assert.Contains("No compartas este código", spanish.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_EnglishReportsOutcome16(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);
        _ = WebUtility.HtmlDecode(english.Html);
        _ = WebUtility.HtmlEncode(Code);

        Assert.Contains("Do not share this code", english.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_EnglishReportsOutcome17(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);
        _ = WebUtility.HtmlDecode(english.Html);
        _ = WebUtility.HtmlEncode(Code);

        Assert.Contains("lang=\"es\"", spanish.Html);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification)]
    [InlineData(EmailTemplate.SignInVerification)]
    [InlineData(EmailTemplate.PasswordChange)]
    [InlineData(EmailTemplate.PasswordRecovery)]
    [InlineData(EmailTemplate.PreviousEmailAuthorization)]
    [InlineData(EmailTemplate.NewEmailVerification)]
    public void Render_VerificationInBothLanguages_EnglishReportsOutcome18(
        EmailTemplate template)
    {
        const string Code = "<pruéba> & \"ñ\"";
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"), Code);
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"), Code);
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlEncode(Code);
        _ = WebUtility.HtmlDecode(english.Html);
        _ = WebUtility.HtmlEncode(Code);

        Assert.Contains("lang=\"en\"", english.Html);
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged, "Se modificó tu contraseña")]
    [InlineData(EmailTemplate.EmailChanged, "Se modificó tu dirección de correo")]
    public void Render_SecurityNotification_MatchesSubject(
        EmailTemplate template, string spanishSubject)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        _ = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));

        Assert.Equal(spanishSubject, spanish.Subject);
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged, "Your password was changed")]
    [InlineData(EmailTemplate.EmailChanged, "Your email address was changed")]
    public void Render_SecurityNotification_MatchesEnglishSubject(
        EmailTemplate template, string englishSubject)
    {
        EmailTemplates templates = new();

        _ = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));

        Assert.Equal(englishSubject, english.Subject);
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged, "Se modificó tu contraseña")]
    [InlineData(EmailTemplate.EmailChanged, "Se modificó tu dirección de correo")]
    public void Render_SecurityNotification_IncludesSpanishSubject(
        EmailTemplate template, string spanishSubject)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        _ = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));

        Assert.Contains(spanishSubject, WebUtility.HtmlDecode(spanish.Html));
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged, "Your password was changed")]
    [InlineData(EmailTemplate.EmailChanged, "Your email address was changed")]
    public void Render_SecurityNotification_IncludesEnglishSubject(
        EmailTemplate template, string englishSubject)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));
        _ = WebUtility.HtmlDecode(spanish.Html);

        Assert.Contains(englishSubject, WebUtility.HtmlDecode(english.Html));
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged)]
    [InlineData(EmailTemplate.EmailChanged)]
    public void Render_SecurityNotification_EnglishReportsOutcome(
        EmailTemplate template)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlDecode(english.Html);

        Assert.Contains("contacta al equipo de soporte", spanish.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged)]
    [InlineData(EmailTemplate.EmailChanged)]
    public void Render_SecurityNotification_EnglishReportsOutcome6(
        EmailTemplate template)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlDecode(english.Html);

        Assert.Contains("contact support", english.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged)]
    [InlineData(EmailTemplate.EmailChanged)]
    public void Render_SecurityNotification_EnglishReportsOutcome7(
        EmailTemplate template)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlDecode(english.Html);

        Assert.DoesNotContain("Código de verificación", spanish.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged)]
    [InlineData(EmailTemplate.EmailChanged)]
    public void Render_SecurityNotification_EnglishReportsOutcome8(
        EmailTemplate template)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlDecode(english.Html);

        Assert.DoesNotContain("Verification code", english.Html);
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged)]
    [InlineData(EmailTemplate.EmailChanged)]
    public void Render_SecurityNotification_EnglishReportsOutcome9(
        EmailTemplate template)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlDecode(english.Html);

        Assert.Contains("Nos vemos en las alturas.", spanish.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged)]
    [InlineData(EmailTemplate.EmailChanged)]
    public void Render_SecurityNotification_EnglishReportsOutcome10(
        EmailTemplate template)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlDecode(english.Html);

        Assert.Contains("See you at the top.", english.PlainText);
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged)]
    [InlineData(EmailTemplate.EmailChanged)]
    public void Render_SecurityNotification_EnglishReportsOutcome11(
        EmailTemplate template)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlDecode(english.Html);

        Assert.Contains("Aviso de seguridad", spanish.Html);
    }

    [Theory]
    [InlineData(EmailTemplate.PasswordChanged)]
    [InlineData(EmailTemplate.EmailChanged)]
    public void Render_SecurityNotification_EnglishReportsOutcome12(
        EmailTemplate template)
    {
        EmailTemplates templates = new();

        EmailContent spanish = templates.Render(template, CultureInfo.GetCultureInfo("es-MX"));
        EmailContent english = templates.Render(template, CultureInfo.GetCultureInfo("en-US"));
        _ = WebUtility.HtmlDecode(spanish.Html);
        _ = WebUtility.HtmlDecode(english.Html);

        Assert.Contains("Security notice", english.Html);
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification, null)]
    [InlineData(EmailTemplate.PasswordRecovery, "code\nnext")]
    [InlineData(EmailTemplate.PasswordChanged, "TEST-ONLY")]
    public void Render_InvalidCodeForTemplate_ThrowsArgumentException(EmailTemplate template, string? code)
    {
        EmailTemplates templates = new();

        ArgumentException error = Assert.ThrowsAny<ArgumentException>(
            () => templates.Render(template, CultureInfo.InvariantCulture, code));
    }

    [Theory]
    [InlineData(EmailTemplate.RegistrationVerification, null)]
    [InlineData(EmailTemplate.PasswordRecovery, "code\nnext")]
    [InlineData(EmailTemplate.PasswordChanged, "TEST-ONLY")]
    public void Render_InvalidCodeForTemplate_MatchesParamName(EmailTemplate template, string? code)
    {
        EmailTemplates templates = new();

        ArgumentException error = (ArgumentException)(Record.Exception(() => templates.Render(template,
            CultureInfo.InvariantCulture, code)))!;

        Assert.Equal("verificationCode", error.ParamName);
    }

}
