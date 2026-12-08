using Vertigo.Client.Core.Sessions;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Validation;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchTurnPresentationTests
{
    private static readonly DateTimeOffset ServerTime = DateTimeOffset.UnixEpoch;

    [Fact]
    public void GetRemainingSeconds_WithServerSample_MatchesGetRemainingSeconds()
    {
        ManualClock clock = new();
        MatchTurnClock countdown = new(clock);
        countdown.SetDeadline(ServerTime.AddSeconds(20), ServerTime);

        Assert.Equal(20, countdown.GetRemainingSeconds());
    }

    [Fact]
    public void GetRemainingSeconds_WithServerSample_MatchesCountdownGetRemainingSeconds()
    {
        ManualClock clock = new();
        MatchTurnClock countdown = new(clock);
        countdown.SetDeadline(ServerTime.AddSeconds(20), ServerTime);

        _ = countdown.GetRemainingSeconds();
        clock.MoveBy(TimeSpan.FromMilliseconds(600));

        Assert.Equal(20, countdown.GetRemainingSeconds());
    }

    [Fact]
    public void GetRemainingSeconds_WithServerSample_CountdownMatchesGetRemainingSeconds()
    {
        ManualClock clock = new();
        MatchTurnClock countdown = new(clock);
        countdown.SetDeadline(ServerTime.AddSeconds(20), ServerTime);

        _ = countdown.GetRemainingSeconds();
        clock.MoveBy(TimeSpan.FromMilliseconds(600));
        _ = countdown.GetRemainingSeconds();
        clock.MoveBy(TimeSpan.FromMilliseconds(400));

        Assert.Equal(19, countdown.GetRemainingSeconds());
    }

    [Fact]
    public void GetRemainingSeconds_WithServerSample_CountdownMatchesGetRemainingSeconds4()
    {
        ManualClock clock = new();
        MatchTurnClock countdown = new(clock);
        countdown.SetDeadline(ServerTime.AddSeconds(20), ServerTime);

        _ = countdown.GetRemainingSeconds();
        clock.MoveBy(TimeSpan.FromMilliseconds(600));
        _ = countdown.GetRemainingSeconds();
        clock.MoveBy(TimeSpan.FromMilliseconds(400));
        _ = countdown.GetRemainingSeconds();
        clock.MoveBy(TimeSpan.FromSeconds(25));

        Assert.Equal(0, countdown.GetRemainingSeconds());
    }

    [Fact]
    public void GetRemainingSeconds_WithServerSample_LeavesUnsetGetRemainingSeconds()
    {
        ManualClock clock = new();
        MatchTurnClock countdown = new(clock);
        countdown.SetDeadline(ServerTime.AddSeconds(20), ServerTime);

        _ = countdown.GetRemainingSeconds();
        clock.MoveBy(TimeSpan.FromMilliseconds(600));
        _ = countdown.GetRemainingSeconds();
        clock.MoveBy(TimeSpan.FromMilliseconds(400));
        _ = countdown.GetRemainingSeconds();
        clock.MoveBy(TimeSpan.FromSeconds(25));
        _ = countdown.GetRemainingSeconds();
        countdown.SetDeadline(null, null);

        Assert.Null(countdown.GetRemainingSeconds());
    }

    [Fact]
    public void GetRemainingSeconds_AfterReconnect_UsesRemainingServerTime()
    {
        ManualClock clock = new();
        MatchTurnClock countdown = new(clock);

        countdown.SetDeadline(ServerTime.AddSeconds(20), ServerTime.AddSeconds(14));

        Assert.Equal(6, countdown.GetRemainingSeconds());
    }

    [Fact]
    public void HasLegalPlacement_OnlyAnotherTowerAcceptsCard_RejectsCanPlace()
    {
        int?[] tops = { 80, null, 12 };
        int[] hand = { 15, 55 };

        Assert.False(MatchTurnRules.CanPlace(tops[0], hand[0]));
    }

    [Fact]
    public void HasLegalPlacement_OnlyAnotherTowerAcceptsCard_ConfirmsHasLegalPlacement()
    {
        int?[] tops = { 80, null, 12 };
        int[] hand = { 15, 55 };

        Assert.True(MatchTurnRules.HasLegalPlacement(tops, hand));
    }

    [Fact]
    public void HasLegalPlacement_NoTowerAcceptsAnyCard_ReturnsFalse()
    {
        int?[] tops = { 80, null, 12 };
        int[] hand = { 10, 40, 100 };

        Assert.False(MatchTurnRules.HasLegalPlacement(tops, hand));
    }

    [Theory]
    [InlineData(12, 12, false)]
    [InlineData(12, 13, true)]
    [InlineData(12, 22, true)]
    [InlineData(12, 23, false)]
    [InlineData(95, 101, false)]
    [InlineData(null, 15, false)]
    public void CanPlace_ModuleAndTower_UsesGameLimits(int? top, int module, bool expected)
    {
        Assert.Equal(expected, MatchTurnRules.CanPlace(top, module));
    }

    [Fact]
    public void ApplyBoardAndHand_LegalCardOnAnotherTower_HasOneHand()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = Assert.Single(turn.Model.Hand);
    }

    [Fact]
    public void ApplyBoardAndHand_LegalCardOnAnotherTower_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectedPile = turn.Model.Piles[0];

        Assert.False(turn.Model.PlaceCardCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_LegalCardOnAnotherTower_RejectsDismantleTowerCommandCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectedPile = turn.Model.Piles[0];
        _ = turn.Model.PlaceCardCommand.CanExecute(null);

        Assert.False(turn.Model.DismantleTowerCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_LegalCardOnAnotherTower_ConfirmsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectedPile = turn.Model.Piles[0];
        _ = turn.Model.PlaceCardCommand.CanExecute(null);
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);

        turn.Model.SelectedPile = turn.Model.Piles[1];

        Assert.True(turn.Model.PlaceCardCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_LegalCardOnAnotherTower_RejectsModelCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectedPile = turn.Model.Piles[0];
        _ = turn.Model.PlaceCardCommand.CanExecute(null);
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);

        turn.Model.SelectedPile = turn.Model.Piles[1];
        _ = turn.Model.PlaceCardCommand.CanExecute(null);

        Assert.False(turn.Model.DismantleTowerCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_SpecialCommands_ConfirmsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Hand.Cards = [39, 41];
        turn.Hand.AvailableActions = MatchAvailableActions.Inversion | MatchAvailableActions.Recycle;
        turn.Hand.RecyclesRemaining = 2;
        turn.Hand.IsInversionAvailable = true;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        turn.Model.SelectedCard = turn.Model.Hand[0];

        Assert.True(turn.Model.RecycleModuleCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_SpecialCommands_ConfirmsUseInversionCommandCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Hand.Cards = [39, 41];
        turn.Hand.AvailableActions = MatchAvailableActions.Inversion | MatchAvailableActions.Recycle;
        turn.Hand.RecyclesRemaining = 2;
        turn.Hand.IsInversionAvailable = true;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        turn.Model.SelectedCard = turn.Model.Hand[0];

        _ = turn.Model.RecycleModuleCommand.CanExecute(null);

        Assert.True(turn.Model.UseInversionCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_SpecialCommands_MatchesRecyclesRemaining()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Hand.Cards = [39, 41];
        turn.Hand.AvailableActions = MatchAvailableActions.Inversion | MatchAvailableActions.Recycle;
        turn.Hand.RecyclesRemaining = 2;
        turn.Hand.IsInversionAvailable = true;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        turn.Model.SelectedCard = turn.Model.Hand[0];

        _ = turn.Model.RecycleModuleCommand.CanExecute(null);
        _ = turn.Model.UseInversionCommand.CanExecute(null);

        Assert.Equal(2, turn.Model.RecyclesRemaining);
    }

    [Fact]
    public void ApplyBoardAndHand_SpecialCommands_ConfirmsIsInversionAvailable()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Hand.Cards = [39, 41];
        turn.Hand.AvailableActions = MatchAvailableActions.Inversion | MatchAvailableActions.Recycle;
        turn.Hand.RecyclesRemaining = 2;
        turn.Hand.IsInversionAvailable = true;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        turn.Model.SelectedCard = turn.Model.Hand[0];

        _ = turn.Model.RecycleModuleCommand.CanExecute(null);
        _ = turn.Model.UseInversionCommand.CanExecute(null);

        Assert.True(turn.Model.IsInversionAvailable);
    }

    [Fact]
    public void ApplyBoardAndHand_SpecialCommands_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Hand.Cards = [39, 41];
        turn.Hand.AvailableActions = MatchAvailableActions.Inversion | MatchAvailableActions.Recycle;
        turn.Hand.RecyclesRemaining = 2;
        turn.Hand.IsInversionAvailable = true;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        turn.Model.SelectedCard = turn.Model.Hand[0];

        _ = turn.Model.RecycleModuleCommand.CanExecute(null);
        _ = turn.Model.UseInversionCommand.CanExecute(null);
        turn.Model.SelectedCard = turn.Model.Hand[1];

        Assert.False(turn.Model.RecycleModuleCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_SpecialCommands_RejectsUseInversionCommandCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Hand.Cards = [39, 41];
        turn.Hand.AvailableActions = MatchAvailableActions.Inversion | MatchAvailableActions.Recycle;
        turn.Hand.RecyclesRemaining = 2;
        turn.Hand.IsInversionAvailable = true;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        turn.Model.SelectedCard = turn.Model.Hand[0];

        _ = turn.Model.RecycleModuleCommand.CanExecute(null);
        _ = turn.Model.UseInversionCommand.CanExecute(null);
        turn.Model.SelectedCard = turn.Model.Hand[1];
        _ = turn.Model.RecycleModuleCommand.CanExecute(null);

        Assert.False(turn.Model.UseInversionCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_SpecialCommands_LeavesUnsetRecyclesRemaining()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Hand.Cards = [39, 41];
        turn.Hand.AvailableActions = MatchAvailableActions.Inversion | MatchAvailableActions.Recycle;
        turn.Hand.RecyclesRemaining = 2;
        turn.Hand.IsInversionAvailable = true;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        turn.Model.SelectedCard = turn.Model.Hand[0];

        _ = turn.Model.RecycleModuleCommand.CanExecute(null);
        _ = turn.Model.UseInversionCommand.CanExecute(null);
        turn.Model.SelectedCard = turn.Model.Hand[1];
        _ = turn.Model.RecycleModuleCommand.CanExecute(null);
        _ = turn.Model.UseInversionCommand.CanExecute(null);
        turn.Model.Reset();

        Assert.Null(turn.Model.RecyclesRemaining);
    }

    [Fact]
    public void ApplyBoardAndHand_SpecialCommands_RejectsIsInversionAvailable()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Hand.Cards = [39, 41];
        turn.Hand.AvailableActions = MatchAvailableActions.Inversion | MatchAvailableActions.Recycle;
        turn.Hand.RecyclesRemaining = 2;
        turn.Hand.IsInversionAvailable = true;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        turn.Model.SelectedCard = turn.Model.Hand[0];

        _ = turn.Model.RecycleModuleCommand.CanExecute(null);
        _ = turn.Model.UseInversionCommand.CanExecute(null);
        turn.Model.SelectedCard = turn.Model.Hand[1];
        _ = turn.Model.RecycleModuleCommand.CanExecute(null);
        _ = turn.Model.UseInversionCommand.CanExecute(null);
        turn.Model.Reset();

        Assert.False(turn.Model.IsInversionAvailable);
    }

    [Fact]
    public void SelectRecycle_EligibleModule_HasOneHand()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = Assert.Single(turn.Model.Hand);
    }

    [Fact]
    public void SelectRecycle_EligibleModule_RejectsCanExecute()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        Assert.False(turn.Model.ConfirmSpecialActionCommand.CanExecute(null));
    }

    [Fact]
    public void SelectRecycle_EligibleModule_ConfirmsIsRecycling()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);
        turn.Model.SelectRecycleCommand.Execute(null);

        Assert.True(turn.Model.IsRecycling);
    }

    [Fact]
    public void SelectRecycle_EligibleModule_ConfirmsCanExecute()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);
        turn.Model.SelectRecycleCommand.Execute(null);

        Assert.True(turn.Model.ConfirmSpecialActionCommand.CanExecute(null));
    }

    [Fact]
    public void SelectRecycle_EligibleModule_MatchesRecyclesRemaining()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);
        turn.Model.SelectRecycleCommand.Execute(null);
        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);

        Assert.Equal(2, turn.Model.RecyclesRemaining);
    }

    [Fact]
    public void SelectRecycle_EligibleModule_LeavesUnsetSelectedCard()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);
        turn.Model.SelectRecycleCommand.Execute(null);
        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);
        turn.Model.CancelMatchInteractionCommand.Execute(null);

        Assert.Null(turn.Model.SelectedCard);
    }

    [Fact]
    public void SelectRecycle_EligibleModule_RejectsConfirmSpecialActionCommandCanExecute()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);
        turn.Model.SelectRecycleCommand.Execute(null);
        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);
        turn.Model.CancelMatchInteractionCommand.Execute(null);

        Assert.False(turn.Model.ConfirmSpecialActionCommand.CanExecute(null));
    }

    [Fact]
    public void SelectRecycle_EligibleModule_MatchesModelRecyclesRemaining()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);
        turn.Model.SelectRecycleCommand.Execute(null);
        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);
        turn.Model.CancelMatchInteractionCommand.Execute(null);
        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);

        Assert.Equal(2, turn.Model.RecyclesRemaining);
    }

    [Theory]
    [InlineData(0, 5, 90)]
    [InlineData(2, 0, 90)]
    [InlineData(2, 5, 15)]
    public void SelectRecycle_UnavailableAction_ConfirmsApplyMatchUpdate(int uses, int deck, int card)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Placement, [card]);
        turn.Hand.RecyclesRemaining = uses;
        MatchSyncUpdate update = MatchReads.Present(turn.Board, turn.Hand);
        update.RemainingDeckModules = deck;

        Assert.True(turn.Model.ApplyMatchUpdate(update, null, null));
    }

    [Theory]
    [InlineData(0, 5, 90)]
    [InlineData(2, 0, 90)]
    [InlineData(2, 5, 15)]
    public void SelectRecycle_UnavailableAction_HasOneHand(int uses, int deck, int card)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Placement, [card]);
        turn.Hand.RecyclesRemaining = uses;
        MatchSyncUpdate update = MatchReads.Present(turn.Board, turn.Hand);
        update.RemainingDeckModules = deck;
        _ = turn.Model.ApplyMatchUpdate(update, null, null);
        turn.Model.SelectedCard = Assert.Single(turn.Model.Hand);
    }

    [Theory]
    [InlineData(0, 5, 90)]
    [InlineData(2, 0, 90)]
    [InlineData(2, 5, 15)]
    public void SelectRecycle_UnavailableAction_MatchesActionStatusText(int uses, int deck, int card)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Placement, [card]);
        turn.Hand.RecyclesRemaining = uses;
        MatchSyncUpdate update = MatchReads.Present(turn.Board, turn.Hand);
        update.RemainingDeckModules = deck;
        _ = turn.Model.ApplyMatchUpdate(update, null, null);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectRecycleCommand.Execute(null);

        string expected = (uses, deck) switch
        {
            (0, _) => "Match.Error.RecycleLimitReached",
            (_, 0) => "Match.Error.RecycleDeckEmpty",
            _ => "Match.Error.RecycleModuleNotBlocked"
        };

        Assert.Equal(expected, turn.Model.ActionStatusText);
    }

    [Theory]
    [InlineData(0, 5, 90)]
    [InlineData(2, 0, 90)]
    [InlineData(2, 5, 15)]
    public void SelectRecycle_UnavailableAction_RejectsCanExecute(int uses, int deck, int card)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Placement, [card]);
        turn.Hand.RecyclesRemaining = uses;
        MatchSyncUpdate update = MatchReads.Present(turn.Board, turn.Hand);
        update.RemainingDeckModules = deck;
        _ = turn.Model.ApplyMatchUpdate(update, null, null);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectRecycleCommand.Execute(null);

        Assert.False(turn.Model.ConfirmSpecialActionCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(35)]
    [InlineData(34)]
    public void SelectInversion_SelectedModule_HasOneHand(int card)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Inversion, [card]);
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = Assert.Single(turn.Model.Hand);
    }

    [Theory]
    [InlineData(35)]
    [InlineData(34)]
    public void SelectInversion_SelectedModule_ConfirmsIsInverting(int card)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Inversion, [card]);
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectInversionCommand.Execute(null);
        turn.Model.SelectedPile = turn.Model.Piles[0];

        Assert.True(turn.Model.IsInverting);
    }

    [Theory]
    [InlineData(35, true)]
    [InlineData(34, false)]
    public void SelectInversion_SelectedModule_MatchesIsCompatible(int card, bool compatible)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Inversion, [card]);
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectInversionCommand.Execute(null);
        turn.Model.SelectedPile = turn.Model.Piles[0];

        Assert.Equal(compatible, turn.Model.Piles[0].IsCompatible);
    }

    [Theory]
    [InlineData(35)]
    [InlineData(34)]
    public void SelectInversion_SelectedModule_RejectsIsCompatible(int card)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Inversion, [card]);
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectInversionCommand.Execute(null);
        turn.Model.SelectedPile = turn.Model.Piles[0];

        Assert.False(turn.Model.Piles[1].IsCompatible);
    }

    [Theory]
    [InlineData(35, true)]
    [InlineData(34, false)]
    public void SelectInversion_SelectedModule_MatchesCanExecute(int card, bool compatible)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Inversion, [card]);
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectInversionCommand.Execute(null);
        turn.Model.SelectedPile = turn.Model.Piles[0];

        Assert.Equal(compatible, turn.Model.ConfirmSpecialActionCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(35)]
    [InlineData(34)]
    public void SelectInversion_SelectedModule_RejectsCanExecute(int card)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Inversion, [card]);
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectInversionCommand.Execute(null);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);

        Assert.False(turn.Model.PlaceCardCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(35)]
    [InlineData(34)]
    public void SelectInversion_SelectedModule_RejectsAddMasterPlanModuleCommandCanExecute(int card)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Inversion, [card]);
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectInversionCommand.Execute(null);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);
        _ = turn.Model.PlaceCardCommand.CanExecute(null);

        Assert.False(turn.Model.AddMasterPlanModuleCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(35)]
    [InlineData(34)]
    public void SelectInversion_SelectedModule_ConfirmsIsInversionAvailable(int card)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Inversion, [card]);
        turn.Board.Piles[0].TopCardNumber = 40;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();

        turn.Model.SelectInversionCommand.Execute(null);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);
        _ = turn.Model.PlaceCardCommand.CanExecute(null);
        _ = turn.Model.AddMasterPlanModuleCommand.CanExecute(null);

        Assert.True(turn.Model.IsInversionAvailable);
    }

    [Fact]
    public void ApplyBoardAndHand_ChangedRevisionOrConnectionLoss_HasOneHand()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = Assert.Single(turn.Model.Hand);
    }

    [Fact]
    public void ApplyBoardAndHand_ChangedRevisionOrConnectionLoss_ConfirmsIsRecycling()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = turn.Model.Hand.First();
        turn.Model.SelectRecycleCommand.Execute(null);

        Assert.True(turn.Model.IsRecycling);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyBoardAndHand_ChangedRevisionOrConnectionLoss_RejectsIsSpecialActionSelected(bool reconnect)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = turn.Model.Hand.First();
        turn.Model.SelectRecycleCommand.Execute(null);

        if (reconnect)
        {
            turn.Model.ApplyBoardFailure(new TimeoutException(), 1, isBoardRead: false);
        }
        else
        {
            turn.Board.Revision++;
            turn.Hand.Revision = turn.Board.Revision;
            turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        }

        Assert.False(turn.Model.IsSpecialActionSelected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyBoardAndHand_ChangedRevisionOrConnectionLoss_RejectsCanExecute(bool reconnect)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = turn.Model.Hand.First();
        turn.Model.SelectRecycleCommand.Execute(null);

        if (reconnect)
        {
            turn.Model.ApplyBoardFailure(new TimeoutException(), 1, isBoardRead: false);
        }
        else
        {
            turn.Board.Revision++;
            turn.Hand.Revision = turn.Board.Revision;
            turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        }

        Assert.False(turn.Model.ConfirmSpecialActionCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyBoardAndHand_ChangedRevisionOrConnectionLoss_MatchesRecyclesRemaining(bool reconnect)
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Model.SelectedCard = turn.Model.Hand.First();
        turn.Model.SelectRecycleCommand.Execute(null);

        if (reconnect)
        {
            turn.Model.ApplyBoardFailure(new TimeoutException(), 1, isBoardRead: false);
        }
        else
        {
            turn.Board.Revision++;
            turn.Hand.Revision = turn.Board.Revision;
            turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        }
        _ = turn.Model.ConfirmSpecialActionCommand.CanExecute(null);

        Assert.Equal(2, turn.Model.RecyclesRemaining);
    }

    [Fact]
    public void ApplyBoardAndHand_AuthoritativeSkip_MatchesActionStatusText()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.None, [92]);

        Assert.Equal("Match.Action.NoMoves", turn.Model.ActionStatusText);
    }

    [Fact]
    public void ApplyBoardAndHand_AuthoritativeSkip_MatchesModelActionStatusText()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.None, [92]);
        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.RecentMoves.Add(new MatchBoardMove
        {
            PlayerId = turn.Hand.PlayerId,
            ActionKind = MatchBoardActionKind.TurnSkippedNoMoves,
            Revision = turn.Board.Revision
        });
        turn.Hand.Revision = turn.Board.Revision;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Equal("Match.Action.Skipped", turn.Model.ActionStatusText);
    }

    [Fact]
    public void ApplyBoardAndHand_AuthoritativeSkip_RejectsShowConfirmPresence()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.None, [92]);
        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.RecentMoves.Add(new MatchBoardMove
        {
            PlayerId = turn.Hand.PlayerId,
            ActionKind = MatchBoardActionKind.TurnSkippedNoMoves,
            Revision = turn.Board.Revision
        });
        turn.Hand.Revision = turn.Board.Revision;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.False(turn.Model.ShowConfirmPresence);
    }

    [Fact]
    public void ApplyBoardAndHand_GlobalClosureWithLaterMoves_MatchesRecentMoves()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Board.RoundSummaries.Add(new MatchRoundSummary
        {
            RoundNumber = 1,
            IsClosedWithoutMoves = true,
            GlobalClosureRevision = 3
        });
        turn.Board.RecentMoves =
        [
            new() { Revision = 1, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] },
            new() { Revision = 2, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] },
            new() { Revision = 4, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] },
            new() { Revision = 5, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] }
        ];

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Equal(new long[] { 2, 3, 4, 5 }, turn.Model.RecentMoves.Select(move => move.Revision));
    }

    [Fact]
    public void ApplyBoardAndHand_GlobalClosureWithLaterMoves_HasOneRecentMoves()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Board.RoundSummaries.Add(new MatchRoundSummary
        {
            RoundNumber = 1,
            IsClosedWithoutMoves = true,
            GlobalClosureRevision = 3
        });
        turn.Board.RecentMoves =
        [
            new() { Revision = 1, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] },
            new() { Revision = 2, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] },
            new() { Revision = 4, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] },
            new() { Revision = 5, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] }
        ];

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Single(turn.Model.RecentMoves, move => move.Text == "Match.Move.GlobalClosure");
    }

    [Fact]
    public void ApplyBoardAndHand_GlobalClosureWithLaterMoves_ExcludesRecentMoves()
    {
        TurnFixture turn = CreateSpecialTurn(MatchAvailableActions.Recycle, [92]);
        turn.Board.RoundSummaries.Add(new MatchRoundSummary
        {
            RoundNumber = 1,
            IsClosedWithoutMoves = true,
            GlobalClosureRevision = 3
        });
        turn.Board.RecentMoves =
        [
            new() { Revision = 1, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] },
            new() { Revision = 2, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] },
            new() { Revision = 4, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] },
            new() { Revision = 5, ActionKind = MatchBoardActionKind.Recycled, CardNumbers = [99, 23] }
        ];

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.DoesNotContain(turn.Model.RecentMoves, move => move.Text.Contains("99", StringComparison.Ordinal));
    }

    private static TurnFixture CreateSpecialTurn(MatchAvailableActions actions, int[] cards)
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Cards = cards.ToList();
        turn.Hand.AvailableActions = actions;
        turn.Hand.RecyclesRemaining = 2;
        turn.Hand.IsInversionAvailable = actions.HasFlag(MatchAvailableActions.Inversion);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        return turn;
    }

    [Fact]
    public void ApplyBoardAndHand_BlockedHand_ConfirmsIsEmpty()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Cards = new List<int> { 50 };
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Model.SelectedPile = turn.Model.Piles[2];

        Assert.True(turn.Model.Piles[2].IsEmpty);
    }

    [Fact]
    public void ApplyBoardAndHand_BlockedHand_MatchesTopCardText()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Cards = new List<int> { 50 };
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Model.SelectedPile = turn.Model.Piles[2];

        Assert.Equal("—", turn.Model.Piles[2].TopCardText);
    }

    [Fact]
    public void ApplyBoardAndHand_BlockedHand_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Cards = new List<int> { 50 };
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Model.SelectedPile = turn.Model.Piles[2];

        Assert.False(turn.Model.DismantleTowerCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_BlockedHand_RejectsIsEmpty()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Cards = new List<int> { 50 };
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Model.SelectedPile = turn.Model.Piles[2];
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);
        turn.Model.SelectedPile = turn.Model.Piles[0];

        Assert.False(turn.Model.Piles[0].IsEmpty);
    }

    [Fact]
    public void ApplyBoardAndHand_BlockedHand_ConfirmsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Cards = new List<int> { 50 };
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Model.SelectedPile = turn.Model.Piles[2];
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);
        turn.Model.SelectedPile = turn.Model.Piles[0];

        Assert.True(turn.Model.DismantleTowerCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_BlockedHand_RejectsDismantleTowerCommandCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Cards = new List<int> { 50 };
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Model.SelectedPile = turn.Model.Piles[2];
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);
        turn.Clock.MoveBy(TimeSpan.FromSeconds(20));

        Assert.False(turn.Model.DismantleTowerCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_BlockedHand_RejectsPlaceCardCommandCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Cards = new List<int> { 50 };
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Model.SelectedPile = turn.Model.Piles[2];
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);
        turn.Clock.MoveBy(TimeSpan.FromSeconds(20));
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);

        Assert.False(turn.Model.PlaceCardCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_HandFromDifferentRevision_LeavesEmptyHand()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Revision = turn.Board.Revision + 1;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Empty(turn.Model.Hand);
    }

    [Fact]
    public void ApplyBoardAndHand_HandFromDifferentRevision_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Revision = turn.Board.Revision + 1;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[0];

        Assert.False(turn.Model.DismantleTowerCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_HandFromDifferentRevision_HasOneHand()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Revision = turn.Board.Revision + 1;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);

        turn.Board.Revision++;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = Assert.Single(turn.Model.Hand);
    }

    [Fact]
    public void ApplyBoardAndHand_HandFromDifferentRevision_ConfirmsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.Revision = turn.Board.Revision + 1;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[0];
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);

        turn.Board.Revision++;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = turn.Model.Hand.First();
        turn.Model.SelectedPile = turn.Model.Piles[1];

        Assert.True(turn.Model.PlaceCardCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_TurnChangesAndLocalPlayerIsExpelled_HasOneHand()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        MatchCardRow oldCard = Assert.Single(turn.Model.Hand);
    }

    [Fact]
    public void ApplyBoardAndHand_TurnChangesAndLocalPlayerIsExpelled_ConfirmsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        MatchCardRow oldCard = turn.Model.Hand.First();
        MatchPileRow oldPile = turn.Model.Piles[1];
        turn.Model.SelectedCard = oldCard;
        turn.Model.SelectedPile = oldPile;

        Assert.True(turn.Model.PlaceCardCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_TurnChangesAndLocalPlayerIsExpelled_LeavesUnsetSelectedCard()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        MatchCardRow oldCard = turn.Model.Hand.First();
        MatchPileRow oldPile = turn.Model.Piles[1];
        turn.Model.SelectedCard = oldCard;
        turn.Model.SelectedPile = oldPile;
        _ = turn.Model.PlaceCardCommand.CanExecute(null);

        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Null(turn.Model.SelectedCard);
    }

    [Fact]
    public void ApplyBoardAndHand_TurnChangesAndLocalPlayerIsExpelled_LeavesUnsetSelectedPile()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        MatchCardRow oldCard = turn.Model.Hand.First();
        MatchPileRow oldPile = turn.Model.Piles[1];
        turn.Model.SelectedCard = oldCard;
        turn.Model.SelectedPile = oldPile;
        _ = turn.Model.PlaceCardCommand.CanExecute(null);

        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Null(turn.Model.SelectedPile);
    }

    [Fact]
    public void ApplyBoardAndHand_TurnChangesAndLocalPlayerIsExpelled_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        MatchCardRow oldCard = turn.Model.Hand.First();
        MatchPileRow oldPile = turn.Model.Piles[1];
        turn.Model.SelectedCard = oldCard;
        turn.Model.SelectedPile = oldPile;
        _ = turn.Model.PlaceCardCommand.CanExecute(null);

        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = oldCard;
        turn.Model.SelectedPile = oldPile;

        Assert.False(turn.Model.PlaceCardCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_TurnChangesAndLocalPlayerIsExpelled_RejectsModelCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        MatchCardRow oldCard = turn.Model.Hand.First();
        MatchPileRow oldPile = turn.Model.Piles[1];
        turn.Model.SelectedCard = oldCard;
        turn.Model.SelectedPile = oldPile;
        _ = turn.Model.PlaceCardCommand.CanExecute(null);

        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = oldCard;
        turn.Model.SelectedPile = oldPile;
        _ = turn.Model.PlaceCardCommand.CanExecute(null);

        Assert.False(turn.Model.DismantleTowerCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_TurnChangesAndLocalPlayerIsExpelled_LeavesEmptyHand()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        MatchCardRow oldCard = turn.Model.Hand.First();
        MatchPileRow oldPile = turn.Model.Piles[1];
        turn.Model.SelectedCard = oldCard;
        turn.Model.SelectedPile = oldPile;
        _ = turn.Model.PlaceCardCommand.CanExecute(null);

        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = oldCard;
        turn.Model.SelectedPile = oldPile;
        _ = turn.Model.PlaceCardCommand.CanExecute(null);
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);

        turn.Board.Revision++;
        turn.Board.ExpelledPlayerIds.Add(turn.Hand.PlayerId);
        turn.Model.ApplyBoardAndHand(turn.Board, null);

        Assert.Empty(turn.Model.Hand);
    }

    [Fact]
    public void ApplyBoardAndHand_TurnChangesAndLocalPlayerIsExpelled_RejectsTurnCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        MatchCardRow oldCard = turn.Model.Hand.First();
        MatchPileRow oldPile = turn.Model.Piles[1];
        turn.Model.SelectedCard = oldCard;
        turn.Model.SelectedPile = oldPile;
        _ = turn.Model.PlaceCardCommand.CanExecute(null);

        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedCard = oldCard;
        turn.Model.SelectedPile = oldPile;
        _ = turn.Model.PlaceCardCommand.CanExecute(null);
        _ = turn.Model.DismantleTowerCommand.CanExecute(null);

        turn.Board.Revision++;
        turn.Board.ExpelledPlayerIds.Add(turn.Hand.PlayerId);
        turn.Model.ApplyBoardAndHand(turn.Board, null);

        Assert.False(turn.Model.DismantleTowerCommand.CanExecute(null));
    }

    [Fact]
    public void ApplyBoardAndHand_PresenceTransitions_ConfirmsShowConfirmPresence()
    {
        TurnFixture turn = CreateTurn();
        Guid playerId = turn.Hand.PlayerId;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.PresenceDeadlinesUtc[playerId] = ServerTime.AddSeconds(12);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.True(turn.Model.ShowConfirmPresence);
    }

    [Fact]
    public void ApplyBoardAndHand_PresenceTransitions_PlayerIdReportsOutcome()
    {
        TurnFixture turn = CreateTurn();
        Guid playerId = turn.Hand.PlayerId;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.PresenceDeadlinesUtc[playerId] = ServerTime.AddSeconds(12);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Contains("Match.Presence.Skipped", turn.Model.PresenceNotice);
    }

    [Fact]
    public void ApplyBoardAndHand_PresenceTransitions_RejectsShowConfirmPresence()
    {
        TurnFixture turn = CreateTurn();
        Guid playerId = turn.Hand.PlayerId;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.PresenceDeadlinesUtc[playerId] = ServerTime.AddSeconds(12);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = playerId;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.False(turn.Model.ShowConfirmPresence);
    }

    [Fact]
    public void ApplyBoardAndHand_PresenceTransitions_PlayerIdReportsOutcome4()
    {
        TurnFixture turn = CreateTurn();
        Guid playerId = turn.Hand.PlayerId;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.PresenceDeadlinesUtc[playerId] = ServerTime.AddSeconds(12);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = playerId;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Contains("Match.Presence.Play", turn.Model.PresenceNotice);
    }

    [Fact]
    public void ApplyBoardAndHand_PresenceTransitions_ConfirmsHasPresenceNotice()
    {
        TurnFixture turn = CreateTurn();
        Guid playerId = turn.Hand.PlayerId;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.PresenceDeadlinesUtc[playerId] = ServerTime.AddSeconds(12);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = playerId;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Board.Revision++;
        turn.Board.PresenceDeadlinesUtc.Clear();
        turn.Board.ExpelledPlayerIds.Add(playerId);
        turn.Board.InactivePlayerIds.Add(playerId);
        turn.Model.ApplyBoardAndHand(turn.Board, null);

        Assert.True(turn.Model.HasPresenceNotice);
    }

    [Fact]
    public void ApplyBoardAndHand_PresenceTransitions_MatchesPresenceNotice()
    {
        TurnFixture turn = CreateTurn();
        Guid playerId = turn.Hand.PlayerId;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.PresenceDeadlinesUtc[playerId] = ServerTime.AddSeconds(12);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = playerId;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Board.Revision++;
        turn.Board.PresenceDeadlinesUtc.Clear();
        turn.Board.ExpelledPlayerIds.Add(playerId);
        turn.Board.InactivePlayerIds.Add(playerId);
        turn.Model.ApplyBoardAndHand(turn.Board, null);

        Assert.Equal("Match.Presence.Expelled", turn.Model.PresenceNotice);
    }

    [Fact]
    public void ApplyBoardAndHand_PresenceTransitions_LeavesEmptyHand()
    {
        TurnFixture turn = CreateTurn();
        Guid playerId = turn.Hand.PlayerId;
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.PresenceDeadlinesUtc[playerId] = ServerTime.AddSeconds(12);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Board.Revision++;
        turn.Board.CurrentTurnPlayerId = playerId;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        turn.Board.Revision++;
        turn.Board.PresenceDeadlinesUtc.Clear();
        turn.Board.ExpelledPlayerIds.Add(playerId);
        turn.Board.InactivePlayerIds.Add(playerId);
        turn.Model.ApplyBoardAndHand(turn.Board, null);

        Assert.Empty(turn.Model.Hand);
    }

    [Fact]
    public void ApplyBoardAndHand_SameRevisionAfterReconnect_ResamplesRemainingTime()
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Clock.MoveBy(TimeSpan.FromSeconds(5));
        turn.Board.ServerTimeUtc = ServerTime.AddSeconds(14);

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Equal("6", turn.Model.TurnSecondsLabel);
    }

    [Theory]
    [InlineData(5L, 23)]
    [InlineData(4L, 15)]
    [InlineData(null, 15)]
    public void ApplyMatchUpdate_OlderResponse_MatchesCardNumber(
        long? supersededRevision, int expectedCard)
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Board.Revision--;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Hand.Cards = [23];

        MatchSyncCursor? previous = supersededRevision is long revision
            ? new MatchSyncCursor { Revision = revision, Instance = Guid.NewGuid() } : null;
        turn.Model.ApplyMatchUpdate(MatchReads.Present(turn.Board, turn.Hand), turn.Clock.GetTimestamp(), previous);

        Assert.Equal(expectedCard, turn.Model.Hand.First().CardNumber);
    }

    [Theory]
    [InlineData(5L)]
    [InlineData(4L)]
    [InlineData(null)]
    public void ApplyMatchUpdate_OlderResponse_HasOneHand(
        long? supersededRevision)
    {
        TurnFixture turn = CreateTurn();
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Board.Revision--;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Hand.Cards = [23];

        MatchSyncCursor? previous = supersededRevision is long revision
            ? new MatchSyncCursor { Revision = revision, Instance = Guid.NewGuid() } : null;
        turn.Model.ApplyMatchUpdate(MatchReads.Present(turn.Board, turn.Hand), turn.Clock.GetTimestamp(), previous);

        Assert.Single(turn.Model.Hand);
    }

    [Fact]
    public void ApplyBoardAndHand_SlowPrivateHandRequest_DoesNotExtendCountdown()
    {
        TurnFixture turn = CreateTurn();
        long boardReceivedAt = turn.Clock.GetTimestamp();
        turn.Clock.MoveBy(TimeSpan.FromSeconds(4));

        turn.Model.ApplyBoardAndHand(turn.Board, (turn.Hand, boardReceivedAt));

        Assert.Equal("16", turn.Model.TurnSecondsLabel);
    }

    [Fact]
    public void MasterPlanDraft_PendingVoteAndUnchangedHand_MatchesMasterPlanPreview()
    {
        TurnFixture turn = CreateTurnWithDraft();

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = Guid.NewGuid(), VoteCount = 1 });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Equal("12 → 15 → 22", turn.Model.MasterPlanPreview);
    }

    [Fact]
    public void MasterPlanDraft_PendingVoteAndUnchangedHand_MatchesMasterPlanSteps()
    {
        TurnFixture turn = CreateTurnWithDraft();

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = Guid.NewGuid(), VoteCount = 1 });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        MatchMasterPlanStep[] expected = [new(12, true), new(15, false), new(22, false)];

        Assert.Equal(expected, turn.Model.MasterPlanSteps);
    }

    [Fact]
    public void MasterPlanDraft_PendingVoteAndUnchangedHand_MatchesMasterPlanCount()
    {
        TurnFixture turn = CreateTurnWithDraft();

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = Guid.NewGuid(), VoteCount = 1 });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Equal(1, turn.Model.MasterPlanCount);
    }

    [Fact]
    public void MasterPlanDraft_PendingVoteAndUnchangedHand_MatchesHand()
    {
        TurnFixture turn = CreateTurnWithDraft();

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = Guid.NewGuid(), VoteCount = 1 });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Equal(new int?[] { 1, 2 }, turn.Model.Hand.Select(card => card.PlanOrder));
    }

    [Fact]
    public void MasterPlanDraft_PendingVoteAndUnchangedHand_ConfirmsCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = Guid.NewGuid(), VoteCount = 1 });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.True(turn.Model.PlayMasterPlanCommand.CanExecute(null));
    }

    [Fact]
    public void MasterPlanDraft_PendingVoteAndUnchangedHand_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = Guid.NewGuid(), VoteCount = 1 });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = turn.Model.PlayMasterPlanCommand.CanExecute(null);
        turn.Model.SelectedCard = turn.Model.Hand[0];

        Assert.False(turn.Model.PlaceCardCommand.CanExecute(null));
    }

    [Fact]
    public void MasterPlanDraft_UndoLast_ConfirmsHasMasterPlanDraft()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow lastCard = turn.Model.Hand[1];
        List<string?> changes = [];
        List<string?> modelChanges = [];
        lastCard.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Model.PropertyChanged += (_, args) => modelChanges.Add(args.PropertyName);

        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);

        Assert.True(turn.Model.HasMasterPlanDraft);
    }

    [Fact]
    public void MasterPlanDraft_UndoLast_MatchesMasterPlanPreview()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow lastCard = turn.Model.Hand[1];
        List<string?> changes = [];
        List<string?> modelChanges = [];
        lastCard.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Model.PropertyChanged += (_, args) => modelChanges.Add(args.PropertyName);

        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);

        Assert.Equal("12 → 15", turn.Model.MasterPlanPreview);
    }

    [Fact]
    public void MasterPlanDraft_UndoLast_MatchesMasterPlanSteps()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow lastCard = turn.Model.Hand[1];
        List<string?> changes = [];
        List<string?> modelChanges = [];
        lastCard.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Model.PropertyChanged += (_, args) => modelChanges.Add(args.PropertyName);

        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);
        MatchMasterPlanStep[] expected = [new(12, true), new(15, false)];

        Assert.Equal(expected, turn.Model.MasterPlanSteps);
    }

    [Fact]
    public void MasterPlanDraft_UndoLast_IncludesMasterPlanSteps()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow lastCard = turn.Model.Hand[1];
        List<string?> changes = [];
        List<string?> modelChanges = [];
        lastCard.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Model.PropertyChanged += (_, args) => modelChanges.Add(args.PropertyName);

        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);

        Assert.Contains(nameof(MatchViewModel.MasterPlanSteps), modelChanges);
    }

    [Fact]
    public void MasterPlanDraft_UndoLast_MatchesHand()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow lastCard = turn.Model.Hand[1];
        List<string?> changes = [];
        List<string?> modelChanges = [];
        lastCard.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Model.PropertyChanged += (_, args) => modelChanges.Add(args.PropertyName);

        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);
        _ = nameof(MatchViewModel.MasterPlanSteps);

        Assert.Equal(new int?[] { 1, null }, turn.Model.Hand.Select(card => card.PlanOrder));
    }

    [Fact]
    public void MasterPlanDraft_UndoLast_IncludesPlanOrder()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow lastCard = turn.Model.Hand[1];
        List<string?> changes = [];
        List<string?> modelChanges = [];
        lastCard.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Model.PropertyChanged += (_, args) => modelChanges.Add(args.PropertyName);

        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);
        _ = nameof(MatchViewModel.MasterPlanSteps);

        Assert.Contains(nameof(MatchCardRow.PlanOrder), changes);
    }

    [Fact]
    public void MasterPlanDraft_UndoLast_IncludesIsInMasterPlan()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow lastCard = turn.Model.Hand[1];
        List<string?> changes = [];
        List<string?> modelChanges = [];
        lastCard.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Model.PropertyChanged += (_, args) => modelChanges.Add(args.PropertyName);

        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);
        _ = nameof(MatchViewModel.MasterPlanSteps);
        _ = nameof(MatchCardRow.PlanOrder);

        Assert.Contains(nameof(MatchCardRow.IsInMasterPlan), changes);
    }

    [Fact]
    public void MasterPlanDraft_UndoLast_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow lastCard = turn.Model.Hand[1];
        List<string?> changes = [];
        List<string?> modelChanges = [];
        lastCard.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Model.PropertyChanged += (_, args) => modelChanges.Add(args.PropertyName);

        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);
        _ = nameof(MatchViewModel.MasterPlanSteps);
        _ = nameof(MatchCardRow.PlanOrder);
        _ = nameof(MatchCardRow.IsInMasterPlan);

        Assert.False(turn.Model.PlayMasterPlanCommand.CanExecute(null));
    }

    [Fact]
    public void MasterPlanDraft_UndoLast_RejectsHasMasterPlanDraft()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow lastCard = turn.Model.Hand[1];
        List<string?> changes = [];
        List<string?> modelChanges = [];
        lastCard.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Model.PropertyChanged += (_, args) => modelChanges.Add(args.PropertyName);

        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);
        _ = nameof(MatchViewModel.MasterPlanSteps);
        _ = nameof(MatchCardRow.PlanOrder);
        _ = nameof(MatchCardRow.IsInMasterPlan);
        _ = turn.Model.PlayMasterPlanCommand.CanExecute(null);
        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);

        Assert.False(turn.Model.HasMasterPlanDraft);
    }

    [Fact]
    public void MasterPlanDraft_UndoLast_LeavesEmptyMasterPlanSteps()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow lastCard = turn.Model.Hand[1];
        List<string?> changes = [];
        List<string?> modelChanges = [];
        lastCard.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Model.PropertyChanged += (_, args) => modelChanges.Add(args.PropertyName);

        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);
        _ = nameof(MatchViewModel.MasterPlanSteps);
        _ = nameof(MatchCardRow.PlanOrder);
        _ = nameof(MatchCardRow.IsInMasterPlan);
        _ = turn.Model.PlayMasterPlanCommand.CanExecute(null);
        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);

        Assert.Empty(turn.Model.MasterPlanSteps);
    }

    [Fact]
    public void MasterPlanDraft_UndoLast_ExcludesHand()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow lastCard = turn.Model.Hand[1];
        List<string?> changes = [];
        List<string?> modelChanges = [];
        lastCard.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Model.PropertyChanged += (_, args) => modelChanges.Add(args.PropertyName);

        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);
        _ = nameof(MatchViewModel.MasterPlanSteps);
        _ = nameof(MatchCardRow.PlanOrder);
        _ = nameof(MatchCardRow.IsInMasterPlan);
        _ = turn.Model.PlayMasterPlanCommand.CanExecute(null);
        turn.Model.RemoveMasterPlanModuleCommand.Execute(null);

        Assert.DoesNotContain(turn.Model.Hand, card => card.IsInMasterPlan);
    }

    [Fact]
    public void MasterPlanDraft_ChangedTower_LeavesUnsetSelectedPile()
    {
        TurnFixture turn = CreateTurnWithDraft();
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Board.Piles[1].TopCardNumber = 14;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Null(turn.Model.SelectedPile);
    }

    [Fact]
    public void MasterPlanDraft_ChangedTower_LeavesEmptyMasterPlanSteps()
    {
        TurnFixture turn = CreateTurnWithDraft();
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Board.Piles[1].TopCardNumber = 14;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Empty(turn.Model.MasterPlanSteps);
    }

    [Fact]
    public void MasterPlanDraft_ChangedTower_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Board.Piles[1].TopCardNumber = 14;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.False(turn.Model.PlayMasterPlanCommand.CanExecute(null));
    }

    [Fact]
    public void MasterPlanDraft_ChangedTower_RejectsAddMasterPlanModuleCommandCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchPileRow oldPile = turn.Model.Piles[1];
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Board.Piles[1].TopCardNumber = 14;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = turn.Model.PlayMasterPlanCommand.CanExecute(null);
        turn.Model.SelectedPile = oldPile;
        turn.Model.SelectedCard = turn.Model.Hand[0];

        Assert.False(turn.Model.AddMasterPlanModuleCommand.CanExecute(null));
    }

    [Fact]
    public void MasterPlanDraft_MissingModule_RejectsHasMasterPlanDraft()
    {
        TurnFixture turn = CreateTurnWithDraft();
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Hand.Cards.Remove(15);

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.False(turn.Model.HasMasterPlanDraft);
    }

    [Fact]
    public void MasterPlanDraft_MissingModule_ExcludesHand()
    {
        TurnFixture turn = CreateTurnWithDraft();
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Hand.Cards.Remove(15);

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.DoesNotContain(turn.Model.Hand, card => card.IsInMasterPlan);
    }

    [Fact]
    public void MasterPlanDraft_MissingModule_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Hand.Cards.Remove(15);

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.False(turn.Model.PlayMasterPlanCommand.CanExecute(null));
    }

    [Fact]
    public void MasterPlanDraft_MissingModule_RejectsRemoveMasterPlanModuleCommandCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Hand.Cards.Remove(15);

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = turn.Model.PlayMasterPlanCommand.CanExecute(null);

        Assert.False(turn.Model.RemoveMasterPlanModuleCommand.CanExecute(null));
    }

    [Fact]
    public void MasterPlanDraft_MissingModule_RejectsAddMasterPlanModuleCommandCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();
        MatchCardRow oldCard = turn.Model.Hand[0];
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Hand.Cards.Remove(15);

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = turn.Model.PlayMasterPlanCommand.CanExecute(null);
        _ = turn.Model.RemoveMasterPlanModuleCommand.CanExecute(null);
        turn.Model.SelectedCard = oldCard;

        Assert.False(turn.Model.AddMasterPlanModuleCommand.CanExecute(null));
    }

    [Fact]
    public void MasterPlanDraft_NoPlansRemaining_MatchesMasterPlanCount()
    {
        TurnFixture turn = CreateTurnWithDraft();
        List<string?> changes = [];
        turn.Model.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Hand.MasterPlans = 0;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Equal(0, turn.Model.MasterPlanCount);
    }

    [Fact]
    public void MasterPlanDraft_NoPlansRemaining_IncludesMasterPlanCount()
    {
        TurnFixture turn = CreateTurnWithDraft();
        List<string?> changes = [];
        turn.Model.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Hand.MasterPlans = 0;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Contains(nameof(MatchViewModel.MasterPlanCount), changes);
    }

    [Fact]
    public void MasterPlanDraft_NoPlansRemaining_LeavesEmptyMasterPlanSteps()
    {
        TurnFixture turn = CreateTurnWithDraft();
        List<string?> changes = [];
        turn.Model.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Hand.MasterPlans = 0;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = nameof(MatchViewModel.MasterPlanCount);

        Assert.Empty(turn.Model.MasterPlanSteps);
    }

    [Fact]
    public void MasterPlanDraft_NoPlansRemaining_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();
        List<string?> changes = [];
        turn.Model.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        turn.Hand.MasterPlans = 0;

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = nameof(MatchViewModel.MasterPlanCount);

        Assert.False(turn.Model.PlayMasterPlanCommand.CanExecute(null));
    }

    [Fact]
    public void MasterPlanDraft_ExpiredTurn_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();
        turn.Clock.MoveBy(TimeSpan.FromSeconds(20));

        Assert.False(turn.Model.PlayMasterPlanCommand.CanExecute(null));
    }

    [Fact]
    public void MasterPlanDraft_ExpiredTurn_RejectsRemoveMasterPlanModuleCommandCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();
        turn.Clock.MoveBy(TimeSpan.FromSeconds(20));

        _ = turn.Model.PlayMasterPlanCommand.CanExecute(null);
        turn.Board.ServerTimeUtc = turn.Board.TurnDeadlineUtc;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.False(turn.Model.RemoveMasterPlanModuleCommand.CanExecute(null));
    }

    [Fact]
    public void MasterPlanDraft_ExpiredTurn_RejectsPlayMasterPlanCommandCanExecute()
    {
        TurnFixture turn = CreateTurnWithDraft();
        turn.Clock.MoveBy(TimeSpan.FromSeconds(20));

        _ = turn.Model.PlayMasterPlanCommand.CanExecute(null);
        turn.Board.ServerTimeUtc = turn.Board.TurnDeadlineUtc;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        _ = turn.Model.RemoveMasterPlanModuleCommand.CanExecute(null);

        Assert.False(turn.Model.PlayMasterPlanCommand.CanExecute(null));
    }

    private static TurnFixture CreateTurnWithDraft()
    {
        TurnFixture turn = CreateTurn();
        turn.Hand.MasterPlans = 1;
        turn.Hand.Cards.Add(22);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        turn.Model.SelectedPile = turn.Model.Piles[1];

        foreach (MatchCardRow card in turn.Model.Hand)
        {
            turn.Model.SelectedCard = card;
            if (!turn.Model.AddMasterPlanModuleCommand.CanExecute(null))
            {
                throw new InvalidOperationException("A module could not be added to the draft fixture.");
            }

            turn.Model.AddMasterPlanModuleCommand.Execute(null);
        }

        if (!turn.Model.PlayMasterPlanCommand.CanExecute(null))
        {
            throw new InvalidOperationException("The draft fixture is not ready to play.");
        }


        return turn;
    }

    [Fact]
    public void VoteCommand_OpenBallot_LeavesUnsetVoteCommand()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = "Carla" });
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Null(turn.Model.Players[0].VoteCommand);
    }

    [Fact]
    public void VoteCommand_OpenBallot_ConfirmsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = "Carla" });
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.True(TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null));
    }

    [Fact]
    public void VoteCommand_OpenBallot_LeavesUnsetPlayersVoteCommand()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = "Carla" });
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null);

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        Guid target = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary
        {
            BallotId = turn.Board.Revision,
            TargetPlayerId = target,
            VoteCount = 1
        });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Null(turn.Model.Players[1].VoteCommand);
    }

    [Fact]
    public void VoteCommand_OpenBallot_ConfirmsRequireCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = "Carla" });
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null);

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        Guid target = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary
        {
            BallotId = turn.Board.Revision,
            TargetPlayerId = target,
            VoteCount = 1
        });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.True(TestValue.Require(turn.Model.Players[2].VoteCommand).CanExecute(null));
    }

    [Fact]
    public void VoteCommand_OpenBallot_HasOneExpulsionPrompts()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = "Carla" });
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null);

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        Guid target = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary
        {
            BallotId = turn.Board.Revision,
            TargetPlayerId = target,
            VoteCount = 1
        });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[2].VoteCommand).CanExecute(null);
        MatchExpulsionPrompt prompt = Assert.Single(turn.Model.ExpulsionPrompts);
    }

    [Fact]
    public void VoteCommand_OpenBallot_ConfirmsAcceptCommandCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = "Carla" });
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null);

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        Guid target = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary
        {
            BallotId = turn.Board.Revision,
            TargetPlayerId = target,
            VoteCount = 1
        });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[2].VoteCommand).CanExecute(null);
        MatchExpulsionPrompt prompt = turn.Model.ExpulsionPrompts.First();

        Assert.True(prompt.AcceptCommand.CanExecute(null));
    }

    [Fact]
    public void VoteCommand_OpenBallot_ConfirmsRejectCommandCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = "Carla" });
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null);

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        Guid target = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary
        {
            BallotId = turn.Board.Revision,
            TargetPlayerId = target,
            VoteCount = 1
        });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[2].VoteCommand).CanExecute(null);
        MatchExpulsionPrompt prompt = turn.Model.ExpulsionPrompts.First();
        _ = prompt.AcceptCommand.CanExecute(null);

        Assert.True(prompt.RejectCommand.CanExecute(null));
    }

    [Fact]
    public void VoteCommand_OpenBallot_HasOneModelExpulsionPrompts()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = "Carla" });
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null);

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        Guid target = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary
        {
            BallotId = turn.Board.Revision,
            TargetPlayerId = target,
            VoteCount = 1
        });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[2].VoteCommand).CanExecute(null);
        MatchExpulsionPrompt prompt = turn.Model.ExpulsionPrompts.First();
        _ = prompt.AcceptCommand.CanExecute(null);
        _ = prompt.RejectCommand.CanExecute(null);

        turn.Hand.VotedExpulsionTargetIds.Add(target);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        prompt = Assert.Single(turn.Model.ExpulsionPrompts);
    }

    [Fact]
    public void VoteCommand_OpenBallot_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = "Carla" });
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null);

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        Guid target = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary
        {
            BallotId = turn.Board.Revision,
            TargetPlayerId = target,
            VoteCount = 1
        });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[2].VoteCommand).CanExecute(null);
        MatchExpulsionPrompt prompt = turn.Model.ExpulsionPrompts.First();
        _ = prompt.AcceptCommand.CanExecute(null);
        _ = prompt.RejectCommand.CanExecute(null);

        turn.Hand.VotedExpulsionTargetIds.Add(target);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        prompt = turn.Model.ExpulsionPrompts.First();

        Assert.False(prompt.AcceptCommand.CanExecute(null));
    }

    [Fact]
    public void VoteCommand_OpenBallot_RejectsRejectCommandCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = "Carla" });
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null);

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        Guid target = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary
        {
            BallotId = turn.Board.Revision,
            TargetPlayerId = target,
            VoteCount = 1
        });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[2].VoteCommand).CanExecute(null);
        MatchExpulsionPrompt prompt = turn.Model.ExpulsionPrompts.First();
        _ = prompt.AcceptCommand.CanExecute(null);
        _ = prompt.RejectCommand.CanExecute(null);

        turn.Hand.VotedExpulsionTargetIds.Add(target);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        prompt = turn.Model.ExpulsionPrompts.First();
        _ = prompt.AcceptCommand.CanExecute(null);

        Assert.False(prompt.RejectCommand.CanExecute(null));
    }

    [Fact]
    public void VoteCommand_OpenBallot_ConfirmsCanHide()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = "Carla" });
        turn.Board.CurrentTurnPlayerId = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null);

        turn.Board.Revision++;
        turn.Hand.Revision = turn.Board.Revision;
        Guid target = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary
        {
            BallotId = turn.Board.Revision,
            TargetPlayerId = target,
            VoteCount = 1
        });
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[2].VoteCommand).CanExecute(null);
        MatchExpulsionPrompt prompt = turn.Model.ExpulsionPrompts.First();
        _ = prompt.AcceptCommand.CanExecute(null);
        _ = prompt.RejectCommand.CanExecute(null);

        turn.Hand.VotedExpulsionTargetIds.Add(target);
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        prompt = turn.Model.ExpulsionPrompts.First();
        _ = prompt.AcceptCommand.CanExecute(null);
        _ = prompt.RejectCommand.CanExecute(null);

        Assert.True(prompt.CanHide);
    }

    [Fact]
    public void VoteCommand_LegacyBallot_LeavesExpulsionPromptsEmpty()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid() });
        turn.Board.ExpulsionVotesRequired = 2;
        Guid target = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = target, VoteCount = 1 });

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.Empty(turn.Model.ExpulsionPrompts);
    }

    [Fact]
    public void VoteCommand_LegacyBallot_ConfirmsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid() });
        turn.Board.ExpulsionVotesRequired = 2;
        Guid target = turn.Board.Players[1].PlayerId;
        turn.Board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = target, VoteCount = 1 });

        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.True(TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null));
    }

    [Fact]
    public void VoteCommand_AtTurnDeadline_ConfirmsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid() });
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);

        Assert.True(TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null));
    }

    [Fact]
    public void VoteCommand_AtTurnDeadline_RejectsCanExecute()
    {
        TurnFixture turn = CreateTurn();
        turn.Board.Players.Add(new MatchBoardPlayer { PlayerId = Guid.NewGuid() });
        turn.Board.ExpulsionVotesRequired = 2;
        turn.Model.ApplyBoardAndHand(turn.Board, turn.Hand);
        _ = TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null);

        turn.Clock.MoveBy(TimeSpan.FromSeconds(20));

        Assert.False(TestValue.Require(turn.Model.Players[1].VoteCommand).CanExecute(null));
    }

    private static TurnFixture CreateTurn()
    {
        ManualClock clock = new();
        PlayerSession session = new(clock);
        Guid player = Guid.NewGuid();
        session.SetSession(new UserSession
        {
            PlayerId = player,
            Username = "Ana",
            Token = "test-token",
            ExpiresAt = clock.GetUtcNow().UtcDateTime.AddHours(1),
            IsGuest = true
        });
        Guid matchId = Guid.NewGuid();
        MatchViewModel model = new(new TestText(), session, clock);
        model.Activate(matchId, "ABC234");
        MatchObservation board = new()
        {
            MatchId = matchId,
            Revision = 5,
            CurrentTurnPlayerId = player,
            ServerTimeUtc = ServerTime,
            TurnDeadlineUtc = ServerTime.AddSeconds(20),
            Players = { new MatchBoardPlayer { PlayerId = player },
                new MatchBoardPlayer { PlayerId = Guid.NewGuid() } },
            Piles =
            {
                new MatchBoardPile { Position = 1, TopCardNumber = 80 },
                new MatchBoardPile { Position = 2, TopCardNumber = 12 },
                new MatchBoardPile { Position = 3 }
            }
        };
        MatchPrivateHand hand = new() { MatchId = matchId, PlayerId = player, Revision = 5, Cards = { 15 } };

        return new TurnFixture
        {
            Model = model,
            Board = board,
            Hand = hand,
            Clock = clock
        };
    }

    private sealed class TurnFixture
    {
        public required MatchViewModel Model { get; init; }
        public required MatchObservation Board { get; init; }
        public required MatchPrivateHand Hand { get; init; }
        public required ManualClock Clock { get; init; }
    }

    private sealed class TestText : ITextLocalizer
    {
        public string Get(string key)
        {
            return key == "Match.Turn.Seconds" ? "{0}" : key;
        }
    }

    private sealed class ManualClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override DateTimeOffset GetUtcNow()
        {
            return ServerTime.AddHours(1);
        }

        public override long GetTimestamp()
        {
            return _ticks;
        }

        public void MoveBy(TimeSpan elapsed)
        {
            _ticks += elapsed.Ticks;
        }
    }
}
