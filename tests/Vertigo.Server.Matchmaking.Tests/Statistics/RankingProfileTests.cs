using System.ServiceModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Enums;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;

namespace Vertigo.Server.Matchmaking.Tests.Statistics;

public sealed class RankingProfileTests
{
    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesPlayerId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            RankingEntry[] friends = statistics.GetFriendsRanking(viewer).ToArray();

            Assert.Equal(new[] { friendId, viewerId }, friends.Select(entry => entry.PlayerId));
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesAvatarId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            RankingEntry[] friends = statistics.GetFriendsRanking(viewer).ToArray();

            Assert.Equal(6, friends[0].AvatarId);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_ExcludesGetRanking()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();

            Assert.DoesNotContain(statistics.GetRanking(viewer), entry => entry.PlayerId == blockerId);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            string guest = server.Guests.Create().Token;

            Assert.Equal(ServiceErrorCodes.Unauthorized, ((FaultException<ServiceFault>)(Record.Exception(() =>
                statistics.GetFriendsRanking(guest)))!).Detail.ErrorCode);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            string guest = server.Guests.Create().Token;

            Assert.Throws<FaultException<ServiceFault>>(
                () => statistics.GetFriendsRanking(guest));
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesDetailErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            string guest = server.Guests.Create().Token;

            Assert.Equal(ServiceErrorCodes.Unauthorized, ((FaultException<ServiceFault>)(Record.Exception(() =>
                statistics.GetCountryRanking(guest)))!).Detail.ErrorCode);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_RejectsGetCountryRanking()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            string guest = server.Guests.Create().Token;

            Assert.Throws<FaultException<ServiceFault>>(
                () => statistics.GetCountryRanking(guest));
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_HasOneGetCountryRanking()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            RankingEntry country = Assert.Single(statistics.GetCountryRanking(viewer));
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesCountryPlayerId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            RankingEntry country = statistics.GetCountryRanking(viewer).First();

            Assert.Equal(strangerId, country.PlayerId);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesUsername()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            RankingEntry[] friends = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            _ = statistics.GetCountryRanking(viewer).First();
            PublicPlayerProfile profile = statistics.GetPlayerProfile(friendId, viewer);

            Assert.Equal(friends[0].Username, profile.Username);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesCountryCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            _ = statistics.GetCountryRanking(viewer).First();
            PublicPlayerProfile profile = statistics.GetPlayerProfile(friendId, viewer);

            Assert.Equal("AR", profile.Record.CountryCode);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesRecordAvatarId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            _ = statistics.GetCountryRanking(viewer).First();
            PublicPlayerProfile profile = statistics.GetPlayerProfile(friendId, viewer);

            Assert.Equal(6, profile.Record.AvatarId);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesMatchesPlayed()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            _ = statistics.GetCountryRanking(viewer).First();
            PublicPlayerProfile profile = statistics.GetPlayerProfile(friendId, viewer);

            Assert.Equal(5, profile.Record.MatchesPlayed);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesThrowsErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            _ = statistics.GetCountryRanking(viewer).First();
            _ = statistics.GetPlayerProfile(friendId, viewer);

            Assert.Equal(ServiceErrorCodes.UserNotFound, ((FaultException<ServiceFault>)(Record.Exception(() =>
                statistics.GetPlayerProfile(blockerId, viewer)))!).Detail.ErrorCode);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_RejectsGetPlayerProfile()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            _ = statistics.GetCountryRanking(viewer).First();
            _ = statistics.GetPlayerProfile(friendId, viewer);

            Assert.Throws<FaultException<ServiceFault>>(
                () => statistics.GetPlayerProfile(blockerId, viewer));
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesSinglePlayerId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            _ = statistics.GetCountryRanking(viewer).First();
            _ = statistics.GetPlayerProfile(friendId, viewer);

            SetCountry(database, viewerId, "AR");

            Assert.Equal(friendId, statistics.GetCountryRanking(viewer).First().PlayerId);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_HasOneStatisticsGetCountryRanking()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            _ = statistics.GetCountryRanking(viewer).First();
            _ = statistics.GetPlayerProfile(friendId, viewer);

