using System.Collections.Concurrent;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

internal static class EngineMatchReads
{
    private static readonly ConcurrentDictionary<Guid, Guid> Hosts = new();

    public static MatchCreation StartObserved(this IMatchSessionStarter game, MatchStartRequest request)
    {
        MatchCreation creation = game.Start(request);
        Hosts[creation.MatchId] = creation.InitialHostPlayerId;
        return creation;
    }

    public static MatchObservation? ReadBoard(this IMatchStateReader game, Guid matchId)
    {
        MatchSyncUpdate? update = game.ReadUpdate(matchId, Hosts.GetValueOrDefault(matchId), null);
        return update is null ? null : MatchReads.Observe(update).Board;
    }

    public static MatchObservation ToBoard(this MatchRecord match)
    {
        MatchSyncUpdate update = match.ReadUpdate(match.Creation.InitialHostPlayerId, null, default)!;
        return MatchReads.Observe(update).Board;
    }
}
