using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class LegacyMatchRecoveryTests
{
    private const string DirectoryName = "0bc723ac4e2648e09214b8fa756da18d";

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesMatchId()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        Guid expectedId = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(new[] { expectedId, expectedId }, new[] { first.Creation.MatchId, second.Creation.MatchId });
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesActivePlayers()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(first.Creation.PlayerIds, first.ActivePlayers);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesSecondActivePlayers()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(second.Creation.PlayerIds, second.ActivePlayers);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesHands()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(first.ActivePlayers, first.Hands.Select(hand => hand.PlayerId));
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesPlayerIdHands()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(second.ActivePlayers, second.Hands.Select(hand => hand.PlayerId));
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_ExcludesHands()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.DoesNotContain(first.Hands, hand => hand.Revision != first.Board.Revision);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_ExcludesSecondHands()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.DoesNotContain(second.Hands, hand => hand.Revision != second.Board.Revision);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesStatus()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(MatchLifecycleStatus.Suspended, first.Lifecycle.Status);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesRevision()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(4L, first.Lifecycle.Revision);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesBoardRevision()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(4, first.Board.Revision);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_HasOnePiles()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Single(first.Board.Piles);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesTopCardNumber()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(38, first.Board.Piles[0].TopCardNumber);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesRecentMoves()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(new long[] { 2, 3 }, first.Board.RecentMoves.Select(move => move.Revision));
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_LeavesUnsetTurnDeadlineUtc()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Null(first.Board.TurnDeadlineUtc);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_EquivalentBoard()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equivalent(first.Board, second.Board, strict: true);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_EquivalentHands()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equivalent(first.Hands, second.Hands, strict: true);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesLifecycle()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(first.Lifecycle, second.Lifecycle);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesEventCount()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(5, eventCount);
    }

    [Fact]
    public void Recover_LegacyJournalPrefix_MatchesRecoveredStart()
    {
        var (first, second, eventCount, originalStart, recoveredStart) = ReadReplays();
        _ = Guid.ParseExact(DirectoryName, "N");

        Assert.Equal(originalStart, recoveredStart);
    }

    private static (
        (MatchCreation Creation, Guid[] ActivePlayers, MatchObservation Board, MatchPrivateHand[] Hands,
            (MatchLifecycleStatus Status, long Revision) Lifecycle) First,
        (MatchCreation Creation, Guid[] ActivePlayers, MatchObservation Board, MatchPrivateHand[] Hands,
            (MatchLifecycleStatus Status, long Revision) Lifecycle) Second,
        int EventCount, byte[] OriginalStart, byte[] RecoveredStart) ReadReplays()
    {
        const string Format = "matches-v1";
        string source = Path.Combine(AppContext.BaseDirectory, "Fixtures", Format, DirectoryName);
        DirectoryInfo root = Directory.CreateTempSubdirectory("vertigo-replay-");
        try
        {
            string target = Path.Combine(root.FullName, Format, DirectoryName);
            Directory.CreateDirectory(target);
            foreach (string file in Directory.EnumerateFiles(source))
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
            }

            var first = Replay(root.FullName);
            var second = Replay(root.FullName);
            return (first, second, Directory.EnumerateFiles(target, "*.event.json").Count(),
                File.ReadAllBytes(Path.Combine(source, "start.json")),
                File.ReadAllBytes(Path.Combine(target, "start.json")));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static (MatchCreation Creation, Guid[] ActivePlayers, MatchObservation Board, MatchPrivateHand[] Hands,
        (MatchLifecycleStatus Status, long Revision) Lifecycle) Replay(string directory)
    {
        using RecoveryDirectory recovery = new(directory);
        InMemoryMatchSessionStarter game = new(new FixedClock(), recovery);
        var (creation, _, players) = game.GetRecoveredMatches().Single();
        MatchSyncUpdate update = TestValue.Require(
            game.ReadUpdate(creation.MatchId, creation.InitialHostPlayerId, null));
        MatchObservation board = MatchReads.Observe(update).Board;
        MatchPrivateHand[] hands = players.Select(player => TestValue.Require(game.GetPrivateHand(creation.MatchId,
            player))).ToArray();

        return (creation, players.ToArray(), board, hands, TestValue.Require(game.ReadLifecycle(creation.MatchId)));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return DateTimeOffset.UnixEpoch;
        }
    }
}
