using System.ServiceModel;
using Vertigo.Client.UI.ViewModels;
using NavigationPage = Vertigo.Client.Core.Navigation.NavigationPage;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Interface;

public sealed partial class InterfaceJourneyTests
{
    [Fact]
    public async Task PlaceCard_StaleRevisionRejection_RefreshesAuthoritativeHand()
    {
        int?[] modules = await ReadAsync(async ui =>
        {
            MatchSyncUpdate full = await OpenPlanBoardAsync(ui);
            MatchSyncCursor before = TestValue.Require(full.Cursor);
            ui.Match.SelectedCard = ui.Match.Hand.Single();
            ui.Match.SelectedPile = ui.Match.Piles.Single();
            ui.LobbyClient.OnPlaceMatchCard = _ => throw new FaultException<ServiceFault>(new ServiceFault
            {
                ErrorCode = ServiceErrorCodes.MatchStaleRevision, MessageKey = "Match.Error.Stale"
            });
            MatchSyncUpdate latest = MatchBoard(before.MatchId, before.PlayerId, players: 2);
            latest.Cursor = MatchCursor((before.MatchId, before.PlayerId, before.Instance), 2,
                MatchBoardActionKind.Placement);
            MatchPrivateHand hand = TestValue.Require(latest.Hand);
            hand.Revision = 2;
            hand.Cards = [16];
            ui.LobbyClient.OnReadMatch = _ => latest;
            Task refresh = WaitForBoardReadAsync(ui);

            await ui.ClickAsync(ui.Match.PlaceCardCommand);
            await refresh;

            return ui.Match.Hand.Select(card => card.CardNumber).ToArray();
        });

        Assert.Equal(new int?[] { 16 }, modules);
    }

    [Fact]
    public async Task ReconnectMatch_RegisteredSessionRevoked_ReturnsToAccess()
    {
        (NavigationPage page, _, _, _, _, _) = await ObserveRevokedReconnectAsync();

        Assert.Equal(NavigationPage.Access, page);
    }

    [Fact]
    public async Task ReconnectMatch_RegisteredSessionRevoked_InvalidatesSession()
    {
        (_, long? session, _, _, _, _) = await ObserveRevokedReconnectAsync();

        Assert.Null(session);
    }

    [Fact]
    public async Task ReconnectMatch_RegisteredSessionRevoked_ClearsBoard()
    {
        (_, _, int piles, _, _, _) = await ObserveRevokedReconnectAsync();

        Assert.Equal(0, piles);
    }

    [Fact]
    public async Task ReconnectMatch_RegisteredSessionRevoked_ClearsPrivateHand()
    {
        (_, _, _, int hand, _, _) = await ObserveRevokedReconnectAsync();

        Assert.Equal(0, hand);
    }

    [Fact]
    public async Task ReconnectMatch_RegisteredSessionRevoked_RequestsReconnectOnce()
    {
        (_, _, _, _, int reconnects, _) = await ObserveRevokedReconnectAsync();

        Assert.Equal(1, reconnects);
    }

    [Fact]
    public async Task ReconnectMatch_RegisteredSessionRevoked_DoesNotRequestPrivateState()
    {
        (_, _, _, _, _, int readsAfterLoss) = await ObserveRevokedReconnectAsync();

        Assert.Equal(0, readsAfterLoss);
    }

    private static async Task<(NavigationPage Page, long? Session, int Piles, int Hand,
        int Reconnects, int ReadsAfterLoss)>
        ObserveRevokedReconnectAsync()
    {
        return await ReadAsync(async ui =>
        {
            using MainViewModel main = ui.CreateMainViewModel();
            _ = await OpenPlanBoardAsync(ui);
            int reconnects = 0;
            int readsAfterLoss = 0;
            ui.LobbyClient.OnReadMatch = _ =>
            {
                Interlocked.Increment(ref readsAfterLoss);
                throw new InvalidOperationException("The revoked session attempted a board read.");
            };
            ui.LobbyClient.OnReconnectMatch = _ =>
            {
                Interlocked.Increment(ref reconnects);
                throw new FaultException<ServiceFault>(new ServiceFault
                {
                    ErrorCode = ServiceErrorCodes.Unauthorized, MessageKey = ServiceMessageKeys.Unauthorized
                });
            };
            ui.Match.ObserveMatchChannelLoss();

            await ui.Match.ReconnectCommand.ExecuteAsync(null);

            return (ui.Navigation.CurrentPage, ui.SessionGeneration, ui.Match.Piles.Count, ui.Match.Hand.Count,
                Volatile.Read(ref reconnects), Volatile.Read(ref readsAfterLoss));
        }, () => new InterfaceSession("es", shareMatch: true));
    }

