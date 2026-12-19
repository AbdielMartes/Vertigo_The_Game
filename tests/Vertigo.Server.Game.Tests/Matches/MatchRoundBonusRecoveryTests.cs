using System.Text.Json;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Server.Game.Matches.Recovery;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchRoundBonusRecoveryTests
{
    private const int TurnLimit = 200;
    private static readonly Guid Seed = new("00000000-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    [Fact]
    public void Recover_LastModuleWasPlaced_PreservesClosersBonus()
    {
        var (before, recovered) = ReadRecoveredRound();

        Assert.Equal(10, recovered.Players.Single(player => player.PlayerId == before.ClosedByPlayerId).BonusFloors);
    }

    [Fact]
    public void Recover_ReplayedRound_PreservesAccumulatedScores()
    {
        var (before, recovered) = ReadRecoveredRound();

        Assert.Equal(before.Players.OrderBy(player => player.PlayerId).Select(player => player.TotalFloors),
            recovered.Players.OrderBy(player => player.PlayerId).Select(player => player.TotalFloors));
    }

    private static (MatchRoundSummary Original, MatchRoundSummary Recovered) ReadRecoveredRound()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            MatchJournal journal = new(directory);
            MatchJournal.Header header = CreateHeader();
            journal.Start(header);
            MatchRecord match = MatchJournal.CreateRecord(header);
            MatchRoundSummary before = CloseRound(match, journal);

            InMemoryMatchSessionStarter restored = new(new FixedClock(), directory);
            MatchSyncUpdate update = TestValue.Require(
                restored.ReadUpdate(header.Session.MatchId, header.Session.InitialHostPlayerId, null));
            return (before, TestValue.Require(update.Rounds).Single());
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    private static MatchJournal.Header CreateHeader()
    {
        Guid host = Guid.NewGuid();
        MatchCreation creation = new()
        {
            InitialHostPlayerId = host,
            LobbyCode = "ABC234",
            LobbyInstanceId = Guid.NewGuid(),
            MatchId = Guid.NewGuid(),
            PlayerIds = [host, Guid.NewGuid()],
            CreatedAtUtc = Now.UtcDateTime
        };
        return new MatchJournal.Header(creation, null, Seed) { HasCurrentRules = true, HasSpecialActions = true };
    }

    private static MatchRoundSummary CloseRound(MatchRecord match, MatchJournal journal)
    {
        MatchObservation board = match.ToBoard();
        int sequence = 1;
        while (board.RoundSummaries.Count == 0 && sequence <= TurnLimit)
        {
            MatchJournal.Entry entry = new(Now, ChooseAction(match, board));
            MatchJournal.Apply(match, entry);
            journal.Append(match.Creation.MatchId, sequence++,
                new MatchJournal.Commit(entry, match.BoardRevision, match.LifecycleRevision));
            board = match.ToBoard();
        }

        return board.RoundSummaries.Single();
    }

    private static MatchJournal.Action ChooseAction(MatchRecord match, MatchObservation board)
    {
        Guid player = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(match.ToPrivateHand(player));
        (int Pile, int Card) legal = (from pile in board.Piles
            from card in hand.Cards
            where pile.TopCardNumber is int top && MatchModuleRules.CanPlace(top, card)
            orderby card
            select (pile.Position, card)).FirstOrDefault();
        MatchJournal.Action action;
        if (legal.Pile > 0)
        {
            JsonElement placement = JsonSerializer.SerializeToElement(
                new MatchPlacement(legal.Card, legal.Pile, board.Revision));
            action = new MatchJournal.Action(nameof(MatchRecord.TryPlace), player, placement);
        }
        else
        {
            int tower = board.Piles.First(pile => pile.TopCardNumber.HasValue).Position;
            JsonElement dismantle = JsonSerializer.SerializeToElement(new MatchDismantle(tower, board.Revision));
            action = new MatchJournal.Action(nameof(MatchRecord.TryDismantle), player, dismantle);
        }

        return action;
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }
}