            SetCountry(database, viewerId, "AR");

            Assert.Single(statistics.GetCountryRanking(viewer));
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_MatchesMessageKey()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            _ = statistics.GetCountryRanking(viewer).First();
            _ = statistics.GetPlayerProfile(friendId, viewer);

            SetCountry(database, viewerId, "AR");
            SetCountry(database, viewerId, null);

            Assert.Equal(ServiceMessageKeys.RankingCountryRequired,
                ((FaultException<ServiceFault>)(Record.Exception(() =>
                    statistics.GetCountryRanking(viewer)))!).Detail.MessageKey);
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Rankings_UseAcceptedFriendsAndSavedCountry_RejectsStatisticsGetCountryRanking()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiry = DateTime.UtcNow.AddMinutes(5);
        string viewer = server.SeedRegisteredSession(expiry, false);
        string friend = server.SeedRegisteredSession(expiry, false);
        string stranger = server.SeedRegisteredSession(expiry, false);
        string blocker = server.SeedRegisteredSession(expiry, false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ISessionIdentityResolver identities = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        Guid viewerId = identities.RequireRegistered(viewer).PlayerId;
        Guid friendId = identities.RequireRegistered(friend).PlayerId;
        Guid strangerId = identities.RequireRegistered(stranger).PlayerId;
        Guid blockerId = identities.RequireRegistered(blocker).PlayerId;
        SeedRanking(database, viewerId, (friendId, strangerId, blockerId));
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService statistics = factory.CreateChannel();

        try
        {
            _ = statistics.GetFriendsRanking(viewer).ToArray();
            _ = statistics.GetRanking(viewer);
            _ = server.Guests.Create().Token;
            _ = statistics.GetCountryRanking(viewer).First();
            _ = statistics.GetPlayerProfile(friendId, viewer);

            SetCountry(database, viewerId, "AR");
            SetCountry(database, viewerId, null);

            Assert.Throws<FaultException<ServiceFault>>(
                () => statistics.GetCountryRanking(viewer));
        }
        finally
        {
            ((IClientChannel)statistics).Abort();
            factory.Abort();
        }
    }

    private static void SeedRanking(VertigoDatabaseContext database, Guid viewer,
        (Guid Friend, Guid Stranger, Guid Blocker) others)
    {
        (Guid friend, Guid stranger, Guid blocker) = others;
        SetCountry(database, viewer, "MX");
        SetCountry(database, friend, "AR");
        SetCountry(database, stranger, "MX");
        SetCountry(database, blocker, "MX");
        database.Players.Where(player => player.PlayerId == friend)
            .ExecuteUpdate(setters => setters.SetProperty(player => player.AvatarId, 6));
        database.Friendships.AddRange(
            new Friendship { FriendshipId = Guid.NewGuid(), PlayerRequesterId = friend, PlayerAddresseeId = viewer,
                Status = FriendshipStatus.Accepted, CreatedAt = DateTime.UtcNow },
            new Friendship { FriendshipId = Guid.NewGuid(), PlayerRequesterId = viewer, PlayerAddresseeId = stranger,
                Status = FriendshipStatus.Pending, CreatedAt = DateTime.UtcNow });
        database.BlockedPlayers.Add(new BlockedPlayer
        {
            BlockId = Guid.NewGuid(), PlayerBlockerId = blocker, PlayerBlockedId = viewer, CreatedAt = DateTime.UtcNow
        });
        database.PlayerStats.AddRange(
            new PlayerStats { PlayerId = friend, MatchesPlayed = 5, MatchesWon = 4 },
            new PlayerStats { PlayerId = stranger, MatchesPlayed = 2, MatchesWon = 1 },
            new PlayerStats { PlayerId = blocker, MatchesPlayed = 2, MatchesWon = 2 });
        database.SaveChanges();
    }

    private static void SetCountry(VertigoDatabaseContext database, Guid playerId, string? country)
    {
        database.Players.Where(player => player.PlayerId == playerId)
            .ExecuteUpdate(setters => setters.SetProperty(player => player.CountryCode, country));
    }
}
