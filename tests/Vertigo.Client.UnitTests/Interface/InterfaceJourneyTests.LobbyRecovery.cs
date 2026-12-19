using System.ServiceModel;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using NavigationPage = Vertigo.Client.Core.Navigation.NavigationPage;

namespace Vertigo.Client.UnitTests.Interface;

public sealed partial class InterfaceJourneyTests
{
    [Fact]
    public async Task LoseLobbyChannel_WithValidDraft_DisablesSending()
    {
        bool canSend = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            ui.Lobby.MessageText = "Ready?";

            LoseLobbyChannel(ui);

            return ui.Button(ui.Lobby.SendMessageCommand).IsEffectivelyEnabled;
        });

        Assert.False(canSend);
    }

    [Fact]
    public async Task RecoverLobby_WithCurrentPreparation_EnablesReady()
    {
        bool canPrepare = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            Guid host = ui.Lobby.HostPlayerId;
            ui.LobbyClient.OnRecover = _ => new LobbyAdmission { LobbyCode = RoomCode, HostPlayerId = host };
            LoseLobbyChannel(ui);

            await ui.ClickAsync(ui.Lobby.RecoverLobbyCommand);

            return ui.Lobby.CanPrepare;
        });

        Assert.True(canPrepare);
    }

    [Fact]
    public async Task RecoverLobby_WithChangedHost_UpdatesTheWaitingRoom()
    {
        Guid newHost = Guid.NewGuid();
        Guid recovered = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            LobbyMember member = new() { PlayerId = newHost, Username = "Host" };
            ui.LobbyClient.OnRecover = _ => new LobbyAdmission
            {
                LobbyCode = RoomCode, HostPlayerId = newHost, ExistingMembers = [member], MaxPlayers = 4
            };
            ui.LobbyClient.Preparation = new LobbyPreparation { LobbyCode = RoomCode, HostPlayerId = newHost };
            LoseLobbyChannel(ui);

            await ui.ClickAsync(ui.Lobby.RecoverLobbyCommand);

            return ui.Lobby.HostPlayerId;
        });

        Assert.Equal(newHost, recovered);
    }

    [Fact]
    public async Task RecoverLobby_WithReplyForAnotherRoom_StaysUnavailable()
    {
        bool requiresRecovery = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            Guid host = ui.Lobby.HostPlayerId;
            ui.LobbyClient.OnRecover = _ => new LobbyAdmission { LobbyCode = RoomCode, HostPlayerId = host };
            ui.LobbyClient.Preparation = new LobbyPreparation { LobbyCode = "DEF567", HostPlayerId = host };
            LoseLobbyChannel(ui);

            await ui.ClickAsync(ui.Lobby.RecoverLobbyCommand);

            return ui.Lobby.IsRecoveryRequired;
        });

        Assert.True(requiresRecovery);
    }

    [Theory]
    [InlineData(ServiceErrorCodes.LobbyNotMember, ServiceMessageKeys.LobbyNotMember)]
    [InlineData(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound)]
    public async Task RecoverLobby_WithPermanentRejection_ReturnsToPlay(string code, string key)
    {
        NavigationPage page = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            ui.LobbyClient.OnRecover = _ => throw new FaultException<ServiceFault>(
                new ServiceFault { ErrorCode = code, MessageKey = key });
            LoseLobbyChannel(ui);

            await ui.ClickAsync(ui.Lobby.RecoverLobbyCommand);

            return ui.Navigation.CurrentPage;
        });

        Assert.Equal(NavigationPage.Play, page);
    }

    [Fact]
    public async Task RecoverLobby_WithTimeout_LeavesRecoveryAvailable()
    {
        bool requiresRecovery = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            ui.LobbyClient.OnRecover = _ => throw new TimeoutException();
            LoseLobbyChannel(ui);

            await ui.ClickAsync(ui.Lobby.RecoverLobbyCommand);

            return ui.Lobby.IsRecoveryRequired;
        });

        Assert.True(requiresRecovery);
    }

    [Theory]
    [InlineData(false, NavigationPage.Home)]
    [InlineData(true, NavigationPage.Lobby)]
    public async Task LeaveLobby_WithUnconfirmedReply_UsesCurrentMembership(bool stillMember, NavigationPage expected)
    {
        NavigationPage result = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            ui.LobbyClient.OnLeave = _ => throw new TimeoutException();
            ui.LobbyClient.CurrentRoom = stillMember ? ui.LobbyClient.Preparation : null;

            await ui.ClickAsync(ui.Lobby.LeaveCommand);

            return ui.Navigation.CurrentPage;
        });

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task LoseLobbyChannel_WithCallbackFromPreviousSession_IgnoresTheCallback()
    {
        bool requiresRecovery = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            LobbyCallbackHandler stale = new(sessionGeneration: 0);

            ui.LobbyClient.NotifyConnectionLost(stale);
            ui.Layout();

            return ui.Lobby.IsRecoveryRequired;
        });

        Assert.False(requiresRecovery);
    }

    [Fact]
    public async Task ToggleReady_WithLostReply_ReflectsConfirmedServerState()
    {
        bool ready = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            Guid host = ui.Lobby.HostPlayerId;
            ui.LobbyClient.OnReady = (_, _) =>
            {
                ui.LobbyClient.Preparation = new LobbyPreparation
                {
                    LobbyCode = RoomCode, HostPlayerId = host, ReadyPlayerIds = [host], Revision = 1
                };
                throw new TimeoutException();
            };

            await ui.ClickAsync(ui.Lobby.ToggleReadyCommand);

            return ui.Lobby.IsReady;
        });

        Assert.True(ready);
    }

    [Fact]
    public async Task ReceivePreparation_WhenRoomCloses_ReturnsToPlay()
    {
        NavigationPage page = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            LobbyPreparation closed = new() { LobbyCode = RoomCode, Revision = 1, IsClosed = true };

            ui.LobbyClient.NotifyPreparation(closed);
            ui.Layout();

            return ui.Navigation.CurrentPage;
        });

        Assert.Equal(NavigationPage.Play, page);
    }

    [Fact]
    public async Task ReceivePreparation_FromReplacedSession_DoesNotCloseCurrentRoom()
    {
        NavigationPage page = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            LobbyPreparation closed = new() { LobbyCode = RoomCode, Revision = 1, IsClosed = true };
            LobbyCallbackHandler previous = new(sessionGeneration: 0);

            ui.LobbyClient.NotifyPreparation(closed, previous);
            ui.Layout();

            return ui.Navigation.CurrentPage;
        });

        Assert.Equal(NavigationPage.Lobby, page);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task ReceiveMembershipCallbacks_WithRepeatedJoin_KeepsOneRowUntilDeparture(
        bool leaves, int expected)
    {
        int rows = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            LobbyMember member = new() { PlayerId = Guid.NewGuid(), Username = "Guest", IsGuest = true };

            ui.LobbyClient.NotifyPlayerJoined(member);
            ui.LobbyClient.NotifyPlayerJoined(member);
            if (leaves)
            {
                ui.LobbyClient.NotifyPlayerLeft(member.PlayerId);
            }
            ui.Layout();

            return ui.Lobby.Members.Count(row => row.PlayerId == member.PlayerId);
        });

        Assert.Equal(expected, rows);
    }

    private static async Task OpenWaitingRoomAsync(InterfaceSession ui)
    {
        UserSession host = ui.SignIn();
        ui.Navigation.NavigateTo(NavigationPage.Play);
        ui.LobbyClient.OnCreate = (_, _) => RoomCode;
        ui.LobbyClient.Preparation = new LobbyPreparation { LobbyCode = RoomCode, HostPlayerId = host.PlayerId };
        ui.Layout();
        await ui.ClickAsync(ui.Play.CreateCommand);
    }

    private static void LoseLobbyChannel(InterfaceSession ui)
    {
        ui.LobbyClient.NotifyConnectionLost();
        ui.Layout();
    }
}
