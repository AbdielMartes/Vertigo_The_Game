using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;

namespace Vertigo.Server.Game.Matches.Models;

internal sealed class MatchScoring
{
    private const int HandExhaustionBonus = 10;
    private readonly List<RoundScore> _rounds = new();

    public int RoundCount => _rounds.Count;

    public bool HasCompletedRounds => RoundCount > 0;

    public CompletedMatchPlayer GetCompletedPlayer(Guid playerId, bool isWinner, int uncreditedFloors)
    {
        int[] floors = _rounds.Select(round => round.Floors.GetValueOrDefault(playerId))
            .Append(uncreditedFloors).ToArray();
        return new CompletedMatchPlayer
        {
            PlayerId = playerId,
            IsWinner = isWinner,
            FloorsBuilt = floors.Sum(),
            HighestSkyscraper = floors.Max()
        };
    }

    public void AddRound(IReadOnlyDictionary<Guid, int> floors, Guid? closedBy, long? globalClosureRevision = null)
    {
        int highest = floors.Values.Max();
        _rounds.Add(new RoundScore(new Dictionary<Guid, int>(floors), closedBy, highest)
        {
            GlobalClosureRevision = globalClosureRevision
        });
    }

    public IEnumerable<Guid> GetLatestRoundLeaders()
    {
        RoundScore round = _rounds[^1];
        return round.Floors.Where(player => player.Value == round.Highest).Select(player => player.Key);
    }

    public int GetGlobalFloors(Guid playerId)
    {
        return _rounds.Sum(round => round.Floors[playerId] + GetBonus(round, playerId));
    }

    // Recovery must keep the opening order used when historical commands were recorded.
    public int GetRoundOpeningPriority(Guid playerId)
    {
        return _rounds.Sum(round => GetRoundOpeningValue(round, playerId));
    }

    public List<MatchRoundSummary> ToRoundSummaries()
    {
        List<MatchRoundSummary> summaries = new();
        Dictionary<Guid, int> totals = new();

        foreach (RoundScore round in _rounds)
        {
            MatchRoundSummary summary = new()
            {
                RoundNumber = summaries.Count + 1,
                ClosedByPlayerId = round.ClosedBy,
                IsClosedWithoutMoves = round.GlobalClosureRevision.HasValue,
                GlobalClosureRevision = round.GlobalClosureRevision
            };
            foreach ((Guid playerId, int floors) in round.Floors)
            {
                int bonus = GetBonus(round, playerId);
                int total = totals.GetValueOrDefault(playerId) + floors + bonus;
                totals[playerId] = total;
                summary.Players.Add(new MatchRoundPlayerScore
                {
                    PlayerId = playerId,
                    FloorsBuilt = floors,
                    BonusFloors = bonus,
                    TotalFloors = total
                });
            }

            summaries.Add(summary);
        }

        return summaries;
    }

    public Guid[] GetWinners(IReadOnlyList<Guid> players)
    {
        return GetFinalPositions(players).Where(entry => entry.Value == 1).Select(entry => entry.Key).ToArray();
    }

    public Dictionary<Guid, int> GetFinalPositions(IReadOnlyList<Guid> players)
    {
        IEnumerable<(Guid PlayerId, (int GlobalFloors, int RoundsClosed, int HighestPersonalFloors) Rank)> standings =
            players.Select(playerId => (PlayerId: playerId, Rank: GetRank(playerId)))
                .OrderByDescending(entry => entry.Rank);
        Dictionary<Guid, int> positions = new();
        (int GlobalFloors, int RoundsClosed, int HighestPersonalFloors)? previousRank = null;
        int position = 0;
        foreach ((Guid playerId, (int GlobalFloors, int RoundsClosed, int HighestPersonalFloors) rank) in standings)
        {
            if (rank != previousRank)
            {
                position = positions.Count + 1;
                previousRank = rank;
            }

            positions.Add(playerId, position);
        }

        return positions;
    }

    private (int GlobalFloors, int RoundsClosed, int HighestPersonalFloors) GetRank(Guid playerId)
    {
        return (GetGlobalFloors(playerId), _rounds.Count(round => round.ClosedBy == playerId),
            _rounds.Max(round => round.Floors[playerId]));
    }

    private static int GetBonus(RoundScore round, Guid playerId)
    {
        return round.ClosedBy == playerId ? HandExhaustionBonus : 0;
    }

    private static int GetRoundOpeningValue(RoundScore round, Guid playerId)
    {
        const int TallestTowerPriority = 10;
        int floors = round.Floors[playerId];
        return floors > 0 && floors == round.Highest ? floors + TallestTowerPriority : floors;
    }

    private sealed record RoundScore(IReadOnlyDictionary<Guid, int> Floors, Guid? ClosedBy, int Highest)
    {
        public long? GlobalClosureRevision { get; init; }
    }
}
