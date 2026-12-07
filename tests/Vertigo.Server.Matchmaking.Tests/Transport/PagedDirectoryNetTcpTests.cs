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
    public async Task PlayerDirectory_LargeLists_UsesBoundedSqlAndReturnsEveryEntryOverTls()
    {
        PagingCommandRecorder sql = new();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(sql);
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (LargeCount, LargeCount, true));

        VerifyFriendsAndRequests(host, owner);
        VerifyBlocked(host, owner);
        VerifyRanking(host, owner);

        Assert.NotEmpty(sql.Reads);
        if (Environment.GetEnvironmentVariable("VERTIGO_DIRECTORY_TEST_SQL") is not null)
        {
            string[] commands = sql.Reads.Distinct().ToArray();
            Assert.All(commands, command =>
            {
                Assert.Contains("TOP(", command, StringComparison.Ordinal);
                Assert.DoesNotContain("PasswordHash", command, StringComparison.Ordinal);
            });
            Assert.Contains(commands, command => command.Contains("CASE", StringComparison.Ordinal)
                || command.Contains(" > ", StringComparison.Ordinal));
            _output.WriteLine(string.Join(Environment.NewLine + Environment.NewLine, commands));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(26)]
    [InlineData(50)]
    public async Task FriendsPage_CommonBoundaries_HasExactContinuation(int count)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (count, 0, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        List<FriendEntry> received = ReadAll<FriendEntry, PlayerDirectoryCursor>("Friends boundaries",
            cursor => service.GetFriendsPage(Request(cursor), owner.Token), count);
        ((IClientChannel)service).Close();

        Assert.Equal(count, received.Count);
        Assert.Equal(count, received.Select(entry => entry.PlayerId).Distinct().Count());
    }

    [SqlServerFact]
    public async Task BlockedPage_BlockAndUnblock_RefreshesRealPageBoundary()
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

        foreach (Player player in players)
        {
            Assert.True(service.BlockPlayer(player.PlayerId, owner.Token));
        }

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> first = service.GetBlockedPlayersPage(new(),
            owner.Token);
        Assert.Equal(capacity, first.Items.Count);
        Assert.NotNull(first.NextCursor);
        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> last =
            service.GetBlockedPlayersPage(new() { Cursor = first.NextCursor }, owner.Token);
        Guid removed = Assert.Single(last.Items).PlayerId;
        Assert.Null(last.NextCursor);
        Assert.DoesNotContain(first.Items, item => item.PlayerId == removed);
        Assert.True(service.UnblockPlayer(removed, owner.Token));

        DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> refreshed = service.GetBlockedPlayersPage(new(),
            owner.Token);
        Assert.Equal(first.Items.Select(item => item.PlayerId), refreshed.Items.Select(item => item.PlayerId));
        Assert.Null(refreshed.NextCursor);
        ((IClientChannel)service).Close();
    }

    [Fact]
    public async Task FriendsPage_InvalidContinuationAndMissingSession_ReturnTypedFaults()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        AssertPagingFault(() => service.GetFriendsPage(null!, owner.Token), ServiceErrorCodes.InvalidData);
        foreach (int size in new[] { 0, -1, 26 })
        {
            AssertPagingFault(() => service.GetFriendsPage(new() { Size = size }, owner.Token),
                ServiceErrorCodes.InvalidData);
        }

        PlayerDirectoryCursor cursor = new()
        {
            Kind = PlayerDirectoryKind.PendingRequests, PlayerId = Guid.NewGuid(), Username = "Known"
        };
        AssertPagingFault(() => service.GetFriendsPage(Request(cursor), owner.Token), ServiceErrorCodes.InvalidData);
        cursor.Kind = PlayerDirectoryKind.Friends;
        cursor.Username = new string('a', RegistrationRules.UsernameMaximumLength + 1);
        AssertPagingFault(() => service.GetFriendsPage(Request(cursor), owner.Token), ServiceErrorCodes.InvalidData);
        cursor.Username = "Known";
        cursor.PlayerId = Guid.Empty;
        AssertPagingFault(() => service.GetFriendsPage(Request(cursor), owner.Token), ServiceErrorCodes.InvalidData);
        AssertPagingFault(() => service.GetFriendsPage(new(), host.Guests.Create().Token),
            ServiceErrorCodes.Unauthorized);

        Assert.Empty(service.GetFriendsPage(new(), owner.Token).Items);
        ((IClientChannel)service).Close();
    }

    [Fact]
    public async Task FriendsPage_CursorFromAnotherViewer_StillUsesCurrentSessionVisibility()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        UserSession owner = RegisterSession(host);
        UserSession other = RegisterSession(host);
        SeedPlayers(host, owner.PlayerId, (26, 0, true));
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();

        PlayerDirectoryCursor? cursor = service.GetFriendsPage(new(), owner.Token).NextCursor;
        Assert.NotNull(cursor);
        Assert.Empty(service.GetFriendsPage(Request(cursor), other.Token).Items);
        ((IClientChannel)service).Close();
    }

    [Fact]
    public async Task LobbyDirectory_PublicRoomsAndPendingInvitations_ReturnStablePagesOverTls()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync(clock: new FrozenClock());
        UserSession invited = RegisterSession(host);
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        const int PublicCount = 760;
        List<string> rooms = new();
        for (int index = 0; index <= PublicCount; index++)
        {
            var owner = host.RegisterPlayer();
            string code = host.Channel.CreateLobby(index < PublicCount, 2, owner.Token);
            Assert.True(directory.RegisterInvitation(code, invited.PlayerId, owner.PlayerId));
            rooms.Add(code);
        }

        List<LobbySummary> summaries = ReadAll<LobbySummary, PublicLobbiesCursor>("Public lobbies",
            cursor => host.Channel.GetPublicLobbiesPage(Request(cursor), invited.Token), PublicCount);
        Assert.Equal(rooms.Take(PublicCount).Order(StringComparer.Ordinal), summaries.Select(room => room.LobbyCode));
        AssertPagingFault(() => host.Channel.GetPublicLobbies(), ServiceErrorCodes.DirectoryPagingRequired);

        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();
        List<LobbyInvitationEntry> invitations = ReadAll<LobbyInvitationEntry, LobbyInvitationCursor>(
            "Pending lobby invitations", cursor => service.GetPendingLobbyInvitationsPage(Request(cursor),
                invited.Token), rooms.Count);
        Assert.Equal(rooms.Order(StringComparer.Ordinal), invitations.Select(entry => entry.LobbyCode));
        AssertPagingFault(() => service.GetPendingLobbyInvitations(invited.Token),
            ServiceErrorCodes.DirectoryPagingRequired);
        string first = invitations[0].LobbyCode;
        Assert.True(service.DeclineLobbyInvitation(first, invited.Token));
        Assert.DoesNotContain(service.GetPendingLobbyInvitationsPage(new(), invited.Token).Items,
            entry => entry.LobbyCode == first);
        ((IClientChannel)service).Close();
    }

    [Fact]
    public async Task InvitableFriendsPage_EarlyCandidatesAreUnavailable_StillFillsPage()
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
        BlockFriend(host, friends[33].PlayerId, owner.PlayerId);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        List<FriendEntry> received = ReadAll<FriendEntry, PlayerDirectoryCursor>("Invitable friends",
            cursor => service.GetInvitableFriendsPage(Request(cursor), room, owner.Token), LargeCount);

        IEnumerable<Guid> expected = friends.Skip(32).Where((_, index) => index != 1).Select(player => player.PlayerId);
        Assert.NotNull(received[0].InvitationAvailableAt);
        Assert.Equal(expected, received.Select(friend => friend.PlayerId));
        AssertPagingFault(() => service.GetInvitableFriends(room, owner.Token),
            ServiceErrorCodes.DirectoryPagingRequired);
        ((IClientChannel)service).Close();
    }

    [SqlServerFact]
    public async Task InvitableFriendsPage_WhenSqlReadFails_ReturnsFaultAndRecovers()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            database.RuntimeConnection);
        UserSession owner = RegisterSession(host);
        Player friend = Assert.Single(SeedPlayers(host, owner.PlayerId, (1, 0, false)));
        host.Services.GetRequiredService<IFriendshipNotifier>().Subscribe(friend.PlayerId, new NotificationStub(),
            "directory-test");
        string room = host.Channel.CreateLobby(true, 2, owner.Token);
        using ChannelFactory<ILobbyInvitationService> factory =
            host.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService service = factory.CreateChannel();

        database.Execute("EXEC sys.sp_rename N'dbo.Friendships', N'UnavailableFriendships', N'OBJECT';");
        AssertPagingFault(() => service.GetInvitableFriendsPage(new(), room, owner.Token),
            ServiceErrorCodes.DependencyUnavailable);

        database.Execute("EXEC sys.sp_rename N'dbo.UnavailableFriendships', N'Friendships', N'OBJECT';");
        DirectoryPage<FriendEntry, PlayerDirectoryCursor> recovered =
            service.GetInvitableFriendsPage(new(), room, owner.Token);
        Assert.Equal(friend.PlayerId, Assert.Single(recovered.Items).PlayerId);
        ((IClientChannel)service).Close();
    }

    private void VerifyFriendsAndRequests(LobbyHarness host, UserSession owner)
    {
        using ChannelFactory<IFriendshipService> factory =
            host.CreateFactory<IFriendshipService>(ServiceEndpoints.FriendshipServicePath);
        IFriendshipService service = factory.CreateChannel();
        List<FriendEntry> friends = ReadAll<FriendEntry, PlayerDirectoryCursor>("Friends",
            cursor => service.GetFriendsPage(Request(cursor), owner.Token), LargeCount);
        List<FriendshipInvitationEntry> pending = ReadAll<FriendshipInvitationEntry, PlayerDirectoryCursor>(
            "Pending friend requests", cursor => service.GetPendingFriendRequestsPage(Request(cursor), owner.Token),
            LargeCount);
        Assert.Equal(LargeCount, friends.Select(entry => entry.PlayerId).Distinct().Count());
        Assert.Equal(LargeCount, pending.Select(entry => entry.SenderId).Distinct().Count());
        Assert.Equal(friends.Select(entry => entry.Username).Order(), friends.Select(entry => entry.Username));
        IEnumerable<string> senderNames = pending.Select(entry => entry.SenderUsername);
        Assert.Equal(senderNames.Order(), senderNames);
        AssertPagingFault(() => service.GetFriends(owner.Token), ServiceErrorCodes.DirectoryPagingRequired);
        AssertPagingFault(() => service.GetPendingFriendRequests(owner.Token),
            ServiceErrorCodes.DirectoryPagingRequired);
        ((IClientChannel)service).Close();
    }

    private void VerifyBlocked(LobbyHarness host, UserSession owner)
    {
        using ChannelFactory<IBlockedPlayerService> factory =
            host.CreateFactory<IBlockedPlayerService>(ServiceEndpoints.BlockedPlayerServicePath);
        IBlockedPlayerService service = factory.CreateChannel();
        List<BlockedPlayerSummary> blocked = ReadAll<BlockedPlayerSummary, BlockedPlayersCursor>("Blocked players",
            cursor => service.GetBlockedPlayersPage(new() { Cursor = cursor }, owner.Token), LargeCount);
        Assert.Equal(LargeCount, blocked.Select(entry => entry.PlayerId).Distinct().Count());
        AssertPagingFault(() => service.GetBlockedPlayers(owner.Token), ServiceErrorCodes.DirectoryPagingRequired);
        ((IClientChannel)service).Close();
    }

    private void VerifyRanking(LobbyHarness host, UserSession owner)
    {
        using ChannelFactory<IStatisticsService> factory =
            host.CreateFactory<IStatisticsService>(ServiceEndpoints.StatisticsServicePath);
        IStatisticsService service = factory.CreateChannel();
        List<RankingEntry> ranking = ReadAll<RankingEntry, FriendsRankingCursor>("Friends ranking",
            cursor => service.GetFriendsRankingPage(Request(cursor), owner.Token), LargeCount + 1);
        Assert.Equal(LargeCount + 1, ranking.Select(entry => entry.PlayerId).Distinct().Count());
        Assert.Contains(ranking, row => row.PlayerId == owner.PlayerId);
        Assert.Equal(ranking.OrderByDescending(row => row.MatchesWon).ThenByDescending(row => row.FloorsBuilt)
            .ThenBy(row => row.Username), ranking);
        AssertPagingFault(() => service.GetFriendsRanking(owner.Token), ServiceErrorCodes.DirectoryPagingRequired);
        ((IClientChannel)service).Close();
    }

    private List<TItem> ReadAll<TItem, TCursor>(string name,
        Func<TCursor?, DirectoryPage<TItem, TCursor>> read, int expectedCount) where TCursor : class
    {
        List<TItem> result = new();
        long maximum = 0;
        TCursor? cursor = null;
        do
        {
            DirectoryPage<TItem, TCursor> page = read(cursor);
            maximum = Math.Max(maximum, BinaryPayloadSize.Measure(page));
            Assert.InRange(page.Items.Count, 0, DirectoryPageLimits.MaximumSize);
            result.AddRange(page.Items);
            cursor = page.NextCursor;
            if (cursor is not null)
            {
                Assert.Equal(DirectoryPageLimits.MaximumSize, page.Items.Count);
                Assert.True(result.Count < expectedCount);
            }
        }
        while (cursor is not null);

        Assert.Equal(expectedCount, result.Count);
        Assert.True(maximum <= DirectoryPageLimits.TargetPayloadBytes);
        long aggregate = BinaryPayloadSize.Measure(result, enforceQuota: false);
        if (expectedCount >= LargeCount)
        {
            Assert.True(aggregate > NetTcpLimits.MaxReceivedMessageSize);
        }

        _output.WriteLine($"{name}: {result.Count} items, maximum page {maximum} bytes, aggregate {aggregate} bytes.");
        return result;
    }

    private static DirectoryPageRequest<TCursor> Request<TCursor>(TCursor? cursor) where TCursor : class
    {
        return new DirectoryPageRequest<TCursor> { Cursor = cursor };
    }

    private static void AssertPagingFault(Action call, string code)
    {
        Assert.Equal(code, Assert.Throws<FaultException<ServiceFault>>(call).Detail.ErrorCode);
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
