using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.PlayerManagement.Verification;

public sealed class EmailVerificationDelivery
{
    private readonly IEmailSender _sender;
    private readonly EmailTemplates _templates;
    private readonly EmailVerificationPolicy _policy;

    public EmailVerificationDelivery(IEmailSender sender, EmailTemplates templates,
    EmailVerificationPolicy policy)
    {
        _sender = sender;
        _templates = templates;
        _policy = policy;
    }

    internal void Send(EmailVerificationIntent intent, string code, CancellationToken cancellationToken)
    {
        EmailContent content = _templates.RenderVerification(SelectTemplate(intent.Purpose), intent.Culture,
            (code, _policy.ValidityMinutes));
        _sender.Send(new EmailMessage(intent.Recipient, content), cancellationToken);
    }

    private static EmailTemplate SelectTemplate(EmailVerificationPurpose purpose)
    {
        return purpose switch
        {
            EmailVerificationPurpose.Registration => EmailTemplate.RegistrationVerification,
            EmailVerificationPurpose.SignIn => EmailTemplate.SignInVerification,
            EmailVerificationPurpose.PasswordChange => EmailTemplate.PasswordChange,
            EmailVerificationPurpose.CurrentEmail => EmailTemplate.PreviousEmailAuthorization,
            EmailVerificationPurpose.NewEmail => EmailTemplate.NewEmailVerification,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose))
        };
    }
}
