using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed partial class ReplyLossNetTcpTests
{
    [Fact]
    public async Task CreateLobby_ReplyDiscardedAfterCreation_ReadsOneRoom()
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register);
        var player = host.RegisterPlayer();
        using LobbyClient lobby = new(host.Transport);
        probe.Arm(nameof(ILobbyService.CreateLobby));

        Exception? failure = Record.Exception(() => lobby.CreateLobby(true, 2, player.Token));
        probe.RequireLostReply(failure);
        string code = TestValue.Require(lobby.GetCurrentLobby(player.Token)).LobbyCode;
        var rooms = lobby.GetPublicLobbies();

        Assert.Equal(new[] { code }, rooms.Select(room => room.LobbyCode));
    }

    [Fact]
    public async Task JoinLobby_ReplyDiscardedAfterAdmission_DoesNotOccupyTwoSeats()
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register);
        var owner = host.RegisterPlayer();
        var player = host.RegisterPlayer();
        using LobbyClient room = new(host.Transport);
        using LobbyClient joining = new(host.Transport);
        string code = room.CreateLobby(true, 3, owner.Token);
        var admitted = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        room.PlayerJoined += (_, member) => admitted.TrySetResult(member.PlayerId);
        probe.Arm(nameof(ILobbyService.JoinLobby));

        Exception? failure = Record.Exception(() => joining.JoinLobby(code, player.Token));
        Guid admittedId = await admitted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        if (admittedId != player.PlayerId)
        {
            throw new InvalidOperationException(
                "The intended join did not take effect before the reply was discarded.");
        }
        probe.RequireLostReply(failure);
        bool hasMembership = joining.GetCurrentLobby(player.Token)?.LobbyCode == code;
        int occupied = room.GetPublicLobbies().Single().CurrentPlayers;

        Assert.Equal(hasMembership ? 2 : 1, occupied);
    }

    [Fact]
    public async Task LeaveLobby_ReplyDiscardedAfterRemoval_ReadsNoMembership()
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register);
        var owner = host.RegisterPlayer();
        var player = host.RegisterPlayer();
        using LobbyClient joining = new(host.Transport);
        string code = host.Channel.CreateLobby(true, 2, owner.Token);
        joining.JoinLobby(code, player.Token);
        probe.Arm(nameof(ILobbyService.LeaveLobby));

        Exception? failure = Record.Exception(() => joining.LeaveLobby(code, player.Token));
        probe.RequireLostReply(failure);
        LobbyPreparation? membership = joining.GetCurrentLobby(player.Token);

        Assert.Null(membership);
    }

    [Fact]
    public async Task StartMatch_ReplyDiscardedAfterJournalWrite_RecoversPersistedMatch()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(storage.FullName);
            ReplyLossProbe probe = new();
            await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register,
                (null, journal, null));
            var owner = host.RegisterPlayer();
            var player = host.RegisterPlayer();
            using LobbyClient lobby = new(host.Transport);
            string code = lobby.CreateLobby(true, 2, owner.Token);
            host.Channel.JoinLobby(code, player.Token);
            lobby.SetReady(code, true, owner.Token);
            host.Channel.SetReady(code, true, player.Token);
            probe.Arm(nameof(ILobbyService.StartMatch));

            Exception? failure = Record.Exception(() => lobby.StartMatch(code, owner.Token));
            probe.RequireLostReply(failure);
            Guid observed = TestValue.Require(lobby.GetCurrentLobby(owner.Token)).MatchId;
            string path = Directory.GetDirectories(Path.Combine(journal.Root, "matches-v1")).Single();

            Assert.Equal(observed.ToString("N"), Path.GetFileName(path));
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task SendLobbyInvitations_ReplyDiscardedAfterCreation_ReadsOnePendingInvitation()
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register);
        var owner = host.RegisterPlayer();
        var player = host.RegisterPlayer();
        host.SeedFriendship(owner.PlayerId, player.PlayerId);
        string code = host.Channel.CreateLobby(true, 2, owner.Token);
        using FriendshipNotificationClient notifications = new(host.Transport);
        if (!notifications.Subscribe(player.Token))
        {
            throw new InvalidOperationException("The invited player did not come online.");
        }

        LobbyInvitationClient invites = new(new ServiceCaller(host.Transport));
        probe.Arm(nameof(ILobbyInvitationService.SendLobbyInvitations));

        var reply = invites.SendLobbyInvitations(code, [player.PlayerId], owner.Token);
        probe.RequireUnconfirmed(reply.HasUnconfirmedOutcome);
        var pending = TestValue.Require(invites.GetPendingLobbyInvitations(player.Token).Value);

        Assert.Equal(new[] { code }, pending.Select(invitation => invitation.LobbyCode));
    }

}
