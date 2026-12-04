using System;
using System.Collections.Generic;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Presentation;

internal sealed class MatchExpulsionVoting
{
    private Guid _matchId;
    private Guid? _localPlayerId;
    private HashSet<Guid>? _votedTargets;
    private MatchVoting _voting = new();
    private bool _isOpen;

    internal Guid? LocalPlayerId => _localPlayerId;

    public List<MatchBoardPlayer> Players { get; private set; } = new();

    public List<MatchExpulsionVoteSummary> Ballots => _voting.Ballots;

    public long Revision => _voting.Revision;

    public int RequiredVotes => _voting.RequiredVotes;

    public void Reset()
    {
        _matchId = Guid.Empty;
        _localPlayerId = null;
        Players = new();
        _voting = new();
        _votedTargets = null;
        _isOpen = false;
    }

    public void ApplyGroups(MatchSyncUpdate update, Guid? localPlayerId)
    {
        _matchId = update.MatchId;
        _localPlayerId = localPlayerId;
        Players = update.Players ?? Players;
        _voting = update.Voting ?? _voting;
        if (update.Turn is { } turn)
        {
            _isOpen = turn.EndReason == MatchEndReason.None && turn.DeadlineUtc.HasValue;
        }
    }

    public void ApplyPrivateHand(MatchPrivateHand? hand)
    {
        _votedTargets = hand is not null && hand.MatchId == _matchId
            && hand.PlayerId == _localPlayerId && hand.VotingRevision == Revision
            && hand.VotedExpulsionTargetIds is not null
            ? new HashSet<Guid>(hand.VotedExpulsionTargetIds) : null;
    }

    public int GetVoteCount(Guid targetId)
    {
        return FindBallot(targetId)?.VoteCount ?? 0;
    }

    public MatchExpulsionVoteSummary? FindBallot(Guid targetId)
    {
        return Ballots.Find(vote => vote.TargetPlayerId == targetId);
    }

    public bool HasVoted(Guid targetId)
    {
        return _votedTargets?.Contains(targetId) == true;
    }

    public bool IsEligibleTarget(Guid targetId)
    {
        return _isOpen
            && RequiredVotes > 0 && Players.Count > RequiredVotes && _localPlayerId is Guid local
            && local != targetId && Players.Exists(player => player.PlayerId == local)
            && Players.Exists(player => player.PlayerId == targetId);
    }

    public bool CanVoteFor(Guid targetId)
    {
        return IsEligibleTarget(targetId) && _votedTargets is not null && !_votedTargets.Contains(targetId);
    }
}
