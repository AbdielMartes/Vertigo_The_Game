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
    public void Recover_LegacyJournalPrefix_ReplaysTheSameBoardAndBothPrivateHands()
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

            Assert.Equal((MatchLifecycleStatus.Suspended, 4L), first.Lifecycle);
            Assert.Equal(4, first.Board.Revision);
            Assert.Equal(38, Assert.Single(first.Board.Piles).TopCardNumber);
            Assert.Collection(first.Board.RecentMoves,
                placement => Assert.Equal(2, placement.Revision),
                placement => Assert.Equal(3, placement.Revision));
            Assert.Null(first.Board.TurnDeadlineUtc);
            Assert.Equivalent(first.Board, second.Board, strict: true);
            Assert.Equivalent(first.Hands, second.Hands, strict: true);
            Assert.Equal(first.Lifecycle, second.Lifecycle);
            Assert.Equal(5, Directory.EnumerateFiles(target, "*.event.json").Count());
            Assert.Equal(File.ReadAllBytes(Path.Combine(source, "start.json")),
                File.ReadAllBytes(Path.Combine(target, "start.json")));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static (MatchObservation Board, MatchPrivateHand[] Hands, (MatchLifecycleStatus, long) Lifecycle)
        Replay(string directory)
    {
        using RecoveryDirectory recovery = new(directory);
        InMemoryMatchSessionStarter game = new(new FixedClock(), recovery);
        var (creation, _, players) = Assert.Single(game.GetRecoveredMatches());
        Assert.Equal(Guid.ParseExact(DirectoryName, "N"), creation.MatchId);
        Assert.Equal(creation.PlayerIds, players);
        MatchSyncUpdate? update = game.ReadUpdate(creation.MatchId, creation.InitialHostPlayerId, null);
        Assert.NotNull(update);
        MatchObservation board = MatchReads.Observe(update).Board;
        MatchPrivateHand[] hands = players.Select(player => TestValue.Require(game.GetPrivateHand(creation.MatchId,
            player))).ToArray();
        Assert.Equal(players, hands.Select(hand => hand.PlayerId));
        Assert.All(hands, hand => Assert.Equal(board.Revision, hand.Revision));
        var lifecycle = game.ReadLifecycle(creation.MatchId);
        Assert.NotNull(lifecycle);
        return (board, hands, lifecycle.Value);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return DateTimeOffset.UnixEpoch;
        }
    }
}
