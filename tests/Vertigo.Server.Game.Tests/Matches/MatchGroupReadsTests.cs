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
    public void ReadUpdate_CurrentCursor_ReturnsPiles()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        _ = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.NotNull(initial.Piles);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_ReturnsHand()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        _ = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.NotNull(initial.Hand);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_MatchesBaseRevision()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        _ = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.Equal(initial.Revision, unchanged.BaseRevision);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_LeavesUnsetPiles()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        _ = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.Null(unchanged.Piles);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_LeavesUnsetPlayers()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        _ = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.Null(unchanged.Players);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_LeavesUnsetRecentMoves()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        _ = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.Null(unchanged.RecentMoves);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_LeavesUnsetRounds()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        _ = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.Null(unchanged.Rounds);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_LeavesUnsetTurn()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        _ = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.Null(unchanged.Turn);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_LeavesUnsetPresence()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        _ = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.Null(unchanged.Presence);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_LeavesUnsetVoting()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        _ = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.Null(unchanged.Voting);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_LeavesUnsetHand()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        _ = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.Null(unchanged.Hand);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_MatchesUnchangedBytes()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        _ = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        long unchangedBytes = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        long envelopeBytes = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.Equal(envelopeBytes, unchangedBytes);
    }

    [Fact]
    public void ReadUpdate_CurrentCursor_ConfirmsUnchangedBytes()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        long initialBytes = Measure(() => game.ReadUpdate(match.MatchId, player, null));
        long unchangedBytes = Measure(() => game.ReadUpdate(match.MatchId, player, initial.Cursor));
        _ = Measure(() => new MatchSyncUpdate { Cursor = new MatchSyncCursor() });

        Assert.True(unchangedBytes < initialBytes);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_ConfirmsTryCancel()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        Assert.True(game.TryCancel(match.MatchId));
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_MatchesBaseRevision()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Equal(initial.Revision, update.BaseRevision);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_ReturnsTurn()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.NotNull(update.Turn);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_LeavesUnsetDeadlineUtc()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Null(update.Turn!.DeadlineUtc);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_ReturnsHand()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.NotNull(update.Hand);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_MatchesPlayerId()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Equal(player, update.Hand!.PlayerId);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_MatchesRecyclesRemaining()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Equal(0, update.Hand!.RecyclesRemaining);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_MatchesAvailableActions()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Equal(MatchAvailableActions.None, update.Hand!.AvailableActions);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_RejectsIsInversionAvailable()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.False(update.Hand!.IsInversionAvailable);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_LeavesUnsetPresence()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Null(update.Presence);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_LeavesUnsetVoting()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Null(update.Voting);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_LeavesUnsetPlayers()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Null(update.Players);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_LeavesUnsetPiles()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Null(update.Piles);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_LeavesUnsetRounds()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Null(update.Rounds);
    }

    [Fact]
    public void ReadUpdate_CancelledWithoutBallotsOrDeadlines_LeavesUnsetRecentMoves()
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncUpdate initial = TestValue.Require(game.ReadUpdate(match.MatchId, player, null));

        _ = game.TryCancel(match.MatchId);
        MatchSyncUpdate update = TestValue.Require(game.ReadUpdate(match.MatchId, player, initial.Cursor));

        Assert.Null(update.RecentMoves);
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_MatchesTryVoteToExpel()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(match.MatchId, voter, vote));
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_MatchesMatchIdTryVoteToExpel()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));

        Assert.Equal(MatchExpulsionVoteResult.AlreadyVoted, game.TryVoteToExpel(match.MatchId, voter, vote));
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_ReturnsVoting()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate voted = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));
        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, voter, voted.Cursor));

        Assert.NotNull(voted.Voting);
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_MatchesHand()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate voted = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));
        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, voter, voted.Cursor));

        Assert.Equal(new[] { target }, voted.Hand?.VotedExpulsionTargetIds);
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_ReturnsPublicVoteVoting()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate voted = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        MatchSyncUpdate publicVote = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));
        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, voter, voted.Cursor));

        Assert.NotNull(publicVote.Voting);
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_LeavesUnsetHand()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate voted = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        MatchSyncUpdate publicVote = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));
        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, voter, voted.Cursor));

        Assert.Null(publicVote.Hand);
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_LeavesUnsetPiles()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate voted = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));
        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, voter, voted.Cursor));

        Assert.Null(voted.Piles);
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_LeavesUnsetRecentMoves()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate voted = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));
        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, voter, voted.Cursor));

        Assert.Null(voted.RecentMoves);
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_LeavesUnsetTurn()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate voted = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));
        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, voter, voted.Cursor));

        Assert.Null(voted.Turn);
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_MatchesRevision()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate voted = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));
        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, voter, voted.Cursor));

        Assert.Equal(voted.Revision, unchanged.Revision);
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_LeavesUnsetVoting()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate voted = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));
        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, voter, voted.Cursor));

        Assert.Null(unchanged.Voting);
    }

    [Fact]
    public void ReadUpdate_DuplicateVote_LeavesUnsetUnchangedHand()
    {
        var (game, match) = StartMatch();
        Guid voter = match.InitialHostPlayerId;
        Guid target = match.PlayerIds[1];
        MatchSyncUpdate before = TestValue.Require(game.ReadUpdate(match.MatchId, voter, null));
        MatchSyncUpdate targetBefore = TestValue.Require(game.ReadUpdate(match.MatchId, target, null));
        MatchExpulsionVote vote = new(target, TestValue.Require(before.Voting).Revision);

        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate voted = TestValue.Require(game.ReadUpdate(match.MatchId, voter, before.Cursor));
        _ = TestValue.Require(game.ReadUpdate(match.MatchId, target, targetBefore.Cursor));
        _ = game.TryVoteToExpel(match.MatchId, voter, vote);
        MatchSyncUpdate unchanged = TestValue.Require(game.ReadUpdate(match.MatchId, voter, voted.Cursor));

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
    public void ReadUpdate_UnusableCursor_LeavesUnsetBaseRevision(string fault)
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncCursor known = TestValue.Require(TestValue.Require(game.ReadUpdate(match.MatchId, player,
            null)).Cursor);
        CorruptCursor(TestValue.Require(known), fault);

        MatchSyncUpdate response = TestValue.Require(game.ReadUpdate(match.MatchId, player, known));

        Assert.Null(response.BaseRevision);
    }

    [Theory]
    [InlineData("negative")]
    [InlineData("incomplete")]
    [InlineData("future")]
    [InlineData("future-group")]
    [InlineData("different-match")]
    [InlineData("different-player")]
    [InlineData("different-instance")]
    public void ReadUpdate_UnusableCursor_MatchesMatchId(string fault)
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncCursor known = TestValue.Require(TestValue.Require(game.ReadUpdate(match.MatchId, player,
            null)).Cursor);
        CorruptCursor(TestValue.Require(known), fault);

        MatchSyncUpdate response = TestValue.Require(game.ReadUpdate(match.MatchId, player, known));

        Assert.Equal(match.MatchId, response.MatchId);
    }

    [Theory]
    [InlineData("negative")]
    [InlineData("incomplete")]
    [InlineData("future")]
    [InlineData("future-group")]
    [InlineData("different-match")]
    [InlineData("different-player")]
    [InlineData("different-instance")]
    public void ReadUpdate_UnusableCursor_MatchesPlayerId(string fault)
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncCursor known = TestValue.Require(TestValue.Require(game.ReadUpdate(match.MatchId, player,
            null)).Cursor);
        CorruptCursor(TestValue.Require(known), fault);

        MatchSyncUpdate response = TestValue.Require(game.ReadUpdate(match.MatchId, player, known));

        Assert.Equal(player, response.PlayerId);
    }

    [Theory]
    [InlineData("negative")]
    [InlineData("incomplete")]
    [InlineData("future")]
    [InlineData("future-group")]
    [InlineData("different-match")]
    [InlineData("different-player")]
    [InlineData("different-instance")]
    public void ReadUpdate_UnusableCursor_ReturnsHand(string fault)
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncCursor known = TestValue.Require(TestValue.Require(game.ReadUpdate(match.MatchId, player,
            null)).Cursor);
        CorruptCursor(TestValue.Require(known), fault);

        MatchSyncUpdate response = TestValue.Require(game.ReadUpdate(match.MatchId, player, known));

        Assert.NotNull(response.Hand);
    }

    [Theory]
    [InlineData("negative")]
    [InlineData("incomplete")]
    [InlineData("future")]
    [InlineData("future-group")]
    [InlineData("different-match")]
    [InlineData("different-player")]
    [InlineData("different-instance")]
    public void ReadUpdate_UnusableCursor_MatchesHandPlayerId(string fault)
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncCursor known = TestValue.Require(TestValue.Require(game.ReadUpdate(match.MatchId, player,
            null)).Cursor);
        CorruptCursor(TestValue.Require(known), fault);

        MatchSyncUpdate response = TestValue.Require(game.ReadUpdate(match.MatchId, player, known));

        Assert.Equal(player, response.Hand!.PlayerId);
    }

    [Theory]
    [InlineData("negative")]
    [InlineData("incomplete")]
    [InlineData("future")]
    [InlineData("future-group")]
    [InlineData("different-match")]
    [InlineData("different-player")]
    [InlineData("different-instance")]
    public void ReadUpdate_UnusableCursor_ReturnsPiles(string fault)
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncCursor known = TestValue.Require(TestValue.Require(game.ReadUpdate(match.MatchId, player,
            null)).Cursor);
        CorruptCursor(TestValue.Require(known), fault);

        MatchSyncUpdate response = TestValue.Require(game.ReadUpdate(match.MatchId, player, known));

        Assert.NotNull(response.Piles);
    }

    [Theory]
    [InlineData("negative")]
    [InlineData("incomplete")]
    [InlineData("future")]
    [InlineData("future-group")]
    [InlineData("different-match")]
    [InlineData("different-player")]
    [InlineData("different-instance")]
    public void ReadUpdate_UnusableCursor_ReturnsVoting(string fault)
    {
        var (game, match) = StartMatch();
        Guid player = match.InitialHostPlayerId;
        MatchSyncCursor known = TestValue.Require(TestValue.Require(game.ReadUpdate(match.MatchId, player,
            null)).Cursor);
        CorruptCursor(TestValue.Require(known), fault);

        MatchSyncUpdate response = TestValue.Require(game.ReadUpdate(match.MatchId, player, known));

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
