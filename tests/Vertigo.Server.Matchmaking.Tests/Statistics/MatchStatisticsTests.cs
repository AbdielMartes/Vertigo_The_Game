using System.ServiceModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;
using Vertigo.Server.PlayerManagement.Statistics;

namespace Vertigo.Server.Matchmaking.Tests.Statistics;

public sealed class MatchStatisticsTests
{
    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_ReturnsRegisteredProfileOnly()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiration = DateTime.UtcNow.AddMinutes(5);
        string withStatistics = server.SeedRegisteredSession(expiration, false);
        string withoutStatistics = server.SeedRegisteredSession(expiration, false);
        string guest = server.Guests.Create().Token;
        await SetProfileDataAsync(server, withStatistics, withoutStatistics);
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService channel = factory.CreateChannel();

        try
        {
            PlayerMatchRecord populated = channel.GetMyRecord(withStatistics);
            PlayerMatchRecord empty = channel.GetMyRecord(withoutStatistics);
            FaultException<ServiceFault> denied = Assert.Throws<FaultException<ServiceFault>>(
                () => channel.GetMyRecord(guest));

            Assert.Equal((8, 2), (populated.MatchesPlayed, populated.MatchesWon));
            Assert.Equal((2018, 4, "MX"), (populated.CreatedYear, populated.AvatarId, populated.CountryCode));
            Assert.Equal((0, 0), (empty.MatchesPlayed, empty.MatchesWon));
            Assert.Equal(2021, empty.CreatedYear);
            Assert.Null(empty.AvatarId);
            Assert.Null(empty.CountryCode);
            Assert.Equal(ServiceErrorCodes.Unauthorized, denied.Detail.ErrorCode);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Record_SharedVictory_CreditsBothAndBreaksRankingTieByUsername()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using IServiceScope scope = server.Services.CreateScope();
        var sessions = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        var recorder = scope.ServiceProvider.GetRequiredService<CompletedMatchRecorder>();
        var repository = scope.ServiceProvider.GetRequiredService<IMatchStatisticsRepository>();
        DateTime expires = DateTime.UtcNow.AddMinutes(5);
        var first = sessions.Require(server.SeedRegisteredSession(expires, false));
        var second = sessions.Require(server.SeedRegisteredSession(expires, false));
        var third = sessions.Require(server.SeedRegisteredSession(expires, false));
        CompletedMatch tie = new()
        {
            MatchId = Guid.NewGuid(),
            CompletedAt = DateTime.UtcNow,
            Rounds = 3,
            WinningHeight = 25,
            Players = [
            new CompletedMatchPlayer { PlayerId = first.PlayerId, IsWinner = true, FloorsBuilt = 18,
                HighestSkyscraper = 12 },
            new CompletedMatchPlayer { PlayerId = second.PlayerId, IsWinner = true, FloorsBuilt = 18,
                HighestSkyscraper = 12 },
            new CompletedMatchPlayer { PlayerId = third.PlayerId, IsWinner = false, FloorsBuilt = 20,
                HighestSkyscraper = 13 }
        ]
        };

        recorder.Record(tie, CancellationToken.None);

        var ranked = repository.GetRanking(3);
        Assert.Equal(new[] { first.Username, second.Username }.Order(StringComparer.Ordinal),
            ranked.Take(2).Select(player => player.Username));
        Assert.All(ranked.Take(2), player => Assert.Equal(1, player.MatchesWon));
        Assert.Equal(third.Username, ranked[2].Username);
        Assert.Equal(0, ranked[2].MatchesWon);
        Assert.Equal(2, repository.GetRanking(2).Count);
    }

