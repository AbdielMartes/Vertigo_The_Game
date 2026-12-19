using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.UI.Utilities.Audio;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Interface;

public sealed partial class InterfaceJourneyTests
{
    [Fact]
    public async Task ReceiveFriendRequest_ReplayedCallback_PlaysOneNotification()
    {
        AudioCue[] played = await ReadAsync(ui =>
        {
            ui.SignIn();
            FriendshipCallbackHandler callback = new(ui.SessionGeneration);
            FriendshipInvitationEntry request = new() { SenderId = Guid.NewGuid() };

            ui.SocialServices.SignalFriendRequest(callback, request);
            ui.SocialServices.SignalFriendRequest(callback, request);
            ui.Layout();

            return Task.FromResult(ui.PlayedSounds.ToArray());
        });

        Assert.Equal(new[] { AudioCue.FriendRequest }, played);
    }

    [Fact]
    public async Task ReceiveLobbyInvitations_FromSameSenderForDifferentRooms_PlaysEachNotification()
    {
        AudioCue[] played = await ReadAsync(ui =>
        {
            ui.SignIn();
            FriendshipCallbackHandler callback = new(ui.SessionGeneration);
            Guid player = Guid.NewGuid();
            LobbyInvitationEntry first = new() { LobbyCode = RoomCode, SenderId = player };
            LobbyInvitationEntry second = new() { LobbyCode = "DEF567", SenderId = player };

            ui.SocialServices.SignalLobbyInvitation(callback, first);
            ui.SocialServices.SignalLobbyInvitation(callback, second);
            ui.Layout();

            return Task.FromResult(ui.PlayedSounds.ToArray());
        });

        Assert.Equal(new[] { AudioCue.LobbyInvitation, AudioCue.LobbyInvitation }, played);
    }

    [Fact]
    public async Task ReceiveFriendRequest_QueuedBeforeAccountChange_DoesNotPlayForNewAccount()
    {
        AudioCue[] played = await ReadAsync(ui =>
        {
            ui.SignIn();
            FriendshipCallbackHandler callback = new(ui.SessionGeneration);
            FriendshipInvitationEntry request = new() { SenderId = Guid.NewGuid() };

            ui.SocialServices.SignalFriendRequest(callback, request);
            ui.SignIn();
            ui.Layout();

            return Task.FromResult(ui.PlayedSounds.ToArray());
        });

        Assert.Empty(played);
    }
}
