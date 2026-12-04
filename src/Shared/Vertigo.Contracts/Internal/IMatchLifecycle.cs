namespace Vertigo.Contracts.Internal;

public interface IMatchLifecycle
{
    (MatchLifecycleStatus Status, long Revision)? ReadLifecycle(Guid matchId);

    bool TryFinish(Guid matchId);

    bool TryCancel(Guid matchId);

    int PurgeTerminated(TimeSpan retention);
}
