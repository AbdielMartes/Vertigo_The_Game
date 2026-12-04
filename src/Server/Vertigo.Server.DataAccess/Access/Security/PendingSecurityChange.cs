using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.DataAccess.Access.Security;

public sealed class PendingSecurityChange
{
    public Guid OperationId { get; init; }
    public Guid PlayerId { get; init; }
    public Guid SessionId { get; init; }
    public required string CurrentEmail { get; init; }
    public string? NewEmail { get; init; }
    public string? PasswordHash { get; init; }
    public string? PasswordSalt { get; init; }
    public required byte[] SecurityBinding { get; init; }
    public required string Language { get; init; }
    public DateTimeOffset ExpiresAtUtc { get; init; }
    public DateTimeOffset? CurrentEmailVerifiedAtUtc { get; set; }

    public EmailVerificationPurpose Purpose
    {
        get
        {
            EmailVerificationPurpose purpose = EmailVerificationPurpose.PasswordChange;
            if (NewEmail is not null)
            {
                purpose = CurrentEmailVerifiedAtUtc is null
                    ? EmailVerificationPurpose.CurrentEmail
                    : EmailVerificationPurpose.NewEmail;
            }

            return purpose;
        }
    }

    public string Recipient => CurrentEmailVerifiedAtUtc is null ? CurrentEmail : NewEmail ?? CurrentEmail;
}
