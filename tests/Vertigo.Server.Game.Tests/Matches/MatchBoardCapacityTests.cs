using System.Text.Json;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Server.Game.Matches.Recovery;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchBoardCapacityTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    private static readonly int[] RemovalOrder = [3, 6, 1, 8, 2, 4, 7, 5];

    [Fact]
    public void Read_BlockedOpening_CreatesOneTower()
    {
        MatchRecord match = WithBlockedHands();

        List<MatchBoardPile> piles = TestValue.Require(Read(match).Piles);

        Assert.Single(piles);
    }

    [Fact]
    public void Read_BlockedOpening_UsesOpeningModule()
    {
        MatchRecord match = WithBlockedHands();

        List<MatchBoardPile> piles = TestValue.Require(Read(match).Piles);

        Assert.Equal(MatchBoardLimits.OpeningModule, piles[0].TopCardNumber);
    }

    [Fact]
    public void TryDismantle_AscendingCapacity_ExpandsOneTowerAtATime()
    {
        MatchRecord match = WithBlockedHands();

        int[] counts = FillTowers(match).Select(board => TestValue.Require(board.Piles).Count).ToArray();

        Assert.Equal(Enumerable.Range(2, MatchBoardLimits.MaximumPiles - 1), counts);
    }

    [Fact]
    public void TryDismantle_FillingTowers_AcceptsEachDismantle()
    {
        MatchRecord match = WithBlockedHands();

        var results = Enumerable.Range(1, MatchBoardLimits.MaximumPiles)
            .Select(_ => DismantleTower(match, 1)).ToArray();

        Assert.Equal(Enumerable.Repeat(MatchDismantleResult.Applied, MatchBoardLimits.MaximumPiles), results);
    }

    [Fact]
    public void TryDismantle_AboveCapacity_RejectsNinthPosition()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);

        MatchDismantleResult result = DismantleTower(match, MatchBoardLimits.MaximumPiles + 1);

        Assert.Equal(MatchDismantleResult.InvalidPile, result);
    }

    [Fact]
    public void TryDismantle_ExhaustedDeck_AcceptsEveryRemovalBeforeLast()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);

        MatchDismantleResult[] results = RemovalOrder.SkipLast(1)
            .Select(position => DismantleTower(match, position)).ToArray();

        Assert.Equal(Enumerable.Repeat(MatchDismantleResult.Applied, RemovalOrder.Length - 1), results);
    }

    [Fact]
    public void TryDismantle_AtCapacity_KeepsTowerCount()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, MatchBoardLimits.MaximumPiles + 1);

        DismantleTower(match, MatchBoardLimits.MaximumPiles);
        MatchSyncUpdate after = Read(match);

        Assert.Equal(MatchBoardLimits.MaximumPiles, TestValue.Require(after.Piles).Count);
    }

    [Fact]
    public void TryDismantle_AtCapacity_ReplacesSelectedTower()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        int? previousTop = TestValue.Require(Read(match).Piles)[^1].TopCardNumber;
        DismantleTower(match, MatchBoardLimits.MaximumPiles + 1);

        DismantleTower(match, MatchBoardLimits.MaximumPiles);
        MatchSyncUpdate after = Read(match);

        Assert.NotEqual(previousTop, TestValue.Require(after.Piles)[^1].TopCardNumber);
    }

    [Fact]
    public void TryDismantle_AtCapacity_ExhaustsDeck()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, MatchBoardLimits.MaximumPiles + 1);

        DismantleTower(match, MatchBoardLimits.MaximumPiles);
        MatchSyncUpdate after = Read(match);

        Assert.Equal(0, after.RemainingDeckModules);
    }

    [Fact]
    public void TryDismantle_AtCapacity_DoesNotReturnOpeningModuleToHand()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, MatchBoardLimits.MaximumPiles + 1);

        DismantleTower(match, MatchBoardLimits.MaximumPiles);
        MatchSyncUpdate after = Read(match);

        Assert.DoesNotContain(MatchBoardLimits.OpeningModule, TestValue.Require(after.Hand).Cards);
    }

    [Fact]
    public void TryDismantle_AtCapacity_AcceptsLastTower()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, MatchBoardLimits.MaximumPiles + 1);

        MatchDismantleResult result = DismantleTower(match, MatchBoardLimits.MaximumPiles);

        Assert.Equal(MatchDismantleResult.Applied, result);
    }

    [Fact]
    public void TryDismantle_BlockedTowersBeforeLast_KeepsFirstRound()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);

        MatchSyncUpdate[] rounds = EmptyTowersBeforeLast(match);

        Assert.Equal(Enumerable.Repeat<int?>(1, rounds.Length),
            rounds.Select(board => TestValue.Require(board.Turn).RoundNumber));
    }

    [Fact]
    public void TryDismantle_BlockedTowersBeforeLast_KeepsDeckExhausted()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);

        MatchSyncUpdate[] rounds = EmptyTowersBeforeLast(match);

        Assert.Equal(Enumerable.Repeat<int?>(0, rounds.Length),
            rounds.Select(board => board.RemainingDeckModules));
    }

    [Fact]
    public void TryDismantle_BlockedTowersBeforeLast_ReturnsTowerLists()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);

        MatchSyncUpdate[] rounds = EmptyTowersBeforeLast(match);

        Assert.Equal(Enumerable.Repeat(typeof(List<MatchBoardPile>), rounds.Length),
            rounds.Select(board => board.Piles?.GetType()));
    }

    [Fact]
    public void TryDismantle_BlockedTowersBeforeLast_EmptiesRequestedNumberOfPositions()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);

        MatchSyncUpdate[] rounds = EmptyTowersBeforeLast(match);

        Assert.Equal(Enumerable.Range(1, rounds.Length),
            rounds.Select(board => TestValue.Require(board.Piles).Count(pile => pile.TopCardNumber is null)));
    }

    [Fact]
    public void TryDismantle_BlockedTowersBeforeLast_KeepsEveryRemainingTowerBlocked()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);

        MatchSyncUpdate[] rounds = EmptyTowersBeforeLast(match);

        Assert.DoesNotContain(rounds, board => TestValue.Require(board.Piles)
            .Any(pile => TestValue.Require(board.Hand).Cards.Any(card => CanPlace(pile, card))));
    }

    [Fact]
    public void TryDismantle_LastBlockedTower_LeavesFullHandBeforeClosure()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);
        MatchSyncUpdate before = EmptyTowersBeforeLast(match)[^1];

        DismantleTower(match, RemovalOrder[^1]);

        Assert.Equal(10, TestValue.Require(before.Hand).Cards.Count);
    }

    [Fact]
    public void TryDismantle_LastBlockedTower_StartsSecondRound()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);
        EmptyTowersBeforeLast(match);

        DismantleTower(match, RemovalOrder[^1]);
        MatchSyncUpdate next = Read(match);

        Assert.Equal(2, TestValue.Require(next.Turn).RoundNumber);
    }

    [Fact]
    public void TryDismantle_LastBlockedTower_ReportsOneClosedRound()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);
        EmptyTowersBeforeLast(match);

        DismantleTower(match, RemovalOrder[^1]);
        MatchSyncUpdate next = Read(match);

        Assert.Single(TestValue.Require(next.Rounds));
    }

    [Fact]
    public void TryDismantle_LastBlockedTower_StartsWithOneTower()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);
        EmptyTowersBeforeLast(match);

        DismantleTower(match, RemovalOrder[^1]);
        MatchSyncUpdate next = Read(match);

        Assert.Single(TestValue.Require(next.Piles));
    }

    [Fact]
    public void TryDismantle_LastBlockedTower_RestoresOpeningModule()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);
        EmptyTowersBeforeLast(match);

        DismantleTower(match, RemovalOrder[^1]);
        MatchSyncUpdate next = Read(match);

        Assert.Equal(MatchBoardLimits.OpeningModule, TestValue.Require(next.Piles)[0].TopCardNumber);
    }

    [Fact]
    public void TryDismantle_LastBlockedTower_DoesNotDealOpeningModule()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);
        EmptyTowersBeforeLast(match);

        DismantleTower(match, RemovalOrder[^1]);
        MatchSyncUpdate next = Read(match);

        Assert.DoesNotContain(MatchBoardLimits.OpeningModule, TestValue.Require(next.Hand).Cards);
    }

    [Fact]
    public void TryDismantle_LastBlockedTower_AcceptsFinalRemoval()
    {
        MatchRecord match = WithBlockedHands();
        FillTowers(match);
        DismantleTower(match, 1);
        EmptyTowersBeforeLast(match);

        MatchDismantleResult result = DismantleTower(match, RemovalOrder[^1]);

        Assert.Equal(MatchDismantleResult.Applied, result);
    }

    private static MatchSyncUpdate[] FillTowers(MatchRecord match)
    {
        return Enumerable.Range(1, MatchBoardLimits.MaximumPiles - 1).Select(_ =>
        {
            DismantleTower(match, 1);
            return Read(match);
        }).ToArray();
    }

    private static MatchSyncUpdate[] EmptyTowersBeforeLast(MatchRecord match)
    {
        return RemovalOrder.SkipLast(1).Select(position =>
        {
            DismantleTower(match, position);
            return Read(match);
        }).ToArray();
    }

    private static MatchDismantleResult DismantleTower(MatchRecord match, int position)
    {
        MatchSyncUpdate board = Read(match);
        return match.TryDismantle(board.PlayerId, new MatchDismantle(position, board.Revision), Now);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyDeckAndLiveTower_MatchesRemainingDeckModules()
    {
        MatchRecord match = CreateMatch([2, 22, 24, 70, 71, 72, 73, 74, 75, 76],
            [3, 80, 81, 82, 83, 84, 85, 86, 87, 88], [20, 21]);
        Place(match, 2);
        Place(match, 3);
        Dismantle(match, 1);
        Dismantle(match, 1);
        MatchSyncUpdate before = Read(match);

        _ = match.TryUseMasterPlan(before.PlayerId,
            new MatchMasterPlan([22, 24], 2, before.Revision), Now);

        Assert.Equal(0, before.RemainingDeckModules);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyDeckAndLiveTower_MatchesMasterPlans()
    {
        MatchRecord match = CreateMatch([2, 22, 24, 70, 71, 72, 73, 74, 75, 76],
            [3, 80, 81, 82, 83, 84, 85, 86, 87, 88], [20, 21]);
        Place(match, 2);
        Place(match, 3);
        Dismantle(match, 1);
        Dismantle(match, 1);
        MatchSyncUpdate before = Read(match);

        _ = match.TryUseMasterPlan(before.PlayerId,
            new MatchMasterPlan([22, 24], 2, before.Revision), Now);

        Assert.Equal(1, TestValue.Require(before.Hand).MasterPlans);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyDeckAndLiveTower_MatchesResult()
    {
        MatchRecord match = CreateMatch([2, 22, 24, 70, 71, 72, 73, 74, 75, 76],
            [3, 80, 81, 82, 83, 84, 85, 86, 87, 88], [20, 21]);
        Place(match, 2);
        Place(match, 3);
        Dismantle(match, 1);
        Dismantle(match, 1);
        MatchSyncUpdate before = Read(match);

        MatchPlacementResult result = match.TryUseMasterPlan(before.PlayerId,
            new MatchMasterPlan([22, 24], 2, before.Revision), Now);

        Assert.Equal(MatchPlacementResult.Applied, result);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyDeckAndLiveTower_MatchesTopCardNumber()
    {
        MatchRecord match = CreateMatch([2, 22, 24, 70, 71, 72, 73, 74, 75, 76],
            [3, 80, 81, 82, 83, 84, 85, 86, 87, 88], [20, 21]);
        Place(match, 2);
        Place(match, 3);
        Dismantle(match, 1);
        Dismantle(match, 1);
        MatchSyncUpdate before = Read(match);

        _ = match.TryUseMasterPlan(before.PlayerId,
            new MatchMasterPlan([22, 24], 2, before.Revision), Now);

        Assert.Equal(24, TestValue.Require(Read(match).Piles)[1].TopCardNumber);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyDeckAndLiveTower_MatchesRoundNumber()
    {
        MatchRecord match = CreateMatch([2, 22, 24, 70, 71, 72, 73, 74, 75, 76],
            [3, 80, 81, 82, 83, 84, 85, 86, 87, 88], [20, 21]);
        Place(match, 2);
        Place(match, 3);
        Dismantle(match, 1);
        Dismantle(match, 1);
        MatchSyncUpdate before = Read(match);

        _ = match.TryUseMasterPlan(before.PlayerId,
            new MatchMasterPlan([22, 24], 2, before.Revision), Now);
        _ = TestValue.Require(Read(match).Piles)[1].TopCardNumber;

        Assert.Equal(1, TestValue.Require(Read(match).Turn).RoundNumber);
    }

    [Fact]
    public void TryDismantle_CurrentHandBlocked_MatchesPlayerId()
    {
        MatchRecord match = CreateMatch(Enumerable.Range(70, 10), [2, 80, 81, 82, 83, 84, 85, 86, 87, 88],
            [3, 4]);
        MatchSyncUpdate blocked = Read(match);
        Guid other = match.ActivePlayers.Single(id => id != blocked.PlayerId);
        _ = TestValue.Require(match.ReadUpdate(other, null, Now));

        Dismantle(match, 1);

        Assert.Equal(blocked.PlayerId, TestValue.Require(blocked.Hand).PlayerId);
    }

    [Fact]
    public void TryDismantle_CurrentHandBlocked_MatchesRequirePlayerId()
    {
        MatchRecord match = CreateMatch(Enumerable.Range(70, 10), [2, 80, 81, 82, 83, 84, 85, 86, 87, 88],
            [3, 4]);
        MatchSyncUpdate blocked = Read(match);
        Guid other = match.ActivePlayers.Single(id => id != blocked.PlayerId);
        MatchSyncUpdate otherView = TestValue.Require(match.ReadUpdate(other, null, Now));

        Dismantle(match, 1);

        Assert.Equal(other, TestValue.Require(otherView.Hand).PlayerId);
    }

    [Fact]
    public void TryDismantle_CurrentHandBlocked_OtherViewReportsOutcome()
    {
        MatchRecord match = CreateMatch(Enumerable.Range(70, 10), [2, 80, 81, 82, 83, 84, 85, 86, 87, 88],
            [3, 4]);
        MatchSyncUpdate blocked = Read(match);
        Guid other = match.ActivePlayers.Single(id => id != blocked.PlayerId);
        _ = TestValue.Require(match.ReadUpdate(other, null, Now));

        Dismantle(match, 1);

        Assert.DoesNotContain(2, TestValue.Require(blocked.Hand).Cards);
    }

    [Fact]
    public void TryDismantle_CurrentHandBlocked_OtherViewReportsOutcome4()
    {
        MatchRecord match = CreateMatch(Enumerable.Range(70, 10), [2, 80, 81, 82, 83, 84, 85, 86, 87, 88],
            [3, 4]);
        MatchSyncUpdate blocked = Read(match);
        Guid other = match.ActivePlayers.Single(id => id != blocked.PlayerId);
        MatchSyncUpdate otherView = TestValue.Require(match.ReadUpdate(other, null, Now));

        Dismantle(match, 1);

        Assert.Contains(2, TestValue.Require(otherView.Hand).Cards);
    }

    [Fact]
    public void TryDismantle_CurrentHandBlocked_MatchesRequire()
    {
        MatchRecord match = CreateMatch(Enumerable.Range(70, 10), [2, 80, 81, 82, 83, 84, 85, 86, 87, 88],
            [3, 4]);
        MatchSyncUpdate blocked = Read(match);
        Guid other = match.ActivePlayers.Single(id => id != blocked.PlayerId);
        _ = TestValue.Require(match.ReadUpdate(other, null, Now));

        Dismantle(match, 1);

        Assert.Equal(2, TestValue.Require(Read(match).Piles).Count);
    }

    [Theory]
    [InlineData(14)]
    [InlineData(16)]
    public void ReadUpdate_JournalAndReconnect_MatchesTryReconnect(int turns)
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        MatchCreation creation = CreateCreation(players);
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8])) { HasCurrentRules = true };
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-expanded-board-");
        try
        {
            MatchSyncUpdate before;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                before = WriteJournal(new MatchJournal(writer), header, turns);
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restored = new(new FixedClock(), reader);

            Assert.Equal(MatchReconnectResult.Reconnected, restored.TryReconnect(creation.MatchId, players[0]));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(14)]
    [InlineData(16)]
    public void ReadUpdate_JournalAndReconnect_LeavesUnsetBaseRevision(int turns)
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        MatchCreation creation = CreateCreation(players);
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8])) { HasCurrentRules = true };
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-expanded-board-");
        try
        {
            MatchSyncUpdate before;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                before = WriteJournal(new MatchJournal(writer), header, turns);
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restored = new(new FixedClock(), reader);
            _ = restored.TryReconnect(creation.MatchId, players[0]);
            MatchSyncUpdate update = TestValue.Require(restored.ReadUpdate(creation.MatchId, players[0],
                before.Cursor));
            _ = restored.GetPrivateHand(creation.MatchId, players[1]);

            Assert.Null(update.BaseRevision);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(14, 7)]
    [InlineData(16, 8)]
    public void ReadUpdate_JournalAndReconnect_MatchesRequire(int turns, int expectedPiles)
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        MatchCreation creation = CreateCreation(players);
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8])) { HasCurrentRules = true };
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-expanded-board-");
        try
        {
            MatchSyncUpdate before;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                before = WriteJournal(new MatchJournal(writer), header, turns);
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restored = new(new FixedClock(), reader);
            _ = restored.TryReconnect(creation.MatchId, players[0]);
            MatchSyncUpdate update = TestValue.Require(restored.ReadUpdate(creation.MatchId, players[0],
                before.Cursor));
            _ = restored.GetPrivateHand(creation.MatchId, players[1]);

            Assert.Equal(expectedPiles, TestValue.Require(update.Piles).Count);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(14)]
    [InlineData(16)]
    public void ReadUpdate_JournalAndReconnect_MatchesPilesRequire(int turns)
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        MatchCreation creation = CreateCreation(players);
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8])) { HasCurrentRules = true };
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-expanded-board-");
        try
        {
            MatchSyncUpdate before;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                before = WriteJournal(new MatchJournal(writer), header, turns);
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restored = new(new FixedClock(), reader);
            _ = restored.TryReconnect(creation.MatchId, players[0]);
            MatchSyncUpdate update = TestValue.Require(restored.ReadUpdate(creation.MatchId, players[0],
                before.Cursor));
            _ = restored.GetPrivateHand(creation.MatchId, players[1]);

            Assert.Equal(TestValue.Require(before.Piles).Select(pile => pile.TopCardNumber),
                TestValue.Require(update.Piles).Select(pile => pile.TopCardNumber));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(14)]
    [InlineData(16)]
    public void ReadUpdate_JournalAndReconnect_MatchesCards(int turns)
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        MatchCreation creation = CreateCreation(players);
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8])) { HasCurrentRules = true };
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-expanded-board-");
        try
        {
            MatchSyncUpdate before;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                before = WriteJournal(new MatchJournal(writer), header, turns);
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restored = new(new FixedClock(), reader);
            _ = restored.TryReconnect(creation.MatchId, players[0]);
            MatchSyncUpdate update = TestValue.Require(restored.ReadUpdate(creation.MatchId, players[0],
                before.Cursor));
            _ = restored.GetPrivateHand(creation.MatchId, players[1]);

            Assert.Equal(TestValue.Require(before.Hand).Cards, TestValue.Require(update.Hand).Cards);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(14)]
    [InlineData(16)]
    public void ReadUpdate_JournalAndReconnect_MatchesPlayerId(int turns)
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        MatchCreation creation = CreateCreation(players);
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8])) { HasCurrentRules = true };
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-expanded-board-");
        try
        {
            MatchSyncUpdate before;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                before = WriteJournal(new MatchJournal(writer), header, turns);
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restored = new(new FixedClock(), reader);
            _ = restored.TryReconnect(creation.MatchId, players[0]);
            MatchSyncUpdate update = TestValue.Require(restored.ReadUpdate(creation.MatchId, players[0],
                before.Cursor));
            _ = restored.GetPrivateHand(creation.MatchId, players[1]);

            Assert.Equal(players[0], TestValue.Require(update.Hand).PlayerId);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(14)]
    [InlineData(16)]
    public void ReadUpdate_JournalAndReconnect_MatchesRequirePlayerId(int turns)
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        MatchCreation creation = CreateCreation(players);
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8])) { HasCurrentRules = true };
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-expanded-board-");
        try
        {
            MatchSyncUpdate before;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                before = WriteJournal(new MatchJournal(writer), header, turns);
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restored = new(new FixedClock(), reader);
            _ = restored.TryReconnect(creation.MatchId, players[0]);
            _ = TestValue.Require(restored.ReadUpdate(creation.MatchId, players[0],
                before.Cursor));
            MatchPrivateHand? peer = restored.GetPrivateHand(creation.MatchId, players[1]);

            Assert.Equal(players[1], TestValue.Require(peer).PlayerId);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(14)]
    [InlineData(16)]
    public void ReadUpdate_JournalAndReconnect_LeavesEmptyIntersect(int turns)
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        MatchCreation creation = CreateCreation(players);
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8])) { HasCurrentRules = true };
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-expanded-board-");
        try
        {
            MatchSyncUpdate before;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                before = WriteJournal(new MatchJournal(writer), header, turns);
            }

            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter restored = new(new FixedClock(), reader);
            _ = restored.TryReconnect(creation.MatchId, players[0]);
            MatchSyncUpdate update = TestValue.Require(restored.ReadUpdate(creation.MatchId, players[0],
                before.Cursor));
            MatchPrivateHand? peer = restored.GetPrivateHand(creation.MatchId, players[1]);

            Assert.Empty(TestValue.Require(peer).Cards.Intersect(TestValue.Require(update.Hand).Cards));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void ScheduleCurrentRules_LegacyRoundInProgress_MatchesPileLimit()
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        int[] historical = Enumerable.Range(71, 19).Prepend(MatchBoardLimits.OpeningModule).Append(40).ToArray();
        MatchRecord record = new(CreateCreation(players), Now,
            (legacy => legacy ? new MatchDeck(historical) : new MatchRandom(Guid.Empty).CreateDeck(), _ => 0, true));
        MatchSyncUpdate legacy = Read(record);

        Assert.Equal(MatchBoardLimits.LegacyMaximumPiles, legacy.PileLimit);
    }

    [Fact]
    public void ScheduleCurrentRules_LegacyRoundInProgress_IncludesOpeningModule()
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        int[] historical = Enumerable.Range(71, 19).Prepend(MatchBoardLimits.OpeningModule).Append(40).ToArray();
        MatchRecord record = new(CreateCreation(players), Now,
            (legacy => legacy ? new MatchDeck(historical) : new MatchRandom(Guid.Empty).CreateDeck(), _ => 0, true));
        MatchSyncUpdate legacy = Read(record);

        Assert.Contains(MatchBoardLimits.OpeningModule, TestValue.Require(legacy.Hand).Cards);
    }

    [Fact]
    public void ScheduleCurrentRules_LegacyRoundInProgress_ConfirmsScheduleCurrentRules()
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        int[] historical = Enumerable.Range(71, 19).Prepend(MatchBoardLimits.OpeningModule).Append(40).ToArray();
        MatchRecord record = new(CreateCreation(players), Now,
            (legacy => legacy ? new MatchDeck(historical) : new MatchRandom(Guid.Empty).CreateDeck(), _ => 0, true));
        MatchSyncUpdate legacy = Read(record);

        Assert.True(record.ScheduleCurrentRules());
    }

    [Fact]
    public void ScheduleCurrentRules_LegacyRoundInProgress_MatchesRoundNumber()
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        int[] historical = Enumerable.Range(71, 19).Prepend(MatchBoardLimits.OpeningModule).Append(40).ToArray();
        MatchRecord record = new(CreateCreation(players), Now,
            (legacy => legacy ? new MatchDeck(historical) : new MatchRandom(Guid.Empty).CreateDeck(), _ => 0, true));
        MatchSyncUpdate legacy = Read(record);

        _ = record.ScheduleCurrentRules();
        Dismantle(record, 1);

        Assert.Equal(2, TestValue.Require(Read(record).Turn).RoundNumber);
    }

    [Fact]
    public void ScheduleCurrentRules_LegacyRoundInProgress_MatchesReadPileLimit()
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        int[] historical = Enumerable.Range(71, 19).Prepend(MatchBoardLimits.OpeningModule).Append(40).ToArray();
        MatchRecord record = new(CreateCreation(players), Now,
            (legacy => legacy ? new MatchDeck(historical) : new MatchRandom(Guid.Empty).CreateDeck(), _ => 0, true));
        MatchSyncUpdate legacy = Read(record);

        _ = record.ScheduleCurrentRules();
        Dismantle(record, 1);

        _ = TestValue.Require(Read(record).Turn).RoundNumber;

        Assert.Equal(MatchBoardLimits.MaximumPiles, Read(record).PileLimit);
    }

    [Fact]
    public void ScheduleCurrentRules_LegacyRoundInProgress_MatchesTopCardNumber()
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        int[] historical = Enumerable.Range(71, 19).Prepend(MatchBoardLimits.OpeningModule).Append(40).ToArray();
        MatchRecord record = new(CreateCreation(players), Now,
            (legacy => legacy ? new MatchDeck(historical) : new MatchRandom(Guid.Empty).CreateDeck(), _ => 0, true));
        MatchSyncUpdate legacy = Read(record);

        _ = record.ScheduleCurrentRules();
        Dismantle(record, 1);

        _ = TestValue.Require(Read(record).Turn).RoundNumber;
        _ = Read(record).PileLimit;

        Assert.Equal(MatchBoardLimits.OpeningModule, TestValue.Require(Read(
            record).Piles).First().TopCardNumber);
    }

    [Fact]
    public void ScheduleCurrentRules_LegacyRoundInProgress_HasOneRequire()
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        int[] historical = Enumerable.Range(71, 19).Prepend(MatchBoardLimits.OpeningModule).Append(40).ToArray();
        MatchRecord record = new(CreateCreation(players), Now,
            (legacy => legacy ? new MatchDeck(historical) : new MatchRandom(Guid.Empty).CreateDeck(), _ => 0, true));
        MatchSyncUpdate legacy = Read(record);

        _ = record.ScheduleCurrentRules();
        Dismantle(record, 1);

        _ = TestValue.Require(Read(record).Turn).RoundNumber;
        _ = Read(record).PileLimit;

        Assert.Single(TestValue.Require(Read(
            record).Piles));
    }

    [Fact]
    public void ScheduleCurrentRules_LegacyRoundInProgress_ExcludesOpeningModule()
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        int[] historical = Enumerable.Range(71, 19).Prepend(MatchBoardLimits.OpeningModule).Append(40).ToArray();
        MatchRecord record = new(CreateCreation(players), Now,
            (legacy => legacy ? new MatchDeck(historical) : new MatchRandom(Guid.Empty).CreateDeck(), _ => 0, true));
        MatchSyncUpdate legacy = Read(record);

        _ = record.ScheduleCurrentRules();
        Dismantle(record, 1);

        _ = TestValue.Require(Read(record).Turn).RoundNumber;
        _ = Read(record).PileLimit;

        Assert.DoesNotContain(MatchBoardLimits.OpeningModule, players.SelectMany(player =>
            TestValue.Require(TestValue.Require(record.ReadUpdate(player, null, Now)).Hand).Cards));
    }

    private static MatchSyncUpdate WriteJournal(MatchJournal journal, MatchJournal.Header header, int turns)
    {
        journal.Start(header);
        MatchRecord record = MatchJournal.CreateRecord(header);
        (int Position, int[] Cards)[] actions =
        [
            (1, [9]), (1, [11]), (1, [21]), (1, []), (1, [80]), (2, [52, 56, 64, 69]),
            (1, [84]), (2, []), (1, []), (3, [37, 40]), (4, [77, 82]), (3, []),
            (4, []), (1, []), (4, [62]), (4, [])
        ];
        for (int index = 0; index < turns; index++)
        {
            (int position, int[] cards) = actions[index];
            MatchSyncUpdate board = Read(record);
            MatchJournal.Entry entry = CreateEntry(board, position, cards);
            MatchJournal.Apply(record, entry);
            if (board.Revision + 1 != record.BoardRevision)
            {
                throw new InvalidOperationException("The historical journal step did not advance the fixture.");
            }
            journal.Append(header.Session.MatchId, index + 1,
                new MatchJournal.Commit(entry, record.BoardRevision, record.LifecycleRevision));
        }

        return TestValue.Require(record.ReadUpdate(header.Session.PlayerIds[0], null, Now));
    }

    private static MatchJournal.Entry CreateEntry(MatchSyncUpdate board, int position, int[] cards)
    {
        MatchJournal.Action action = cards.Length switch
        {
            0 => new(nameof(MatchRecord.TryDismantle), board.PlayerId,
                JsonSerializer.SerializeToElement(new MatchDismantle(position, board.Revision))),
            1 => new(nameof(MatchRecord.TryPlace), board.PlayerId,
                JsonSerializer.SerializeToElement(new MatchPlacement(cards[0], position, board.Revision))),
            _ => new(nameof(MatchRecord.TryUseMasterPlan), board.PlayerId,
                JsonSerializer.SerializeToElement(new MatchMasterPlan(cards, position, board.Revision)))
        };
        return new MatchJournal.Entry(Now, action);
    }

    private static MatchRecord WithBlockedHands()
    {
        return CreateMatch(Enumerable.Range(70, 10), Enumerable.Range(80, 10), Enumerable.Range(2, 15));
    }

    private static MatchRecord CreateMatch(IEnumerable<int> first, IEnumerable<int> second, IEnumerable<int> deck)
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        int[] order = first.Concat(second).Concat(deck).ToArray();
        return new MatchRecord(CreateCreation(players), Now, (_ => new MatchDeck(order), _ => 0, false));
    }

    private static MatchCreation CreateCreation(Guid[] players)
    {
        return new MatchCreation
        {
            MatchId = Guid.NewGuid(),
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            InitialHostPlayerId = players[0],
            PlayerIds = players,
            CreatedAtUtc = Now.UtcDateTime
        };
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    private static MatchSyncUpdate Read(MatchRecord match)
    {
        MatchSyncUpdate observed = TestValue.Require(match.ReadUpdate(match.ActivePlayers[0], null, Now));
        Guid player = TestValue.Require(observed.Turn).CurrentTurnPlayerId;
        return TestValue.Require(match.ReadUpdate(player, null, Now));
    }

    private static bool CanPlace(MatchBoardPile pile, int card)
    {
        return pile.TopCardNumber is int top && MatchPlacementRules.IsValid(top, card);
    }

    private static void Dismantle(MatchRecord match, int position)
    {
        MatchSyncUpdate board = Read(match);
        if (match.TryDismantle(board.PlayerId, new MatchDismantle(position, board.Revision), Now)
            != MatchDismantleResult.Applied)
        {
            throw new InvalidOperationException("The dismantle step could not prepare the match.");
        }
    }

    private static void Place(MatchRecord match, int card)
    {
        MatchSyncUpdate board = Read(match);
        if (match.TryPlace(board.PlayerId, new MatchPlacement(card, 1, board.Revision), Now)
            != MatchPlacementResult.Applied)
        {
            throw new InvalidOperationException("The placement step could not prepare the match.");
        }
    }
}
