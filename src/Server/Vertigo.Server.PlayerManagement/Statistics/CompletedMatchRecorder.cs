using Vertigo.Contracts.Internal;
using Vertigo.Server.DataAccess.Entities.Game;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Interfaces;

namespace Vertigo.Server.PlayerManagement.Statistics;

public sealed class CompletedMatchRecorder
{
    private readonly IMatchStatisticsRepository _repository;

    public CompletedMatchRecorder(IMatchStatisticsRepository repository)
    {
        _repository = repository;
    }

    public void Record(CompletedMatch result, CancellationToken cancellationToken)
    {
        MatchHistory history = new()
        {
            MatchId = result.MatchId,
            PlayedAt = result.CompletedAt,
            RoundsPlayed = result.Rounds,
            WinningHeight = result.WinningHeight,
            WinnerId = result.SoleWinner
        };
        PlayerStats[] contributions = result.Players.Select(player => new PlayerStats
        {
            PlayerId = player.PlayerId,
            MatchesWon = player.IsWinner ? 1 : 0,
            TotalFloorsBuilt = player.FloorsBuilt,
            HighestSkyscraper = player.HighestSkyscraper
        }).ToArray();
        _repository.Record(history, contributions, cancellationToken);
    }
}
