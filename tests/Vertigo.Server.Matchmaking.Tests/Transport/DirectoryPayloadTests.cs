using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Enums;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Xunit.Abstractions;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class DirectoryPayloadTests
{
    private const int AccountCount = 60;
    private const int FriendCount = 25;
    private const int BlockCount = 10;
    private readonly ITestOutputHelper _output;

    public DirectoryPayloadTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task ReadDirectory_RepresentativeSocialData_FitsNetTcpQuotas()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);

        VerifyRanking(host, token);
        VerifyFriendsAndSearch(host, token);
        VerifyBlocked(host, token);
    }

    [Fact]
    public async Task GetBlockedPlayersPage_MultiplePages_ReturnsAllBlockedPlayersOnce()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        List<BlockedPlayerSummary> expected = service.GetBlockedPlayers(token);
        List<BlockedPlayerSummary> received = new();
        BlockedPlayersCursor? cursor = null;
        do
        {
            BlockedPlayersPageRequest request = new() { Size = 3, Cursor = cursor };
            DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> page =
                service.GetBlockedPlayersPage(request, token);
            Assert.InRange(page.Items.Count, 1, request.Size);
            received.AddRange(page.Items);
            Assert.True(received.Count <= expected.Count);
            Assert.True(BinaryPayloadSize.Measure(page) < DirectoryPageLimits.TargetPayloadBytes);
            cursor = page.NextCursor;
        }
        while (cursor is not null);
        ((IClientChannel)service).Close();

        Assert.Equal(expected.Select(player => player.PlayerId), received.Select(player => player.PlayerId));
    }

    private void VerifyRanking(LobbyHarness host, string token)
    {
        using ChannelFactory<IStatisticsService> factory =
            host.CreateFactory<IStatisticsService>(ServiceEndpoints.StatisticsServicePath);
        IStatisticsService service = factory.CreateChannel();
        List<RankingEntry> ranking = service.GetRanking(token);
        List<RankingEntry> friends = service.GetFriendsRanking(token);
        ((IClientChannel)service).Close();
        Assert.Equal(50, ranking.Count);
        Assert.Equal(FriendCount + 1, friends.Count);
        MeasureList("Global ranking", ranking);
        MeasureList("Friend ranking", friends);
    }

    private void VerifyFriendsAndSearch(LobbyHarness host, string token)
    {
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();
        List<FriendEntry> friends = service.GetFriends(token);
        List<PlayerSearchEntry> search = service.SearchPlayers("fixture", token);
        ((IClientChannel)service).Close();
        Assert.Equal(FriendCount, friends.Count);
        Assert.Equal(20, search.Count);
        MeasureList("Friends", friends);
        MeasureList("Player search", search);
    }

    private void VerifyBlocked(LobbyHarness host, string token)
    {
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        List<BlockedPlayerSummary> blocked = service.GetBlockedPlayers(token);
        ((IClientChannel)service).Close();
        Assert.Equal(BlockCount, blocked.Count);
        MeasureList("Blocked players", blocked);
    }

    private void MeasureList<T>(string name, List<T> items)
    {
        _output.WriteLine($"{name}, {items.Count} entries: {BinaryPayloadSize.Measure(items)} binary XML bytes.");
    }

    private static void SeedDirectory(LobbyHarness host, string token)
    {
        using ChannelFactory<IAuthService> factory = host.CreateFactory<IAuthService>(ServiceEndpoints.AuthServicePath);
        IAuthService auth = factory.CreateChannel();
        UserSession owner = auth.ResumeSession(token);
        ((IClientChannel)auth).Close();

        using IServiceScope scope = host.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        for (int index = 0; index < AccountCount; index++)
        {
            Player player = CreateAccount(index);
            database.Players.Add(player);
            if (index < FriendCount)
            {
                database.Friendships.Add(new Friendship
                {
                    FriendshipId = Guid.NewGuid(),
                    PlayerRequesterId = owner.PlayerId,
                    PlayerAddresseeId = player.PlayerId,
                    Status = FriendshipStatus.Accepted,
                    CreatedAt = DateTime.UtcNow
                });
            }
            else if (index < FriendCount + BlockCount)
            {
                database.BlockedPlayers.Add(new BlockedPlayer
                {
                    BlockId = Guid.NewGuid(),
                    PlayerBlockerId = owner.PlayerId,
                    PlayerBlockedId = player.PlayerId,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        database.SaveChanges();
    }

    private static Player CreateAccount(int index)
    {
        return new Player
        {
            PlayerId = Guid.NewGuid(),
            Username = $"fixtureplayer{index:D2}",
            Email = $"fixture{index:D2}@example.test",
            CreatedAt = DateTime.UtcNow,
            Stats = new PlayerStats { MatchesPlayed = 10, MatchesWon = index % 10, TotalFloorsBuilt = 100 + index }
        };
    }
}