    [Fact]
    public async Task LeaveMatch_WithThreeOtherParticipants_ReturnsHomeAfterConfirmation()
    {
        (NavigationPage page, _) = await ObserveConfirmedDepartureAsync();

        Assert.Equal(NavigationPage.Home, page);
    }

    [Fact]
    public async Task LeaveMatch_WithThreeOtherParticipants_SendsActiveMatchId()
    {
        (_, bool sentActiveMatchId) = await ObserveConfirmedDepartureAsync();

        Assert.True(sentActiveMatchId);
    }

    private static async Task<(NavigationPage Page, bool SentActiveMatchId)> ObserveConfirmedDepartureAsync()
    {
        return await ReadAsync(async ui =>
        {
            MatchSyncUpdate full = await OpenPlanBoardAsync(ui, (1, 4));
            Guid processed = Guid.Empty;
            ui.LobbyClient.OnLeaveMatch = request =>
            {
                processed = request.MatchId;
                return true;
            };
            ui.Match.RequestExitCommand.Execute(null);

            await ui.Match.ConfirmExitCommand.ExecuteAsync(null);

            return (ui.Navigation.CurrentPage, processed == full.MatchId);
        });
    }

    [Theory]
    [InlineData(false, NavigationPage.Home)]
    [InlineData(true, NavigationPage.Match)]
    public async Task LeaveMatch_WithUnconfirmedReply_ReconcilesMembership(bool stillMember,
        NavigationPage expected)
    {
        NavigationPage page = await ReadAsync(async ui =>
        {
            MatchSyncUpdate full = await OpenPlanBoardAsync(ui, (1, 4));
            ui.LobbyClient.OnLeaveMatch = _ => throw new TimeoutException();
            ui.LobbyClient.CurrentRoom = stillMember ? new LobbyPreparation { MatchId = full.MatchId } : null;
            ui.Match.RequestExitCommand.Execute(null);

            await ui.Match.ConfirmExitCommand.ExecuteAsync(null);

            return ui.Navigation.CurrentPage;
        });

        Assert.Equal(expected, page);
    }

    [Fact]
    public async Task LeaveMatch_MembershipReadAlsoFails_KeepsTheMatchOpen()
    {
        NavigationPage page = await ReadAsync(async ui =>
        {
            _ = await OpenPlanBoardAsync(ui, (1, 4));
            ui.LobbyClient.OnLeaveMatch = _ => throw new TimeoutException();
            ui.LobbyClient.OnReadMembership = () => throw new CommunicationException();
            ui.Match.RequestExitCommand.Execute(null);

            await ui.Match.ConfirmExitCommand.ExecuteAsync(null);

            return ui.Navigation.CurrentPage;
        });

        Assert.Equal(NavigationPage.Match, page);
    }

    [Fact]
    public async Task LeaveMatch_MembershipReplyForPreviousSession_DoesNotNavigateTheNewSession()
    {
        NavigationPage page = await ReadAsync(async ui =>
        {
            _ = await OpenPlanBoardAsync(ui, (1, 4));
            var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            ui.LobbyClient.OnLeaveMatch = _ => throw new TimeoutException();
            ui.LobbyClient.OnReadMembership = () =>
            {
                reading.TrySetResult();
                release.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                return null;
            };
            ui.Match.RequestExitCommand.Execute(null);
            Task pending = ui.Match.ConfirmExitCommand.ExecuteAsync(null);
            await reading.Task.WaitAsync(TimeSpan.FromSeconds(5));

            ui.SignIn();
            release.TrySetResult();
            await pending;

            return ui.Navigation.CurrentPage;
        });

        Assert.Equal(NavigationPage.Match, page);
    }
}
