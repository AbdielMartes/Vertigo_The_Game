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
    public async Task GetMyRecord_RegisteredOrGuest_ThrowsServiceFault()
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
            _ = channel.GetMyRecord(withStatistics);
            _ = channel.GetMyRecord(withoutStatistics);
            FaultException<ServiceFault> denied = Assert.Throws<FaultException<ServiceFault>>(
                () => channel.GetMyRecord(guest));
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_MatchesMatchesPlayed()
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
            _ = channel.GetMyRecord(withoutStatistics);
            _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.GetMyRecord(guest)))!;

            Assert.Equal(8, populated.MatchesPlayed);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_MatchesMatchesWon()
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
            _ = channel.GetMyRecord(withoutStatistics);
            _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.GetMyRecord(guest)))!;

            Assert.Equal(2, populated.MatchesWon);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_MatchesCreatedYear()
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
            _ = channel.GetMyRecord(withoutStatistics);
            _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.GetMyRecord(guest)))!;

            Assert.Equal(2018, populated.CreatedYear);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_MatchesAvatarId()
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
            _ = channel.GetMyRecord(withoutStatistics);
            _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.GetMyRecord(guest)))!;

            Assert.Equal(4, populated.AvatarId);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_MatchesCountryCode()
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
            _ = channel.GetMyRecord(withoutStatistics);
            _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.GetMyRecord(guest)))!;

            Assert.Equal("MX", populated.CountryCode);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_MatchesEmptyMatchesPlayed()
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
            _ = channel.GetMyRecord(withStatistics);
            PlayerMatchRecord empty = channel.GetMyRecord(withoutStatistics);
            _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.GetMyRecord(guest)))!;

            Assert.Equal(0, empty.MatchesPlayed);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_MatchesEmptyMatchesWon()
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
            _ = channel.GetMyRecord(withStatistics);
            PlayerMatchRecord empty = channel.GetMyRecord(withoutStatistics);
            _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.GetMyRecord(guest)))!;

            Assert.Equal(0, empty.MatchesWon);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_MatchesEmptyCreatedYear()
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
            _ = channel.GetMyRecord(withStatistics);
            PlayerMatchRecord empty = channel.GetMyRecord(withoutStatistics);
            _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.GetMyRecord(guest)))!;

            Assert.Equal(2021, empty.CreatedYear);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_LeavesUnsetAvatarId()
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
            _ = channel.GetMyRecord(withStatistics);
            PlayerMatchRecord empty = channel.GetMyRecord(withoutStatistics);
            _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.GetMyRecord(guest)))!;

            Assert.Null(empty.AvatarId);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_LeavesUnsetCountryCode()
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
            _ = channel.GetMyRecord(withStatistics);
            PlayerMatchRecord empty = channel.GetMyRecord(withoutStatistics);
            _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.GetMyRecord(guest)))!;

            Assert.Null(empty.CountryCode);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task GetMyRecord_RegisteredOrGuest_MatchesErrorCode()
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
            _ = channel.GetMyRecord(withStatistics);
            _ = channel.GetMyRecord(withoutStatistics);
            FaultException<ServiceFault> denied = (FaultException<ServiceFault>)(Record.Exception(() =>
                channel.GetMyRecord(guest)))!;

            Assert.Equal(ServiceErrorCodes.Unauthorized, denied.Detail.ErrorCode);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Record_SharedVictory_MatchesTake()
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
    }

    [Fact]
    public async Task Record_SharedVictory_ExcludesTake()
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
        _ = new[] { first.Username, second.Username }.Order(StringComparer.Ordinal);
        _ = ranked.Take(2).Select(player => player.Username);

        Assert.DoesNotContain(ranked.Take(2), player => player.MatchesWon != 1);
    }

    [Fact]
    public async Task Record_SharedVictory_MatchesUsername()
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
        _ = new[] { first.Username, second.Username }.Order(StringComparer.Ordinal);
        _ = ranked.Take(2).Select(player => player.Username);
        _ = ranked.Take(2);

        Assert.Equal(third.Username, ranked[2].Username);
    }

    [Fact]
    public async Task Record_SharedVictory_MatchesMatchesWon()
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
        _ = new[] { first.Username, second.Username }.Order(StringComparer.Ordinal);
        _ = ranked.Take(2).Select(player => player.Username);
        _ = ranked.Take(2);

        Assert.Equal(0, ranked[2].MatchesWon);
    }

    [Fact]
    public async Task Record_SharedVictoryReplay_CreditsEachWinnerOnce()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using IServiceScope scope = server.Services.CreateScope();
        var sessions = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        var recorder = scope.ServiceProvider.GetRequiredService<CompletedMatchRecorder>();
        var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        DateTime expires = DateTime.UtcNow.AddMinutes(5);
        var first = sessions.Require(server.SeedRegisteredSession(expires, false));
        var second = sessions.Require(server.SeedRegisteredSession(expires, false));
        CompletedMatch tie = new()
        {
            MatchId = Guid.NewGuid(),
            CompletedAt = DateTime.UtcNow,
            Rounds = 3,
            WinningHeight = 2,
            Players = [
            new CompletedMatchPlayer { PlayerId = first.PlayerId, IsWinner = true, FloorsBuilt = 2,
                HighestSkyscraper = 1 },
            new CompletedMatchPlayer { PlayerId = second.PlayerId, IsWinner = true, FloorsBuilt = 2,
                HighestSkyscraper = 1 }
        ]
        };

        recorder.Record(tie, CancellationToken.None);
        recorder.Record(tie, CancellationToken.None);
        var saved = await database.PlayerStats.AsNoTracking().ToListAsync();

        string expected = string.Join(';', new[] { first.PlayerId, second.PlayerId }
            .Order().Select(id => (id, 1, 1, 2)));
        Assert.Equal((expected, 1, (Guid?)null),
            (string.Join(';', saved.OrderBy(row => row.PlayerId)
                .Select(row => (row.PlayerId, row.MatchesPlayed, row.MatchesWon, row.TotalFloorsBuilt))),
                await database.MatchHistory.CountAsync(), (await database.MatchHistory.SingleAsync()).WinnerId));
    }

    [Fact]
    public async Task Record_SharedVictory_MatchesGetRanking()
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
        _ = new[] { first.Username, second.Username }.Order(StringComparer.Ordinal);
        _ = ranked.Take(2).Select(player => player.Username);
        _ = ranked.Take(2);

        Assert.Equal(2, repository.GetRanking(2).Count);
    }

    [Fact]
    public async Task Record_RegisteredWinnerAgainstGuestAndGuestWinner_MatchesPlayerId()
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
    }

    [Fact]
    public async Task Record_RegisteredWinnerAgainstGuestAndGuestWinner_MatchesMatchesPlayed()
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

        Assert.Equal(2, record.MatchesPlayed);
    }

    [Fact]
    public async Task Record_RegisteredWinnerAgainstGuestAndGuestWinner_MatchesMatchesWon()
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

        Assert.Equal(1, record.MatchesWon);
    }

    [Fact]
    public async Task Record_RegisteredWinnerAgainstGuestAndGuestWinner_MatchesTotalFloorsBuilt()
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

        Assert.Equal(26, record.TotalFloorsBuilt);
    }

    [Fact]
    public async Task Record_RegisteredWinnerAgainstGuestAndGuestWinner_MatchesHighestSkyscraper()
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

        Assert.Equal(12, record.HighestSkyscraper);
    }

    [Fact]
    public async Task Record_RegisteredWinnerAgainstGuestAndGuestWinner_MatchesWinnerId()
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

        _ = await database.PlayerStats.SingleAsync();

        Assert.Equal(player, (await database.MatchHistory.SingleAsync(match => match.MatchId == won.MatchId)).WinnerId);
    }

    [Fact]
    public async Task Record_RegisteredWinnerAgainstGuestAndGuestWinner_LeavesUnsetWinnerId()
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

        _ = await database.PlayerStats.SingleAsync();
        _ = (await database.MatchHistory.SingleAsync(match => match.MatchId == won.MatchId)).WinnerId;

        Assert.Null((await database.MatchHistory.SingleAsync(match => match.MatchId == lost.MatchId)).WinnerId);
    }

    [Fact]
    public async Task Record_RegisteredWinnerAgainstGuestAndGuestWinner_MatchesCountAsync()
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

        _ = await database.PlayerStats.SingleAsync();
        _ = (await database.MatchHistory.SingleAsync(match => match.MatchId == won.MatchId)).WinnerId;
        _ = (await database.MatchHistory.SingleAsync(match => match.MatchId == lost.MatchId)).WinnerId;

        Assert.Equal(2, await database.MatchHistory.CountAsync());
    }

    [Fact]
    public async Task Record_CancelledBeforeWrite_ThrowsOperationCanceledException()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using IServiceScope scope = server.Services.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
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
    }

    [Fact]
    public async Task Record_CancelledBeforeWrite_LeavesEmptyMatchHistory()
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

        Record.Exception(() => recorder.Record(match, cancelled.Token));

        Assert.Empty(database.MatchHistory);
    }

    [Fact]
    public async Task Record_CancelledBeforeWrite_LeavesEmptyPlayerStats()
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

        Record.Exception(() => recorder.Record(match, cancelled.Token));

        Assert.Empty(database.PlayerStats);
    }

    [Fact]
    public async Task Record_CancelledBeforeWrite_MatchesMatchId()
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

        Record.Exception(() => recorder.Record(match, cancelled.Token));
        recorder.Record(match, CancellationToken.None);
        recorder.Record(match, CancellationToken.None);

        Assert.Equal(match.MatchId, database.MatchHistory.First().MatchId);
    }

    [Fact]
    public async Task Record_CancelledBeforeWrite_HasOneMatchHistory()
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

        Record.Exception(() => recorder.Record(match, cancelled.Token));
        recorder.Record(match, CancellationToken.None);
        recorder.Record(match, CancellationToken.None);

        Assert.Single(database.MatchHistory);
    }

    [Fact]
    public async Task Record_CancelledBeforeWrite_MatchesMatchesPlayed()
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

        Record.Exception(() => recorder.Record(match, cancelled.Token));
        recorder.Record(match, CancellationToken.None);
        recorder.Record(match, CancellationToken.None);

        Assert.Equal(1, database.PlayerStats.First().MatchesPlayed);
    }

    [Fact]
    public async Task Record_CancelledBeforeWrite_HasOnePlayerStats()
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

        Record.Exception(() => recorder.Record(match, cancelled.Token));
        recorder.Record(match, CancellationToken.None);
        recorder.Record(match, CancellationToken.None);

        Assert.Single(database.PlayerStats);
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
