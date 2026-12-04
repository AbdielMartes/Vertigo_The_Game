namespace Vertigo.Server.DataAccess.Verification;

public sealed record EmailVerificationScope(EmailVerificationPurpose Purpose, Guid OperationId)
{
    public Guid? AccountId { get; init; }
    public Guid? SessionId { get; init; }
    public required string RecipientKey { get; init; }
}
