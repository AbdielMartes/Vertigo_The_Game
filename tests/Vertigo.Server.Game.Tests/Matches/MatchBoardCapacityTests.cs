using System.Text.Json;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Server.Game.Matches.Recovery;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchBoardCapacityTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    [Fact]
    public void TryDismantle_AscendingCapacity_ReusesTheSelectedPositionAndRejectsNinth()
    {
        MatchRecord match = WithBlockedHands();
        MatchSyncUpdate opening = Read(match);
        Assert.Equal(MatchBoardLimits.OpeningModule, Assert.Single(opening.Piles!).TopCardNumber);
        for (int count = 2; count <= MatchBoardLimits.MaximumPiles; count++)
        {
            Dismantle(match, 1);
            Assert.Equal(count, Read(match).Piles!.Count);
        }

        MatchSyncUpdate before = Read(match);
        MatchDismantleResult rejected = match.TryDismantle(before.PlayerId,
            new MatchDismantle(MatchBoardLimits.MaximumPiles + 1, before.Revision), Now);
        Dismantle(match, MatchBoardLimits.MaximumPiles);

        Assert.Equal(MatchDismantleResult.InvalidPile, rejected);
        MatchSyncUpdate after = Read(match);
        Assert.Equal(MatchBoardLimits.MaximumPiles, after.Piles!.Count);
        Assert.NotEqual(before.Piles![^1].TopCardNumber, after.Piles[^1].TopCardNumber);
        Assert.Equal(0, after.RemainingDeckModules);
        Assert.DoesNotContain(after.Hand!.Cards, card => card == MatchBoardLimits.OpeningModule);
    }

    [Fact]
    public void TryDismantle_EightBlockedPiles_RemainsPlayableUntilTheLastTowerIsRemoved()
    {
        MatchRecord match = WithBlockedHands();
        for (int count = 0; count < MatchBoardLimits.MaximumPiles; count++)
        {
            Dismantle(match, 1);
        }

        int[] positions = [3, 6, 1, 8, 2, 4, 7, 5];
        for (int empty = 1; empty < positions.Length; empty++)
        {
            Dismantle(match, positions[empty - 1]);
            MatchSyncUpdate round = Read(match);
            Assert.Equal(1, round.Turn!.RoundNumber);
            Assert.Equal(0, round.RemainingDeckModules);
            List<MatchBoardPile> piles = Assert.IsType<List<MatchBoardPile>>(round.Piles);
            Assert.Equal(empty, piles.Count(pile => pile.TopCardNumber is null));
            Assert.DoesNotContain(piles, pile => round.Hand!.Cards.Any(card => CanPlace(pile, card)));
        }

        MatchSyncUpdate handBeforeClose = Read(match);
        Dismantle(match, positions[^1]);
        MatchSyncUpdate next = Read(match);

        Assert.Equal(10, handBeforeClose.Hand!.Cards.Count);
        Assert.Equal(2, next.Turn!.RoundNumber);
        Assert.Single(next.Rounds!);
        Assert.Equal(MatchBoardLimits.OpeningModule, Assert.Single(next.Piles!).TopCardNumber);
        Assert.DoesNotContain(MatchBoardLimits.OpeningModule, next.Hand!.Cards);
    }

    [Fact]
    public void TryUseMasterPlan_EmptyDeckAndLiveTower_AppliesTheExistingChain()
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

        Assert.Equal(0, before.RemainingDeckModules);
        Assert.Equal(1, before.Hand!.MasterPlans);
        Assert.Equal(MatchPlacementResult.Applied, result);
        Assert.Equal(24, Read(match).Piles![1].TopCardNumber);
        Assert.Equal(1, Read(match).Turn!.RoundNumber);
    }

    [Fact]
    public void TryDismantle_CurrentHandBlocked_DoesNotRevealTheOtherHand()
    {
        MatchRecord match = CreateMatch(Enumerable.Range(70, 10), [2, 80, 81, 82, 83, 84, 85, 86, 87, 88],
            [3, 4]);
        MatchSyncUpdate blocked = Read(match);
        Guid other = match.ActivePlayers.Single(id => id != blocked.PlayerId);
        MatchSyncUpdate otherView = match.ReadUpdate(other, null, Now)!;

        Dismantle(match, 1);

        Assert.Equal(blocked.PlayerId, blocked.Hand!.PlayerId);
        Assert.Equal(other, otherView.Hand!.PlayerId);
        Assert.DoesNotContain(2, blocked.Hand.Cards);
        Assert.Contains(2, otherView.Hand.Cards);
        Assert.Equal(2, Read(match).Piles!.Count);
    }

    [Theory]
    [InlineData(14, 7)]
    [InlineData(16, 8)]
    public void ReadUpdate_JournalAndReconnect_RestoresExpandedBoardAndPrivateHands(int turns, int expectedPiles)
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        MatchCreation creation = CreateCreation(players);
        MatchJournal.Header header = new(creation, null, new Guid(7, 0, 0, new byte[8])) { CurrentRules = true };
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
            MatchSyncUpdate update = restored.ReadUpdate(creation.MatchId, players[0], before.Cursor)!;
            MatchPrivateHand? peer = restored.GetPrivateHand(creation.MatchId, players[1]);

            Assert.Null(update.BaseRevision);
            Assert.Equal(expectedPiles, update.Piles!.Count);
            Assert.Equal(before.Piles!.Select(pile => pile.TopCardNumber),
                update.Piles.Select(pile => pile.TopCardNumber));
            Assert.Equal(before.Hand!.Cards, update.Hand!.Cards);
            Assert.Equal(players[0], update.Hand.PlayerId);
            Assert.Equal(players[1], peer!.PlayerId);
            Assert.Empty(peer.Cards.Intersect(update.Hand.Cards));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void ScheduleCurrentRules_LegacyRoundInProgress_ReservesModuleOnlyInTheNextRound()
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        int[] historical = Enumerable.Range(71, 19).Prepend(MatchBoardLimits.OpeningModule).Append(40).ToArray();
        MatchRecord record = new(CreateCreation(players), Now,
            (legacy => legacy ? new MatchDeck(historical) : new MatchRandom(Guid.Empty).CreateDeck(), _ => 0, true));
        MatchSyncUpdate legacy = Read(record);
        Assert.Equal(MatchBoardLimits.LegacyMaximumPiles, legacy.PileLimit);
        Assert.Contains(MatchBoardLimits.OpeningModule, legacy.Hand!.Cards);

        Assert.True(record.ScheduleCurrentRules());
        Dismantle(record, 1);

        Assert.Equal(2, Read(record).Turn!.RoundNumber);
        Assert.Equal(MatchBoardLimits.MaximumPiles, Read(record).PileLimit);
        Assert.Equal(MatchBoardLimits.OpeningModule, Assert.Single(Read(record).Piles!).TopCardNumber);
        Assert.All(players, player =>
            Assert.DoesNotContain(MatchBoardLimits.OpeningModule, record.ReadUpdate(player, null, Now)!.Hand!.Cards));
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
            Assert.Equal(board.Revision + 1, record.BoardRevision);
            journal.Append(header.Session.MatchId, index + 1,
                new MatchJournal.Commit(entry, record.BoardRevision, record.LifecycleRevision));
        }

        return record.ReadUpdate(header.Session.PlayerIds[0], null, Now)!;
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
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static MatchSyncUpdate Read(MatchRecord match)
    {
        MatchSyncUpdate observed = match.ReadUpdate(match.ActivePlayers[0], null, Now)!;
        Guid player = observed.Turn!.CurrentTurnPlayerId;
        return match.ReadUpdate(player, null, Now)!;
    }

    private static bool CanPlace(MatchBoardPile pile, int card)
    {
        return pile.TopCardNumber is int top && MatchPlacementRules.IsValid(top, card);
    }

    private static void Dismantle(MatchRecord match, int position)
    {
        MatchSyncUpdate board = Read(match);
        Assert.Equal(MatchDismantleResult.Applied,
            match.TryDismantle(board.PlayerId, new MatchDismantle(position, board.Revision), Now));
    }

    private static void Place(MatchRecord match, int card)
    {
        MatchSyncUpdate board = Read(match);
        Assert.Equal(MatchPlacementResult.Applied,
            match.TryPlace(board.PlayerId, new MatchPlacement(card, 1, board.Revision), Now));
    }
}
