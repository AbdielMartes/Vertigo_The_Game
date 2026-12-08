using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchExpulsionVotingTests
{
    [Fact]
    public void CanVoteFor_ActiveLocalPlayer_ChangesCurrentTurnPlayerId()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchObservation board = CreateBoard(localId, targetId, Guid.NewGuid());

        voting.ApplyBoard(board, localId);
        voting.ApplyPrivateHand(CreateHand(board, localId));

        Assert.NotEqual(localId, board.CurrentTurnPlayerId);
    }

    [Fact]
    public void CanVoteFor_ActiveLocalPlayer_ConfirmsCanVoteFor()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchObservation board = CreateBoard(localId, targetId, Guid.NewGuid());

        voting.ApplyBoard(board, localId);
        voting.ApplyPrivateHand(CreateHand(board, localId));

        Assert.True(voting.CanVoteFor(targetId));
    }

    [Fact]
    public void CanVoteFor_ActiveLocalPlayer_RejectsCanVoteFor()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchObservation board = CreateBoard(localId, targetId, Guid.NewGuid());

        voting.ApplyBoard(board, localId);
        voting.ApplyPrivateHand(CreateHand(board, localId));
        _ = voting.CanVoteFor(targetId);

        Assert.False(voting.CanVoteFor(localId));
    }

    [Fact]
    public void CanVoteFor_ActiveLocalPlayer_RejectsNewGuidCanVoteFor()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchObservation board = CreateBoard(localId, targetId, Guid.NewGuid());

        voting.ApplyBoard(board, localId);
        voting.ApplyPrivateHand(CreateHand(board, localId));
        _ = voting.CanVoteFor(targetId);
        _ = voting.CanVoteFor(localId);

        Assert.False(voting.CanVoteFor(Guid.NewGuid()));
    }

    [Fact]
    public void ApplyPrivateHand_PreviousVoteAfterReconnect_ConfirmsIsEligibleTarget()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        Guid otherId = Guid.NewGuid();
        MatchObservation board = CreateBoard(localId, targetId, otherId);
        board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = targetId, VoteCount = 1 });

        voting.ApplyBoard(board, localId);
        voting.ApplyPrivateHand(CreateHand(board, localId, targetId));

        Assert.True(voting.IsEligibleTarget(targetId));
    }

    [Fact]
    public void ApplyPrivateHand_PreviousVoteAfterReconnect_RejectsCanVoteFor()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        Guid otherId = Guid.NewGuid();
        MatchObservation board = CreateBoard(localId, targetId, otherId);
        board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = targetId, VoteCount = 1 });

        voting.ApplyBoard(board, localId);
        voting.ApplyPrivateHand(CreateHand(board, localId, targetId));

        _ = voting.IsEligibleTarget(targetId);

        Assert.False(voting.CanVoteFor(targetId));
    }

    [Fact]
    public void ApplyPrivateHand_PreviousVoteAfterReconnect_ConfirmsCanVoteFor()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        Guid otherId = Guid.NewGuid();
        MatchObservation board = CreateBoard(localId, targetId, otherId);
        board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = targetId, VoteCount = 1 });

        voting.ApplyBoard(board, localId);
        voting.ApplyPrivateHand(CreateHand(board, localId, targetId));

        _ = voting.IsEligibleTarget(targetId);
        _ = voting.CanVoteFor(targetId);

        Assert.True(voting.CanVoteFor(otherId));
    }

    [Fact]
    public void ApplyPrivateHand_PreviousVoteAfterReconnect_MatchesGetVoteCount()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        Guid otherId = Guid.NewGuid();
        MatchObservation board = CreateBoard(localId, targetId, otherId);
        board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = targetId, VoteCount = 1 });

        voting.ApplyBoard(board, localId);
        voting.ApplyPrivateHand(CreateHand(board, localId, targetId));

        _ = voting.IsEligibleTarget(targetId);
        _ = voting.CanVoteFor(targetId);
        _ = voting.CanVoteFor(otherId);

        Assert.Equal(1, voting.GetVoteCount(targetId));
    }

    [Fact]
    public void ApplyPrivateHand_PreviousVoteAfterReconnect_MatchesRequiredVotes()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        Guid otherId = Guid.NewGuid();
        MatchObservation board = CreateBoard(localId, targetId, otherId);
        board.ExpulsionVotes.Add(new MatchExpulsionVoteSummary { TargetPlayerId = targetId, VoteCount = 1 });

        voting.ApplyBoard(board, localId);
        voting.ApplyPrivateHand(CreateHand(board, localId, targetId));

        _ = voting.IsEligibleTarget(targetId);
        _ = voting.CanVoteFor(targetId);
        _ = voting.CanVoteFor(otherId);
        _ = voting.GetVoteCount(targetId);

        Assert.Equal(2, voting.RequiredVotes);
    }

    [Fact]
    public void CanVoteFor_TwoPlayersOrMatchFinished_RejectsIsEligibleTarget()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchObservation twoPlayers = CreateBoard(localId, targetId);
        voting.ApplyBoard(twoPlayers, localId);
        voting.ApplyPrivateHand(CreateHand(twoPlayers, localId));

        Assert.False(voting.IsEligibleTarget(targetId));
    }

    [Fact]
    public void CanVoteFor_TwoPlayersOrMatchFinished_RejectsCanVoteFor()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchObservation twoPlayers = CreateBoard(localId, targetId);
        voting.ApplyBoard(twoPlayers, localId);
        voting.ApplyPrivateHand(CreateHand(twoPlayers, localId));
        _ = voting.IsEligibleTarget(targetId);

        Assert.False(voting.CanVoteFor(targetId));
    }

    [Fact]
    public void CanVoteFor_TwoPlayersOrMatchFinished_RejectsVotingIsEligibleTarget()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchObservation twoPlayers = CreateBoard(localId, targetId);
        voting.ApplyBoard(twoPlayers, localId);
        voting.ApplyPrivateHand(CreateHand(twoPlayers, localId));
        _ = voting.IsEligibleTarget(targetId);
        _ = voting.CanVoteFor(targetId);

        MatchObservation finished = CreateBoard(localId, targetId, Guid.NewGuid());
        finished.EndReason = MatchEndReason.Completed;
        voting.ApplyBoard(finished, localId);
        voting.ApplyPrivateHand(CreateHand(finished, localId));

        Assert.False(voting.IsEligibleTarget(targetId));
    }

    [Fact]
    public void CanVoteFor_TwoPlayersOrMatchFinished_RejectsVotingCanVoteFor()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchObservation twoPlayers = CreateBoard(localId, targetId);
        voting.ApplyBoard(twoPlayers, localId);
        voting.ApplyPrivateHand(CreateHand(twoPlayers, localId));
        _ = voting.IsEligibleTarget(targetId);
        _ = voting.CanVoteFor(targetId);

        MatchObservation finished = CreateBoard(localId, targetId, Guid.NewGuid());
        finished.EndReason = MatchEndReason.Completed;
        voting.ApplyBoard(finished, localId);
        voting.ApplyPrivateHand(CreateHand(finished, localId));
        _ = voting.IsEligibleTarget(targetId);

        Assert.False(voting.CanVoteFor(targetId));
    }

    [Fact]
    public void ApplyPrivateHand_DifferentVotingRevision_RejectsCanVoteFor()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchObservation board = CreateBoard(localId, targetId, Guid.NewGuid());
        board.VotingRevision = 1;
        MatchPrivateHand stale = CreateHand(board, localId);
        stale.VotingRevision = 0;

        voting.ApplyBoard(board, localId);
        voting.ApplyPrivateHand(stale);

        Assert.False(voting.CanVoteFor(targetId));
    }

    [Fact]
    public void ApplyPrivateHand_DifferentVotingRevision_ConfirmsCanVoteFor()
    {
        MatchExpulsionVoting voting = new();
        Guid localId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchObservation board = CreateBoard(localId, targetId, Guid.NewGuid());
        board.VotingRevision = 1;
        MatchPrivateHand stale = CreateHand(board, localId);
        stale.VotingRevision = 0;

        voting.ApplyBoard(board, localId);
        voting.ApplyPrivateHand(stale);
        _ = voting.CanVoteFor(targetId);

        voting.ApplyPrivateHand(CreateHand(board, localId));

        Assert.True(voting.CanVoteFor(targetId));
    }

    private static MatchObservation CreateBoard(params Guid[] players)
    {
        return new MatchObservation
        {
            MatchId = Guid.NewGuid(),
            CurrentTurnPlayerId = players[1],
            TurnDeadlineUtc = DateTimeOffset.UnixEpoch.AddSeconds(20),
            Players = players.Select(id => new MatchBoardPlayer { PlayerId = id }).ToList(),
            ExpulsionVotesRequired = players.Length / 2 + 1
        };
    }

    private static MatchPrivateHand CreateHand(MatchObservation board, Guid playerId, params Guid[] votedTargets)
    {
        return new MatchPrivateHand
        {
            MatchId = board.MatchId,
            PlayerId = playerId,
            VotingRevision = board.VotingRevision,
            VotedExpulsionTargetIds = votedTargets.ToList()
        };
    }
}
