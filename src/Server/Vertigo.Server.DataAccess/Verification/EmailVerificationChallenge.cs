namespace Vertigo.Server.DataAccess.Verification;

public sealed class EmailVerificationChallenge
{
    public Guid ChallengeId { get; init; }
    public EmailVerificationPurpose Purpose { get; init; }
    public Guid OperationId { get; init; }
    public Guid? AccountId { get; init; }
    public Guid? SessionId { get; init; }
    public required string RecipientKey { get; init; }
    public required string SourceKey { get; init; }
    public required byte[] Verifier { get; init; }
    public DateTimeOffset IssuedAtUtc { get; init; }
    public DateTimeOffset ExpiresAtUtc { get; init; }
    public DateTimeOffset? LastFailedAtUtc { get; set; }
    public DateTimeOffset? ConsumedAtUtc { get; set; }
    public int FailedAttempts { get; set; }
    public EmailVerificationState State { get; set; }

    internal bool IsInScope(EmailVerificationScope scope)
    {
        return Purpose == scope.Purpose && OperationId == scope.OperationId && AccountId == scope.AccountId
            && SessionId == scope.SessionId && RecipientKey == scope.RecipientKey;
    }
}
