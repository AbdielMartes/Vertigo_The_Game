using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Client.Networking.Sessions;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.Matchmaking.Tests.Persistence;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed partial class ReplyLossNetTcpTests
{
    [Fact]
    public async Task CreateGuest_ReplyDiscardedAfterIssuance_LeavesTheLocalSessionUnauthenticated()
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register);
        PlayerSession local = new(TimeProvider.System);
        AuthClient auth = new(new ServiceCaller(host.Transport));
        SessionCoordinator coordinator = new(auth, local);
        probe.Arm(nameof(IAuthService.CreateGuestSession));

        var reply = coordinator.CreateGuestSession();
        probe.RequireUnconfirmed(reply.HasUnconfirmedOutcome);

        Assert.False(local.IsAuthenticated);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Logout_ReplyDiscardedAfterRevocation_ClearsTheSession(bool verifyLocal)
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register);
        var player = host.RegisterPlayer();
        PlayerSession local = new(TimeProvider.System);
        AuthClient auth = new(new ServiceCaller(host.Transport));
        SessionCoordinator coordinator = new(auth, local);
        if (!coordinator.ResumeSession(player.Token).IsSuccess)
        {
            throw new InvalidOperationException("The study session was not opened.");
        }
        probe.Arm(nameof(IAuthService.Logout));

        var reply = coordinator.Logout();
        probe.RequireUnconfirmed(reply.HasUnconfirmedOutcome);
        bool isSessionValid = verifyLocal ? local.IsAuthenticated : auth.ResumeSession(player.Token).IsSuccess;

        Assert.False(isSessionValid);
    }

    [SqlServerFact]
    public async Task RespondToFriendship_ReplyDiscardedAfterAcceptance_ReadsOneFriendship()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register,
            connection: database.RuntimeConnection);
        var sender = host.RegisterPlayer();
        var recipient = host.RegisterPlayer();
        FriendshipClient client = new(new ServiceCaller(host.Transport));
        if (client.SendFriendRequest(recipient.PlayerId, sender.Token).Value != PlayerRelation.RequestSent)
        {
            throw new InvalidOperationException("The pending friendship was not created.");
        }
        probe.Arm(nameof(IFriendshipService.RespondToFriendship));

        var reply = client.RespondToFriendship(sender.PlayerId, true, recipient.Token);
        probe.RequireUnconfirmed(reply.HasUnconfirmedOutcome);
        var friends = client.GetFriends(recipient.Token).Value ?? throw new InvalidOperationException("Read failed.");

        Assert.Equal(new[] { sender.PlayerId }, friends.Select(friend => friend.PlayerId));
    }
}
