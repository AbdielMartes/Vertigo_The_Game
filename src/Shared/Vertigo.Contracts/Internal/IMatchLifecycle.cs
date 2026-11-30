namespace Vertigo.Contracts.Internal;

// In-process API only; deliberately not a CoreWCF endpoint.
public interface IMatchLifecycle
{
    (MatchLifecycleStatus Status, long Revision)? ReadLifecycle(Guid matchId);

    bool TryFinish(Guid matchId);

    bool TryCancel(Guid matchId);

    int PurgeTerminated(TimeSpan retention);
}
