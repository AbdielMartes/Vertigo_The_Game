using System.Reflection;
using System.Text.Json;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Server.Game.Matches.Recovery;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchSpecialActionsTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private static readonly Guid[] Players = [new(1, 0, 0, new byte[8]), new(2, 0, 0, new byte[8])];

    [Fact]
    public void TryRecycle_BlockedModule_MatchesResult()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        MatchPlacementResult result = Recycle(match, Players[0], 30);
        _ = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));

        Assert.Equal(MatchPlacementResult.Applied, result);
    }

    [Fact]
    public void TryRecycle_BlockedModule_MatchesCards()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));

        Assert.Equal(TestValue.Require(before.Hand).Cards.Count, TestValue.Require(after.Hand).Cards.Count);
    }

    [Fact]
    public void TryRecycle_BlockedModule_PeerDeltaReportsOutcome()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));

        Assert.DoesNotContain(30, TestValue.Require(after.Hand).Cards);
    }

    [Fact]
    public void TryRecycle_BlockedModule_ConfirmedHandReportsOutcome()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        MatchPrivateHand confirmedHand = TestValue.Require(after.Hand);

        Assert.Contains(11, confirmedHand.Cards);
    }

    [Fact]
    public void TryRecycle_BlockedModule_MatchesRecyclesRemaining()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        MatchPrivateHand confirmedHand = TestValue.Require(after.Hand);

        Assert.Equal(1, confirmedHand.RecyclesRemaining);
    }

    [Fact]
    public void TryRecycle_BlockedModule_MatchesRequireRecyclesRemaining()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        MatchSyncUpdate peerDelta = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        _ = TestValue.Require(after.Hand);

        Assert.Equal(2, TestValue.Require(peerDelta.Hand).RecyclesRemaining);
    }

    [Fact]
    public void TryRecycle_BlockedModule_MatchesRequireCards()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        MatchSyncUpdate peerDelta = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        _ = TestValue.Require(after.Hand);

        Assert.Equal(TestValue.Require(peer.Hand).Cards, TestValue.Require(peerDelta.Hand).Cards);
    }

    [Fact]
    public void TryRecycle_BlockedModule_MatchesRemainingDeckModules()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        _ = TestValue.Require(after.Hand);

        Assert.Equal(2, after.RemainingDeckModules);
    }

    [Fact]
    public void TryRecycle_BlockedModule_MatchesCurrentTurnPlayerId()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        _ = TestValue.Require(after.Hand);

        Assert.Equal(Players[1], TestValue.Require(after.Turn).CurrentTurnPlayerId);
    }

    [Fact]
    public void TryRecycle_BlockedModule_HasOneRequire()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        _ = TestValue.Require(after.Hand);
        MatchBoardMove move = Assert.Single(TestValue.Require(after.RecentMoves));
    }

    [Fact]
    public void TryRecycle_BlockedModule_MatchesActionKind()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        _ = TestValue.Require(after.Hand);
        MatchBoardMove move = TestValue.Require(after.RecentMoves).First();

        Assert.Equal(MatchBoardActionKind.Recycled, move.ActionKind);
    }

    [Fact]
    public void TryRecycle_BlockedModule_LeavesEmptyCardNumbers()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        _ = TestValue.Require(after.Hand);
        MatchBoardMove move = TestValue.Require(after.RecentMoves).First();

        Assert.Empty(move.CardNumbers);
    }

    [Fact]
    public void TryRecycle_BlockedModule_LeavesUnsetPreviousTop()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        _ = TestValue.Require(after.Hand);
        MatchBoardMove move = TestValue.Require(after.RecentMoves).First();

        Assert.Null(move.PreviousTop);
    }

    [Fact]
    public void TryRecycle_BlockedModule_MatchesPilePosition()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        _ = TestValue.Require(after.Hand);
        MatchBoardMove move = TestValue.Require(after.RecentMoves).First();

        Assert.Equal(0, move.PilePosition);
    }

    [Fact]
    public void TryRecycle_BlockedModule_ExcludesRequire()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        _ = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));
        _ = TestValue.Require(after.Hand);
        _ = TestValue.Require(after.RecentMoves).First();

        Assert.DoesNotContain(TestValue.Require(Read(match, Players[0]).Players), player => player.FloorsBuilt != 0);
    }

    [Theory]
    [InlineData(1, MatchPlacementResult.CardNotOwned)]
    [InlineData(2, MatchPlacementResult.RecycleModuleNotBlocked)]
    [InlineData(60, MatchPlacementResult.CardNotOwned)]
    [InlineData(101, MatchPlacementResult.CardNotOwned)]
    public void TryRecycle_InvalidModule_MatchesResult(int module, MatchPlacementResult expected)
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12]);
        _ = Read(match, Players[0]);

        MatchPlacementResult result = Recycle(match, Players[0], module);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(60)]
    [InlineData(101)]
    public void TryRecycle_InvalidModule_MatchesSerialize(int module)
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12]);
        MatchSyncUpdate before = Read(match, Players[0]);

        _ = Recycle(match, Players[0], module);

        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(Read(match, Players[0])));
    }

    [Fact]
    public void TryRecycle_ThirdUseAndStaleRevision_MatchesRecycle()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11, 12, 13, 14, 15]);

        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[0], 30));
    }

    [Fact]
    public void TryRecycle_ThirdUseAndStaleRevision_MatchesTryRecycle()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11, 12, 13, 14, 15]);
        long originalRevision = match.BoardRevision;
        _ = Recycle(match, Players[0], 30);

        Assert.Equal(MatchPlacementResult.StaleRevision,
            match.TryRecycle(Players[0], new MatchRecycle(30, originalRevision), Now));
    }

    [Fact]
    public void TryRecycle_ThirdUseAndStaleRevision_MatchesMatchRecycle()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11, 12, 13, 14, 15]);
        long originalRevision = match.BoardRevision;
        _ = Recycle(match, Players[0], 30);
        _ = match.TryRecycle(Players[0], new MatchRecycle(30, originalRevision), Now);

        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[1], 60));
    }

    [Fact]
    public void TryRecycle_ThirdUseAndStaleRevision_MatchesPlayersRecycle()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11, 12, 13, 14, 15]);
        long originalRevision = match.BoardRevision;
        _ = Recycle(match, Players[0], 30);
        _ = match.TryRecycle(Players[0], new MatchRecycle(30, originalRevision), Now);
        _ = Recycle(match, Players[1], 60);

        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[0], 31));
    }

    [Fact]
    public void TryRecycle_ThirdUseAndStaleRevision_MatchesRecycleApplied()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11, 12, 13, 14, 15]);
        long originalRevision = match.BoardRevision;
        _ = Recycle(match, Players[0], 30);
        _ = match.TryRecycle(Players[0], new MatchRecycle(30, originalRevision), Now);
        _ = Recycle(match, Players[1], 60);
        _ = Recycle(match, Players[0], 31);

        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[1], 61));
    }

    [Fact]
    public void TryRecycle_ThirdUseAndStaleRevision_MatchesResult()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11, 12, 13, 14, 15]);
        long originalRevision = match.BoardRevision;
        _ = Recycle(match, Players[0], 30);
        _ = match.TryRecycle(Players[0], new MatchRecycle(30, originalRevision), Now);
        _ = Recycle(match, Players[1], 60);
        _ = Recycle(match, Players[0], 31);
        _ = Recycle(match, Players[1], 61);

        MatchPlacementResult result = Recycle(match, Players[0], 32);

        Assert.Equal(MatchPlacementResult.RecycleLimitReached, result);
    }

    [Fact]
    public void TryRecycle_ThirdUseAndStaleRevision_MatchesRemainingDeckCount()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11, 12, 13, 14, 15]);
        long originalRevision = match.BoardRevision;
        _ = Recycle(match, Players[0], 30);
        _ = match.TryRecycle(Players[0], new MatchRecycle(30, originalRevision), Now);
        _ = Recycle(match, Players[1], 60);
        _ = Recycle(match, Players[0], 31);
        _ = Recycle(match, Players[1], 61);

        _ = Recycle(match, Players[0], 32);

        Assert.Equal(1, match.RemainingDeckCount);
    }

    [Fact]
    public void TryRecycle_ThirdUseAndStaleRevision_MatchesRecyclesRemaining()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11, 12, 13, 14, 15]);
        long originalRevision = match.BoardRevision;
        _ = Recycle(match, Players[0], 30);
        _ = match.TryRecycle(Players[0], new MatchRecycle(30, originalRevision), Now);
        _ = Recycle(match, Players[1], 60);
        _ = Recycle(match, Players[0], 31);
        _ = Recycle(match, Players[1], 61);

        MatchSyncUpdate before = Read(match, Players[0]);

        _ = Recycle(match, Players[0], 32);
        MatchSyncUpdate after = Read(match, Players[0]);

        Assert.Equal((before.Revision, Players[0], (int?)0), (after.Revision,
            TestValue.Require(after.Turn).CurrentTurnPlayerId, TestValue.Require(after.Hand).RecyclesRemaining));
    }

    [Fact]
    public void TryRecycle_EmptyDeckOrWrongPlayer_MatchesRecycle()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), []);

        Assert.Equal(MatchPlacementResult.NotYourTurn, Recycle(match, Players[1], 60));
    }

    [Fact]
    public void TryRecycle_EmptyDeckOrWrongPlayer_MatchesMatchRecycle()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), []);

        _ = Recycle(match, Players[1], 60);

        Assert.Equal(MatchPlacementResult.RecycleDeckEmpty, Recycle(match, Players[0], 30));
    }

    [Fact]
    public void TryRecycle_EmptyDeckOrWrongPlayer_MatchesAvailableActions()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), []);

        _ = Recycle(match, Players[1], 60);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchPrivateHand hand = TestValue.Require(before.Hand);

        _ = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = Read(match, Players[0]);
        MatchPrivateHand unchanged = TestValue.Require(after.Hand);

        Assert.Equal((before.Revision, TestValue.Require(before.Turn).CurrentTurnPlayerId,
                MatchAvailableActions.Dismantle, string.Join(',', hand.Cards)),
            (after.Revision, TestValue.Require(after.Turn).CurrentTurnPlayerId, unchanged.AvailableActions,
                string.Join(',', unchanged.Cards)));
    }

    [Theory]
    [InlineData(39, true)]
    [InlineData(38, true)]
    [InlineData(37, true)]
    [InlineData(36, true)]
    [InlineData(35, true)]
    [InlineData(34, false)]
    [InlineData(40, false)]
    [InlineData(41, false)]
    public void IsValidInversion_TopForty_MatchesIsValidInversion(int module, bool expected)
    {
        Assert.Equal(expected, MatchModuleRules.IsValidInversion(40, module));
    }

    [Theory]
    [InlineData(39)]
    [InlineData(38)]
    [InlineData(37)]
    [InlineData(36)]
    [InlineData(35)]
    [InlineData(34)]
    [InlineData(40)]
    [InlineData(41)]
    public void IsValidInversion_TopForty_RejectsIsValidInversion(int module)
    {
        _ = MatchModuleRules.IsValidInversion(40, module);

        Assert.False(MatchModuleRules.IsValidInversion(null, module));
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_MatchesTryInvert()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));

        Assert.Equal(MatchPlacementResult.InversionUnavailable,
            match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now));
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_MatchesTryDismantle()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);

        Assert.Equal(MatchDismantleResult.Applied,
            match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now));
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_ConfirmsIsClosedWithoutMoves()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        MatchSyncUpdate next = Read(match, Players[0]);

        Assert.True(TestValue.Require(next.Rounds).First().IsClosedWithoutMoves);
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_HasOneRequire()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        MatchSyncUpdate next = Read(match, Players[0]);

        Assert.Single(TestValue.Require(next.Rounds));
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_ConfirmsIsInversionAvailable()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        MatchSyncUpdate next = Read(match, Players[0]);

        Assert.True(TestValue.Require(next.Hand).IsInversionAvailable);
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_RejectsIsInversionAvailable()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        _ = Read(match, Players[0]);

        Assert.False(TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable);
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_MatchesRecyclesRemaining()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        MatchSyncUpdate next = Read(match, Players[0]);
        _ = TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable;

        Assert.Equal(2, TestValue.Require(next.Hand).RecyclesRemaining);
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_MatchesRecycle()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        _ = Read(match, Players[0]);
        _ = TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable;

        Place(match, Players[1], 10);
        Place(match, Players[0], 20);
        Place(match, Players[1], 30);
        Place(match, Players[0], 40);

        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[1], 80));
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_MatchesMatchTryInvert()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        _ = Read(match, Players[0]);
        _ = TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable;

        Place(match, Players[1], 10);
        Place(match, Players[0], 20);
        Place(match, Players[1], 30);
        Place(match, Players[0], 40);
        _ = Recycle(match, Players[1], 80);
        long revision = match.BoardRevision;

        Assert.Equal(MatchPlacementResult.InvalidInversion,
            match.TryInvert(Players[0], new MatchInversion(34, 1, revision), Now));
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_MatchesPlayersTryInvert()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        _ = Read(match, Players[0]);
        _ = TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable;

        Place(match, Players[1], 10);
        Place(match, Players[0], 20);
        Place(match, Players[1], 30);
        Place(match, Players[0], 40);
        _ = Recycle(match, Players[1], 80);
        long revision = match.BoardRevision;
        _ = match.TryInvert(Players[0], new MatchInversion(34, 1, revision), Now);

        Assert.Equal(MatchPlacementResult.Applied,
            match.TryInvert(Players[0], new MatchInversion(35, 1, revision), Now));
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_MatchesMatchRecycle()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        _ = Read(match, Players[0]);
        _ = TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable;

        Place(match, Players[1], 10);
        Place(match, Players[0], 20);
        Place(match, Players[1], 30);
        Place(match, Players[0], 40);
        _ = Recycle(match, Players[1], 80);
        long revision = match.BoardRevision;
        _ = match.TryInvert(Players[0], new MatchInversion(34, 1, revision), Now);
        _ = match.TryInvert(Players[0], new MatchInversion(35, 1, revision), Now);

        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[1], 81));
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_MatchesTopCardNumber()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        _ = Read(match, Players[0]);
        _ = TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable;

        Place(match, Players[1], 10);
        Place(match, Players[0], 20);
        Place(match, Players[1], 30);
        Place(match, Players[0], 40);
        _ = Recycle(match, Players[1], 80);
        long revision = match.BoardRevision;
        _ = match.TryInvert(Players[0], new MatchInversion(34, 1, revision), Now);
        _ = match.TryInvert(Players[0], new MatchInversion(35, 1, revision), Now);
        _ = Recycle(match, Players[1], 81);

        MatchSyncUpdate result = Read(match, Players[0]);

        Assert.Equal(35, TestValue.Require(result.Piles).First().TopCardNumber);
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_HasOnePilesRequire()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        _ = Read(match, Players[0]);
        _ = TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable;

        Place(match, Players[1], 10);
        Place(match, Players[0], 20);
        Place(match, Players[1], 30);
        Place(match, Players[0], 40);
        _ = Recycle(match, Players[1], 80);
        long revision = match.BoardRevision;
        _ = match.TryInvert(Players[0], new MatchInversion(34, 1, revision), Now);
        _ = match.TryInvert(Players[0], new MatchInversion(35, 1, revision), Now);
        _ = Recycle(match, Players[1], 81);

        MatchSyncUpdate result = Read(match, Players[0]);

        Assert.Single(TestValue.Require(result.Piles));
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_RejectsRequireIsInversionAvailable()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        _ = Read(match, Players[0]);
        _ = TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable;

        Place(match, Players[1], 10);
        Place(match, Players[0], 20);
        Place(match, Players[1], 30);
        Place(match, Players[0], 40);
        _ = Recycle(match, Players[1], 80);
        long revision = match.BoardRevision;
        _ = match.TryInvert(Players[0], new MatchInversion(34, 1, revision), Now);
        _ = match.TryInvert(Players[0], new MatchInversion(35, 1, revision), Now);
        _ = Recycle(match, Players[1], 81);

        MatchSyncUpdate result = Read(match, Players[0]);

        Assert.False(TestValue.Require(result.Hand).IsInversionAvailable);
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_ExcludesRequire()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        _ = Read(match, Players[0]);
        _ = TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable;

        Place(match, Players[1], 10);
        Place(match, Players[0], 20);
        Place(match, Players[1], 30);
        Place(match, Players[0], 40);
        _ = Recycle(match, Players[1], 80);
        long revision = match.BoardRevision;
        _ = match.TryInvert(Players[0], new MatchInversion(34, 1, revision), Now);
        _ = match.TryInvert(Players[0], new MatchInversion(35, 1, revision), Now);
        _ = Recycle(match, Players[1], 81);

        MatchSyncUpdate result = Read(match, Players[0]);

        Assert.DoesNotContain(TestValue.Require(result.Players), player => player.FloorsBuilt != 0);
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_MatchesRevisionTryInvert()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        _ = match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now);
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);
        _ = Read(match, Players[0]);
        _ = TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable;

        Place(match, Players[1], 10);
        Place(match, Players[0], 20);
        Place(match, Players[1], 30);
        Place(match, Players[0], 40);
        _ = Recycle(match, Players[1], 80);
        long revision = match.BoardRevision;
        _ = match.TryInvert(Players[0], new MatchInversion(34, 1, revision), Now);
        _ = match.TryInvert(Players[0], new MatchInversion(35, 1, revision), Now);
        _ = Recycle(match, Players[1], 81);

        MatchSyncUpdate result = Read(match, Players[0]);

        Assert.Equal(MatchPlacementResult.InversionUnavailable,
            match.TryInvert(Players[0], new MatchInversion(36, 1, result.Revision), Now));
    }

    [Fact]
    public void TryRecycle_InfrastructureSuspended_ConfirmsSetInfrastructureAvailability()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11]);

        Assert.True(match.SetInfrastructureAvailability(false, Now, Now));
    }

    [Fact]
    public void TryRecycle_InfrastructureSuspended_MatchesResult()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11]);
        _ = match.SetInfrastructureAvailability(false, Now, Now);

        MatchPlacementResult result = Recycle(match, Players[0], 30);

        Assert.Equal(MatchPlacementResult.MatchUnavailable, result);
    }

    [Fact]
    public void TryRecycle_InfrastructureSuspended_MatchesRecyclesRemaining()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11]);
        _ = match.SetInfrastructureAvailability(false, Now, Now);

        _ = Recycle(match, Players[0], 30);

        Assert.Equal(2, TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining);
    }

    [Fact]
    public void TryRecycle_InfrastructureSuspended_MatchesRemainingDeckCount()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11]);
        _ = match.SetInfrastructureAvailability(false, Now, Now);

        _ = Recycle(match, Players[0], 30);
        _ = TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining;

        Assert.Equal(1, match.RemainingDeckCount);
    }

    [Fact]
    public async Task TryRecycle_ConcurrentRequestsAndRestart_MatchesTryReconnect()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-special-replay-");
        MatchCreation creation = CreateMatch();
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8]))
        {
            HasCurrentRules = true,
            HasSpecialActions = true
        };
        try
        {
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                new MatchJournal(writer).Start(header);
                InMemoryMatchSessionStarter starter = new(new FixedClock(), writer);

                Assert.Equal(MatchReconnectResult.Reconnected, starter.TryReconnect(creation.MatchId, Players[0]));
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TryRecycle_ConcurrentRequestsAndRestart_MatchesMatchIdTryReconnect()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-special-replay-");
        MatchCreation creation = CreateMatch();
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8]))
        {
            HasCurrentRules = true,
            HasSpecialActions = true
        };
        try
        {
            Guid current;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                new MatchJournal(writer).Start(header);
                InMemoryMatchSessionStarter starter = new(new FixedClock(), writer);
                _ = starter.TryReconnect(creation.MatchId, Players[0]);
                MatchSyncUpdate board = TestValue.Require(starter.ReadUpdate(creation.MatchId, Players[0], null));
                current = TestValue.Require(board.Turn).CurrentTurnPlayerId;

                Assert.Equal(MatchReconnectResult.Reconnected, starter.TryReconnect(creation.MatchId, current));
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TryRecycle_ConcurrentRequestsAndRestart_HasOneResults()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-special-replay-");
        MatchCreation creation = CreateMatch();
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8]))
        {
            HasCurrentRules = true,
            HasSpecialActions = true
        };
        try
        {
            Guid current;
            MatchRecycle move;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                new MatchJournal(writer).Start(header);
                InMemoryMatchSessionStarter starter = new(new FixedClock(), writer);
                _ = starter.TryReconnect(creation.MatchId, Players[0]);
                MatchSyncUpdate board = TestValue.Require(starter.ReadUpdate(creation.MatchId, Players[0], null));
                current = TestValue.Require(board.Turn).CurrentTurnPlayerId;
                _ = starter.TryReconnect(creation.MatchId, current);
                MatchPrivateHand hand = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
                move = new(hand.Cards.First(card => card > 11), board.Revision);
                MatchPlacementResult[] results = await Task.WhenAll(
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)),
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)));

                Assert.Single(results, result => result == MatchPlacementResult.Applied);
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TryRecycle_ConcurrentRequestsAndRestart_MatchesRestartedTryReconnect()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-special-replay-");
        MatchCreation creation = CreateMatch();
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8]))
        {
            HasCurrentRules = true,
            HasSpecialActions = true
        };
        try
        {
            MatchPrivateHand confirmed;
            Guid current;
            MatchRecycle move;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                new MatchJournal(writer).Start(header);
                InMemoryMatchSessionStarter starter = new(new FixedClock(), writer);
                _ = starter.TryReconnect(creation.MatchId, Players[0]);
                MatchSyncUpdate board = TestValue.Require(starter.ReadUpdate(creation.MatchId, Players[0], null));
                current = TestValue.Require(board.Turn).CurrentTurnPlayerId;
                _ = starter.TryReconnect(creation.MatchId, current);
                MatchPrivateHand hand = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
                move = new(hand.Cards.First(card => card > 11), board.Revision);
                _ = await Task.WhenAll(
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)),
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)));
                confirmed = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restarted = new(new FixedClock(), reader);

            Assert.Equal(MatchReconnectResult.Reconnected, restarted.TryReconnect(creation.MatchId, current));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TryRecycle_ConcurrentRequestsAndRestart_MatchesRecyclesRemaining()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-special-replay-");
        MatchCreation creation = CreateMatch();
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8]))
        {
            HasCurrentRules = true,
            HasSpecialActions = true
        };
        try
        {
            MatchPrivateHand confirmed;
            Guid current;
            MatchRecycle move;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                new MatchJournal(writer).Start(header);
                InMemoryMatchSessionStarter starter = new(new FixedClock(), writer);
                _ = starter.TryReconnect(creation.MatchId, Players[0]);
                MatchSyncUpdate board = TestValue.Require(starter.ReadUpdate(creation.MatchId, Players[0], null));
                current = TestValue.Require(board.Turn).CurrentTurnPlayerId;
                _ = starter.TryReconnect(creation.MatchId, current);
                MatchPrivateHand hand = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
                move = new(hand.Cards.First(card => card > 11), board.Revision);
                _ = await Task.WhenAll(
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)),
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)));
                confirmed = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restarted = new(new FixedClock(), reader);
            _ = restarted.TryReconnect(creation.MatchId, current);
            MatchPrivateHand replay = TestValue.Require(restarted.GetPrivateHand(creation.MatchId, current));

            Assert.Equal(1, replay.RecyclesRemaining);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TryRecycle_ConcurrentRequestsAndRestart_MatchesCards()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-special-replay-");
        MatchCreation creation = CreateMatch();
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8]))
        {
            HasCurrentRules = true,
            HasSpecialActions = true
        };
        try
        {
            MatchPrivateHand confirmed;
            Guid current;
            MatchRecycle move;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                new MatchJournal(writer).Start(header);
                InMemoryMatchSessionStarter starter = new(new FixedClock(), writer);
                _ = starter.TryReconnect(creation.MatchId, Players[0]);
                MatchSyncUpdate board = TestValue.Require(starter.ReadUpdate(creation.MatchId, Players[0], null));
                current = TestValue.Require(board.Turn).CurrentTurnPlayerId;
                _ = starter.TryReconnect(creation.MatchId, current);
                MatchPrivateHand hand = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
                move = new(hand.Cards.First(card => card > 11), board.Revision);
                _ = await Task.WhenAll(
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)),
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)));
                confirmed = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restarted = new(new FixedClock(), reader);
            _ = restarted.TryReconnect(creation.MatchId, current);
            MatchPrivateHand replay = TestValue.Require(restarted.GetPrivateHand(creation.MatchId, current));

            Assert.Equal(confirmed.Cards, replay.Cards);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TryRecycle_ConcurrentRequestsAndRestart_ExcludesCardNumber()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-special-replay-");
        MatchCreation creation = CreateMatch();
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8]))
        {
            HasCurrentRules = true,
            HasSpecialActions = true
        };
        try
        {
            MatchPrivateHand confirmed;
            Guid current;
            MatchRecycle move;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                new MatchJournal(writer).Start(header);
                InMemoryMatchSessionStarter starter = new(new FixedClock(), writer);
                _ = starter.TryReconnect(creation.MatchId, Players[0]);
                MatchSyncUpdate board = TestValue.Require(starter.ReadUpdate(creation.MatchId, Players[0], null));
                current = TestValue.Require(board.Turn).CurrentTurnPlayerId;
                _ = starter.TryReconnect(creation.MatchId, current);
                MatchPrivateHand hand = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
                move = new(hand.Cards.First(card => card > 11), board.Revision);
                _ = await Task.WhenAll(
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)),
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)));
                confirmed = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restarted = new(new FixedClock(), reader);
            _ = restarted.TryReconnect(creation.MatchId, current);
            MatchPrivateHand replay = TestValue.Require(restarted.GetPrivateHand(creation.MatchId, current));

            Assert.DoesNotContain(move.CardNumber, replay.Cards);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TryRecycle_ConcurrentRequestsAndRestart_MatchesTryRecycle()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-special-replay-");
        MatchCreation creation = CreateMatch();
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8]))
        {
            HasCurrentRules = true,
            HasSpecialActions = true
        };
        try
        {
            MatchPrivateHand confirmed;
            Guid current;
            MatchRecycle move;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                new MatchJournal(writer).Start(header);
                InMemoryMatchSessionStarter starter = new(new FixedClock(), writer);
                _ = starter.TryReconnect(creation.MatchId, Players[0]);
                MatchSyncUpdate board = TestValue.Require(starter.ReadUpdate(creation.MatchId, Players[0], null));
                current = TestValue.Require(board.Turn).CurrentTurnPlayerId;
                _ = starter.TryReconnect(creation.MatchId, current);
                MatchPrivateHand hand = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
                move = new(hand.Cards.First(card => card > 11), board.Revision);
                _ = await Task.WhenAll(
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)),
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)));
                confirmed = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restarted = new(new FixedClock(), reader);
            _ = restarted.TryReconnect(creation.MatchId, current);
            _ = TestValue.Require(restarted.GetPrivateHand(creation.MatchId, current));

            Assert.Equal(MatchPlacementResult.StaleRevision,
                restarted.TryRecycle(creation.MatchId, current, move));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryRecycle_ConsecutiveBlockedPlayers_MatchesResult()
    {
        Guid[] roster = [.. Players, new(3, 0, 0, new byte[8]), new(4, 0, 0, new byte[8])];
        int[] order = Enumerable.Range(2, 55).ToArray();
        MatchRecord match = new(CreateMatch(roster), Now, (_ => new MatchDeck(order), _ => 0,
            MatchRules.SpecialActions));
        ArrangeBoardWithoutTowers(match, roster);
        MatchSyncUpdate before = Read(match, roster[0]);

        MatchPlacementResult result = Recycle(match, roster[0], TestValue.Require(before.Hand).Cards[0]);
        _ = Read(match, roster[0]);

        Assert.Equal(MatchPlacementResult.Applied, result);
    }

    [Fact]
    public void TryRecycle_ConsecutiveBlockedPlayers_MatchesCurrentTurnPlayerId()
    {
        Guid[] roster = [.. Players, new(3, 0, 0, new byte[8]), new(4, 0, 0, new byte[8])];
        int[] order = Enumerable.Range(2, 55).ToArray();
        MatchRecord match = new(CreateMatch(roster), Now, (_ => new MatchDeck(order), _ => 0,
            MatchRules.SpecialActions));
        ArrangeBoardWithoutTowers(match, roster);
        MatchSyncUpdate before = Read(match, roster[0]);

        _ = Recycle(match, roster[0], TestValue.Require(before.Hand).Cards[0]);
        MatchSyncUpdate after = Read(match, roster[0]);

        Assert.Equal(roster[3], TestValue.Require(after.Turn).CurrentTurnPlayerId);
    }

    [Fact]
    public void TryRecycle_ConsecutiveBlockedPlayers_LeavesEmptyInactive()
    {
        Guid[] roster = [.. Players, new(3, 0, 0, new byte[8]), new(4, 0, 0, new byte[8])];
        int[] order = Enumerable.Range(2, 55).ToArray();
        MatchRecord match = new(CreateMatch(roster), Now, (_ => new MatchDeck(order), _ => 0,
            MatchRules.SpecialActions));
        ArrangeBoardWithoutTowers(match, roster);
        MatchSyncUpdate before = Read(match, roster[0]);

        _ = Recycle(match, roster[0], TestValue.Require(before.Hand).Cards[0]);
        MatchSyncUpdate after = Read(match, roster[0]);

        Assert.Empty(TestValue.Require(after.Presence).Inactive);
    }

    [Fact]
    public void TryRecycle_ConsecutiveBlockedPlayers_LeavesEmptyDeadlinesUtc()
    {
        Guid[] roster = [.. Players, new(3, 0, 0, new byte[8]), new(4, 0, 0, new byte[8])];
        int[] order = Enumerable.Range(2, 55).ToArray();
        MatchRecord match = new(CreateMatch(roster), Now, (_ => new MatchDeck(order), _ => 0,
            MatchRules.SpecialActions));
        ArrangeBoardWithoutTowers(match, roster);
        MatchSyncUpdate before = Read(match, roster[0]);

        _ = Recycle(match, roster[0], TestValue.Require(before.Hand).Cards[0]);
        MatchSyncUpdate after = Read(match, roster[0]);

        Assert.Empty(TestValue.Require(after.Presence).DeadlinesUtc);
    }

    [Fact]
    public void TryRecycle_ConsecutiveBlockedPlayers_MatchesRequire()
    {
        Guid[] roster = [.. Players, new(3, 0, 0, new byte[8]), new(4, 0, 0, new byte[8])];
        int[] order = Enumerable.Range(2, 55).ToArray();
        MatchRecord match = new(CreateMatch(roster), Now, (_ => new MatchDeck(order), _ => 0,
            MatchRules.SpecialActions));
        ArrangeBoardWithoutTowers(match, roster);
        MatchSyncUpdate before = Read(match, roster[0]);

        _ = Recycle(match, roster[0], TestValue.Require(before.Hand).Cards[0]);
        MatchSyncUpdate after = Read(match, roster[0]);

        Assert.Equal(roster[1..3], TestValue.Require(after.RecentMoves)
            .Where(move => move.ActionKind == MatchBoardActionKind.TurnSkippedNoMoves)
            .Select(move => move.PlayerId));
    }

    [Fact]
    public void TryRecycle_ConsecutiveBlockedPlayers_MatchesRecyclesRemaining()
    {
        Guid[] roster = [.. Players, new(3, 0, 0, new byte[8]), new(4, 0, 0, new byte[8])];
        int[] order = Enumerable.Range(2, 55).ToArray();
        MatchRecord match = new(CreateMatch(roster), Now, (_ => new MatchDeck(order), _ => 0,
            MatchRules.SpecialActions));
        ArrangeBoardWithoutTowers(match, roster);
        MatchSyncUpdate before = Read(match, roster[0]);

        _ = Recycle(match, roster[0], TestValue.Require(before.Hand).Cards[0]);
        _ = Read(match, roster[0]);

        Assert.Equal(0, TestValue.Require(Read(match, roster[1]).Hand).RecyclesRemaining);
    }

    [Fact]
    public void TryRecycle_ConsecutiveBlockedPlayers_MatchesRequireRecyclesRemaining()
    {
        Guid[] roster = [.. Players, new(3, 0, 0, new byte[8]), new(4, 0, 0, new byte[8])];
        int[] order = Enumerable.Range(2, 55).ToArray();
        MatchRecord match = new(CreateMatch(roster), Now, (_ => new MatchDeck(order), _ => 0,
            MatchRules.SpecialActions));
        ArrangeBoardWithoutTowers(match, roster);
        MatchSyncUpdate before = Read(match, roster[0]);

        _ = Recycle(match, roster[0], TestValue.Require(before.Hand).Cards[0]);
        _ = Read(match, roster[0]);
        _ = TestValue.Require(Read(match, roster[1]).Hand).RecyclesRemaining;

        Assert.Equal(0, TestValue.Require(Read(match, roster[2]).Hand).RecyclesRemaining);
    }

    [Fact]
    public void TryRecycle_ConsecutiveBlockedPlayers_ExcludesRequire()
    {
        Guid[] roster = [.. Players, new(3, 0, 0, new byte[8]), new(4, 0, 0, new byte[8])];
        int[] order = Enumerable.Range(2, 55).ToArray();
        MatchRecord match = new(CreateMatch(roster), Now, (_ => new MatchDeck(order), _ => 0,
            MatchRules.SpecialActions));
        ArrangeBoardWithoutTowers(match, roster);
        MatchSyncUpdate before = Read(match, roster[0]);

        _ = Recycle(match, roster[0], TestValue.Require(before.Hand).Cards[0]);
        MatchSyncUpdate after = Read(match, roster[0]);
        _ = TestValue.Require(Read(match, roster[1]).Hand).RecyclesRemaining;
        _ = TestValue.Require(Read(match, roster[2]).Hand).RecyclesRemaining;

        Assert.DoesNotContain(TestValue.Require(after.Players), player => player.FloorsBuilt != 0);
    }

    [Fact]
    public void GetLatestRoundLeaders_TiedRound_MatchesGetLatestRoundLeaders()
    {
        Guid[] roster = [.. Players, new(3, 0, 0, new byte[8]), new(4, 0, 0, new byte[8])];
        MatchScoring scoring = new();
        scoring.AddRound(new Dictionary<Guid, int>
        {
            [roster[0]] = 18, [roster[1]] = 0, [roster[2]] = 0, [roster[3]] = 0
        }, roster[0]);

        scoring.AddRound(new Dictionary<Guid, int>
        {
            [roster[0]] = 1, [roster[1]] = 3, [roster[2]] = 3, [roster[3]] = 3
        }, roster[0]);

        Assert.Equal(roster[1..], scoring.GetLatestRoundLeaders());
    }

    [Fact]
    public void GetLatestRoundLeaders_TiedRound_ConfirmsGetGlobalFloors()
    {
        Guid[] roster = [.. Players, new(3, 0, 0, new byte[8]), new(4, 0, 0, new byte[8])];
        MatchScoring scoring = new();
        scoring.AddRound(new Dictionary<Guid, int>
        {
            [roster[0]] = 18, [roster[1]] = 0, [roster[2]] = 0, [roster[3]] = 0
        }, roster[0]);

        scoring.AddRound(new Dictionary<Guid, int>
        {
            [roster[0]] = 1, [roster[1]] = 3, [roster[2]] = 3, [roster[3]] = 3
        }, roster[0]);

        _ = scoring.GetLatestRoundLeaders();

        Assert.True(scoring.GetGlobalFloors(roster[0]) > scoring.GetGlobalFloors(roster[1]));
    }

    [Fact]
    public void ScheduleSpecialActions_ExpandedRound_LeavesUnsetRecyclesRemaining()
    {
        int[] initial = [.. Enumerable.Range(30, 10), .. Enumerable.Range(60, 10)];
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(initial), _ => 0,
            MatchRules.ExpandedBoard));

        Assert.Null(TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining);
    }

    [Fact]
    public void ScheduleSpecialActions_ExpandedRound_ConfirmsScheduleSpecialActions()
    {
        int[] initial = [.. Enumerable.Range(30, 10), .. Enumerable.Range(60, 10)];
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(initial), _ => 0,
            MatchRules.ExpandedBoard));
        _ = TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining;

        Assert.True(match.ScheduleSpecialActions());
    }

    [Fact]
    public void ScheduleSpecialActions_ExpandedRound_MatchesRecycle()
    {
        int[] initial = [.. Enumerable.Range(30, 10), .. Enumerable.Range(60, 10)];
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(initial), _ => 0,
            MatchRules.ExpandedBoard));
        _ = TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining;

        _ = match.ScheduleSpecialActions();

        Assert.Equal(MatchPlacementResult.SpecialActionUnavailable, Recycle(match, Players[0], 30));
    }

    [Fact]
    public void ScheduleSpecialActions_ExpandedRound_MatchesTryDismantle()
    {
        int[] initial = [.. Enumerable.Range(30, 10), .. Enumerable.Range(60, 10)];
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(initial), _ => 0,
            MatchRules.ExpandedBoard));
        _ = TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining;

        _ = match.ScheduleSpecialActions();
        _ = Recycle(match, Players[0], 30);

        Assert.Equal(MatchDismantleResult.Applied,
            match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now));
    }

    [Fact]
    public void ScheduleSpecialActions_ExpandedRound_MatchesRoundNumber()
    {
        int[] initial = [.. Enumerable.Range(30, 10), .. Enumerable.Range(60, 10)];
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(initial), _ => 0,
            MatchRules.ExpandedBoard));
        _ = TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining;

        _ = match.ScheduleSpecialActions();
        _ = Recycle(match, Players[0], 30);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);

        Assert.Equal(2, TestValue.Require(Read(match, Players[0]).Turn).RoundNumber);
    }

    [Fact]
    public void ScheduleSpecialActions_ExpandedRound_MatchesRecyclesRemaining()
    {
        int[] initial = [.. Enumerable.Range(30, 10), .. Enumerable.Range(60, 10)];
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(initial), _ => 0,
            MatchRules.ExpandedBoard));
        _ = TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining;

        _ = match.ScheduleSpecialActions();
        _ = Recycle(match, Players[0], 30);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);

        _ = TestValue.Require(Read(match, Players[0]).Turn).RoundNumber;

        Assert.Equal(2, TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining);
    }

    [Fact]
    public void ScheduleSpecialActions_ExpandedRound_ConfirmsIsInversionAvailable()
    {
        int[] initial = [.. Enumerable.Range(30, 10), .. Enumerable.Range(60, 10)];
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(initial), _ => 0,
            MatchRules.ExpandedBoard));
        _ = TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining;

        _ = match.ScheduleSpecialActions();
        _ = Recycle(match, Players[0], 30);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);

        _ = TestValue.Require(Read(match, Players[0]).Turn).RoundNumber;
        _ = TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining;

        Assert.True(TestValue.Require(Read(match, Players[0]).Hand).IsInversionAvailable);
    }

    [Fact]
    public void ScheduleSpecialActions_ExpandedRound_RejectsScheduleSpecialActions()
    {
        int[] initial = [.. Enumerable.Range(30, 10), .. Enumerable.Range(60, 10)];
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(initial), _ => 0,
            MatchRules.ExpandedBoard));
        _ = TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining;

        _ = match.ScheduleSpecialActions();
        _ = Recycle(match, Players[0], 30);
        _ = match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now);

        _ = TestValue.Require(Read(match, Players[0]).Turn).RoundNumber;
        _ = TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining;
        _ = TestValue.Require(Read(match, Players[0]).Hand).IsInversionAvailable;

        Assert.False(match.ScheduleSpecialActions());
    }

    private static void ArrangeBoardWithoutTowers(MatchRecord match, Guid[] roster)
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        FieldInfo pileField = TestValue.Require(typeof(MatchRecord).GetField("_piles", Flags));
        List<MatchBoardPile> piles = TestValue.Require(pileField.GetValue(match) as List<MatchBoardPile>);
        piles.Clear();
        FieldInfo recycleField = TestValue.Require(typeof(MatchRecord).GetField("_remainingRecycles", Flags));
        Dictionary<Guid, int> uses = TestValue.Require(recycleField.GetValue(match) as Dictionary<Guid, int>);
        uses[roster[1]] = 0;
        uses[roster[2]] = 0;
    }

    private static MatchRecord Create(IEnumerable<int> first, IEnumerable<int> second, IEnumerable<int> deck)
    {
        int[] order = first.Concat(second).Concat(deck).ToArray();
        return new(CreateMatch(), Now, (_ => new MatchDeck(order), _ => 0, MatchRules.SpecialActions));
    }

    private static MatchCreation CreateMatch(Guid[]? roster = null)
    {
        return new()
        {
            MatchId = Guid.NewGuid(),
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            InitialHostPlayerId = (roster ?? Players)[0],
            PlayerIds = roster ?? Players,
            CreatedAtUtc = Now.UtcDateTime
        };
    }

    private static MatchSyncUpdate Read(MatchRecord record, Guid player)
    {
        return TestValue.Require(record.ReadUpdate(player, null, Now));
    }

    private static MatchPlacementResult Recycle(MatchRecord record, Guid player, int card)
    {
        return record.TryRecycle(player, new MatchRecycle(card, record.BoardRevision), Now);
    }

    private static void Place(MatchRecord record, Guid player, int card)
    {
        if (record.TryPlace(player, new MatchPlacement(card, 1, record.BoardRevision), Now)
            != MatchPlacementResult.Applied)
        {
            throw new InvalidOperationException("The placement step could not prepare the match.");
        }
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }
}
