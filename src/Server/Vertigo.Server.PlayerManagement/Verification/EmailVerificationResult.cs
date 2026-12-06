using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.PlayerManagement.Verification;

public sealed record EmailVerificationResult(EmailVerificationOutcome Outcome, Guid? ChallengeId = null)
{
    internal Exception? StorageCause { get; init; }

    public string MessageKey => $"Verification.Outcome.{Outcome}";
}
