using System.Text.Json;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Server.Game.Matches.Recovery;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchExpulsionVoteTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesExpulsionVotesRequired()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        clock.Now = Start.AddSeconds(7);

        Assert.Equal(2, initial.ExpulsionVotesRequired);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);

        Assert.Equal(MatchExpulsionVoteResult.InvalidTarget, game.TryVoteToExpel(initial.MatchId, target, vote));
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesMatchIdTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(initial.MatchId, next, vote));
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesGameTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        Assert.Equal(MatchExpulsionVoteResult.AlreadyVoted, game.TryVoteToExpel(initial.MatchId, next, vote));
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_HasOneExpulsionVotes()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        MatchExpulsionVoteSummary count = Assert.Single(pending.ExpulsionVotes);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesTargetPlayerId()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        MatchExpulsionVoteSummary count = pending.ExpulsionVotes.First();

        Assert.Equal(target, count.TargetPlayerId);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesVoteCount()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        MatchExpulsionVoteSummary count = pending.ExpulsionVotes.First();

        Assert.Equal(1, count.VoteCount);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesRevision()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();

        Assert.Equal(initial.Revision + 1, pending.Revision);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesTurnDeadlineUtc()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();

        Assert.Equal(initial.TurnDeadlineUtc, pending.TurnDeadlineUtc);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_LeavesEmptyRecentMoves()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();

        Assert.Empty(pending.RecentMoves);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesVotingRevision()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        MatchPrivateHand votedHand = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));

        Assert.Equal(pending.VotingRevision, votedHand.VotingRevision);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesSingle()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        MatchPrivateHand votedHand = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));

        Assert.Equal(target, votedHand.VotedExpulsionTargetIds.First());
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_HasOneVotedExpulsionTargetIds()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        _ = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        MatchPrivateHand votedHand = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));

        Assert.Single(votedHand.VotedExpulsionTargetIds);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_LeavesEmptyVotedExpulsionTargetIds()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));

        Assert.Empty(TestValue.Require(game.GetPrivateHand(initial.MatchId, other)).VotedExpulsionTargetIds);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesInitialTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));

        Assert.Equal(MatchExpulsionVoteResult.Expelled, game.TryVoteToExpel(initial.MatchId, other, vote));
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesCurrentTurnPlayerId()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Equal(next, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesAfterTurnDeadlineUtc()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Equal(clock.Now + (TestValue.Require(initial.TurnDeadlineUtc) - Start), after.TurnDeadlineUtc);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesAfterRevision()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Equal(initial.Revision + 2, after.Revision);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesExpelledPlayerIdsSingle()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Equal(target, after.ExpelledPlayerIds.First());
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_HasOneExpelledPlayerIds()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Single(after.ExpelledPlayerIds);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesExpelledByVotePlayerIdsSingle()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Equal(target, after.ExpelledByVotePlayerIds.First());
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_HasOneExpelledByVotePlayerIds()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Single(after.ExpelledByVotePlayerIds);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesActionKind()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Equal(MatchBoardActionKind.ExpelledByVote, after.RecentMoves.First().ActionKind);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_HasOneRecentMoves()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Single(after.RecentMoves);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_LeavesEmptyExpulsionVotes()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Empty(after.ExpulsionVotes);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_LeavesUnsetGetPrivateHand()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        _ = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Null(game.GetPrivateHand(initial.MatchId, target));
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_MatchesAfterHandVotingRevision()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));
        MatchPrivateHand afterHand = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));

        Assert.Equal(after.VotingRevision, afterHand.VotingRevision);
    }

    [Fact]
    public void TryVoteToExpel_ThreePlayers_LeavesEmptyAfterHandVotedExpulsionTargetIds()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 3);
        Guid target = initial.CurrentTurnPlayerId;
        Guid[] playerOrder = initial.Players.Select(player => player.PlayerId).ToArray();
        Guid next = playerOrder[(Array.IndexOf(playerOrder, target) + 1) % playerOrder.Length];
        Guid other = playerOrder.Single(playerId => playerId != target && playerId != next);
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(7);
        _ = game.TryVoteToExpel(initial.MatchId, target, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);
        _ = game.TryVoteToExpel(initial.MatchId, next, vote);

        MatchObservation pending = TestValue.Require(game.ReadBoard(initial.MatchId));
        _ = pending.ExpulsionVotes.First();
        _ = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));
        _ = game.TryVoteToExpel(initial.MatchId, other, vote);

        _ = TestValue.Require(game.ReadBoard(initial.MatchId));
        MatchPrivateHand afterHand = TestValue.Require(game.GetPrivateHand(initial.MatchId, next));

        Assert.Empty(afterHand.VotedExpulsionTargetIds);
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_MatchesExpulsionVotesRequired()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        _ = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        clock.Now = Start.AddSeconds(12);

        Assert.Equal(3, initial.ExpulsionVotesRequired);
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_MatchesTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        Guid[] voters = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        clock.Now = Start.AddSeconds(12);
        MatchExpulsionVote oldVoteForAnotherPlayer = new(voters[1], initial.VotingRevision);

        Assert.Equal(MatchExpulsionVoteResult.Recorded,
            game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer));
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_MatchesMatchIdTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        Guid[] voters = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(12);
        MatchExpulsionVote oldVoteForAnotherPlayer = new(voters[1], initial.VotingRevision);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer);

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(initial.MatchId, voters[0], vote));
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_MatchesGameTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        Guid[] voters = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(12);
        MatchExpulsionVote oldVoteForAnotherPlayer = new(voters[1], initial.VotingRevision);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], vote);

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(initial.MatchId, voters[1], vote));
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_LeavesEmptyExpelledPlayerIds()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        Guid[] voters = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(12);
        MatchExpulsionVote oldVoteForAnotherPlayer = new(voters[1], initial.VotingRevision);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[1], vote);

        Assert.Empty(TestValue.Require(game.ReadBoard(initial.MatchId)).ExpelledPlayerIds);
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_MatchesInitialTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        Guid[] voters = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(12);
        MatchExpulsionVote oldVoteForAnotherPlayer = new(voters[1], initial.VotingRevision);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[1], vote);

        Assert.Equal(MatchExpulsionVoteResult.Expelled, game.TryVoteToExpel(initial.MatchId, voters[2], vote));
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_MatchesCurrentTurnPlayerId()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        Guid[] voters = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(12);
        MatchExpulsionVote oldVoteForAnotherPlayer = new(voters[1], initial.VotingRevision);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[1], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[2], vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Equal(initial.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_MatchesTurnDeadlineUtc()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        Guid[] voters = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(12);
        MatchExpulsionVote oldVoteForAnotherPlayer = new(voters[1], initial.VotingRevision);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[1], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[2], vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Equal(initial.TurnDeadlineUtc, after.TurnDeadlineUtc);
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_MatchesVotingRevision()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        Guid[] voters = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(12);
        MatchExpulsionVote oldVoteForAnotherPlayer = new(voters[1], initial.VotingRevision);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[1], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[2], vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Equal(initial.VotingRevision + 1, after.VotingRevision);
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_LeavesEmptyExpulsionVotes()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        Guid[] voters = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(12);
        MatchExpulsionVote oldVoteForAnotherPlayer = new(voters[1], initial.VotingRevision);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[1], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[2], vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Empty(after.ExpulsionVotes);
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_MatchesVotersTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        Guid[] voters = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(12);
        MatchExpulsionVote oldVoteForAnotherPlayer = new(voters[1], initial.VotingRevision);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[1], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[2], vote);

        _ = TestValue.Require(game.ReadBoard(initial.MatchId));

        Assert.Equal(MatchExpulsionVoteResult.StaleVotingRevision,
            game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer));
    }

    [Fact]
    public void TryVoteToExpel_FourPlayers_MatchesVotingRevisionTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation initial = StartMatch(game, 4);
        Guid target = initial.Players.First(player => player.PlayerId != initial.CurrentTurnPlayerId).PlayerId;
        Guid[] voters = initial.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, initial.VotingRevision);
        clock.Now = Start.AddSeconds(12);
        MatchExpulsionVote oldVoteForAnotherPlayer = new(voters[1], initial.VotingRevision);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer);
        _ = game.TryVoteToExpel(initial.MatchId, voters[0], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[1], vote);
        _ = game.TryVoteToExpel(initial.MatchId, voters[2], vote);

        MatchObservation after = TestValue.Require(game.ReadBoard(initial.MatchId));

        _ = game.TryVoteToExpel(initial.MatchId, voters[0], oldVoteForAnotherPlayer);

        Assert.Equal(MatchExpulsionVoteResult.InvalidVoter,
            game.TryVoteToExpel(initial.MatchId, target, new MatchExpulsionVote(voters[1], after.VotingRevision)));
    }

    [Fact]
    public void TryVoteToExpel_ConcurrentVotesWithSameRevision_HasOneResults()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        MatchExpulsionVoteResult[] results = new MatchExpulsionVoteResult[voters.Length];

        Parallel.For(0, voters.Length, index =>
        {
            results[index] = game.TryVoteToExpel(board.MatchId, voters[index], vote);
        });

        Assert.Single(results, result => result == MatchExpulsionVoteResult.Recorded);
    }

    [Fact]
    public void TryVoteToExpel_ConcurrentVotesWithSameRevision_HasOneResultsResults()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        MatchExpulsionVoteResult[] results = new MatchExpulsionVoteResult[voters.Length];

        Parallel.For(0, voters.Length, index =>
        {
            results[index] = game.TryVoteToExpel(board.MatchId, voters[index], vote);
        });

        Assert.Single(results, result => result == MatchExpulsionVoteResult.Expelled);
    }

    [Fact]
    public void TryVoteToExpel_ConcurrentVotesWithSameRevision_MatchesRevision()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        MatchExpulsionVoteResult[] results = new MatchExpulsionVoteResult[voters.Length];

        Parallel.For(0, voters.Length, index =>
        {
            results[index] = game.TryVoteToExpel(board.MatchId, voters[index], vote);
        });
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Equal(board.Revision + 2, after.Revision);
    }

    [Fact]
    public void TryVoteToExpel_ConcurrentVotesWithSameRevision_MatchesVotingRevision()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        MatchExpulsionVoteResult[] results = new MatchExpulsionVoteResult[voters.Length];

        Parallel.For(0, voters.Length, index =>
        {
            results[index] = game.TryVoteToExpel(board.MatchId, voters[index], vote);
        });
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Equal(board.VotingRevision + 1, after.VotingRevision);
    }

    [Fact]
    public void TryVoteToExpel_ConcurrentVotesWithSameRevision_MatchesSingle()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        MatchExpulsionVoteResult[] results = new MatchExpulsionVoteResult[voters.Length];

        Parallel.For(0, voters.Length, index =>
        {
            results[index] = game.TryVoteToExpel(board.MatchId, voters[index], vote);
        });
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Equal(target, after.ExpelledPlayerIds.First());
    }

    [Fact]
    public void TryVoteToExpel_ConcurrentVotesWithSameRevision_HasOneExpelledPlayerIds()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        MatchExpulsionVoteResult[] results = new MatchExpulsionVoteResult[voters.Length];

        Parallel.For(0, voters.Length, index =>
        {
            results[index] = game.TryVoteToExpel(board.MatchId, voters[index], vote);
        });
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Single(after.ExpelledPlayerIds);
    }

    [Fact]
    public void TryVoteToExpel_ConcurrentVotesWithSameRevision_MatchesActionKind()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        MatchExpulsionVoteResult[] results = new MatchExpulsionVoteResult[voters.Length];

        Parallel.For(0, voters.Length, index =>
        {
            results[index] = game.TryVoteToExpel(board.MatchId, voters[index], vote);
        });
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Equal(MatchBoardActionKind.ExpelledByVote, after.RecentMoves.First().ActionKind);
    }

    [Fact]
    public void TryVoteToExpel_ConcurrentVotesWithSameRevision_HasOneRecentMoves()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        MatchExpulsionVoteResult[] results = new MatchExpulsionVoteResult[voters.Length];

        Parallel.For(0, voters.Length, index =>
        {
            results[index] = game.TryVoteToExpel(board.MatchId, voters[index], vote);
        });
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Single(after.RecentMoves);
    }

    [Fact]
    public void TryVoteToExpel_ConcurrentVotesWithSameRevision_LeavesEmptyExpulsionVotes()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        MatchExpulsionVoteResult[] results = new MatchExpulsionVoteResult[voters.Length];

        Parallel.For(0, voters.Length, index =>
        {
            results[index] = game.TryVoteToExpel(board.MatchId, voters[index], vote);
        });
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Empty(after.ExpulsionVotes);
    }

    [Fact]
    public void TryVoteToExpel_TwoPlayers_MatchesResultTooFewPlayers()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 2);
        Guid voter = board.Players[0].PlayerId;
        Guid target = board.Players[1].PlayerId;

        MatchExpulsionVoteResult result = game.TryVoteToExpel(
            board.MatchId, voter, new MatchExpulsionVote(target, board.VotingRevision));

        Assert.Equal(MatchExpulsionVoteResult.TooFewPlayers, result);
    }

    [Fact]
    public void TryVoteToExpel_TwoPlayers_MatchesRevisionRevision()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 2);
        Guid voter = board.Players[0].PlayerId;
        Guid target = board.Players[1].PlayerId;

        MatchExpulsionVoteResult result = game.TryVoteToExpel(
            board.MatchId, voter, new MatchExpulsionVote(target, board.VotingRevision));

        Assert.Equal(board.Revision, TestValue.Require(game.ReadBoard(board.MatchId)).Revision);
    }

    [Fact]
    public void TryVoteToExpel_TwoPlayers_LeavesExpulsionVotesEmpty()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 2);
        Guid voter = board.Players[0].PlayerId;
        Guid target = board.Players[1].PlayerId;

        MatchExpulsionVoteResult result = game.TryVoteToExpel(
            board.MatchId, voter, new MatchExpulsionVote(target, board.VotingRevision));

        Assert.Empty(TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes);
    }

    [Fact]
    public void TryVoteToExpel_AtGraceExpiry_MatchesTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(board.MatchId, voters[0], vote));
    }

    [Fact]
    public void TryVoteToExpel_AtGraceExpiry_MatchesTryExpireTurn()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], vote);
        clock.Now = TestValue.Require(board.TurnDeadlineUtc);

        Assert.Equal(target, game.TryExpireTurn(board.MatchId));
    }

    [Fact]
    public void TryVoteToExpel_AtGraceExpiry_ConfirmsTurnExpired()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], vote);
        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = TestValue.Require(game.ReadBoard(board.MatchId)).PresenceDeadlinesUtc[target];
        MatchExpulsionVoteResult result = default;
        Guid? expired = null;

        Parallel.Invoke(
            () => result = game.TryVoteToExpel(board.MatchId, voters[1], vote),
            () => expired = game.TryExpireTurn(board.MatchId));

        Assert.True(result is MatchExpulsionVoteResult.TurnExpired or MatchExpulsionVoteResult.StaleVotingRevision);
    }

    [Fact]
    public void TryVoteToExpel_AtGraceExpiry_MatchesExpired()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], vote);
        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = TestValue.Require(game.ReadBoard(board.MatchId)).PresenceDeadlinesUtc[target];
        MatchExpulsionVoteResult result = default;
        Guid? expired = null;

        Parallel.Invoke(
            () => result = game.TryVoteToExpel(board.MatchId, voters[1], vote),
            () => expired = game.TryExpireTurn(board.MatchId));

        Assert.Equal(target, expired);
    }

    [Fact]
    public void TryVoteToExpel_AtGraceExpiry_MatchesRevision()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], vote);
        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = TestValue.Require(game.ReadBoard(board.MatchId)).PresenceDeadlinesUtc[target];
        MatchExpulsionVoteResult result = default;
        Guid? expired = null;

        Parallel.Invoke(
            () => result = game.TryVoteToExpel(board.MatchId, voters[1], vote),
            () => expired = game.TryExpireTurn(board.MatchId));
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Equal(board.Revision + 3, after.Revision);
    }

    [Fact]
    public void TryVoteToExpel_AtGraceExpiry_MatchesSingle()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], vote);
        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = TestValue.Require(game.ReadBoard(board.MatchId)).PresenceDeadlinesUtc[target];
        MatchExpulsionVoteResult result = default;
        Guid? expired = null;

        Parallel.Invoke(
            () => result = game.TryVoteToExpel(board.MatchId, voters[1], vote),
            () => expired = game.TryExpireTurn(board.MatchId));
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Equal(target, after.ExpelledPlayerIds.First());
    }

    [Fact]
    public void TryVoteToExpel_AtGraceExpiry_HasOneExpelledPlayerIds()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], vote);
        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = TestValue.Require(game.ReadBoard(board.MatchId)).PresenceDeadlinesUtc[target];
        MatchExpulsionVoteResult result = default;
        Guid? expired = null;

        Parallel.Invoke(
            () => result = game.TryVoteToExpel(board.MatchId, voters[1], vote),
            () => expired = game.TryExpireTurn(board.MatchId));
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Single(after.ExpelledPlayerIds);
    }

    [Fact]
    public void TryVoteToExpel_AtGraceExpiry_MatchesActionKind()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], vote);
        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = TestValue.Require(game.ReadBoard(board.MatchId)).PresenceDeadlinesUtc[target];
        MatchExpulsionVoteResult result = default;
        Guid? expired = null;

        Parallel.Invoke(
            () => result = game.TryVoteToExpel(board.MatchId, voters[1], vote),
            () => expired = game.TryExpireTurn(board.MatchId));
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Equal(MatchBoardActionKind.TurnExpired, after.RecentMoves.Last().ActionKind);
    }

    [Fact]
    public void TryVoteToExpel_AtGraceExpiry_LeavesEmptyExpulsionVotes()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote vote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], vote);
        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = TestValue.Require(game.ReadBoard(board.MatchId)).PresenceDeadlinesUtc[target];
        MatchExpulsionVoteResult result = default;
        Guid? expired = null;

        Parallel.Invoke(
            () => result = game.TryVoteToExpel(board.MatchId, voters[1], vote),
            () => expired = game.TryExpireTurn(board.MatchId));
        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = after.RecentMoves.Last().ActionKind;

        Assert.Empty(after.ExpulsionVotes);
    }

    [Fact]
    public void TryVoteToExpel_DuringAnotherPlayersTurn_RecordsVote()
    {
        var (vote, _, _, _) = PlayAfterVote();

        Assert.Equal(MatchExpulsionVoteResult.Recorded, vote);
    }

    [Fact]
    public void TryPlay_WhenOnlyAVoteChangedRevision_AppliesCurrentAction()
    {
        var (_, applied, _, _) = PlayAfterVote();

        Assert.True(applied);
    }

    [Fact]
    public void TryPlay_AfterVoteAndAction_RejectsActionReplay()
    {
        var (_, _, stale, _) = PlayAfterVote();

        Assert.True(stale);
    }

    [Fact]
    public void TryPlay_AfterVoteAndAction_AdvancesTwoRevisions()
    {
        var (_, _, _, revisions) = PlayAfterVote();

        Assert.Equal(2, revisions);
    }

    private static (MatchExpulsionVoteResult Vote, bool Applied, bool Stale, long Revisions) PlayAfterVote()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid active = board.CurrentTurnPlayerId;
        Guid voter = board.Players.First(player => player.PlayerId != active).PlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(board.MatchId, active));
        (int Card, int Pile) position = (from card in hand.Cards
                                        from pile in board.Piles
                                        where pile.TopCardNumber is int top && MatchPlacementRules.IsValid(top, card)
                                        select (card, pile.Position)).FirstOrDefault();
        MatchExpulsionVoteResult vote =
            game.TryVoteToExpel(board.MatchId, voter, new MatchExpulsionVote(active, board.VotingRevision));
        bool applied;
        bool stale;
        if (position.Pile == 0)
        {
            MatchDismantle move = new(1, board.Revision);
            applied = game.TryDismantle(board.MatchId, active, move) == MatchDismantleResult.Applied;
            stale = game.TryDismantle(board.MatchId, active, move) == MatchDismantleResult.StaleRevision;
        }
        else
        {
            MatchPlacement move = new(position.Card, position.Pile, board.Revision);
            applied = game.TryPlace(board.MatchId, active, move) == MatchPlacementResult.Applied;
            stale = game.TryPlace(board.MatchId, active, move) == MatchPlacementResult.StaleRevision;
        }

        return (vote, applied, stale, TestValue.Require(game.ReadBoard(board.MatchId)).Revision - board.Revision);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(board.MatchId, voters[0], request));
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_HasOneExpulsionVotes()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = Assert.Single(TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesMatchIdTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };

        Assert.Equal(MatchExpulsionVoteResult.InvalidTarget, game.TryVoteToExpel(board.MatchId, target, reject));
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesGameTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);

        Assert.Equal(MatchExpulsionVoteResult.AlreadyVoted, game.TryVoteToExpel(board.MatchId, voters[0], reject));
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesBoardTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(board.MatchId, voters[1], reject));
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_HasOneAfterExpulsionVotes()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = Assert.Single(after.ExpulsionVotes);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_ConfirmsIsRejected()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        Assert.True(closed.IsRejected);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesVoteCount()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        Assert.Equal(1, closed.VoteCount);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesRejectedCount()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        Assert.Equal(1, closed.RejectedCount);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_LeavesEmptyExpelledPlayerIds()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = after.ExpulsionVotes.First();

        Assert.Empty(after.ExpelledPlayerIds);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_LeavesEmptyRecentMoves()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = after.ExpulsionVotes.First();

        Assert.Empty(after.RecentMoves);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesSingle()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = after.ExpulsionVotes.First();

        Assert.Equal(target, TestValue.Require(game.GetPrivateHand(board.MatchId,
            voters[1])).VotedExpulsionTargetIds.First());
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_HasOneVotedExpulsionTargetIds()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = after.ExpulsionVotes.First();

        Assert.Single(TestValue.Require(game.GetPrivateHand(board.MatchId,
            voters[1])).VotedExpulsionTargetIds);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesVotersTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = after.ExpulsionVotes.First();

        Assert.Equal(MatchExpulsionVoteResult.StaleVotingRevision,
            game.TryVoteToExpel(board.MatchId, voters[0], request));
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesLegacyVoteTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = after.ExpulsionVotes.First();

        MatchExpulsionVote legacyVote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);

        Assert.Equal(MatchExpulsionVoteResult.StaleVotingRevision,
            game.TryVoteToExpel(board.MatchId, voters[1], legacyVote));
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesRevision()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = after.ExpulsionVotes.First();

        MatchExpulsionVote legacyVote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);

        Assert.Equal(after.Revision, TestValue.Require(game.ReadBoard(board.MatchId)).Revision);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesReopenTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        MatchExpulsionVote legacyVote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);

        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = Start.AddSeconds(60);
        MatchExpulsionVote reopen = request with { BallotId = closed.BallotId };

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(board.MatchId, voters[0], reopen));
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesRejectTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        MatchExpulsionVote legacyVote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);

        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = Start.AddSeconds(60);
        MatchExpulsionVote reopen = request with { BallotId = closed.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reopen);

        Assert.Equal(
            MatchExpulsionVoteResult.StaleVotingRevision,
            game.TryVoteToExpel(board.MatchId, voters[1], reject));
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesTryVoteToExpelStaleVotingRevision()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        MatchExpulsionVote legacyVote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);

        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = Start.AddSeconds(60);
        MatchExpulsionVote reopen = request with { BallotId = closed.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reopen);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        Assert.Equal(MatchExpulsionVoteResult.StaleVotingRevision,
            game.TryVoteToExpel(board.MatchId, voters[1], legacyVote));
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_HasOneRequireExpulsionVotes()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        MatchExpulsionVote legacyVote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);

        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = Start.AddSeconds(60);
        MatchExpulsionVote reopen = request with { BallotId = closed.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reopen);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);
        MatchExpulsionVoteSummary reopened = Assert.Single(TestValue.Require(game.ReadBoard(
            board.MatchId)).ExpulsionVotes);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_ChangesBallotId()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        MatchExpulsionVote legacyVote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);

        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = Start.AddSeconds(60);
        MatchExpulsionVote reopen = request with { BallotId = closed.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reopen);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);
        MatchExpulsionVoteSummary reopened = TestValue.Require(game.ReadBoard(
            board.MatchId)).ExpulsionVotes.First();

        Assert.NotEqual(open.BallotId, reopened.BallotId);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_RejectsIsRejected()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        MatchExpulsionVote legacyVote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);

        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = Start.AddSeconds(60);
        MatchExpulsionVote reopen = request with { BallotId = closed.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reopen);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);
        MatchExpulsionVoteSummary reopened = TestValue.Require(game.ReadBoard(
            board.MatchId)).ExpulsionVotes.First();

        Assert.False(reopened.IsRejected);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesReopenedVoteCount()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        MatchExpulsionVote legacyVote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);

        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = Start.AddSeconds(60);
        MatchExpulsionVote reopen = request with { BallotId = closed.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reopen);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);
        MatchExpulsionVoteSummary reopened = TestValue.Require(game.ReadBoard(
            board.MatchId)).ExpulsionVotes.First();

        Assert.Equal(1, reopened.VoteCount);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesReopenedRejectedCount()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        MatchExpulsionVote legacyVote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);

        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = Start.AddSeconds(60);
        MatchExpulsionVote reopen = request with { BallotId = closed.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reopen);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);
        MatchExpulsionVoteSummary reopened = TestValue.Require(game.ReadBoard(
            board.MatchId)).ExpulsionVotes.First();

        Assert.Equal(0, reopened.RejectedCount);
    }

    [Fact]
    public void TryVoteToExpel_RejectedBallot_MatchesAcceptTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision, MatchExpulsionDecision.Request);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, target, reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);

        MatchObservation after = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchExpulsionVoteSummary closed = after.ExpulsionVotes.First();

        MatchExpulsionVote legacyVote = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);

        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = Start.AddSeconds(60);
        MatchExpulsionVote reopen = request with { BallotId = closed.BallotId };
        _ = game.TryVoteToExpel(board.MatchId, voters[0], reopen);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], legacyVote);
        MatchExpulsionVoteSummary reopened = TestValue.Require(game.ReadBoard(
            board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote accept = new(target, board.VotingRevision,
            MatchExpulsionDecision.Accept) { BallotId = reopened.BallotId };

        Assert.Equal(MatchExpulsionVoteResult.Expelled, game.TryVoteToExpel(board.MatchId, voters[1], accept));
    }

    [Fact]
    public void TryVoteToExpel_FivePlayers_MatchesExpulsionVotesRequired()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 5);
        Guid target = board.CurrentTurnPlayerId;
        _ = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();

        Assert.Equal(3, board.ExpulsionVotesRequired);
    }

    [Fact]
    public void TryVoteToExpel_FivePlayers_MatchesTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 5);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(
            board.MatchId, voters[0], new MatchExpulsionVote(
                target,
                board.VotingRevision,
                MatchExpulsionDecision.Request)));
    }

    [Fact]
    public void TryVoteToExpel_FivePlayers_HasOneExpulsionVotes()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 5);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        _ = game.TryVoteToExpel(
            board.MatchId, voters[0], new MatchExpulsionVote(
                target,
                board.VotingRevision,
                MatchExpulsionDecision.Request));
        MatchExpulsionVoteSummary open = Assert.Single(TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes);
    }

    [Fact]
    public void TryVoteToExpel_FivePlayers_MatchesMatchIdTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 5);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        _ = game.TryVoteToExpel(
            board.MatchId, voters[0], new MatchExpulsionVote(
                target,
                board.VotingRevision,
                MatchExpulsionDecision.Request));
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(board.MatchId, voters[1], reject));
    }

    [Fact]
    public void TryVoteToExpel_FivePlayers_HasOneRequireExpulsionVotes()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 5);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        _ = game.TryVoteToExpel(
            board.MatchId, voters[0], new MatchExpulsionVote(
                target,
                board.VotingRevision,
                MatchExpulsionDecision.Request));
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };

        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);
        MatchExpulsionVoteSummary pending = Assert.Single(TestValue.Require(game.ReadBoard(
            board.MatchId)).ExpulsionVotes);
    }

    [Fact]
    public void TryVoteToExpel_FivePlayers_RejectsIsRejected()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 5);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        _ = game.TryVoteToExpel(
            board.MatchId, voters[0], new MatchExpulsionVote(
                target,
                board.VotingRevision,
                MatchExpulsionDecision.Request));
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };

        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);
        MatchExpulsionVoteSummary pending = TestValue.Require(game.ReadBoard(
            board.MatchId)).ExpulsionVotes.First();

        Assert.False(pending.IsRejected);
    }

    [Fact]
    public void TryVoteToExpel_FivePlayers_MatchesRejectedCount()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 5);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        _ = game.TryVoteToExpel(
            board.MatchId, voters[0], new MatchExpulsionVote(
                target,
                board.VotingRevision,
                MatchExpulsionDecision.Request));
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };

        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);
        MatchExpulsionVoteSummary pending = TestValue.Require(game.ReadBoard(
            board.MatchId)).ExpulsionVotes.First();

        Assert.Equal(1, pending.RejectedCount);
    }

    [Fact]
    public void TryVoteToExpel_FivePlayers_MatchesGameTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 5);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        _ = game.TryVoteToExpel(
            board.MatchId, voters[0], new MatchExpulsionVote(
                target,
                board.VotingRevision,
                MatchExpulsionDecision.Request));
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };

        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);
        _ = TestValue.Require(game.ReadBoard(
            board.MatchId)).ExpulsionVotes.First();

        MatchExpulsionVote accept = reject with { Decision = MatchExpulsionDecision.Accept };

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(board.MatchId, voters[2], accept));
    }

    [Fact]
    public void TryVoteToExpel_FivePlayers_MatchesBoardTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 5);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        _ = game.TryVoteToExpel(
            board.MatchId, voters[0], new MatchExpulsionVote(
                target,
                board.VotingRevision,
                MatchExpulsionDecision.Request));
        MatchExpulsionVoteSummary open = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.First();
        MatchExpulsionVote reject = new(target, board.VotingRevision,
            MatchExpulsionDecision.Reject) { BallotId = open.BallotId };

        _ = game.TryVoteToExpel(board.MatchId, voters[1], reject);
        _ = TestValue.Require(game.ReadBoard(
            board.MatchId)).ExpulsionVotes.First();

        MatchExpulsionVote accept = reject with { Decision = MatchExpulsionDecision.Accept };
        _ = game.TryVoteToExpel(board.MatchId, voters[2], accept);

        Assert.Equal(MatchExpulsionVoteResult.Expelled, game.TryVoteToExpel(board.MatchId, voters[3], accept));
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_MatchesTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(board.MatchId, voters[0], request));
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_ReturnsReadBoard()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchObservation recorded = Assert.IsType<MatchObservation>(game.ReadBoard(board.MatchId));
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_MatchesMatchIdTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        Assert.Equal(MatchExpulsionVoteResult.AlreadyVoted, game.TryVoteToExpel(board.MatchId, voters[0], request));
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_ReturnsMatchIdReadBoard()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchObservation duplicate = Assert.IsType<MatchObservation>(game.ReadBoard(board.MatchId));
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_MatchesGameTryVoteToExpel()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        Assert.Equal(MatchExpulsionVoteResult.Expelled, game.TryVoteToExpel(board.MatchId, voters[1], request));
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_ReturnsGameReadBoard()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], request);
        MatchObservation confirmed = Assert.IsType<MatchObservation>(game.ReadBoard(board.MatchId));
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_MatchesRevision()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchObservation recorded = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchObservation duplicate = ((MatchObservation)game.ReadBoard(board.MatchId)!);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        Assert.Equal(recorded.Revision, duplicate.Revision);
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_MatchesVotingRevision()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchObservation recorded = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchObservation duplicate = ((MatchObservation)game.ReadBoard(board.MatchId)!);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        Assert.Equal(recorded.VotingRevision, duplicate.VotingRevision);
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_LeavesEmptyRecentMoves()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchObservation duplicate = ((MatchObservation)game.ReadBoard(board.MatchId)!);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        Assert.Empty(duplicate.RecentMoves);
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_MatchesConfirmedRevision()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        MatchObservation recorded = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], request);
        MatchObservation confirmed = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        Assert.Equal(recorded.Revision + 1, confirmed.Revision);
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_MatchesActionKind()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], request);
        MatchObservation confirmed = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        Assert.Equal(MatchBoardActionKind.ExpelledByVote, confirmed.RecentMoves.First().ActionKind);
    }

    [Fact]
    public void TryVoteToExpel_DuplicateThenMajority_HasOneRecentMoves()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation board = StartMatch(game, 3);
        Guid target = board.CurrentTurnPlayerId;
        Guid[] voters = board.Players.Select(player => player.PlayerId).Where(id => id != target).ToArray();
        MatchExpulsionVote request = new(target, board.VotingRevision);
        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        _ = game.TryVoteToExpel(board.MatchId, voters[0], request);
        _ = ((MatchObservation)game.ReadBoard(board.MatchId)!);
        _ = game.TryVoteToExpel(board.MatchId, voters[1], request);
        MatchObservation confirmed = ((MatchObservation)game.ReadBoard(board.MatchId)!);

        Assert.Single(confirmed.RecentMoves);
    }

    [Fact]
    public void TryVoteToExpel_TwoPlayersWithoutMajority_DoesNotExpelOrAwardWin()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid voter = before.Players[0].PlayerId;
        MatchExpulsionVote vote = new(before.Players[1].PlayerId, before.VotingRevision,
            MatchExpulsionDecision.Request);

        var result = game.TryVoteToExpel(before.MatchId, voter, vote);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal((MatchExpulsionVoteResult.TooFewPlayers, before.Revision, 0, 0, 0),
            (result, after.Revision, after.ExpulsionVotes.Count, after.ExpelledPlayerIds.Count, after.WinnerIds.Count));
    }

    [Theory]
    [InlineData(59, MatchExpulsionVoteResult.Cooldown)]
    [InlineData(60, MatchExpulsionVoteResult.Recorded)]
    public void TryVoteToExpel_ReconnectionDuringWait_PreservesOriginalDeadline(
        int seconds, MatchExpulsionVoteResult expected)
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation board = StartMatch(game, 4);
        Guid[] players = board.Players.Select(player => player.PlayerId).ToArray();
        MatchExpulsionVote initial = new(players[1], board.VotingRevision, MatchExpulsionDecision.Request);
        _ = game.TryVoteToExpel(board.MatchId, players[0], initial);
        long ballot = TestValue.Require(game.ReadBoard(board.MatchId)).ExpulsionVotes.Single().BallotId;
        _ = game.TryVoteToExpel(board.MatchId, players[2],
            initial with { Decision = MatchExpulsionDecision.Reject, BallotId = ballot });
        clock.Now = Start.AddSeconds(30);
        _ = game.TryDisconnect(board.MatchId, players[3]);
        _ = game.TryReconnect(board.MatchId, players[3]);
        clock.Now = TestValue.Require(board.TurnDeadlineUtc);
        _ = game.TryExpireTurn(board.MatchId);
        clock.Now = Start.AddSeconds(seconds);
        MatchExpulsionVote next = new(players[2], board.VotingRevision, MatchExpulsionDecision.Request);

        var result = game.TryVoteToExpel(board.MatchId, players[3], next);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void TryVoteToExpel_RecoveryFromJournal_PreservesWait()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ManualClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            MatchObservation original = StartMatch(game, 4);
            Guid[] players = original.Players.Select(player => player.PlayerId).ToArray();
            MatchExpulsionVote vote = new(players[1], original.VotingRevision, MatchExpulsionDecision.Request);
            _ = game.TryVoteToExpel(original.MatchId, players[0], vote);
            long ballot = TestValue.Require(game.ReadBoard(original.MatchId)).ExpulsionVotes.Single().BallotId;
            _ = game.TryVoteToExpel(original.MatchId, players[2],
                vote with { Decision = MatchExpulsionDecision.Reject, BallotId = ballot });
            clock.Now = Start.AddSeconds(30);
            InMemoryMatchSessionStarter restarted = new(clock, directory);
            _ = restarted.TryReconnect(original.MatchId, players[0]);
            var recovered = TestValue.Require(restarted.ReadBoard(original.MatchId));
            MatchExpulsionVote next = new(players[2], recovered.VotingRevision, MatchExpulsionDecision.Request);

            var result = restarted.TryVoteToExpel(original.MatchId, players[0], next);

            Assert.Equal(MatchExpulsionVoteResult.Cooldown, result);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void Apply_HistoricalJournalWithImmediateReopen_PreservesTheRecordedVote()
    {
        Guid[] players = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
        MatchCreation creation = new()
        {
            MatchId = Guid.NewGuid(), LobbyInstanceId = Guid.NewGuid(), LobbyCode = "ABC234",
            PlayerIds = players, InitialHostPlayerId = players[0], CreatedAtUtc = Start.UtcDateTime
        };
        MatchJournal.Header header = new(creation, null, Guid.NewGuid());
        MatchRecord record = MatchJournal.CreateRecord(header);
        MatchExpulsionVote vote = new(players[1], 0, MatchExpulsionDecision.Request);
        _ = record.TryVoteToExpel(players[0], vote, Start);
        long firstBallot = record.BoardRevision;
        _ = record.TryVoteToExpel(players[2],
            vote with { BallotId = firstBallot, Decision = MatchExpulsionDecision.Reject }, Start);
        long rejectedRevision = record.BoardRevision;
        MatchJournal.Entry historical = new(Start, new MatchJournal.Action(nameof(record.TryVoteToExpel),
            players[0], JsonSerializer.SerializeToElement(vote with { BallotId = firstBallot })));

        MatchJournal.Apply(record, historical);

        Assert.Equal(rejectedRevision + 1, record.BoardRevision);
    }

    private static MatchObservation StartMatch(InMemoryMatchSessionStarter game, int playerCount)
    {
        Guid[] players = Enumerable.Range(0, playerCount).Select(_ => Guid.NewGuid()).ToArray();
        MatchCreation session = game.StartObserved(new MatchStartRequest
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            HostPlayerId = players[0],
            PlayerIds = players
        });

        return TestValue.Require(game.ReadBoard(session.MatchId));
    }

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Start;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }
}