    [Fact]
    public async Task Record_RegisteredWinnerAgainstGuestAndGuestWinner_OnlyCountsRegisteredStatistics()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using IServiceScope scope = server.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        var recorder = scope.ServiceProvider.GetRequiredService<CompletedMatchRecorder>();
        var sessions = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid player = sessions.Require(server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false)).PlayerId;
        Guid guest = server.Guests.Create().PlayerId;
        CompletedMatch won = new()
        {
            MatchId = Guid.NewGuid(),
            CompletedAt = DateTime.UtcNow,
            Rounds = 3,
            WinningHeight = 25,
            SoleWinner = player,
            Players = [new CompletedMatchPlayer { PlayerId = player, IsWinner = true, FloorsBuilt = 18,
                HighestSkyscraper = 12 }, new CompletedMatchPlayer { PlayerId = guest, IsWinner = false,
                    FloorsBuilt = 4,
                    HighestSkyscraper = 4 }]
        };
        CompletedMatch lost = new()
        {
            MatchId = Guid.NewGuid(),
            CompletedAt = DateTime.UtcNow,
            Rounds = 3,
            WinningHeight = 18,
            SoleWinner = guest,
            Players = [new CompletedMatchPlayer { PlayerId = player, IsWinner = false, FloorsBuilt = 8,
                HighestSkyscraper = 7 }, new CompletedMatchPlayer { PlayerId = guest, IsWinner = true, FloorsBuilt = 10,
                    HighestSkyscraper = 8 }]
        };

        recorder.Record(won, CancellationToken.None);
        recorder.Record(lost, CancellationToken.None);
        recorder.Record(won, CancellationToken.None);

        var record = await database.PlayerStats.SingleAsync();
        Assert.Equal(player, record.PlayerId);
        Assert.Equal((2, 1, 26, 12), (record.MatchesPlayed, record.MatchesWon, record.TotalFloorsBuilt,
            record.HighestSkyscraper));
        Assert.Equal(player, (await database.MatchHistory.SingleAsync(match => match.MatchId == won.MatchId)).WinnerId);
        Assert.Null((await database.MatchHistory.SingleAsync(match => match.MatchId == lost.MatchId)).WinnerId);
        Assert.Equal(2, await database.MatchHistory.CountAsync());
    }

    [Fact]
    public async Task Record_CancelledBeforeWrite_LeavesMatchAvailableForRetry()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        CompletedMatchRecorder recorder = scope.ServiceProvider.GetRequiredService<CompletedMatchRecorder>();
        ISessionIdentityResolver sessions = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid player = sessions.Require(server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false)).PlayerId;
        CompletedMatch match = new()
        {
            MatchId = Guid.NewGuid(),
            CompletedAt = DateTime.UtcNow,
            Rounds = 3,
            WinningHeight = 25,
            SoleWinner = player,
            Players = [new CompletedMatchPlayer { PlayerId = player, IsWinner = true, FloorsBuilt = 18,
                HighestSkyscraper = 12 }]
        };
        using CancellationTokenSource cancelled = new();
        cancelled.Cancel();

        Assert.Throws<OperationCanceledException>(() => recorder.Record(match, cancelled.Token));

        Assert.Empty(database.MatchHistory);
        Assert.Empty(database.PlayerStats);
        recorder.Record(match, CancellationToken.None);
        recorder.Record(match, CancellationToken.None);
        Assert.Equal(match.MatchId, Assert.Single(database.MatchHistory).MatchId);
        Assert.Equal(1, Assert.Single(database.PlayerStats).MatchesPlayed);
    }

    private static async Task SetProfileDataAsync(LobbyHarness server, string withStatistics, string withoutStatistics)
    {
        using IServiceScope scope = server.Services.CreateScope();
        ISessionIdentityResolver sessions = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        Guid firstId = sessions.RequireRegistered(withStatistics).PlayerId;
        Guid secondId = sessions.RequireRegistered(withoutStatistics).PlayerId;
        Player first = await database.Players.SingleAsync(player => player.PlayerId == firstId);
        Player second = await database.Players.SingleAsync(player => player.PlayerId == secondId);
        first.CreatedAt = new DateTime(2018, 12, 31, 23, 30, 0, DateTimeKind.Utc);
        first.CountryCode = "MX";
        first.AvatarId = 4;
        second.CreatedAt = new DateTime(2021, 1, 1, 0, 30, 0, DateTimeKind.Utc);
        database.PlayerStats.Add(new PlayerStats { PlayerId = firstId, MatchesPlayed = 8, MatchesWon = 2 });

        await database.SaveChangesAsync();
    }
}
