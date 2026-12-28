using Microsoft.EntityFrameworkCore;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Enums;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class SocialPersistenceNetTcpTests
{
    [SqlServerFact]
    public async Task RespondToFriendship_DeclinedRequest_RemovesRelationship()
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        AuthenticatedSession sender = host.RegisterPlayer();
        AuthenticatedSession recipient = host.RegisterPlayer();
        FriendshipClient client = new(new ServiceCaller(host.Transport));
        if (client.SendFriendRequest(recipient.PlayerId, sender.Token).Value != PlayerRelation.RequestSent)
        {
            throw new InvalidOperationException("The fixture did not create a pending request.");
        }

        _ = client.RespondToFriendship(sender.PlayerId, false, recipient.Token);

        using VertigoDatabaseContext database = lab.Open(runtime: true);
        Assert.Empty(database.Friendships.AsNoTracking());
    }

    [SqlServerTheory]
    [InlineData("self", ServiceErrorCodes.InvalidData)]
    [InlineData("existing", ServiceErrorCodes.AlreadyFriends)]
    [InlineData("blocked", ServiceErrorCodes.FriendshipBlocked)]
    [InlineData("missing", ServiceErrorCodes.UserNotFound)]
    [InlineData("revoked", ServiceErrorCodes.Unauthorized)]
    public async Task SendFriendRequest_RejectedTarget_ReturnsPublicFault(string scenario, string expected)
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        var (sender, target) = PrepareFriendRequest(host, scenario);
        FriendshipClient client = new(new ServiceCaller(host.Transport));

        string error = client.SendFriendRequest(target, sender.Token).ErrorCode;

        Assert.Equal(expected, error);
    }

    [SqlServerTheory]
    [InlineData("self", false)]
    [InlineData("existing", true)]
    [InlineData("blocked", false)]
    [InlineData("missing", false)]
    [InlineData("revoked", false)]
    public async Task SendFriendRequest_RejectedTarget_PreservesRelationships(string scenario, bool alreadyFriends)
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        var (sender, target) = PrepareFriendRequest(host, scenario);
        FriendshipClient client = new(new ServiceCaller(host.Transport));
        FriendshipStatus[] expected = alreadyFriends ? [FriendshipStatus.Accepted] : [];

        _ = client.SendFriendRequest(target, sender.Token);

        using VertigoDatabaseContext database = lab.Open(runtime: true);
        Assert.Equal(expected, database.Friendships.Select(relation => relation.Status).ToArray());
    }

    [SqlServerTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendFriendRequest_IdenticalAttempts_PersistsOnePendingRequest(bool concurrent)
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        AuthenticatedSession sender = host.RegisterPlayer();
        AuthenticatedSession recipient = host.RegisterPlayer();
        FriendshipClient first = new(new ServiceCaller(host.Transport));
        FriendshipClient second = new(new ServiceCaller(host.Transport));

        await SubmitTwice(concurrent, () => first.SendFriendRequest(recipient.PlayerId, sender.Token),
            () => second.SendFriendRequest(recipient.PlayerId, sender.Token));

        using VertigoDatabaseContext database = lab.Open(runtime: true);
        Assert.Equal(new[] { (sender.PlayerId, recipient.PlayerId, FriendshipStatus.Pending) },
            database.Friendships.Select(r => new ValueTuple<Guid, Guid, FriendshipStatus>(
                r.PlayerRequesterId, r.PlayerAddresseeId, r.Status)).ToArray());
    }

    [SqlServerFact]
    public async Task SearchPlayers_UnmatchedName_ReturnsEmptyResults()
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        AuthenticatedSession viewer = host.RegisterPlayer();
        _ = host.RegisterPlayer();
        FriendshipClient client = new(new ServiceCaller(host.Transport));

        var result = client.SearchPlayers("InventedPlayer", viewer.Token);

        Assert.Empty(TestValue.Require(result.Value));
    }

    [SqlServerFact]
    public async Task GetCountryRanking_NoScoredPlayersInCountry_ReturnsNoRows()
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        AuthenticatedSession viewer = host.RegisterPlayer();
        _ = host.RegisterPlayer();
        ServiceCaller caller = new(host.Transport);
        AccountClient account = new(caller);
        if (!account.UpdateProfile(new ProfileUpdate { Username = viewer.Username, CountryCode = "MX" },
            viewer.Token).Value)
        {
            throw new InvalidOperationException("The fixture did not configure a valid country.");
        }
        StatisticsClient client = new(caller);

        var result = client.GetCountryRanking(viewer.Token);

        Assert.Empty(TestValue.Require(result.Value));
    }

    [SqlServerFact]
    public async Task GetFriendsRankingPage_RevokedSession_RejectsWithoutReturningData()
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        AuthenticatedSession viewer = host.RegisterPlayer();
        AuthenticatedSession peer = host.RegisterPlayer();
        host.SeedFriendship(viewer.PlayerId, peer.PlayerId);
        AuthClient auth = new(new ServiceCaller(host.Transport));
        StatisticsClient client = new(new ServiceCaller(host.Transport));
        _ = auth.Logout(viewer.Token);

        var result = client.GetFriendsRankingPage(new DirectoryPageRequest<FriendsRankingCursor>(), viewer.Token);

        Assert.Equal((ServiceErrorCodes.Unauthorized, (DirectoryPage<RankingEntry, FriendsRankingCursor>?)null),
            (result.ErrorCode, result.Value));
    }

    [SqlServerFact]
    public async Task GetPlayerProfile_UnknownPlayer_ReturnsNoProfile()
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        AuthenticatedSession viewer = host.RegisterPlayer();
        StatisticsClient client = new(new ServiceCaller(host.Transport));

        var result = client.GetPlayerProfile(Guid.NewGuid(), viewer.Token);

        Assert.Equal((ServiceErrorCodes.UserNotFound, (PublicPlayerProfile?)null), (result.ErrorCode, result.Value));
    }

    [SqlServerFact]
    public async Task SendLobbyInvitations_BlockedTarget_DeliversNoInvitation()
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        AuthenticatedSession owner = host.RegisterPlayer();
        AuthenticatedSession target = host.RegisterPlayer();
        ServiceCaller caller = new(host.Transport);
        LobbyInvitationClient invitations = new(caller);
        BlockedPlayerClient blockers = new(caller);
        string code = host.Channel.CreateLobby(true, 2, owner.Token);
        if (!blockers.BlockPlayer(target.PlayerId, owner.Token).Value)
        {
            throw new InvalidOperationException("The fixture did not establish a block.");
        }

        _ = invitations.SendLobbyInvitations(code, [target.PlayerId], owner.Token);

        Assert.Empty(TestValue.Require(invitations.GetPendingLobbyInvitations(target.Token).Value));
    }

    [SqlServerTheory]
    [InlineData("accepted")]
    [InlineData("pending")]
    [InlineData("unblock")]
    public async Task BlockRelationship_PriorFriendship_DoesNotLeaveOrRestoreFriendship(string scenario)
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        AuthenticatedSession owner = host.RegisterPlayer();
        AuthenticatedSession target = host.RegisterPlayer();
        ServiceCaller caller = new(host.Transport);
        BlockedPlayerClient blockers = new(caller);
        if (scenario == "pending")
        {
            FriendshipClient friends = new(caller);
            _ = friends.SendFriendRequest(target.PlayerId, owner.Token);
        }
        else
        {
            host.SeedFriendship(owner.PlayerId, target.PlayerId);
        }

        _ = blockers.BlockPlayer(target.PlayerId, owner.Token);
        if (scenario == "unblock")
        {
            _ = blockers.UnblockPlayer(target.PlayerId, owner.Token);
        }

        using VertigoDatabaseContext database = lab.Open(runtime: true);
        int expectedBlocks = scenario == "unblock" ? 0 : 1;
        Assert.Equal((expectedBlocks, 0), (database.BlockedPlayers.Count(), database.Friendships.Count()));
    }

    [SqlServerTheory]
    [InlineData("self", ServiceErrorCodes.InvalidData)]
    [InlineData("missing", ServiceErrorCodes.UserNotFound)]
    [InlineData("revoked", ServiceErrorCodes.Unauthorized)]
    public async Task BlockPlayer_RejectedTarget_ReturnsPublicFault(string scenario, string expected)
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        var (owner, target) = PrepareBlock(host, scenario);
        BlockedPlayerClient client = new(new ServiceCaller(host.Transport));

        string error = client.BlockPlayer(target, owner.Token).ErrorCode;

        Assert.Equal(expected, error);
    }

    [SqlServerTheory]
    [InlineData("self", 0)]
    [InlineData("missing", 0)]
    [InlineData("revoked", 1)]
    public async Task BlockPlayer_RejectedTarget_PreservesPersistedRelationships(string scenario,
        int expectedFriendships)
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        var (owner, target) = PrepareBlock(host, scenario);
        BlockedPlayerClient client = new(new ServiceCaller(host.Transport));

        _ = client.BlockPlayer(target, owner.Token);

        using VertigoDatabaseContext database = lab.Open(runtime: true);
        Assert.Equal((0, expectedFriendships), (database.BlockedPlayers.Count(), database.Friendships.Count()));
    }

    [SqlServerFact]
    public async Task BlockPlayer_UnknownTarget_DoesNotLogTechnicalOrSecurityFailure()
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        AuthenticatedSession owner = host.RegisterPlayer();
        BlockedPlayerClient client = new(new ServiceCaller(host.Transport));
        Guid missingPlayer = Guid.NewGuid();

        _ = client.BlockPlayer(missingPlayer, owner.Token);

        int[] failureEvents = [2102, 2103, 2107];
        Assert.Empty(failureEvents.SelectMany(host.Log.Messages));
    }

    [SqlServerTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BlockPlayer_IdenticalAttempts_PersistsOneBlock(bool concurrent)
    {
        using MigrationDatabase lab = PrepareDatabase();
        await using LobbyHarness host = await StartAsync(lab);
        AuthenticatedSession owner = host.RegisterPlayer();
        AuthenticatedSession target = host.RegisterPlayer();
        BlockedPlayerClient first = new(new ServiceCaller(host.Transport));
        BlockedPlayerClient second = new(new ServiceCaller(host.Transport));

        await SubmitTwice(concurrent, () => first.BlockPlayer(target.PlayerId, owner.Token),
            () => second.BlockPlayer(target.PlayerId, owner.Token));

        using VertigoDatabaseContext database = lab.Open(runtime: true);
        Assert.Equal(new[] { (owner.PlayerId, target.PlayerId) },
            database.BlockedPlayers.Select(block => new ValueTuple<Guid, Guid>(
                block.PlayerBlockerId, block.PlayerBlockedId)).ToArray());
    }

    private static (AuthenticatedSession Sender, Guid Target) PrepareFriendRequest(LobbyHarness host, string scenario)
    {
        AuthenticatedSession sender = host.RegisterPlayer();
        AuthenticatedSession other = host.RegisterPlayer();
        ServiceCaller caller = new(host.Transport);
        switch (scenario)
        {
            case "self":
                return (sender, sender.PlayerId);
            case "missing":
                return (sender, Guid.NewGuid());
            case "existing":
                host.SeedFriendship(sender.PlayerId, other.PlayerId);
                break;
            case "blocked":
                BlockedPlayerClient blocked = new(caller);
                _ = blocked.BlockPlayer(other.PlayerId, sender.Token);
                break;
            case "revoked":
                AuthClient authentication = new(caller);
                _ = authentication.Logout(sender.Token);
                break;
        }

        return (sender, other.PlayerId);
    }

    private static (AuthenticatedSession Owner, Guid Target) PrepareBlock(LobbyHarness host, string scenario)
    {
        AuthenticatedSession owner = host.RegisterPlayer();
        AuthenticatedSession target = host.RegisterPlayer();
        if (scenario == "revoked")
        {
            host.SeedFriendship(owner.PlayerId, target.PlayerId);
            AuthClient authentication = new(new ServiceCaller(host.Transport));
            _ = authentication.Logout(owner.Token);
        }

        return (owner, scenario switch { "self" => owner.PlayerId, "missing" => Guid.NewGuid(), _ => target.PlayerId });
    }

    private static async Task SubmitTwice<TResult>(bool concurrent, Func<TResult> first, Func<TResult> second)
    {
        if (concurrent)
        {
            using Barrier start = new(2);
            await Task.WhenAll(Task.Run(() => SubmitAtBarrier(start, first)),
                Task.Run(() => SubmitAtBarrier(start, second)));
            return;
        }

        _ = first();
        _ = second();
    }

    private static TResult SubmitAtBarrier<TResult>(Barrier start, Func<TResult> submit)
    {
        if (!start.SignalAndWait(TimeSpan.FromSeconds(10)))
        {
            throw new TimeoutException("The requests did not reach the common start point.");
        }

        return submit();
    }

    private static MigrationDatabase PrepareDatabase()
    {
        MigrationDatabase lab = new();
        try
        {
            lab.Prepare();
            return lab;
        }
        catch
        {
            lab.Dispose();
            throw;
        }
    }

    private static Task<LobbyHarness> StartAsync(MigrationDatabase lab)
    {
        return LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(), lab.RuntimeConnection);
    }
}
