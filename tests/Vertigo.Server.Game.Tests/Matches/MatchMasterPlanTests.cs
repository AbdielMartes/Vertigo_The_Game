using System.Collections.ObjectModel;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchMasterPlanTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private static readonly ReadOnlyCollection<int> PlannedModules =
        Array.AsReadOnly<int>([42, 48]);

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesApplied()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        MatchPlacementResult applied = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);

        Assert.Equal(MatchPlacementResult.Applied, applied);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesRepeated()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchPlacementResult repeated = match.TryUseMasterPlan(playerId, plan, Now);

        Assert.Equal(MatchPlacementResult.StaleRevision, repeated);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesRevision()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Revision + 1, after.Revision);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesCurrentTurnPlayerId()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(match.Creation.PlayerIds[0], after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesTopCardNumber()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(48, after.Piles[0].TopCardNumber);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesCardCount()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(3, after.Piles[0].CardCount);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesFloorsBuilt()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(3, after.Players.Single(player => player.PlayerId == playerId).FloorsBuilt);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesMasterPlans()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.ToBoard();
        MatchPrivateHand hand = TestValue.Require(match.ToPrivateHand(playerId));

        Assert.Equal(0, hand.MasterPlans);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesCards()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.ToBoard();
        MatchPrivateHand hand = TestValue.Require(match.ToPrivateHand(playerId));

        Assert.Equal(new[] { 43, 44, 45, 46, 47, 49, 50 }, hand.Cards);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesRecentMoves()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(playerId));

        Assert.Equal(4, after.RecentMoves.Count);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesActionKindRecentMoves()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(playerId));

        Assert.Equal(new[] { MatchBoardActionKind.Placement, MatchBoardActionKind.Dismantle,
            MatchBoardActionKind.Placement, MatchBoardActionKind.MasterPlan },
            after.RecentMoves.Select(entry => entry.ActionKind));
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesMoveRevision()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchBoardMove move = after.RecentMoves[^1];

        Assert.Equal(after.Revision, move.Revision);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesPlayerId()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchBoardMove move = after.RecentMoves[^1];

        Assert.Equal(playerId, move.PlayerId);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesPreviousTop()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchBoardMove move = after.RecentMoves[^1];

        Assert.Equal(36, move.PreviousTop);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesCardNumbers()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchBoardMove move = after.RecentMoves[^1];

        Assert.Equal(new[] { 42, 48 }, move.CardNumbers);
    }

    [Fact]
    public void TryUseMasterPlan_ValidChain_MatchesRecentMovesCardNumbers()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchMasterPlan plan = new(PlannedModules, 1, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchBoardMove move = after.RecentMoves[^1];

        move.CardNumbers.Clear();
        after.RecentMoves.Clear();

        Assert.Equal(new[] { 42, 48 }, match.ToBoard().RecentMoves[^1].CardNumbers);
    }

    [Theory]
    [InlineData(new[] { 42, 45, 44 }, 1, MatchPlacementResult.InvalidMasterPlanChain)]
    [InlineData(new[] { 42, 45, 42 }, 1, MatchPlacementResult.InvalidMasterPlanChain)]
    [InlineData(new[] { 42 }, 1, MatchPlacementResult.InvalidMasterPlanChain)]
    [InlineData(new[] { 42, 51 }, 1, MatchPlacementResult.CardNotOwned)]
    [InlineData(new[] { 42, 48 }, 5, MatchPlacementResult.InvalidPile)]
    public void TryUseMasterPlan_InvalidRequest_MatchesResult(
        int[] modules, int pile, MatchPlacementResult expected)
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchMasterPlan plan = new(modules, pile, before.Revision);

        MatchPlacementResult result = match.TryUseMasterPlan(playerId, plan, Now);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(new[] { 42, 45, 44 }, 1)]
    [InlineData(new[] { 42, 45, 42 }, 1)]
    [InlineData(new[] { 42 }, 1)]
    [InlineData(new[] { 42, 51 }, 1)]
    [InlineData(new[] { 42, 48 }, 5)]
    public void TryUseMasterPlan_InvalidRequest_MatchesRevision(
        int[] modules, int pile)
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchMasterPlan plan = new(modules, pile, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Revision, after.Revision);
    }

    [Theory]
    [InlineData(new[] { 42, 45, 44 }, 1)]
    [InlineData(new[] { 42, 45, 42 }, 1)]
    [InlineData(new[] { 42 }, 1)]
    [InlineData(new[] { 42, 51 }, 1)]
    [InlineData(new[] { 42, 48 }, 5)]
    public void TryUseMasterPlan_InvalidRequest_MatchesCurrentTurnPlayerId(
        int[] modules, int pile)
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchMasterPlan plan = new(modules, pile, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
    }

    [Theory]
    [InlineData(new[] { 42, 45, 44 }, 1)]
    [InlineData(new[] { 42, 45, 42 }, 1)]
    [InlineData(new[] { 42 }, 1)]
    [InlineData(new[] { 42, 51 }, 1)]
    [InlineData(new[] { 42, 48 }, 5)]
    public void TryUseMasterPlan_InvalidRequest_MatchesCardCount(
        int[] modules, int pile)
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchMasterPlan plan = new(modules, pile, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Piles[0].CardCount, after.Piles[0].CardCount);
    }

    [Theory]
    [InlineData(new[] { 42, 45, 44 }, 1)]
    [InlineData(new[] { 42, 45, 42 }, 1)]
    [InlineData(new[] { 42 }, 1)]
    [InlineData(new[] { 42, 51 }, 1)]
    [InlineData(new[] { 42, 48 }, 5)]
    public void TryUseMasterPlan_InvalidRequest_MatchesTopCardNumber(
        int[] modules, int pile)
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchMasterPlan plan = new(modules, pile, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Piles[0].TopCardNumber, after.Piles[0].TopCardNumber);
    }

    [Theory]
    [InlineData(new[] { 42, 45, 44 }, 1)]
    [InlineData(new[] { 42, 45, 42 }, 1)]
    [InlineData(new[] { 42 }, 1)]
    [InlineData(new[] { 42, 51 }, 1)]
    [InlineData(new[] { 42, 48 }, 5)]
    public void TryUseMasterPlan_InvalidRequest_MatchesRecentMoves(
        int[] modules, int pile)
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchMasterPlan plan = new(modules, pile, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.RecentMoves.Select(move => move.Revision), after.RecentMoves.Select(move => move.Revision));
    }

    [Theory]
    [InlineData(new[] { 42, 45, 44 }, 1)]
    [InlineData(new[] { 42, 45, 42 }, 1)]
    [InlineData(new[] { 42 }, 1)]
    [InlineData(new[] { 42, 51 }, 1)]
    [InlineData(new[] { 42, 48 }, 5)]
    public void TryUseMasterPlan_InvalidRequest_MatchesCards(
        int[] modules, int pile)
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(match.ToPrivateHand(playerId));
        MatchMasterPlan plan = new(modules, pile, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.ToBoard();
        MatchPrivateHand afterHand = TestValue.Require(match.ToPrivateHand(playerId));

        Assert.Equal(hand.Cards, afterHand.Cards);
    }

    [Theory]
    [InlineData(new[] { 42, 45, 44 }, 1)]
    [InlineData(new[] { 42, 45, 42 }, 1)]
    [InlineData(new[] { 42 }, 1)]
    [InlineData(new[] { 42, 51 }, 1)]
    [InlineData(new[] { 42, 48 }, 5)]
    public void TryUseMasterPlan_InvalidRequest_MatchesMasterPlans(
        int[] modules, int pile)
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(playerId));
        MatchMasterPlan plan = new(modules, pile, before.Revision);

        _ = match.TryUseMasterPlan(playerId, plan, Now);
        _ = match.ToBoard();
        MatchPrivateHand afterHand = TestValue.Require(match.ToPrivateHand(playerId));

        Assert.Equal(1, afterHand.MasterPlans);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_MatchesResult()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        MatchPlacementResult result = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);

        Assert.Equal(MatchPlacementResult.Applied, result);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_MatchesRoundNumber()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        _ = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(2, after.RoundNumber);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_MatchesRevision()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        _ = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Revision + 1, after.Revision);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_MatchesCurrentTurnPlayerId()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        _ = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(match.Creation.PlayerIds[0], after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_HasOneRoundSummaries()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        _ = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);
        MatchObservation after = match.ToBoard();
        MatchRoundSummary summary = Assert.Single(after.RoundSummaries);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_MatchesClosedByPlayerId()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        _ = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);
        MatchObservation after = match.ToBoard();
        MatchRoundSummary summary = after.RoundSummaries.First();

        Assert.Equal(playerId, summary.ClosedByPlayerId);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_MatchesFloorsBuilt()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        _ = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);
        MatchObservation after = match.ToBoard();
        MatchRoundSummary summary = after.RoundSummaries.First();
        MatchRoundPlayerScore score = summary.Players.Single(entry => entry.PlayerId == playerId);

        Assert.Equal(3, score.FloorsBuilt);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_MatchesBonusFloors()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        _ = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);
        MatchObservation after = match.ToBoard();
        MatchRoundSummary summary = after.RoundSummaries.First();
        MatchRoundPlayerScore score = summary.Players.Single(entry => entry.PlayerId == playerId);

        Assert.Equal(10, score.BonusFloors);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_MatchesTotalFloors()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        _ = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);
        MatchObservation after = match.ToBoard();
        MatchRoundSummary summary = after.RoundSummaries.First();
        MatchRoundPlayerScore score = summary.Players.Single(entry => entry.PlayerId == playerId);

        Assert.Equal(13, score.TotalFloors);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_MatchesCardNumbers()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        _ = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);
        MatchObservation after = match.ToBoard();
        MatchRoundSummary summary = after.RoundSummaries.First();
        _ = summary.Players.Single(entry => entry.PlayerId == playerId);

        Assert.Equal(modules, after.RecentMoves[^1].CardNumbers);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_MatchesMasterPlans()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        _ = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);
        MatchObservation after = match.ToBoard();
        MatchRoundSummary summary = after.RoundSummaries.First();
        _ = summary.Players.Single(entry => entry.PlayerId == playerId);

        Assert.Equal(0, TestValue.Require(match.ToPrivateHand(playerId)).MasterPlans);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyHand_MatchesCards()
    {
        MatchRecord match = CreateMatchWithEarnedPlan();
        MatchObservation before = match.ToBoard();
        Guid playerId = before.CurrentTurnPlayerId;
        int[] modules = Enumerable.Range(42, 9).ToArray();

        _ = match.TryUseMasterPlan(
            playerId, new MatchMasterPlan(modules, 1, before.Revision), Now);
        MatchObservation after = match.ToBoard();
        MatchRoundSummary summary = after.RoundSummaries.First();
        _ = summary.Players.Single(entry => entry.PlayerId == playerId);
        _ = TestValue.Require(match.ToPrivateHand(playerId)).MasterPlans;

        Assert.Equal(10, TestValue.Require(match.ToPrivateHand(playerId)).Cards.Count);
    }

    [Fact]
    public void TryUseMasterPlan_ClosesRoundWhileOpenerIsInGrace_MatchesResult()
    {
        MatchRecord match = CreateMatchWithEarnedPlan(skipOtherPlayer: true);
        MatchObservation before = match.ToBoard();
        DateTimeOffset playedAt = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1);

        MatchPlacementResult result = match.TryUseMasterPlan(before.CurrentTurnPlayerId,
            new MatchMasterPlan(Enumerable.Range(42, 9).ToArray(), 1, before.Revision), playedAt);

        Assert.Equal(MatchPlacementResult.Applied, result);
    }

    [Fact]
    public void TryUseMasterPlan_ClosesRoundWhileOpenerIsInGrace_MatchesRoundNumber()
    {
        MatchRecord match = CreateMatchWithEarnedPlan(skipOtherPlayer: true);
        MatchObservation before = match.ToBoard();
        DateTimeOffset playedAt = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1);

        _ = match.TryUseMasterPlan(before.CurrentTurnPlayerId,
            new MatchMasterPlan(Enumerable.Range(42, 9).ToArray(), 1, before.Revision), playedAt);
        MatchObservation after = match.ToBoard();

        Assert.Equal(2, after.RoundNumber);
    }

    [Fact]
    public void TryUseMasterPlan_ClosesRoundWhileOpenerIsInGrace_MatchesCurrentTurnPlayerId()
    {
        MatchRecord match = CreateMatchWithEarnedPlan(skipOtherPlayer: true);
        MatchObservation before = match.ToBoard();
        Guid skippedPlayer = match.Creation.PlayerIds[0];
        DateTimeOffset playedAt = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1);

        _ = match.TryUseMasterPlan(before.CurrentTurnPlayerId,
            new MatchMasterPlan(Enumerable.Range(42, 9).ToArray(), 1, before.Revision), playedAt);
        MatchObservation after = match.ToBoard();

        Assert.Equal(skippedPlayer, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryUseMasterPlan_ClosesRoundWhileOpenerIsInGrace_MatchesTurnDeadlineUtc()
    {
        MatchRecord match = CreateMatchWithEarnedPlan(skipOtherPlayer: true);
        MatchObservation before = match.ToBoard();
        DateTimeOffset playedAt = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1);

        _ = match.TryUseMasterPlan(before.CurrentTurnPlayerId,
            new MatchMasterPlan(Enumerable.Range(42, 9).ToArray(), 1, before.Revision), playedAt);
        MatchObservation after = match.ToBoard();

        Assert.Equal(playedAt.AddSeconds(45), after.TurnDeadlineUtc);
    }

    [Fact]
    public void TryUseMasterPlan_ClosesRoundWhileOpenerIsInGrace_MatchesPresenceDeadlinesUtc()
    {
        MatchRecord match = CreateMatchWithEarnedPlan(skipOtherPlayer: true);
        MatchObservation before = match.ToBoard();
        Guid skippedPlayer = match.Creation.PlayerIds[0];
        DateTimeOffset playedAt = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1);

        _ = match.TryUseMasterPlan(before.CurrentTurnPlayerId,
            new MatchMasterPlan(Enumerable.Range(42, 9).ToArray(), 1, before.Revision), playedAt);
        MatchObservation after = match.ToBoard();

        Assert.Equal(after.TurnDeadlineUtc, after.PresenceDeadlinesUtc[skippedPlayer]);
    }

    [Fact]
    public void TryUseMasterPlan_ClosesRoundWhileOpenerIsInGrace_MatchesTryExpireTurn()
    {
        MatchRecord match = CreateMatchWithEarnedPlan(skipOtherPlayer: true);
        MatchObservation before = match.ToBoard();
        Guid skippedPlayer = match.Creation.PlayerIds[0];
        DateTimeOffset playedAt = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1);

        _ = match.TryUseMasterPlan(before.CurrentTurnPlayerId,
            new MatchMasterPlan(Enumerable.Range(42, 9).ToArray(), 1, before.Revision), playedAt);
        MatchObservation after = match.ToBoard();

        Assert.Equal(skippedPlayer, match.TryExpireTurn(TestValue.Require(after.TurnDeadlineUtc)));
    }

    private static MatchRecord CreateMatchWithEarnedPlan(bool skipOtherPlayer = false)
    {
        Guid[] players = { Guid.NewGuid(), Guid.NewGuid() };
        MatchCreation session = new()
        {
            MatchId = Guid.NewGuid(),
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            InitialHostPlayerId = players[0],
            PlayerIds = players,
            CreatedAtUtc = Now.UtcDateTime
        };
        int[] modules = { 4, 91, 20, 21, 22, 23, 24, 25, 26, 27,
            3, 42, 43, 44, 45, 46, 47, 48, 49, 50, 1, 36, 90, 100 };
        MatchRecord match = new(session, Now, (_ => new MatchDeck(modules), _ => 1, true));

        MatchObservation before = match.ToBoard();
        MatchMasterPlan unavailable = new(PlannedModules, 1, before.Revision);
        if (match.TryUseMasterPlan(players[1], unavailable, Now) != MatchPlacementResult.MasterPlanRequired)
        {
            throw new InvalidOperationException("The fixture could not prepare an earned master plan.");
        }
        Place(match, 3, 1);
        Place(match, 4, 1);
        MatchObservation towerReady = match.ToBoard();
        if (match.TryDismantle(
            players[1], new MatchDismantle(1, towerReady.Revision), Now) != MatchDismantleResult.Applied)
        {
            throw new InvalidOperationException("The fixture could not prepare an earned master plan.");
        }
        if (skipOtherPlayer)
        {
            DateTimeOffset deadline = TestValue.Require(match.ToBoard().TurnDeadlineUtc);
            if (match.TryExpireTurn(deadline) != players[0])
        {
            throw new InvalidOperationException("The fixture could not prepare an earned master plan.");
        }
        }
        else
        {
            Place(match, 91, 2);
        }

        return match;
    }

    private static void Place(MatchRecord match, int module, int position)
    {
        MatchObservation board = match.ToBoard();
        MatchPlacement placement = new(module, position, board.Revision);

        if (match.TryPlace(board.CurrentTurnPlayerId, placement, Now) != MatchPlacementResult.Applied)
        {
            throw new InvalidOperationException("The placement step could not prepare the match.");
        }
    }
}
