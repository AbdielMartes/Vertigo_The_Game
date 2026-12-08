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
    public async Task GetRanking_RepresentativeDirectory_ReturnsExpectedEntriesOverNetTcp()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IStatisticsService> factory =
            host.CreateFactory<IStatisticsService>(ServiceEndpoints.StatisticsServicePath);
        IStatisticsService service = factory.CreateChannel();

        List<RankingEntry> entries = service.GetRanking(token);
        ((IClientChannel)service).Close();
        MeasureList("Global ranking", entries);

        Assert.Equal(50, entries.Count);
    }

    [Fact]
    public async Task GetFriendsRanking_RepresentativeDirectory_ReturnsExpectedEntriesOverNetTcp()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IStatisticsService> factory =
            host.CreateFactory<IStatisticsService>(ServiceEndpoints.StatisticsServicePath);
        IStatisticsService service = factory.CreateChannel();

        List<RankingEntry> entries = service.GetFriendsRanking(token);
        ((IClientChannel)service).Close();
        MeasureList("Friend ranking", entries);

        Assert.Equal(FriendCount + 1, entries.Count);
    }

    [Fact]
    public async Task GetFriends_RepresentativeDirectory_ReturnsExpectedEntriesOverNetTcp()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<FriendEntry> entries = service.GetFriends(token);
        ((IClientChannel)service).Close();
        MeasureList("Friends", entries);

        Assert.Equal(FriendCount, entries.Count);
    }

    [Fact]
    public async Task SearchPlayers_RepresentativeDirectory_ReturnsExpectedEntriesOverNetTcp()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<PlayerSearchEntry> entries = service.SearchPlayers("fixture", token);
        ((IClientChannel)service).Close();
        MeasureList("Player search", entries);

        Assert.Equal(20, entries.Count);
    }

    [Fact]
    public async Task GetBlockedPlayers_RepresentativeDirectory_ReturnsExpectedEntriesOverNetTcp()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();

        List<BlockedPlayerSummary> entries = service.GetBlockedPlayers(token);
        ((IClientChannel)service).Close();
        MeasureList("Blocked players", entries);

        Assert.Equal(BlockCount, entries.Count);
    }

    [Fact]
    public async Task GetRanking_RepresentativeDirectory_FitsReceiveQuotaOverNetTcp()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IStatisticsService> factory =
            host.CreateFactory<IStatisticsService>(ServiceEndpoints.StatisticsServicePath);
        IStatisticsService service = factory.CreateChannel();

        List<RankingEntry> entries = service.GetRanking(token);
        ((IClientChannel)service).Close();
        long bytes = BinaryPayloadSize.Measure(entries);

        Assert.True(bytes < NetTcpLimits.MaxReceivedMessageSize);
    }

    [Fact]
    public async Task GetFriendsRanking_RepresentativeDirectory_FitsReceiveQuotaOverNetTcp()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IStatisticsService> factory =
            host.CreateFactory<IStatisticsService>(ServiceEndpoints.StatisticsServicePath);
        IStatisticsService service = factory.CreateChannel();

        List<RankingEntry> entries = service.GetFriendsRanking(token);
        ((IClientChannel)service).Close();
        long bytes = BinaryPayloadSize.Measure(entries);

        Assert.True(bytes < NetTcpLimits.MaxReceivedMessageSize);
    }

    [Fact]
    public async Task GetFriends_RepresentativeDirectory_FitsReceiveQuotaOverNetTcp()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<FriendEntry> entries = service.GetFriends(token);
        ((IClientChannel)service).Close();
        long bytes = BinaryPayloadSize.Measure(entries);

        Assert.True(bytes < NetTcpLimits.MaxReceivedMessageSize);
    }

    [Fact]
    public async Task SearchPlayers_RepresentativeDirectory_FitsReceiveQuotaOverNetTcp()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<PlayerSearchEntry> entries = service.SearchPlayers("fixture", token);
        ((IClientChannel)service).Close();
        long bytes = BinaryPayloadSize.Measure(entries);

        Assert.True(bytes < NetTcpLimits.MaxReceivedMessageSize);
    }

    [Fact]
    public async Task GetBlockedPlayers_RepresentativeDirectory_FitsReceiveQuotaOverNetTcp()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();

        List<BlockedPlayerSummary> entries = service.GetBlockedPlayers(token);
        ((IClientChannel)service).Close();
        long bytes = BinaryPayloadSize.Measure(entries);

        Assert.True(bytes < NetTcpLimits.MaxReceivedMessageSize);
    }

    [Fact]
    public async Task GetBlockedPlayersPage_MultiplePages_ExcludesSizes()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = service.GetBlockedPlayers(token);
        List<BlockedPlayerSummary> received = new();
        BlockedPlayersCursor? cursor = null;
        List<int> sizes = new();
        List<int> totals = new();
        List<long> bytes = new();
        do
        {
            BlockedPlayersPageRequest request = new() { Size = 3, Cursor = cursor };
            DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> page =
                service.GetBlockedPlayersPage(request, token);
            sizes.Add(page.Items.Count);
            received.AddRange(page.Items);
            totals.Add(received.Count);
            bytes.Add(BinaryPayloadSize.Measure(page));
            cursor = page.NextCursor;
        }
        while (cursor is not null);
        ((IClientChannel)service).Close();

        Assert.DoesNotContain(sizes, size => size is < 1 or > 3);
    }

    [Fact]
    public async Task GetBlockedPlayersPage_MultiplePages_ExcludesTotals()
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
        List<int> sizes = new();
        List<int> totals = new();
        List<long> bytes = new();
        do
        {
            BlockedPlayersPageRequest request = new() { Size = 3, Cursor = cursor };
            DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> page =
                service.GetBlockedPlayersPage(request, token);
            sizes.Add(page.Items.Count);
            received.AddRange(page.Items);
            totals.Add(received.Count);
            bytes.Add(BinaryPayloadSize.Measure(page));
            cursor = page.NextCursor;
        }
        while (cursor is not null);
        ((IClientChannel)service).Close();

        Assert.DoesNotContain(totals, count => count > expected.Count);
    }

    [Fact]
    public async Task GetBlockedPlayersPage_MultiplePages_ExcludesBytes()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        SeedDirectory(host, token);
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = service.GetBlockedPlayers(token);
        List<BlockedPlayerSummary> received = new();
        BlockedPlayersCursor? cursor = null;
        List<int> sizes = new();
        List<int> totals = new();
        List<long> bytes = new();
        do
        {
            BlockedPlayersPageRequest request = new() { Size = 3, Cursor = cursor };
            DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> page =
                service.GetBlockedPlayersPage(request, token);
            sizes.Add(page.Items.Count);
            received.AddRange(page.Items);
            totals.Add(received.Count);
            bytes.Add(BinaryPayloadSize.Measure(page));
            cursor = page.NextCursor;
        }
        while (cursor is not null);
        ((IClientChannel)service).Close();

        Assert.DoesNotContain(bytes, size => size >= DirectoryPageLimits.TargetPayloadBytes);
    }

    [Fact]
    public async Task GetBlockedPlayersPage_MultiplePages_MatchesPlayerId()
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
        List<int> sizes = new();
        List<int> totals = new();
        List<long> bytes = new();
        do
        {
            BlockedPlayersPageRequest request = new() { Size = 3, Cursor = cursor };
            DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> page =
                service.GetBlockedPlayersPage(request, token);
            sizes.Add(page.Items.Count);
            received.AddRange(page.Items);
            totals.Add(received.Count);
            bytes.Add(BinaryPayloadSize.Measure(page));
            cursor = page.NextCursor;
        }
        while (cursor is not null);
        ((IClientChannel)service).Close();

        Assert.Equal(expected.Select(player => player.PlayerId), received.Select(player => player.PlayerId));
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
