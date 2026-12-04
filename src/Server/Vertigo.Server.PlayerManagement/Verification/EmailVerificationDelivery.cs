using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.PlayerManagement.Verification;

public sealed class EmailVerificationDelivery(IEmailSender sender, EmailTemplates templates, EmailVerificationPolicy policy)
{
    internal void Send(EmailVerificationIntent intent, string code, CancellationToken cancellationToken)
    {
        EmailContent content = templates.RenderVerification(SelectTemplate(intent.Purpose), intent.Culture,
            (code, policy.ValidityMinutes));
        sender.Send(new EmailMessage(intent.Recipient, content), cancellationToken);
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
