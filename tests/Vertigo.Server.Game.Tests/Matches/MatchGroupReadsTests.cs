using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Testing;
using Xunit.Abstractions;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchGroupReadsTests
{
    private readonly ITestOutputHelper _output;

    public MatchGroupReadsTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private const int Samples = 256;

    [Fact]
    public void ReadUpdate_CurrentCursor_AllocatesOnlyTheReplyAndCursor()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        long initialBytes = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        long unchangedBytes = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        long envelopeBytes = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.NotNull(initial.Piles);
        Assert.NotNull(initial.Hand);
        Assert.Equal(initial.Revision, unchanged.BaseRevision);
        Assert.Null(unchanged.Piles);
        Assert.Null(unchanged.Players);
        Assert.Null(unchanged.RecentMoves);
        Assert.Null(unchanged.Rounds);
        Assert.Null(unchanged.Turn);
        Assert.Null(unchanged.Presence);
        Assert.Null(unchanged.Voting);
        Assert.Null(unchanged.Hand);
        Assert.Equal(envelopeBytes, unchangedBytes);
        Assert.True(unchangedBytes < initialBytes);
        _output.WriteLine($"Current cursor: {unchangedBytes / Samples} B/read. "
            + $"Initial: {initialBytes / Samples} B/read.");
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_ClosesTurnAndDiscardsPrivateActions()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        Assert.True(game.TryCancel(match.MatchId));
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Equal(initial.Revision, update.BaseRevision);
        Assert.NotNull(update.Turn);
        Assert.Null(update.Turn.DeadlineUtc);
        Assert.NotNull(update.Hand);
        Assert.Equal(player, update.Hand.PlayerId);
        Assert.Equal(0, update.Hand.RecyclesRemaining);
        Assert.Equal(MatchAvailableActions.None, update.Hand.AvailableActions);
        Assert.False(update.Hand.IsInversionAvailable);
        Assert.Null(update.Presence);
        Assert.Null(update.Voting);
        Assert.Null(update.Players);
        Assert.Null(update.Piles);
        Assert.Null(update.Rounds);
        Assert.Null(update.RecentMoves);
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_ChangesOnlyTheBallotAndVoterHandOnce()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(match.MatchId, voter, vote));
        MatchSyncUpdate voted = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        MatchSyncUpdate publicVote = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));
        Assert.Equal(MatchExpulsionVoteResult.AlreadyVoted, game.TryVoteToExpel(match.MatchId, voter, vote));
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, voter, voted.Cursor));

        Assert.NotNull(voted.Voting);
        Assert.Equal(new[] { target }, voted.Hand?.VotedExpulsionTargetIds);
        Assert.NotNull(publicVote.Voting);
        Assert.Null(publicVote.Hand);
        Assert.Null(voted.Piles);
        Assert.Null(voted.RecentMoves);
        Assert.Null(voted.Turn);
        Assert.Equal(voted.Revision, unchanged.Revision);
        Assert.Null(unchanged.Voting);
        Assert.Null(unchanged.Hand);
    }

    [Theory]
    [InlineData("negative")]
    [InlineData("incomplete")]
    [InlineData("future")]
    [InlineData("future-group")]
    [InlineData("different-match")]
    [InlineData("different-player")]
    [InlineData("different-instance")]
    public void ReadUpdate_UnusableCursor_ReturnsAuthorizedInitialGroups(string fault)
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncCursor known = TestValue.Require(TestValue.Require(game.ReadUpdate(match.MatchId, player,
            null)).Cursor);
        CorruptCursor(TestValue.Require(known), fault);

        MatchSyncUpdate response = TestValue.Require(game.ReadUpdate(match.MatchId, player, known));

        Assert.Null(response.BaseRevision);
        Assert.Equal(match.MatchId, response.MatchId);
        Assert.Equal(player, response.PlayerId);
        Assert.NotNull(response.Hand);
        Assert.Equal(player, response.Hand.PlayerId);
        Assert.NotNull(response.Piles);
        Assert.NotNull(response.Voting);
    }

    private static void CorruptCursor(MatchSyncCursor known, string fault)
    {
        switch (fault)
        {
            case "negative":
                known.Revision = -1;
                break;
            case "incomplete":
                known.Rounds = 0;
                break;
            case "future":
                known.Revision++;
                break;
            case "future-group":
                known.Hand++;
                break;
            case "different-match":
                known.MatchId = Guid.NewGuid();
                break;
            case "different-player":
                known.PlayerId = Guid.NewGuid();
                break;
            case "different-instance":
                known.Instance = Guid.NewGuid();
                break;
        }
    }

    private static (InMemoryMatchSessionStarter Game, MatchCreation Match) StartMatch()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid host = Guid.NewGuid();
        MatchCreation match = game.Start(new MatchStartRequest
        {
            HostPlayerId = host,
            PlayerIds = [host, Guid.NewGuid(), Guid.NewGuid()],
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234"
        });
        return (game, match);
    }

    private static long Measure(Func<MatchSyncUpdate?> read)
    {
        GC.KeepAlive(read());
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int index = 0; index < Samples; index++)
        {
            GC.KeepAlive(read());
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
