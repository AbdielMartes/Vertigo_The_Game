using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Enums;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Xunit.Abstractions;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class PagedDirectoryNetTcpTests
{
    private readonly ITestOutputHelper _output;

    public PagedDirectoryNetTcpTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private const int LargeCount = 650;

    [Fact]
    public async Task Friends_LargeDirectory_ReturnsEveryEntryOnce()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<FriendEntry> received = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetFriendsPage(Request(cursor), owner.Token), LargeCount);
        ((IClientChannel)service).Close();

        Assert.Equal(LargeCount, received.Select(entry => entry.PlayerId).Distinct().Count());
    }

    [Fact]
    public async Task Friends_LargeDirectory_RequiresPagingForLegacyRequest()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        string? fault = ReadFaultCode(() => service.GetFriends(owner.Token));
        ((IClientChannel)service).Close();

        Assert.Equal(ServiceErrorCodes.DirectoryPagingRequired, fault);
    }

    [Fact]
    public async Task Friends_LargeDirectory_SortsByUsername()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<FriendEntry> received = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetFriendsPage(Request(cursor), owner.Token), LargeCount);
        ((IClientChannel)service).Close();
        IEnumerable<string> usernames = received.Select(entry => entry.Username);

        Assert.Equal(usernames.Order(), usernames);
    }

    [Fact]
    public async Task FriendRequests_LargeDirectory_ReturnsEveryEntryOnce()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<FriendshipInvitationEntry> received =
            ReadAll<FriendshipInvitationEntry, PlayerDirectoryCursor>(
            cursor => service.GetPendingFriendRequestsPage(Request(cursor), owner.Token), LargeCount);
        ((IClientChannel)service).Close();

        Assert.Equal(LargeCount, received.Select(entry => entry.SenderId).Distinct().Count());
    }

    [Fact]
    public async Task FriendRequests_LargeDirectory_RequiresPagingForLegacyRequest()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        string? fault = ReadFaultCode(() => service.GetPendingFriendRequests(owner.Token));
        ((IClientChannel)service).Close();

        Assert.Equal(ServiceErrorCodes.DirectoryPagingRequired, fault);
    }

    [Fact]
    public async Task FriendRequests_LargeDirectory_SortsByUsername()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<FriendshipInvitationEntry> received =
            ReadAll<FriendshipInvitationEntry, PlayerDirectoryCursor>(
            cursor => service.GetPendingFriendRequestsPage(Request(cursor), owner.Token), LargeCount);
        ((IClientChannel)service).Close();
        IEnumerable<string> usernames = received.Select(entry => entry.SenderUsername);

        Assert.Equal(usernames.Order(), usernames);
    }

    [Fact]
    public async Task BlockedPlayers_LargeDirectory_ReturnsEveryEntryOnce()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();

        List<BlockedPlayerSummary> received = ReadAll<BlockedPlayerSummary, BlockedPlayersCursor>(
            cursor => service.GetBlockedPlayersPage(new() { Cursor = cursor }, owner.Token), LargeCount);
        ((IClientChannel)service).Close();

        Assert.Equal(LargeCount, received.Select(entry => entry.PlayerId).Distinct().Count());
    }

    [Fact]
    public async Task BlockedPlayers_LargeDirectory_RequiresPagingForLegacyRequest()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();

        string? fault = ReadFaultCode(() => service.GetBlockedPlayers(owner.Token));
        ((IClientChannel)service).Close();

        Assert.Equal(ServiceErrorCodes.DirectoryPagingRequired, fault);
    }

    [Fact]
    public async Task FriendsRanking_LargeDirectory_ReturnsEveryEntryOnce()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IStatisticsService> factory =
            host.CreateFactory<IStatisticsService>(ServiceEndpoints.StatisticsServicePath);
        IStatisticsService service = factory.CreateChannel();

        List<RankingEntry> received = ReadAll<RankingEntry, FriendsRankingCursor>(
            cursor => service.GetFriendsRankingPage(Request(cursor), owner.Token), LargeCount + 1);
        ((IClientChannel)service).Close();

        Assert.Equal(LargeCount + 1, received.Select(entry => entry.PlayerId).Distinct().Count());
    }

    [Fact]
    public async Task FriendsRanking_LargeDirectory_RequiresPagingForLegacyRequest()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IStatisticsService> factory =
            host.CreateFactory<IStatisticsService>(ServiceEndpoints.StatisticsServicePath);
        IStatisticsService service = factory.CreateChannel();

        string? fault = ReadFaultCode(() => service.GetFriendsRanking(owner.Token));
        ((IClientChannel)service).Close();

        Assert.Equal(ServiceErrorCodes.DirectoryPagingRequired, fault);
    }

    [Fact]
    public async Task FriendsRanking_LargeDirectory_IncludesViewer()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IStatisticsService> factory =
            host.CreateFactory<IStatisticsService>(ServiceEndpoints.StatisticsServicePath);
        IStatisticsService service = factory.CreateChannel();

        List<RankingEntry> received = ReadAll<RankingEntry, FriendsRankingCursor>(
            cursor => service.GetFriendsRankingPage(Request(cursor), owner.Token), LargeCount + 1);
        ((IClientChannel)service).Close();

        Assert.Contains(received, entry => entry.PlayerId == owner.PlayerId);
    }

    [Fact]
    public async Task FriendsRanking_LargeDirectory_SortsByRankingCriteria()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));
        using ChannelFactory<IStatisticsService> factory =
            host.CreateFactory<IStatisticsService>(ServiceEndpoints.StatisticsServicePath);
        IStatisticsService service = factory.CreateChannel();

        List<RankingEntry> received = ReadAll<RankingEntry, FriendsRankingCursor>(
            cursor => service.GetFriendsRankingPage(Request(cursor), owner.Token), LargeCount + 1);
        ((IClientChannel)service).Close();

        Assert.Equal(received.OrderByDescending(row => row.MatchesWon).ThenByDescending(row => row.FloorsBuilt)
            .ThenBy(row => row.Username), received);
    }

    [Fact]
    public async Task PlayerDirectory_LargeLists_CompletesEachDirectory()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));

        List<PageTrace> pages = ReadLargeDirectory(host, owner);

        Assert.DoesNotContain(pages, page => !page.HasNext && page.Total != page.ExpectedTotal);
    }

    [Fact]
    public async Task PlayerDirectory_LargeLists_KeepsEveryPageWithinTheItemLimit()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));

        List<PageTrace> pages = ReadLargeDirectory(host, owner);

        Assert.DoesNotContain(pages, page => page.Size > DirectoryPageLimits.MaximumSize);
    }

    [Fact]
    public async Task PlayerDirectory_LargeLists_FillsPagesWithContinuation()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));

        List<PageTrace> pages = ReadLargeDirectory(host, owner);

        Assert.DoesNotContain(pages, page => page.HasNext && page.Size != DirectoryPageLimits.MaximumSize);
    }

    [Fact]
    public async Task PlayerDirectory_LargeLists_StopsBeforeOfferingContinuationAtTheLastItem()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));

        List<PageTrace> pages = ReadLargeDirectory(host, owner);

        Assert.DoesNotContain(pages, page => page.HasNext && page.Total >= page.ExpectedTotal);
    }

    [Fact]
    public async Task PlayerDirectory_LargeLists_KeepsEveryPageWithinThePayloadLimit()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));

        List<PageTrace> pages = ReadLargeDirectory(host, owner);

        Assert.DoesNotContain(pages, page => page.Bytes > DirectoryPageLimits.TargetPayloadBytes);
    }

    [Fact]
    public async Task PlayerDirectory_LargeLists_WouldExceedTheTransportQuotaAsOneResponse()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));

        List<PageTrace> pages = ReadLargeDirectory(host, owner);

        Assert.DoesNotContain(pages,
            page => !page.HasNext && page.AggregateBytes <= NetTcpLimits.MaxReceivedMessageSize);
    }

    [Fact]
    public async Task PlayerDirectory_LargeLists_ExecutesDirectoryQueries()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));

        _ = ReadLargeDirectory(host, owner);

        Assert.NotEmpty(sql.Reads);
    }

    [SqlServerFact]
    public async Task PlayerDirectory_SqlServer_LimitsEveryQuery()
    {
        PagingCommandRecorder sql = new();
        using MigrationDatabase database = new();
        database.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql, database.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));

        _ = ReadLargeDirectory(host, owner);
        string[] commands = sql.Reads.Distinct().ToArray();
        _output.WriteLine(string.Join(Environment.NewLine + Environment.NewLine, commands));

        Assert.DoesNotContain(commands, command => !command.Contains("TOP(", StringComparison.Ordinal));
    }

    [SqlServerFact]
    public async Task PlayerDirectory_SqlServer_OmitsPasswords()
    {
        PagingCommandRecorder sql = new();
        using MigrationDatabase database = new();
        database.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql, database.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));

        _ = ReadLargeDirectory(host, owner);
        string[] commands = sql.Reads.Distinct().ToArray();
        _output.WriteLine(string.Join(Environment.NewLine + Environment.NewLine, commands));

        Assert.DoesNotContain(commands, command => command.Contains("PasswordHash", StringComparison.Ordinal));
    }

    [SqlServerFact]
    public async Task PlayerDirectory_SqlServer_ContinuesByKey()
    {
        PagingCommandRecorder sql = new();
        using MigrationDatabase database = new();
        database.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql, database.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));

        _ = ReadLargeDirectory(host, owner);
        string[] commands = sql.Reads.Distinct().ToArray();
        _output.WriteLine(string.Join(Environment.NewLine + Environment.NewLine, commands));

        Assert.Contains(commands, command => command.Contains("CASE", StringComparison.Ordinal)
            || command.Contains(" > ", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(26)]
    [InlineData(50)]
    public async Task FriendsPage_CommonBoundaries_MatchesReceived(int count)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (count, 0, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<FriendEntry> received = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetFriendsPage(Request(cursor), owner.Token), count);
        ((IClientChannel)service).Close();

        Assert.Equal(count, received.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(26)]
    [InlineData(50)]
    public async Task FriendsPage_CommonBoundaries_MatchesDistinct(int count)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (count, 0, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<FriendEntry> received = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetFriendsPage(Request(cursor), owner.Token), count);
        ((IClientChannel)service).Close();

        Assert.Equal(count, received.Select(entry => entry.PlayerId).Distinct().Count());
    }

    [SqlServerFact]
    public async Task BlockedPage_BlockAndUnblock_LeavesEmptyItems()
    {
        using MigrationDatabase fixture = new();
        fixture.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            fixture.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        int capacity = DirectoryPageLimits.DefaultSize;
        Player[] players = Enumerable.Range(0, capacity + 1).Select(index => CreatePlayer("blocking", index)).ToArray();
        using (IServiceScope scope = host.Services.CreateScope())
        {
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.Players.AddRange(players);
            database.SaveChanges();
        }
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();

        Assert.Empty(service.GetBlockedPlayersPage(new(), owner.Token).Items);
    }

    [SqlServerFact]
    public async Task BlockedPage_BlockAndUnblock_BlockedReportsOutcome()
    {
        using MigrationDatabase fixture = new();
        fixture.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            fixture.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        int capacity = DirectoryPageLimits.DefaultSize;
        Player[] players = Enumerable.Range(0, capacity + 1).Select(index => CreatePlayer("blocking", index)).ToArray();
        using (IServiceScope scope = host.Services.CreateScope())
        {
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.Players.AddRange(players);
            database.SaveChanges();
        }
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = service.GetBlockedPlayersPage(new(), owner.Token).Items;

        bool[] blocked = players.Select(player => service.BlockPlayer(player.PlayerId, owner.Token)).ToArray();

        Assert.DoesNotContain(false, blocked);
    }

    [SqlServerFact]
    public async Task BlockedPage_BlockAndUnblock_MatchesItems()
    {
        using MigrationDatabase fixture = new();
        fixture.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            fixture.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        int capacity = DirectoryPageLimits.DefaultSize;
        Player[] players = Enumerable.Range(0, capacity + 1).Select(index => CreatePlayer("blocking", index)).ToArray();
        using (IServiceScope scope = host.Services.CreateScope())
        {
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.Players.AddRange(players);
            database.SaveChanges();
        }
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = service.GetBlockedPlayersPage(new(), owner.Token).Items;

        _ = players.Select(player => service.BlockPlayer(player.PlayerId, owner.Token)).ToArray();

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> first = service.GetBlockedPlayersPage(new(),
            owner.Token);

        Assert.Equal(capacity, first.Items.Count);
    }

    [SqlServerFact]
    public async Task BlockedPage_BlockAndUnblock_ReturnsNextCursor()
    {
        using MigrationDatabase fixture = new();
        fixture.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            fixture.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        int capacity = DirectoryPageLimits.DefaultSize;
        Player[] players = Enumerable.Range(0, capacity + 1).Select(index => CreatePlayer("blocking", index)).ToArray();
        using (IServiceScope scope = host.Services.CreateScope())
        {
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.Players.AddRange(players);
            database.SaveChanges();
        }
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = service.GetBlockedPlayersPage(new(), owner.Token).Items;

        _ = players.Select(player => service.BlockPlayer(player.PlayerId, owner.Token)).ToArray();

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> first = service.GetBlockedPlayersPage(new(),
            owner.Token);

        Assert.NotNull(first.NextCursor);
    }

    [SqlServerFact]
    public async Task BlockedPage_BlockAndUnblock_HasOneItems()
    {
        using MigrationDatabase fixture = new();
        fixture.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            fixture.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        int capacity = DirectoryPageLimits.DefaultSize;
        Player[] players = Enumerable.Range(0, capacity + 1).Select(index => CreatePlayer("blocking", index)).ToArray();
        using (IServiceScope scope = host.Services.CreateScope())
        {
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.Players.AddRange(players);
            database.SaveChanges();
        }
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = service.GetBlockedPlayersPage(new(), owner.Token).Items;

        _ = players.Select(player => service.BlockPlayer(player.PlayerId, owner.Token)).ToArray();

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> first = service.GetBlockedPlayersPage(new(),
            owner.Token);
        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> last =
            service.GetBlockedPlayersPage(new() { Cursor = first.NextCursor }, owner.Token);
        Guid removed = Assert.Single(last.Items).PlayerId;
    }

    [SqlServerFact]
    public async Task BlockedPage_BlockAndUnblock_LeavesUnsetNextCursor()
    {
        using MigrationDatabase fixture = new();
        fixture.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            fixture.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        int capacity = DirectoryPageLimits.DefaultSize;
        Player[] players = Enumerable.Range(0, capacity + 1).Select(index => CreatePlayer("blocking", index)).ToArray();
        using (IServiceScope scope = host.Services.CreateScope())
        {
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.Players.AddRange(players);
            database.SaveChanges();
        }
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = service.GetBlockedPlayersPage(new(), owner.Token).Items;

        _ = players.Select(player => service.BlockPlayer(player.PlayerId, owner.Token)).ToArray();

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> first = service.GetBlockedPlayersPage(new(),
            owner.Token);
        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> last =
            service.GetBlockedPlayersPage(new() { Cursor = first.NextCursor }, owner.Token);
        _ = last.Items.First().PlayerId;

        Assert.Null(last.NextCursor);
    }

    [SqlServerFact]
    public async Task BlockedPage_BlockAndUnblock_ExcludesItems()
    {
        using MigrationDatabase fixture = new();
        fixture.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            fixture.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        int capacity = DirectoryPageLimits.DefaultSize;
        Player[] players = Enumerable.Range(0, capacity + 1).Select(index => CreatePlayer("blocking", index)).ToArray();
        using (IServiceScope scope = host.Services.CreateScope())
        {
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.Players.AddRange(players);
            database.SaveChanges();
        }
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = service.GetBlockedPlayersPage(new(), owner.Token).Items;

        _ = players.Select(player => service.BlockPlayer(player.PlayerId, owner.Token)).ToArray();

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> first = service.GetBlockedPlayersPage(new(),
            owner.Token);
        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> last =
            service.GetBlockedPlayersPage(new() { Cursor = first.NextCursor }, owner.Token);
        Guid removed = last.Items.First().PlayerId;

        Assert.DoesNotContain(first.Items, item => item.PlayerId == removed);
    }

    [SqlServerFact]
    public async Task BlockedPage_BlockAndUnblock_ConfirmsUnblockPlayer()
    {
        using MigrationDatabase fixture = new();
        fixture.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            fixture.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        int capacity = DirectoryPageLimits.DefaultSize;
        Player[] players = Enumerable.Range(0, capacity + 1).Select(index => CreatePlayer("blocking", index)).ToArray();
        using (IServiceScope scope = host.Services.CreateScope())
        {
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.Players.AddRange(players);
            database.SaveChanges();
        }
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = service.GetBlockedPlayersPage(new(), owner.Token).Items;

        _ = players.Select(player => service.BlockPlayer(player.PlayerId, owner.Token)).ToArray();

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> first = service.GetBlockedPlayersPage(new(),
            owner.Token);
        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> last =
            service.GetBlockedPlayersPage(new() { Cursor = first.NextCursor }, owner.Token);
        Guid removed = last.Items.First().PlayerId;

        Assert.True(service.UnblockPlayer(removed, owner.Token));
    }

    [SqlServerFact]
    public async Task BlockedPage_BlockAndUnblock_MatchesPlayerIdItems()
    {
        using MigrationDatabase fixture = new();
        fixture.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            fixture.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        int capacity = DirectoryPageLimits.DefaultSize;
        Player[] players = Enumerable.Range(0, capacity + 1).Select(index => CreatePlayer("blocking", index)).ToArray();
        using (IServiceScope scope = host.Services.CreateScope())
        {
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.Players.AddRange(players);
            database.SaveChanges();
        }
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = service.GetBlockedPlayersPage(new(), owner.Token).Items;

        _ = players.Select(player => service.BlockPlayer(player.PlayerId, owner.Token)).ToArray();

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> first = service.GetBlockedPlayersPage(new(),
            owner.Token);
        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> last =
            service.GetBlockedPlayersPage(new() { Cursor = first.NextCursor }, owner.Token);
        Guid removed = last.Items.First().PlayerId;
        _ = service.UnblockPlayer(removed, owner.Token);

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> refreshed = service.GetBlockedPlayersPage(new(),
            owner.Token);

        Assert.Equal(first.Items.Select(item => item.PlayerId), refreshed.Items.Select(item => item.PlayerId));
    }

    [SqlServerFact]
    public async Task BlockedPage_BlockAndUnblock_LeavesUnsetRefreshedNextCursor()
    {
        using MigrationDatabase fixture = new();
        fixture.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            fixture.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        int capacity = DirectoryPageLimits.DefaultSize;
        Player[] players = Enumerable.Range(0, capacity + 1).Select(index => CreatePlayer("blocking", index)).ToArray();
        using (IServiceScope scope = host.Services.CreateScope())
        {
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.Players.AddRange(players);
            database.SaveChanges();
        }
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = service.GetBlockedPlayersPage(new(), owner.Token).Items;

        _ = players.Select(player => service.BlockPlayer(player.PlayerId, owner.Token)).ToArray();

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> first = service.GetBlockedPlayersPage(new(),
            owner.Token);
        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> last =
            service.GetBlockedPlayersPage(new() { Cursor = first.NextCursor }, owner.Token);
        Guid removed = last.Items.First().PlayerId;
        _ = service.UnblockPlayer(removed, owner.Token);

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> refreshed = service.GetBlockedPlayersPage(new(),
            owner.Token);

        Assert.Null(refreshed.NextCursor);
    }

    [Fact]
    public async Task FriendsPage_InvalidContinuationAndMissingSession_MatchesGetFriendsPage()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        Assert.Equal(ServiceErrorCodes.InvalidData, ReadFaultCode(() => service.GetFriendsPage(null!, owner.Token)));
    }

    [Fact]
    public async Task FriendsPage_InvalidContinuationAndMissingSession_MatchesInvalidSizeFaults()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        _ = ReadFaultCode(() => service.GetFriendsPage(null!, owner.Token));
        int[] invalidSizes = [0, -1, 26];
        string?[] invalidSizeFaults = invalidSizes.Select(size =>
            ReadFaultCode(() => service.GetFriendsPage(new() { Size = size }, owner.Token))).ToArray();

        Assert.Equal(Enumerable.Repeat(ServiceErrorCodes.InvalidData, invalidSizes.Length), invalidSizeFaults);
    }

    [Fact]
    public async Task FriendsPage_InvalidContinuationAndMissingSession_MatchesTokenGetFriendsPage()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        _ = ReadFaultCode(() => service.GetFriendsPage(null!, owner.Token));
        int[] invalidSizes = [0, -1, 26];
        _ = invalidSizes.Select(size =>
            ReadFaultCode(() => service.GetFriendsPage(new() { Size = size }, owner.Token))).ToArray();
        _ = Enumerable.Repeat(ServiceErrorCodes.InvalidData, invalidSizes.Length);

        PlayerDirectoryCursor cursor = new()
        {
            Kind = PlayerDirectoryKind.PendingRequests, PlayerId = Guid.NewGuid(), Username = "Known"
        };

        Assert.Equal(ServiceErrorCodes.InvalidData, ReadFaultCode(() =>
            service.GetFriendsPage(Request(cursor), owner.Token)));
    }

    [Fact]
    public async Task FriendsPage_InvalidContinuationAndMissingSession_MatchesReadFaultCodeGetFriendsPage()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        _ = ReadFaultCode(() => service.GetFriendsPage(null!, owner.Token));
        int[] invalidSizes = [0, -1, 26];
        _ = invalidSizes.Select(size =>
            ReadFaultCode(() => service.GetFriendsPage(new() { Size = size }, owner.Token))).ToArray();
        _ = Enumerable.Repeat(ServiceErrorCodes.InvalidData, invalidSizes.Length);

        PlayerDirectoryCursor cursor = new()
        {
            Kind = PlayerDirectoryKind.PendingRequests, PlayerId = Guid.NewGuid(), Username = "Known"
        };
        _ = ReadFaultCode(() => service.GetFriendsPage(Request(cursor), owner.Token));
        cursor.Kind = PlayerDirectoryKind.Friends;
        cursor.Username = new string('a', RegistrationRules.UsernameMaximumLength + 1);

        Assert.Equal(ServiceErrorCodes.InvalidData, ReadFaultCode(() =>
            service.GetFriendsPage(Request(cursor), owner.Token)));
    }

    [Fact]
    public async Task FriendsPage_InvalidContinuationAndMissingSession_MatchesServiceGetFriendsPage()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        _ = ReadFaultCode(() => service.GetFriendsPage(null!, owner.Token));
        int[] invalidSizes = [0, -1, 26];
        _ = invalidSizes.Select(size =>
            ReadFaultCode(() => service.GetFriendsPage(new() { Size = size }, owner.Token))).ToArray();
        _ = Enumerable.Repeat(ServiceErrorCodes.InvalidData, invalidSizes.Length);

        PlayerDirectoryCursor cursor = new()
        {
            Kind = PlayerDirectoryKind.PendingRequests, PlayerId = Guid.NewGuid(), Username = "Known"
        };
        _ = ReadFaultCode(() => service.GetFriendsPage(Request(cursor), owner.Token));
        cursor.Kind = PlayerDirectoryKind.Friends;
        cursor.Username = new string('a', RegistrationRules.UsernameMaximumLength + 1);
        _ = ReadFaultCode(() => service.GetFriendsPage(Request(cursor), owner.Token));
        cursor.Username = "Known";
        cursor.PlayerId = Guid.Empty;

        Assert.Equal(ServiceErrorCodes.InvalidData, ReadFaultCode(() =>
            service.GetFriendsPage(Request(cursor), owner.Token)));
    }

    [Fact]
    public async Task FriendsPage_InvalidContinuationAndMissingSession_MatchesCreateGetFriendsPage()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        _ = ReadFaultCode(() => service.GetFriendsPage(null!, owner.Token));
        int[] invalidSizes = [0, -1, 26];
        _ = invalidSizes.Select(size =>
            ReadFaultCode(() => service.GetFriendsPage(new() { Size = size }, owner.Token))).ToArray();
        _ = Enumerable.Repeat(ServiceErrorCodes.InvalidData, invalidSizes.Length);

        PlayerDirectoryCursor cursor = new()
        {
            Kind = PlayerDirectoryKind.PendingRequests, PlayerId = Guid.NewGuid(), Username = "Known"
        };
        _ = ReadFaultCode(() => service.GetFriendsPage(Request(cursor), owner.Token));
        cursor.Kind = PlayerDirectoryKind.Friends;
        cursor.Username = new string('a', RegistrationRules.UsernameMaximumLength + 1);
        _ = ReadFaultCode(() => service.GetFriendsPage(Request(cursor), owner.Token));
        cursor.Username = "Known";
        cursor.PlayerId = Guid.Empty;
        _ = ReadFaultCode(() => service.GetFriendsPage(Request(cursor), owner.Token));

        Assert.Equal(ServiceErrorCodes.Unauthorized, ReadFaultCode(() => service.GetFriendsPage(new(),
            host.Guests.Create().Token)));
    }

    [Fact]
    public async Task FriendsPage_InvalidContinuationAndMissingSession_LeavesEmptyItems()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        _ = ReadFaultCode(() => service.GetFriendsPage(null!, owner.Token));
        int[] invalidSizes = [0, -1, 26];
        _ = invalidSizes.Select(size =>
            ReadFaultCode(() => service.GetFriendsPage(new() { Size = size }, owner.Token))).ToArray();
        _ = Enumerable.Repeat(ServiceErrorCodes.InvalidData, invalidSizes.Length);

        PlayerDirectoryCursor cursor = new()
        {
            Kind = PlayerDirectoryKind.PendingRequests, PlayerId = Guid.NewGuid(), Username = "Known"
        };
        _ = ReadFaultCode(() => service.GetFriendsPage(Request(cursor), owner.Token));
        cursor.Kind = PlayerDirectoryKind.Friends;
        cursor.Username = new string('a', RegistrationRules.UsernameMaximumLength + 1);
        _ = ReadFaultCode(() => service.GetFriendsPage(Request(cursor), owner.Token));
        cursor.Username = "Known";
        cursor.PlayerId = Guid.Empty;
        _ = ReadFaultCode(() => service.GetFriendsPage(Request(cursor), owner.Token));
        _ = ReadFaultCode(() => service.GetFriendsPage(new(), host.Guests.Create().Token));

        Assert.Empty(service.GetFriendsPage(new(), owner.Token).Items);
    }

    [Fact]
    public async Task FriendsPage_CursorFromAnotherViewer_ReturnsCursor()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        _ = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (26, 0, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        PlayerDirectoryCursor? cursor = service.GetFriendsPage(new(), owner.Token).NextCursor;

        Assert.NotNull(cursor);
    }

    [Fact]
    public async Task FriendsPage_CursorFromAnotherViewer_LeavesEmptyItems()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        UserSession other = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (26, 0, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        PlayerDirectoryCursor? cursor = service.GetFriendsPage(new(), owner.Token).NextCursor;

        Assert.Empty(service.GetFriendsPage(Request(cursor), other.Token).Items);
    }

    [Fact]
    public async Task LobbyDirectory_PublicRoomsAndPendingInvitations_RegistrationsReportsOutcome()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        Assert.DoesNotContain(false, registrations);
    }

    [Fact]
    public async Task LobbyDirectory_PublicRoomsAndPendingInvitations_MatchesLobbyCode()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        List<LobbySummary> summaries = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);

        Assert.Equal(rooms.Take(PublicCount).Order(StringComparer.Ordinal), summaries.Select(room => room.LobbyCode));
    }

    [Fact]
    public async Task LobbyDirectory_PublicRoomsAndPendingInvitations_MatchesGetPublicLobbies()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        _ = rooms.Take(PublicCount).Order(StringComparer.Ordinal);

        Assert.Equal(ServiceErrorCodes.DirectoryPagingRequired, ReadFaultCode(() => host.Channel.GetPublicLobbies()));
    }

    [Fact]
    public async Task LobbyDirectory_PublicRoomsAndPendingInvitations_MatchesInvitationsLobbyCode()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        _ = rooms.Take(PublicCount).Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => host.Channel.GetPublicLobbies());

        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();
        List<LobbyInvitationEntry> invitations = ReadAll<LobbyInvitationEntry, LobbyInvitationCursor>(
            cursor => service.GetPendingLobbyInvitationsPage(Request(cursor),
                invited.Token), rooms.Count);

        Assert.Equal(rooms.Order(StringComparer.Ordinal), invitations.Select(entry => entry.LobbyCode));
    }

    [Fact]
    public async Task LobbyDirectory_PublicRoomsAndPendingInvitations_MatchesGetPendingLobbyInvitations()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        _ = rooms.Take(PublicCount).Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => host.Channel.GetPublicLobbies());

        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();
        _ = ReadAll<LobbyInvitationEntry, LobbyInvitationCursor>(
            cursor => service.GetPendingLobbyInvitationsPage(Request(cursor),
                invited.Token), rooms.Count);
        _ = rooms.Order(StringComparer.Ordinal);

        Assert.Equal(ServiceErrorCodes.DirectoryPagingRequired, ReadFaultCode(() =>
            service.GetPendingLobbyInvitations(invited.Token)));
    }

    [Fact]
    public async Task LobbyDirectory_PublicRoomsAndPendingInvitations_ConfirmsDeclineLobbyInvitation()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        _ = rooms.Take(PublicCount).Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => host.Channel.GetPublicLobbies());

        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();
        List<LobbyInvitationEntry> invitations = ReadAll<LobbyInvitationEntry, LobbyInvitationCursor>(
            cursor => service.GetPendingLobbyInvitationsPage(Request(cursor),
                invited.Token), rooms.Count);
        _ = rooms.Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => service.GetPendingLobbyInvitations(invited.Token));
        string first = invitations[0].LobbyCode;

        Assert.True(service.DeclineLobbyInvitation(first, invited.Token));
    }

    [Fact]
    public async Task LobbyDirectory_PublicRoomsAndPendingInvitations_ExcludesItems()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        _ = rooms.Take(PublicCount).Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => host.Channel.GetPublicLobbies());

        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();
        List<LobbyInvitationEntry> invitations = ReadAll<LobbyInvitationEntry, LobbyInvitationCursor>(
            cursor => service.GetPendingLobbyInvitationsPage(Request(cursor),
                invited.Token), rooms.Count);
        _ = rooms.Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => service.GetPendingLobbyInvitations(invited.Token));
        string first = invitations[0].LobbyCode;
        _ = service.DeclineLobbyInvitation(first, invited.Token);

        Assert.DoesNotContain(service.GetPendingLobbyInvitationsPage(new(), invited.Token).Items,
            entry => entry.LobbyCode == first);
    }

    [Fact]
    public async Task InvitableFriendsPage_EarlyCandidatesAreUnavailable_ConfirmsRegisterInvitation()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        const int Excluded = 33;
        List<Player> friends = SeedPlayers(host, owner.PlayerId, (LargeCount + Excluded, 0, false));
        string room = host.Channel.CreateLobby(false, 6, owner.Token);
        IFriendshipNotifier notifier = host.Services.GetRequiredService<IFriendshipNotifier>();
        for (int index = 32; index < friends.Count; index++)
        {
            notifier.Subscribe(friends[index].PlayerId, new NotificationStub(), $"directory-test-{index}");
        }

        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();

        Assert.True(directory.RegisterInvitation(room, friends[32].PlayerId, owner.PlayerId));
    }

    [Fact]
    public async Task InvitableFriendsPage_EarlyCandidatesAreUnavailable_ReturnsInvitationAvailableAt()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        const int Excluded = 33;
        List<Player> friends = SeedPlayers(host, owner.PlayerId, (LargeCount + Excluded, 0, false));
        string room = host.Channel.CreateLobby(false, 6, owner.Token);
        IFriendshipNotifier notifier = host.Services.GetRequiredService<IFriendshipNotifier>();
        for (int index = 32; index < friends.Count; index++)
        {
            notifier.Subscribe(friends[index].PlayerId, new NotificationStub(), $"directory-test-{index}");
        }

        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(room, friends[32].PlayerId, owner.PlayerId);
        BlockFriend(host, friends[33].PlayerId, owner.PlayerId);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        List<FriendEntry> received = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetInvitableFriendsPage(Request(cursor), room, owner.Token), LargeCount);

        _ = friends.Skip(32).Where((_, index) => index != 1).Select(player => player.PlayerId);

        Assert.NotNull(received[0].InvitationAvailableAt);
    }

    [Fact]
    public async Task InvitableFriendsPage_EarlyCandidatesAreUnavailable_MatchesPlayerId()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        const int Excluded = 33;
        List<Player> friends = SeedPlayers(host, owner.PlayerId, (LargeCount + Excluded, 0, false));
        string room = host.Channel.CreateLobby(false, 6, owner.Token);
        IFriendshipNotifier notifier = host.Services.GetRequiredService<IFriendshipNotifier>();
        for (int index = 32; index < friends.Count; index++)
        {
            notifier.Subscribe(friends[index].PlayerId, new NotificationStub(), $"directory-test-{index}");
        }

        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(room, friends[32].PlayerId, owner.PlayerId);
        BlockFriend(host, friends[33].PlayerId, owner.PlayerId);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        List<FriendEntry> received = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetInvitableFriendsPage(Request(cursor), room, owner.Token), LargeCount);

        IEnumerable<Guid> expected = friends.Skip(32).Where((_, index) => index != 1).Select(player => player.PlayerId);

        Assert.Equal(expected, received.Select(friend => friend.PlayerId));
    }

    [Fact]
    public async Task InvitableFriendsPage_EarlyCandidatesAreUnavailable_MatchesGetInvitableFriends()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        const int Excluded = 33;
        List<Player> friends = SeedPlayers(host, owner.PlayerId, (LargeCount + Excluded, 0, false));
        string room = host.Channel.CreateLobby(false, 6, owner.Token);
        IFriendshipNotifier notifier = host.Services.GetRequiredService<IFriendshipNotifier>();
        for (int index = 32; index < friends.Count; index++)
        {
            notifier.Subscribe(friends[index].PlayerId, new NotificationStub(), $"directory-test-{index}");
        }

        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(room, friends[32].PlayerId, owner.PlayerId);
        BlockFriend(host, friends[33].PlayerId, owner.PlayerId);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetInvitableFriendsPage(Request(cursor), room, owner.Token), LargeCount);

        _ = friends.Skip(32).Where((_, index) => index != 1).Select(player => player.PlayerId);

        Assert.Equal(ServiceErrorCodes.DirectoryPagingRequired, ReadFaultCode(() =>
            service.GetInvitableFriends(room, owner.Token)));
    }

    [SqlServerFact]
    public async Task InvitableFriendsPage_WhenSqlReadFails_HasOnePlayerId()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            database.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        Player friend = Assert.Single(SeedPlayers(host, owner.PlayerId, (1, 0, false)));
    }

    [SqlServerFact]
    public async Task InvitableFriendsPage_WhenSqlReadFails_MatchesGetInvitableFriendsPage()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            database.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        Player friend = SeedPlayers(host, owner.PlayerId, (1, 0, false)).First();
        host.Services.GetRequiredService<IFriendshipNotifier>().Subscribe(friend.PlayerId, new NotificationStub(),
            "directory-test");
        string room = host.Channel.CreateLobby(true, 2, owner.Token);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        database.Execute("EXEC sys.sp_rename N'dbo.Friendships', N'UnavailableFriendships', N'OBJECT';");

        Assert.Equal(ServiceErrorCodes.DependencyUnavailable, ReadFaultCode(() =>
            service.GetInvitableFriendsPage(new(), room, owner.Token)));
    }

    [SqlServerFact]
    public async Task InvitableFriendsPage_WhenSqlReadFails_MatchesPlayerId()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            database.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        Player friend = SeedPlayers(host, owner.PlayerId, (1, 0, false)).First();
        host.Services.GetRequiredService<IFriendshipNotifier>().Subscribe(friend.PlayerId, new NotificationStub(),
            "directory-test");
        string room = host.Channel.CreateLobby(true, 2, owner.Token);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        database.Execute("EXEC sys.sp_rename N'dbo.Friendships', N'UnavailableFriendships', N'OBJECT';");
        _ = ReadFaultCode(() => service.GetInvitableFriendsPage(new(), room, owner.Token));

        database.Execute("EXEC sys.sp_rename N'dbo.UnavailableFriendships', N'Friendships', N'OBJECT';");
        DirectoryPage<FriendEntry, PlayerDirectoryCursor> recovered =
            service.GetInvitableFriendsPage(new(), room, owner.Token);

        Assert.Equal(friend.PlayerId, recovered.Items.First().PlayerId);
    }

    [SqlServerFact]
    public async Task InvitableFriendsPage_WhenSqlReadFails_HasOneItems()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            database.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        Player friend = SeedPlayers(host, owner.PlayerId, (1, 0, false)).First();
        host.Services.GetRequiredService<IFriendshipNotifier>().Subscribe(friend.PlayerId, new NotificationStub(),
            "directory-test");
        string room = host.Channel.CreateLobby(true, 2, owner.Token);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        database.Execute("EXEC sys.sp_rename N'dbo.Friendships', N'UnavailableFriendships', N'OBJECT';");
        _ = ReadFaultCode(() => service.GetInvitableFriendsPage(new(), room, owner.Token));

        database.Execute("EXEC sys.sp_rename N'dbo.UnavailableFriendships', N'Friendships', N'OBJECT';");
        DirectoryPage<FriendEntry, PlayerDirectoryCursor> recovered =
            service.GetInvitableFriendsPage(new(), room, owner.Token);

        Assert.Single(recovered.Items);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(26)]
    [InlineData(50)]
    public async Task FriendsPage_CommonBoundaries_StopsAfterTheExpectedEntryCount(int count)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (count, 0, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<PageTrace> pages = new();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetFriendsPage(Request(cursor), owner.Token), count, pages);
        ((IClientChannel)service).Close();

        Assert.DoesNotContain(pages, page => !page.HasNext && page.Total != page.ExpectedTotal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(26)]
    [InlineData(50)]
    public async Task FriendsPage_CommonBoundaries_BoundsTheNumberOfItemsPerPage(int count)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (count, 0, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<PageTrace> pages = new();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetFriendsPage(Request(cursor), owner.Token), count, pages);
        ((IClientChannel)service).Close();

        Assert.DoesNotContain(pages, page => page.Size > DirectoryPageLimits.MaximumSize);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(26)]
    [InlineData(50)]
    public async Task FriendsPage_CommonBoundaries_FillsPagesWithContinuation(int count)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (count, 0, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<PageTrace> pages = new();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetFriendsPage(Request(cursor), owner.Token), count, pages);
        ((IClientChannel)service).Close();

        Assert.DoesNotContain(pages, page => page.HasNext && page.Size != DirectoryPageLimits.MaximumSize);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(26)]
    [InlineData(50)]
    public async Task FriendsPage_CommonBoundaries_KeepsPayloadsWithinThePageBudget(int count)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (count, 0, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<PageTrace> pages = new();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetFriendsPage(Request(cursor), owner.Token), count, pages);
        ((IClientChannel)service).Close();

        Assert.DoesNotContain(pages, page => page.Bytes > DirectoryPageLimits.TargetPayloadBytes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(26)]
    [InlineData(50)]
    public async Task FriendsPage_CommonBoundaries_OnlyContinuesWhenMoreEntriesArePending(int count)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (count, 0, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<PageTrace> pages = new();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetFriendsPage(Request(cursor), owner.Token), count, pages);
        ((IClientChannel)service).Close();

        Assert.DoesNotContain(pages, page => page.HasNext && page.Total >= page.ExpectedTotal);
    }

    [Fact]
    public async Task PublicRoomsPage_LargeDirectory_StopsAfterTheExpectedEntryCount()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        List<PageTrace> pages = new();
        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount, pages);

        Assert.DoesNotContain(pages, page => !page.HasNext && page.Total != page.ExpectedTotal);
    }

    [Fact]
    public async Task PublicRoomsPage_LargeDirectory_BoundsTheNumberOfItemsPerPage()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        List<PageTrace> pages = new();
        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount, pages);

        Assert.DoesNotContain(pages, page => page.Size > DirectoryPageLimits.MaximumSize);
    }

    [Fact]
    public async Task PublicRoomsPage_LargeDirectory_FillsPagesWithContinuation()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        List<PageTrace> pages = new();
        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount, pages);

        Assert.DoesNotContain(pages, page => page.HasNext && page.Size != DirectoryPageLimits.MaximumSize);
    }

    [Fact]
    public async Task PublicRoomsPage_LargeDirectory_KeepsPayloadsWithinThePageBudget()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        List<PageTrace> pages = new();
        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount, pages);

        Assert.DoesNotContain(pages, page => page.Bytes > DirectoryPageLimits.TargetPayloadBytes);
    }

    [Fact]
    public async Task PublicRoomsPage_LargeDirectory_OnlyContinuesWhenMoreEntriesArePending()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        List<PageTrace> pages = new();
        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount, pages);

        Assert.DoesNotContain(pages, page => page.HasNext && page.Total >= page.ExpectedTotal);
    }

    [Fact]
    public async Task PublicRoomsPage_LargeDirectory_WouldExceedTheTransportQuotaAsOneResponse()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        List<PageTrace> pages = new();
        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount, pages);

        Assert.DoesNotContain(pages,
            page => !page.HasNext && page.AggregateBytes <= NetTcpLimits.MaxReceivedMessageSize);
    }

    [Fact]
    public async Task PendingInvitationsPage_LargeDirectory_StopsAfterTheExpectedEntryCount()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        _ = rooms.Take(PublicCount).Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => host.Channel.GetPublicLobbies());

        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();
        List<PageTrace> pages = new();
        _ = ReadAll<LobbyInvitationEntry, LobbyInvitationCursor>(
            cursor => service.GetPendingLobbyInvitationsPage(Request(cursor),
                invited.Token), rooms.Count, pages);

        Assert.DoesNotContain(pages, page => !page.HasNext && page.Total != page.ExpectedTotal);
    }

    [Fact]
    public async Task PendingInvitationsPage_LargeDirectory_BoundsTheNumberOfItemsPerPage()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        _ = rooms.Take(PublicCount).Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => host.Channel.GetPublicLobbies());

        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();
        List<PageTrace> pages = new();
        _ = ReadAll<LobbyInvitationEntry, LobbyInvitationCursor>(
            cursor => service.GetPendingLobbyInvitationsPage(Request(cursor),
                invited.Token), rooms.Count, pages);

        Assert.DoesNotContain(pages, page => page.Size > DirectoryPageLimits.MaximumSize);
    }

    [Fact]
    public async Task PendingInvitationsPage_LargeDirectory_FillsPagesWithContinuation()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        _ = rooms.Take(PublicCount).Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => host.Channel.GetPublicLobbies());

        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();
        List<PageTrace> pages = new();
        _ = ReadAll<LobbyInvitationEntry, LobbyInvitationCursor>(
            cursor => service.GetPendingLobbyInvitationsPage(Request(cursor),
                invited.Token), rooms.Count, pages);

        Assert.DoesNotContain(pages, page => page.HasNext && page.Size != DirectoryPageLimits.MaximumSize);
    }

    [Fact]
    public async Task PendingInvitationsPage_LargeDirectory_KeepsPayloadsWithinThePageBudget()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        _ = rooms.Take(PublicCount).Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => host.Channel.GetPublicLobbies());

        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();
        List<PageTrace> pages = new();
        _ = ReadAll<LobbyInvitationEntry, LobbyInvitationCursor>(
            cursor => service.GetPendingLobbyInvitationsPage(Request(cursor),
                invited.Token), rooms.Count, pages);

        Assert.DoesNotContain(pages, page => page.Bytes > DirectoryPageLimits.TargetPayloadBytes);
    }

    [Fact]
    public async Task PendingInvitationsPage_LargeDirectory_OnlyContinuesWhenMoreEntriesArePending()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        _ = rooms.Take(PublicCount).Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => host.Channel.GetPublicLobbies());

        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();
        List<PageTrace> pages = new();
        _ = ReadAll<LobbyInvitationEntry, LobbyInvitationCursor>(
            cursor => service.GetPendingLobbyInvitationsPage(Request(cursor),
                invited.Token), rooms.Count, pages);

        Assert.DoesNotContain(pages, page => page.HasNext && page.Total >= page.ExpectedTotal);
    }

    [Fact]
    public async Task PendingInvitationsPage_LargeDirectory_WouldExceedTheTransportQuotaAsOneResponse()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        List<bool> registrations = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            registrations.Add(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        _ = ReadAll<LobbySummary, PublicLobbiesCursor>(
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        _ = rooms.Take(PublicCount).Order(StringComparer.Ordinal);
        _ = ReadFaultCode(() => host.Channel.GetPublicLobbies());

        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();
        List<PageTrace> pages = new();
        _ = ReadAll<LobbyInvitationEntry, LobbyInvitationCursor>(
            cursor => service.GetPendingLobbyInvitationsPage(Request(cursor),
                invited.Token), rooms.Count, pages);

        Assert.DoesNotContain(pages,
            page => !page.HasNext && page.AggregateBytes <= NetTcpLimits.MaxReceivedMessageSize);
    }

    [Fact]
    public async Task InvitableFriendsPage_EarlyCandidates_StopsAfterTheExpectedEntryCount()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        const int Excluded = 33;
        List<Player> friends = SeedPlayers(host, owner.PlayerId, (LargeCount + Excluded, 0, false));
        string room = host.Channel.CreateLobby(false, 6, owner.Token);
        IFriendshipNotifier notifier = host.Services.GetRequiredService<IFriendshipNotifier>();
        for (int index = 32; index < friends.Count; index++)
        {
            notifier.Subscribe(friends[index].PlayerId, new NotificationStub(), $"directory-test-{index}");
        }

        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(room, friends[32].PlayerId, owner.PlayerId);
        BlockFriend(host, friends[33].PlayerId, owner.PlayerId);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        List<PageTrace> pages = new();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetInvitableFriendsPage(Request(cursor), room, owner.Token), LargeCount, pages);

        IEnumerable<Guid> expected = friends.Skip(32).Where((_, index) => index != 1).Select(player => player.PlayerId);

        Assert.DoesNotContain(pages, page => !page.HasNext && page.Total != page.ExpectedTotal);
    }

    [Fact]
    public async Task InvitableFriendsPage_EarlyCandidates_BoundsTheNumberOfItemsPerPage()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        const int Excluded = 33;
        List<Player> friends = SeedPlayers(host, owner.PlayerId, (LargeCount + Excluded, 0, false));
        string room = host.Channel.CreateLobby(false, 6, owner.Token);
        IFriendshipNotifier notifier = host.Services.GetRequiredService<IFriendshipNotifier>();
        for (int index = 32; index < friends.Count; index++)
        {
            notifier.Subscribe(friends[index].PlayerId, new NotificationStub(), $"directory-test-{index}");
        }

        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(room, friends[32].PlayerId, owner.PlayerId);
        BlockFriend(host, friends[33].PlayerId, owner.PlayerId);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        List<PageTrace> pages = new();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetInvitableFriendsPage(Request(cursor), room, owner.Token), LargeCount, pages);

        IEnumerable<Guid> expected = friends.Skip(32).Where((_, index) => index != 1).Select(player => player.PlayerId);

        Assert.DoesNotContain(pages, page => page.Size > DirectoryPageLimits.MaximumSize);
    }

    [Fact]
    public async Task InvitableFriendsPage_EarlyCandidates_FillsPagesWithContinuation()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        const int Excluded = 33;
        List<Player> friends = SeedPlayers(host, owner.PlayerId, (LargeCount + Excluded, 0, false));
        string room = host.Channel.CreateLobby(false, 6, owner.Token);
        IFriendshipNotifier notifier = host.Services.GetRequiredService<IFriendshipNotifier>();
        for (int index = 32; index < friends.Count; index++)
        {
            notifier.Subscribe(friends[index].PlayerId, new NotificationStub(), $"directory-test-{index}");
        }

        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(room, friends[32].PlayerId, owner.PlayerId);
        BlockFriend(host, friends[33].PlayerId, owner.PlayerId);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        List<PageTrace> pages = new();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetInvitableFriendsPage(Request(cursor), room, owner.Token), LargeCount, pages);

        IEnumerable<Guid> expected = friends.Skip(32).Where((_, index) => index != 1).Select(player => player.PlayerId);

        Assert.DoesNotContain(pages, page => page.HasNext && page.Size != DirectoryPageLimits.MaximumSize);
    }

    [Fact]
    public async Task InvitableFriendsPage_EarlyCandidates_KeepsPayloadsWithinThePageBudget()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        const int Excluded = 33;
        List<Player> friends = SeedPlayers(host, owner.PlayerId, (LargeCount + Excluded, 0, false));
        string room = host.Channel.CreateLobby(false, 6, owner.Token);
        IFriendshipNotifier notifier = host.Services.GetRequiredService<IFriendshipNotifier>();
        for (int index = 32; index < friends.Count; index++)
        {
            notifier.Subscribe(friends[index].PlayerId, new NotificationStub(), $"directory-test-{index}");
        }

        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(room, friends[32].PlayerId, owner.PlayerId);
        BlockFriend(host, friends[33].PlayerId, owner.PlayerId);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        List<PageTrace> pages = new();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetInvitableFriendsPage(Request(cursor), room, owner.Token), LargeCount, pages);

        IEnumerable<Guid> expected = friends.Skip(32).Where((_, index) => index != 1).Select(player => player.PlayerId);

        Assert.DoesNotContain(pages, page => page.Bytes > DirectoryPageLimits.TargetPayloadBytes);
    }

    [Fact]
    public async Task InvitableFriendsPage_EarlyCandidates_OnlyContinuesWhenMoreEntriesArePending()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        const int Excluded = 33;
        List<Player> friends = SeedPlayers(host, owner.PlayerId, (LargeCount + Excluded, 0, false));
        string room = host.Channel.CreateLobby(false, 6, owner.Token);
        IFriendshipNotifier notifier = host.Services.GetRequiredService<IFriendshipNotifier>();
        for (int index = 32; index < friends.Count; index++)
        {
            notifier.Subscribe(friends[index].PlayerId, new NotificationStub(), $"directory-test-{index}");
        }

        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(room, friends[32].PlayerId, owner.PlayerId);
        BlockFriend(host, friends[33].PlayerId, owner.PlayerId);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        List<PageTrace> pages = new();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetInvitableFriendsPage(Request(cursor), room, owner.Token), LargeCount, pages);

        IEnumerable<Guid> expected = friends.Skip(32).Where((_, index) => index != 1).Select(player => player.PlayerId);

        Assert.DoesNotContain(pages, page => page.HasNext && page.Total >= page.ExpectedTotal);
    }

    [Fact]
    public async Task InvitableFriendsPage_EarlyCandidates_WouldExceedTheTransportQuotaAsOneResponse()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        const int Excluded = 33;
        List<Player> friends = SeedPlayers(host, owner.PlayerId, (LargeCount + Excluded, 0, false));
        string room = host.Channel.CreateLobby(false, 6, owner.Token);
        IFriendshipNotifier notifier = host.Services.GetRequiredService<IFriendshipNotifier>();
        for (int index = 32; index < friends.Count; index++)
        {
            notifier.Subscribe(friends[index].PlayerId, new NotificationStub(), $"directory-test-{index}");
        }

        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(room, friends[32].PlayerId, owner.PlayerId);
        BlockFriend(host, friends[33].PlayerId, owner.PlayerId);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        List<PageTrace> pages = new();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetInvitableFriendsPage(Request(cursor), room, owner.Token), LargeCount, pages);

        IEnumerable<Guid> expected = friends.Skip(32).Where((_, index) => index != 1).Select(player => player.PlayerId);

        Assert.DoesNotContain(pages,
            page => !page.HasNext && page.AggregateBytes <= NetTcpLimits.MaxReceivedMessageSize);
    }

    private List<PageTrace> ReadLargeDirectory(LobbyHarness host, UserSession owner)
    {
        List<PageTrace> result = new();
        ReadFriends(host, owner.Token, result);
        ReadFriendRequests(host, owner.Token, result);
        ReadBlockedPlayers(host, owner.Token, result);
        ReadFriendsRanking(host, owner.Token, result);
        return result;
    }

    private void ReadFriends(LobbyHarness host, string token, List<PageTrace> trace)
    {
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();
        _ = ReadAll<FriendEntry, PlayerDirectoryCursor>(
            cursor => service.GetFriendsPage(Request(cursor), token), LargeCount, trace);
        ((IClientChannel)service).Close();
    }

    private void ReadFriendRequests(LobbyHarness host, string token, List<PageTrace> trace)
    {
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();
        _ = ReadAll<FriendshipInvitationEntry, PlayerDirectoryCursor>(
            cursor => service.GetPendingFriendRequestsPage(Request(cursor), token), LargeCount, trace);
        ((IClientChannel)service).Close();
    }

    private void ReadBlockedPlayers(LobbyHarness host, string token, List<PageTrace> trace)
    {
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        _ = ReadAll<BlockedPlayerSummary, BlockedPlayersCursor>(
            cursor => service.GetBlockedPlayersPage(new() { Cursor = cursor }, token), LargeCount, trace);
        ((IClientChannel)service).Close();
    }

    private void ReadFriendsRanking(LobbyHarness host, string token, List<PageTrace> trace)
    {
        using ChannelFactory<IStatisticsService> factory =
            host.CreateFactory<IStatisticsService>(ServiceEndpoints.StatisticsServicePath);
        IStatisticsService service = factory.CreateChannel();
        _ = ReadAll<RankingEntry, FriendsRankingCursor>(
            cursor => service.GetFriendsRankingPage(Request(cursor), token), LargeCount + 1, trace);
        ((IClientChannel)service).Close();
    }

    private List<TItem> ReadAll<TItem, TCursor>(
        Func<TCursor?, DirectoryPage<TItem, TCursor>> read, int expectedCount, List<PageTrace>? trace = null)
        where TCursor : class
    {
        List<TItem> result = new();
        long maximum = 0;
        TCursor? cursor = null;
        int pageLimit = expectedCount + 1;
        do
        {
            DirectoryPage<TItem, TCursor> page = read(cursor);
            long bytes = BinaryPayloadSize.Measure(page);
            maximum = Math.Max(maximum, bytes);
            result.AddRange(page.Items);
            cursor = page.NextCursor;
            long aggregate = cursor is null ? BinaryPayloadSize.Measure(result) : 0;
            trace?.Add(new PageTrace
            {
                Size = page.Items.Count,
                Total = result.Count,
                ExpectedTotal = expectedCount,
                Bytes = bytes,
                HasNext = cursor is not null,
                AggregateBytes = aggregate
            });
            pageLimit--;
        }
        while (cursor is not null && pageLimit > 0);

        if (cursor is not null)
        {
            throw new InvalidOperationException("The directory cursor did not terminate.");
        }

        _output.WriteLine($"{typeof(TItem).Name}: {result.Count} items, maximum page {maximum} bytes.");
        return result;
    }

    private sealed record PageTrace
    {
        public required int Size { get; init; }
        public required int Total { get; init; }
        public required int ExpectedTotal { get; init; }
        public required long Bytes { get; init; }
        public required bool HasNext { get; init; }
        public required long AggregateBytes { get; init; }
    }

    private static DirectoryPageRequest<TCursor> Request<TCursor>(TCursor? cursor) where TCursor : class
    {
        return new DirectoryPageRequest<TCursor> { Cursor = cursor };
    }

    private static string? ReadFaultCode(Action action)
    {
        return (Record.Exception(action) as FaultException<ServiceFault>)?.Detail.ErrorCode;
    }

    private static UserSession RegisterSession(LobbyHarness host)
    {
        string token = host.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        using ChannelFactory<IAuthService> factory = host.CreateFactory<IAuthService>(ServiceEndpoints.AuthServicePath);
        IAuthService channel = factory.CreateChannel();
        UserSession session = channel.ResumeSession(token);
        ((IClientChannel)channel).Close();
        return session;
    }

    private static List<Player> SeedPlayers(LobbyHarness host, Guid owner,
        (int Friends, int Pending, bool AddBlocks) seed)
    {
        using IServiceScope scope = host.Services.CreateScope();
        VertigoDatabaseContext db = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        List<Player> players = new();
        string prefix = Guid.NewGuid().ToString("N")[..8];
        for (int index = 0; index < seed.Friends + seed.Pending; index++)
        {
            Player player = CreatePlayer(prefix, index);
            db.Players.Add(player);
            db.Friendships.Add(CreateRelation(owner, player.PlayerId, index < seed.Friends));
            if (index < seed.Friends)
            {
                players.Add(player);
                if (seed.AddBlocks)
                {
                    db.BlockedPlayers.Add(CreateBlock(owner, player.PlayerId));
                }
            }
        }

        db.SaveChanges();
        return players;
    }

    private static Player CreatePlayer(string prefix, int index)
    {
        return new Player
        {
            PlayerId = Guid.NewGuid(),
            Username = (prefix + index.ToString("D5")).PadRight(RegistrationRules.UsernameMaximumLength, 'x'),
            Email = $"{prefix}{index}@example.test",
            PasswordHash = "test-hash",
            PasswordSalt = "test-salt",
            CreatedAt = DateTime.UtcNow,
            Stats = new PlayerStats { MatchesPlayed = 8, MatchesWon = index % 4, TotalFloorsBuilt = index % 3 }
        };
    }

    private static Friendship CreateRelation(Guid owner, Guid other, bool accepted)
    {
        return new Friendship
        {
            FriendshipId = Guid.NewGuid(),
            PlayerRequesterId = accepted ? owner : other,
            PlayerAddresseeId = accepted ? other : owner,
            Status = accepted ? FriendshipStatus.Accepted : FriendshipStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
    }

    private static BlockedPlayer CreateBlock(Guid owner, Guid other)
    {
        return new BlockedPlayer
        {
            BlockId = Guid.NewGuid(), PlayerBlockerId = owner, PlayerBlockedId = other, CreatedAt = DateTime.UtcNow
        };
    }

    private static void BlockFriend(LobbyHarness host, Guid owner, Guid other)
    {
        using IServiceScope scope = host.Services.CreateScope();
        VertigoDatabaseContext db = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        db.BlockedPlayers.Add(CreateBlock(owner, other));
        db.SaveChanges();
    }

    private sealed class FrozenClock : TimeProvider
    {
        private readonly DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }
    }

    private sealed class NotificationStub : IFriendshipCallback
    {
        public void Notify(FriendshipNotification notification)
        {
        }
    }
}
