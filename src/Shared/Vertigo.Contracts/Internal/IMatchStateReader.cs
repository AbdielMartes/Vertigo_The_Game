using Vertigo.Contracts.Models;

namespace Vertigo.Contracts.Internal;

public interface IMatchStateReader : IMatchPrivateHandReader
{
    MatchSyncUpdate? ReadUpdate(Guid matchId, Guid playerId, MatchSyncCursor? known);
    (long Revision, Guid? PlayerId, MatchBoardActionKind? Kind)? ReadLatestActivity(Guid matchId);
    bool CanObserveAfterReconnect(Guid matchId, Guid playerId);
    long? ReadExpelledRevision(Guid matchId, Guid playerId);
    IReadOnlyList<Guid> ReadChatParticipants(Guid matchId);
}
