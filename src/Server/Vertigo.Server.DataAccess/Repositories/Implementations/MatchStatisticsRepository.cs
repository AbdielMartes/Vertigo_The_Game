using System.Data;
using Microsoft.EntityFrameworkCore;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Enums;
using Vertigo.Server.DataAccess.Entities.Game;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.DataAccess.Repositories.Statistics;

namespace Vertigo.Server.DataAccess.Repositories.Implementations;

public sealed class MatchStatisticsRepository : IMatchStatisticsRepository
{
    private readonly VertigoDatabaseContext _database;

    public MatchStatisticsRepository(VertigoDatabaseContext database)
    {
        _database = database;
    }

    public void Record(
        MatchHistory match,
        IReadOnlyList<PlayerStats> contributions,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaction = _database.Database
            .BeginTransaction(IsolationLevel.Serializable);
        if (!_database.MatchHistory.Any(row => row.MatchId == match.MatchId))
        {
            Guid[] participants = contributions.Select(row => row.PlayerId).ToArray();
            Dictionary<Guid, Player> players = _database.Players.Include(player => player.Stats)
                .Where(player => participants.Contains(player.PlayerId))
                .ToDictionary(player => player.PlayerId);
            if (players.Count > 0)
            {
                match.WinnerId = match.WinnerId is Guid winner && players.ContainsKey(winner) ? winner : null;
                _database.MatchHistory.Add(match);
                foreach (PlayerStats score in contributions)
                {
                    if (players.TryGetValue(score.PlayerId, out Player? player))
                    {
                        UpdateStats(player, score);
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                _database.SaveChanges();
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        transaction.Commit();
    }

    public List<RankingPlayer> GetRanking(int limit, Guid? viewerId = null)
    {
        return ReadRanking(VisiblePlayers(viewerId)
            .Where(player => player.Stats != null && player.Stats.MatchesPlayed > 0), limit);
    }

    public List<RankingPlayer> GetFriendsRanking(Guid playerId, RankingPageQuery page)
    {
        IQueryable<Player> players = VisiblePlayers(playerId).Where(player =>
            player.PlayerId == playerId || _database.Friendships.Any(friendship =>
                friendship.Status == FriendshipStatus.Accepted
                && ((friendship.PlayerRequesterId == playerId && friendship.PlayerAddresseeId == player.PlayerId)
                    || (friendship.PlayerAddresseeId == playerId && friendship.PlayerRequesterId == player.PlayerId))));
        if (page.AfterUsername is { } username)
        {
            players = ApplyCursor(players, page, username);
        }

        return ReadRanking(players, page.TakeCount);
    }

    public List<RankingPlayer> GetCountryRanking(Guid playerId, int limit)
    {
        return ReadRanking(VisiblePlayers(playerId).Where(player =>
            player.CountryCode != null && player.Stats != null && player.Stats.MatchesPlayed > 0
            && _database.Players.Any(viewer => viewer.PlayerId == playerId && viewer.CountryCode
                == player.CountryCode)),
            limit);
    }

    public PlayerProfileRecord? GetPlayerProfile(Guid playerId, Guid? viewerId = null)
    {
        return VisiblePlayers(viewerId)
            .Where(player => player.PlayerId == playerId)
            .Select(player => new PlayerProfileRecord
            {
                Username = player.Username,
                CreatedYear = player.CreatedAt.Year,
                AvatarId = player.AvatarId,
                CountryCode = player.CountryCode,
                MatchesPlayed = player.Stats == null ? 0 : player.Stats.MatchesPlayed,
                MatchesWon = player.Stats == null ? 0 : player.Stats.MatchesWon
            })
            .SingleOrDefault();
    }

    private void UpdateStats(Player player, PlayerStats contribution)
    {
        if (player.Stats is null)
        {
            player.Stats = new PlayerStats { PlayerId = player.PlayerId };
            _database.PlayerStats.Add(player.Stats);
        }

        PlayerStats stats = player.Stats;
        stats.MatchesPlayed++;
        stats.MatchesWon += contribution.MatchesWon;
        stats.TotalFloorsBuilt += contribution.TotalFloorsBuilt;
        stats.HighestSkyscraper = Math.Max(stats.HighestSkyscraper, contribution.HighestSkyscraper);
    }

    private static IQueryable<Player> ApplyCursor(IQueryable<Player> players, RankingPageQuery page, string username)
    {
        return from player in players
               let wins = player.Stats == null ? 0 : player.Stats.MatchesWon
               let floors = player.Stats == null ? 0 : player.Stats.TotalFloorsBuilt
               where wins < page.AfterWins || (wins == page.AfterWins && (floors < page.AfterFloors
                   || (floors == page.AfterFloors && (player.Username.CompareTo(username) > 0
                       || (player.Username == username && player.PlayerId.CompareTo(page.AfterPlayerId) > 0)))))
               select player;
    }

    private static List<RankingPlayer> ReadRanking(IQueryable<Player> players, int? limit = null)
    {
        IQueryable<Player> ranking = players
            .OrderByDescending(player => player.Stats == null ? 0 : player.Stats.MatchesWon)
            .ThenByDescending(player => player.Stats == null ? 0 : player.Stats.TotalFloorsBuilt)
            .ThenBy(player => player.Username)
            .ThenBy(player => player.PlayerId);
        if (limit.HasValue)
        {
            ranking = ranking.Take(limit.Value);
        }

        return ranking.Select(player => new RankingPlayer
            {
                PlayerId = player.PlayerId,
                Username = player.Username,
                AvatarId = player.AvatarId,
                MatchesWon = player.Stats == null ? 0 : player.Stats.MatchesWon,
                FloorsBuilt = player.Stats == null ? 0 : player.Stats.TotalFloorsBuilt
            })
            .ToList();
    }

    private IQueryable<Player> VisiblePlayers(Guid? viewerId)
    {
        return _database.Players.AsNoTracking().Where(player => !_database.BlockedPlayers.Any(block =>
            block.PlayerBlockerId == player.PlayerId && block.PlayerBlockedId == viewerId));
    }
}
