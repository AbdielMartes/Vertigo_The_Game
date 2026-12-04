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
    public void TryRecycle_BlockedModule_UsesNextDrawAndPublishesNoCards()
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12, 13]);
        MatchSyncUpdate before = Read(match, Players[0]);
        MatchSyncUpdate peer = Read(match, Players[1]);

        MatchPlacementResult result = Recycle(match, Players[0], 30);
        MatchSyncUpdate after = TestValue.Require(match.ReadUpdate(Players[0], before.Cursor, Now));
        MatchSyncUpdate peerDelta = TestValue.Require(match.ReadUpdate(Players[1], peer.Cursor, Now));

        Assert.Equal(MatchPlacementResult.Applied, result);
        Assert.Equal(TestValue.Require(before.Hand).Cards.Count, TestValue.Require(after.Hand).Cards.Count);
        Assert.DoesNotContain(30, TestValue.Require(after.Hand).Cards);
        MatchPrivateHand confirmedHand = TestValue.Require(after.Hand);
        Assert.Contains(11, confirmedHand.Cards);
        Assert.Equal(1, confirmedHand.RecyclesRemaining);
        Assert.Equal(2, TestValue.Require(peerDelta.Hand).RecyclesRemaining);
        Assert.Equal(TestValue.Require(peer.Hand).Cards, TestValue.Require(peerDelta.Hand).Cards);
        Assert.Equal(2, after.RemainingDeckModules);
        Assert.Equal(Players[1], TestValue.Require(after.Turn).CurrentTurnPlayerId);
        MatchBoardMove move = Assert.Single(TestValue.Require(after.RecentMoves));
        Assert.Equal(MatchBoardActionKind.Recycled, move.ActionKind);
        Assert.Empty(move.CardNumbers);
        Assert.Null(move.PreviousTop);
        Assert.Equal(0, move.PilePosition);
        Assert.All(TestValue.Require(Read(match, Players[0]).Players), player => Assert.Equal(0, player.FloorsBuilt));
    }

    [Theory]
    [InlineData(1, MatchPlacementResult.CardNotOwned)]
    [InlineData(2, MatchPlacementResult.RecycleModuleNotBlocked)]
    [InlineData(60, MatchPlacementResult.CardNotOwned)]
    [InlineData(101, MatchPlacementResult.CardNotOwned)]
    public void TryRecycle_InvalidModule_LeavesStateUntouched(int module, MatchPlacementResult expected)
    {
        MatchRecord match = Create([2, .. Enumerable.Range(30, 9)], Enumerable.Range(60, 10), [11, 12]);
        MatchSyncUpdate before = Read(match, Players[0]);

        MatchPlacementResult result = Recycle(match, Players[0], module);

        Assert.Equal(expected, result);
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(Read(match, Players[0])));
    }

    [Fact]
    public void TryRecycle_ThirdUseAndStaleRevision_RejectsWithoutConsumingDraw()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11, 12, 13, 14, 15]);
        long originalRevision = match.BoardRevision;
        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[0], 30));
        Assert.Equal(MatchPlacementResult.StaleRevision,
            match.TryRecycle(Players[0], new MatchRecycle(30, originalRevision), Now));
        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[1], 60));
        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[0], 31));
        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[1], 61));

        MatchPlacementResult result = Recycle(match, Players[0], 32);

        Assert.Equal(MatchPlacementResult.RecycleLimitReached, result);
        Assert.Equal(1, match.RemainingDeckCount);
        Assert.Equal(0, TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining);
    }

    [Fact]
    public void TryRecycle_EmptyDeckOrWrongPlayer_Rejects()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), []);

        Assert.Equal(MatchPlacementResult.NotYourTurn, Recycle(match, Players[1], 60));
        Assert.Equal(MatchPlacementResult.RecycleDeckEmpty, Recycle(match, Players[0], 30));
        Assert.Equal(MatchAvailableActions.Dismantle, TestValue.Require(Read(match, Players[0]).Hand).AvailableActions);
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
    public void IsValidInversion_TopForty_EnforcesDescendingBounds(int module, bool expected)
    {
        Assert.Equal(expected, MatchModuleRules.IsValidInversion(40, module));
        Assert.False(MatchModuleRules.IsValidInversion(null, module));
    }

    [Fact]
    public void TryInvert_RoundWinnerAfterGlobalClosure_CanPlayOnce()
    {
        int[] first = [2, .. Enumerable.Range(70, 9), 3, .. Enumerable.Range(80, 9)];
        int[] second = [20, 40, 34, 35, 36, 39, 41, 70, 71, 72,
            10, 30, .. Enumerable.Range(80, 8), 50, 51, 52];
        Queue<int[]> orders = new([first, second]);
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(orders.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        Assert.Equal(MatchPlacementResult.InversionUnavailable,
            match.TryInvert(Players[0], new MatchInversion(2, 1, match.BoardRevision), Now));
        Place(match, Players[0], 2);
        Place(match, Players[1], 3);
        Assert.Equal(MatchDismantleResult.Applied,
            match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now));
        MatchSyncUpdate next = Read(match, Players[0]);
        Assert.True(Assert.Single(TestValue.Require(next.Rounds)).IsClosedWithoutMoves);
        Assert.True(TestValue.Require(next.Hand).IsInversionAvailable);
        Assert.False(TestValue.Require(Read(match, Players[1]).Hand).IsInversionAvailable);
        Assert.Equal(2, TestValue.Require(next.Hand).RecyclesRemaining);

        Place(match, Players[1], 10);
        Place(match, Players[0], 20);
        Place(match, Players[1], 30);
        Place(match, Players[0], 40);
        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[1], 80));
        long revision = match.BoardRevision;
        Assert.Equal(MatchPlacementResult.InvalidInversion,
            match.TryInvert(Players[0], new MatchInversion(34, 1, revision), Now));
        Assert.Equal(MatchPlacementResult.Applied,
            match.TryInvert(Players[0], new MatchInversion(35, 1, revision), Now));
        Assert.Equal(MatchPlacementResult.Applied, Recycle(match, Players[1], 81));

        MatchSyncUpdate result = Read(match, Players[0]);
        Assert.Equal(35, Assert.Single(TestValue.Require(result.Piles)).TopCardNumber);
        Assert.False(TestValue.Require(result.Hand).IsInversionAvailable);
        Assert.All(TestValue.Require(result.Players), player => Assert.Equal(0, player.FloorsBuilt));
        Assert.Equal(MatchPlacementResult.InversionUnavailable,
            match.TryInvert(Players[0], new MatchInversion(36, 1, result.Revision), Now));
    }

    [Fact]
    public void TryRecycle_InfrastructureSuspended_RejectsWithoutConsumingAction()
    {
        MatchRecord match = Create(Enumerable.Range(30, 10), Enumerable.Range(60, 10), [11]);
        Assert.True(match.SetInfrastructureAvailability(false, Now, Now));

        MatchPlacementResult result = Recycle(match, Players[0], 30);

        Assert.Equal(MatchPlacementResult.MatchUnavailable, result);
        Assert.Equal(2, TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining);
        Assert.Equal(1, match.RemainingDeckCount);
    }

    [Fact]
    public async Task TryRecycle_ConcurrentRequestsAndRestart_OnlyOneExchangeIsCommitted()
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
                Assert.Equal(MatchReconnectResult.Reconnected, starter.TryReconnect(creation.MatchId, Players[0]));
                MatchSyncUpdate board = TestValue.Require(starter.ReadUpdate(creation.MatchId, Players[0], null));
                current = TestValue.Require(board.Turn).CurrentTurnPlayerId;
                Assert.Equal(MatchReconnectResult.Reconnected, starter.TryReconnect(creation.MatchId, current));
                MatchPrivateHand hand = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
                move = new(hand.Cards.First(card => card > 11), board.Revision);
                MatchPlacementResult[] results = await Task.WhenAll(
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)),
                    Task.Run(() => starter.TryRecycle(creation.MatchId, current, move)));
                Assert.Single(results, result => result == MatchPlacementResult.Applied);
                confirmed = TestValue.Require(starter.GetPrivateHand(creation.MatchId, current));
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restarted = new(new FixedClock(), reader);
            Assert.Equal(MatchReconnectResult.Reconnected, restarted.TryReconnect(creation.MatchId, current));
            MatchPrivateHand replay = TestValue.Require(restarted.GetPrivateHand(creation.MatchId, current));
            Assert.Equal(1, replay.RecyclesRemaining);
            Assert.Equal(confirmed.Cards, replay.Cards);
            Assert.DoesNotContain(move.CardNumber, replay.Cards);
            Assert.Equal(MatchPlacementResult.StaleRevision,
                restarted.TryRecycle(creation.MatchId, current, move));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryRecycle_ConsecutiveBlockedPlayers_SkipsWithoutInactivity()
    {
        Guid[] roster = [.. Players, new(3, 0, 0, new byte[8]), new(4, 0, 0, new byte[8])];
        int[] order = Enumerable.Range(2, 55).ToArray();
        MatchRecord match = new(CreateMatch(roster), Now, (_ => new MatchDeck(order), _ => 0,
            MatchRules.SpecialActions));
        ArrangeBoardWithoutTowers(match, roster);
        MatchSyncUpdate before = Read(match, roster[0]);

        MatchPlacementResult result = Recycle(match, roster[0], TestValue.Require(before.Hand).Cards[0]);
        MatchSyncUpdate after = Read(match, roster[0]);

        Assert.Equal(MatchPlacementResult.Applied, result);
        Assert.Equal(roster[3], TestValue.Require(after.Turn).CurrentTurnPlayerId);
        Assert.Empty(TestValue.Require(after.Presence).Inactive);
        Assert.Empty(TestValue.Require(after.Presence).DeadlinesUtc);
        Assert.Equal(roster[1..3], TestValue.Require(after.RecentMoves)
            .Where(move => move.ActionKind == MatchBoardActionKind.TurnSkippedNoMoves)
            .Select(move => move.PlayerId));
        Assert.Equal(0, TestValue.Require(Read(match, roster[1]).Hand).RecyclesRemaining);
        Assert.Equal(0, TestValue.Require(Read(match, roster[2]).Hand).RecyclesRemaining);
        Assert.All(TestValue.Require(after.Players), player => Assert.Equal(0, player.FloorsBuilt));
    }

    [Fact]
    public void GetLatestRoundLeaders_TiedRound_UsesRoundHeightAndExcludesPreviousLeader()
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
        Assert.True(scoring.GetGlobalFloors(roster[0]) > scoring.GetGlobalFloors(roster[1]));
    }

    [Fact]
    public void ScheduleSpecialActions_ExpandedRound_PreservesCurrentRulesUntilNextDeal()
    {
        int[] initial = [.. Enumerable.Range(30, 10), .. Enumerable.Range(60, 10)];
        MatchRecord match = new(CreateMatch(), Now, (_ => new MatchDeck(initial), _ => 0,
            MatchRules.ExpandedBoard));
        Assert.Null(TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining);

        Assert.True(match.ScheduleSpecialActions());
        Assert.Equal(MatchPlacementResult.SpecialActionUnavailable, Recycle(match, Players[0], 30));
        Assert.Equal(MatchDismantleResult.Applied,
            match.TryDismantle(Players[0], new MatchDismantle(1, match.BoardRevision), Now));

        Assert.Equal(2, TestValue.Require(Read(match, Players[0]).Turn).RoundNumber);
        Assert.Equal(2, TestValue.Require(Read(match, Players[0]).Hand).RecyclesRemaining);
        Assert.True(TestValue.Require(Read(match, Players[0]).Hand).IsInversionAvailable);
        Assert.False(match.ScheduleSpecialActions());
    }

    private static void ArrangeBoardWithoutTowers(MatchRecord match, Guid[] roster)
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        FieldInfo pileField = TestValue.Require(typeof(MatchRecord).GetField("_piles", Flags));
        List<MatchBoardPile> piles = Assert.IsType<List<MatchBoardPile>>(pileField.GetValue(match));
        piles.Clear();
        FieldInfo recycleField = TestValue.Require(typeof(MatchRecord).GetField("_remainingRecycles", Flags));
        Dictionary<Guid, int> uses = Assert.IsType<Dictionary<Guid, int>>(recycleField.GetValue(match));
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
        Assert.Equal(MatchPlacementResult.Applied,
            record.TryPlace(player, new MatchPlacement(card, 1, record.BoardRevision), Now));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }
}
