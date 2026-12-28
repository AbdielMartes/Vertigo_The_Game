using System.Security.Cryptography;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Contracts.Synchronization;

namespace Vertigo.Server.Game.Matches.Models;

internal sealed partial class MatchRecord
{
    private const int FirstRoundNumber = 1;
    private const int FinalRoundNumber = 3;
    private const int MinimumPlayerCount = 2;
    private const int MaximumPlayerCount = 6;
    private const int MaximumFloorsPerDismantle = 10;
    private const int MinimumBlocksForMasterPlan = 3;
    private const int MaximumRecentMoves = 4;
    private const long InitialBoardRevision = 1;

    private static readonly TimeSpan LegacyClockDuration = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan TurnDuration = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan PresenceGraceDuration = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan ExpulsionVoteWait = TimeSpan.FromSeconds(60);

    private readonly Dictionary<Guid, DateTimeOffset> _presenceDeadlinesUtc = new();
    private readonly HashSet<Guid> _presenceRetryPlayerIds = new();
    private readonly List<Guid> _inactivePlayerIds = new();
    private readonly List<Guid> _expelledByVotePlayerIds = new();
    private readonly HashSet<Guid> _disconnectedPlayerIds = new();
    private readonly HashSet<Guid> _activePlayerIds;
    private readonly Dictionary<Guid, MatchExpulsionBallot> _expulsionVotes = new();
    private readonly Dictionary<Guid, IReadOnlyList<int>> _hands = new();
    private readonly Dictionary<Guid, int> _personalFloors = new();
    private readonly Dictionary<Guid, int> _masterPlans = new();
    private readonly MatchScoring _scoring = new();
    private readonly Func<bool, MatchDeck> _createDeck;
    private readonly List<MatchBoardPile> _piles = new();
    private readonly Queue<MatchBoardMove> _recentMoves = new();
    private readonly bool _hasIndependentTurnClock;
    private readonly Guid _readInstance = Guid.NewGuid();
    private readonly Dictionary<Guid, long> _handRevisions = new();
    private bool _legacyRound;
    private bool _upgradeNextRound;
    private MatchDeck _deck;
    private int _roundNumber = FirstRoundNumber;
    private Guid _roundOpenerId;
    private Guid _currentTurnPlayerId;
    private DateTimeOffset? _turnDeadlineUtc;
    private MatchEndReason _endReason;
    private Guid[] _winnerIds = Array.Empty<Guid>();
    private long _boardRevision = InitialBoardRevision;
    private long _latestGameplayRevision = InitialBoardRevision;
    private long _votingRevision;
    private DateTimeOffset _nextExpulsionVoteAt;
    private DateTimeOffset? _recoveryPausedAt;
    private bool _preserveTurnAfterRestart;
    private bool _hasEarlyResultRules;
    private readonly HashSet<Guid> _departedPlayerIds = new();
    private DateTimeOffset? _infrastructurePausedAt;
    private long _pileRevision = 1;
    private long _playerRevision = 1;
    private long _moveRevision = 1;
    private long _turnRevision = 1;
    private long _presenceRevision = 1;
    private long _ballotRevision = 1;

    public MatchCreation Creation { get; }

    public MatchLifecycleStatus LifecycleStatus { get; private set; } = MatchLifecycleStatus.Running;
    public long LifecycleRevision { get; private set; } = 1;
    public DateTimeOffset LifecycleUpdatedAt { get; private set; }

    private int TowerLimit => _legacyRound ? MatchBoardLimits.LegacyMaximumPiles : MatchBoardLimits.MaximumPiles;

    private int ExpulsionVotesRequired => _activePlayerIds.Count / 2 + 1;

    public long BoardRevision => _boardRevision;

    internal int RemainingDeckCount => _deck.RemainingCount;

    public IReadOnlyList<Guid> ActivePlayers => Creation.PlayerIds.Where(_activePlayerIds.Contains).ToArray();

    public bool IsInfrastructureSuspended => _infrastructurePausedAt.HasValue;

    public bool IsTerminal => LifecycleStatus is MatchLifecycleStatus.Finished or MatchLifecycleStatus.Cancelled;

    internal static bool HasValidPlayers(IReadOnlyList<Guid>? players, Guid host)
    {
        return players is { Count: >= MinimumPlayerCount and <= MaximumPlayerCount }
            && players.Contains(host) && !players.Contains(Guid.Empty) && players.Distinct().Count() == players.Count;
    }

    public MatchRecord(MatchCreation creation, DateTimeOffset createdAtUtc)
        : this(
            creation,
            createdAtUtc,
            (_ => new MatchDeck(), RandomNumberGenerator.GetInt32, MatchRules.SpecialActions, true))
    {
    }

    internal MatchRecord(MatchCreation creation, DateTimeOffset createdAtUtc,
        (Func<bool, MatchDeck> CreateDeck, Func<int, int> PickOpeningPlayer, bool LegacyRound) setup)
        : this(creation, createdAtUtc, (setup.CreateDeck, setup.PickOpeningPlayer,
            setup.LegacyRound ? MatchRules.Legacy : MatchRules.ExpandedBoard, true))
    {
    }

    internal MatchRecord(MatchCreation creation, DateTimeOffset createdAtUtc,
        (Func<bool, MatchDeck> CreateDeck, Func<int, int> PickOpeningPlayer, MatchRules Rules) setup)
        : this(creation, createdAtUtc, (setup.CreateDeck, setup.PickOpeningPlayer, setup.Rules, true))
    {
    }

    internal MatchRecord(MatchCreation creation, DateTimeOffset createdAtUtc,
        (Func<bool, MatchDeck> CreateDeck, Func<int, int> PickOpeningPlayer, MatchRules Rules,
            bool HasIndependentTurnClock) setup)
    {
        Creation = creation;
        _activePlayerIds = new HashSet<Guid>(creation.PlayerIds);
        _createDeck = setup.CreateDeck;
        _legacyRound = setup.Rules == MatchRules.Legacy;
        _specialActions = setup.Rules == MatchRules.SpecialActions;
        _hasIndependentTurnClock = setup.HasIndependentTurnClock;
        _deck = _createDeck(_legacyRound);
        Guid opener = creation.PlayerIds[setup.PickOpeningPlayer(creation.PlayerIds.Count)];
        DealRound(opener, createdAtUtc);
        LifecycleUpdatedAt = createdAtUtc;
    }

    public bool ScheduleCurrentRules()
    {
        _upgradeNextRound = _legacyRound;
        return _upgradeNextRound;
    }

    public (long Revision, Guid? PlayerId, MatchBoardActionKind? Kind) ReadLatestActivity()
    {
        MatchBoardMove? lastMove = _recentMoves.LastOrDefault();
        return (_boardRevision, lastMove?.PlayerId, lastMove?.ActionKind);
    }

    public bool IsExpelled(Guid playerId)
    {
        return Creation.PlayerIds.Contains(playerId) && !_activePlayerIds.Contains(playerId);
    }

    public bool CanObserveAfterReconnect(Guid playerId)
    {
        return _turnDeadlineUtc is null || IsExpelled(playerId);
    }

    public CompletedMatch? ReadCompletedResult()
    {
        CompletedMatch? result = null;
        if (_endReason == MatchEndReason.Completed
            || _hasEarlyResultRules && _endReason == MatchEndReason.Abandonment && _scoring.HasCompletedRounds)
        {
            IReadOnlyList<Guid> candidates = _hasEarlyResultRules ? Creation.PlayerIds : ActivePlayers;
            HashSet<Guid>? registered = Lobby?.Members.Where(member => !member.IsGuest)
                .Select(member => member.PlayerId).ToHashSet();
            CompletedMatchPlayer[] participants = candidates
                .Where(id => registered is null || registered.Contains(id))
                .Select(GetCompletedPlayer).ToArray();
            if (participants.Length > 0)
            {
                result = new CompletedMatch
                {
                    MatchId = Creation.MatchId,
                    CompletedAt = LifecycleUpdatedAt.UtcDateTime,
                    Rounds = _scoring.RoundCount,
                    WinningHeight = _winnerIds.Select(_scoring.GetGlobalFloors).DefaultIfEmpty().Max(),
                    SoleWinner = _winnerIds.Length == 1 ? _winnerIds[0] : null,
                    Players = participants
                };
            }
        }

        return result;
    }

    private CompletedMatchPlayer GetCompletedPlayer(Guid playerId)
    {
        int uncreditedFloors = _endReason == MatchEndReason.Completed && _activePlayerIds.Contains(playerId)
            ? 0 : _personalFloors[playerId];
        return _scoring.GetCompletedPlayer(playerId, _winnerIds.Contains(playerId), uncreditedFloors);
    }

    public void EnableEarlyResultRules()
    {
        _hasEarlyResultRules = true;
    }

    public IReadOnlyList<Guid> ReadResultObservers()
    {
        return Creation.PlayerIds.Where(id => !_departedPlayerIds.Contains(id)).ToArray();
    }

    public bool HasResultObservers => _departedPlayerIds.Count < Creation.PlayerIds.Count;

    public bool HasAdjudicatedResult => _endReason != MatchEndReason.None;

    public bool HasEarlyResultRules => _hasEarlyResultRules;

    public MatchEndReason EndReason => _endReason;

    public int WinnerCount => _winnerIds.Length;

    public RecoverableLobby? Lobby { get; init; }

    public IReadOnlyList<Guid> ReadChatParticipants()
    {
        IReadOnlyList<Guid> participants = Array.Empty<Guid>();
        if (_endReason == MatchEndReason.None && _turnDeadlineUtc.HasValue)
        {
            participants = ActivePlayers;
        }

        return participants;
    }

    public MatchSyncUpdate? ReadUpdate(Guid playerId, MatchSyncCursor? known, DateTimeOffset now)
    {
        if (!_handRevisions.ContainsKey(playerId))
        {
            return null;
        }

        MatchSyncCursor current = ReadCursor(playerId);
        if (!MatchCursorRules.IsUsable(known, current))
        {
            known = null;
        }

        MatchSyncUpdate update = ReadPublicGroups(known, current);
        update.ServerTimeUtc = now;
        if (known?.Hand != current.Hand)
        {
            update.Hand = ToPrivateHand(playerId);
        }

        return update;
    }

    public MatchPlacementResult TryPlace(Guid playerId, MatchPlacement move, DateTimeOffset now)
    {
        return GetTurnRejection(playerId, move.ExpectedRevision, now) ?? TryApplyPlacement(playerId, move, now);
    }

    public MatchPlacementResult TryUseMasterPlan(Guid playerId, MatchMasterPlan move, DateTimeOffset now)
    {
        return GetTurnRejection(playerId, move.ExpectedRevision, now) ?? TryApplyMasterPlan(playerId, move, now);
    }

    public MatchDismantleResult TryDismantle(Guid playerId, MatchDismantle move, DateTimeOffset now)
    {
        MatchDismantleResult result = GetTurnRejection(playerId, move.ExpectedRevision, now) switch
        {
            MatchPlacementResult.MatchUnavailable => MatchDismantleResult.MatchUnavailable,
            MatchPlacementResult.StaleRevision => MatchDismantleResult.StaleRevision,
            MatchPlacementResult.TurnExpired => MatchDismantleResult.TurnExpired,
            MatchPlacementResult.NotYourTurn => MatchDismantleResult.NotYourTurn,
            null => TryApplyDismantle(playerId, move, now),
            _ => throw new InvalidOperationException("Unexpected turn rejection.")
        };

        return result;
    }

    public MatchDepartureResult TryLeaveMatch(Guid playerId, DateTimeOffset now, bool expireDueTurn = true)
    {
        bool accepted = Creation.PlayerIds.Contains(playerId);
        long previousRevision = _boardRevision;
        bool departed = accepted && _hasEarlyResultRules && _departedPlayerIds.Add(playerId);
        if (accepted && !IsTerminal && _activePlayerIds.Contains(playerId))
        {
            AdjudicateVoluntaryDeparture(playerId, now, expireDueTurn);
        }

        if (departed && _boardRevision == previousRevision)
        {
            LifecycleRevision++;
        }

        return new MatchDepartureResult(accepted, _boardRevision != previousRevision);
    }

    private void AdjudicateVoluntaryDeparture(Guid playerId, DateTimeOffset now, bool expireDueTurn)
    {
        if (expireDueTurn)
        {
            TryExpireTurn(now);
        }

        if (!IsTerminal && _activePlayerIds.Contains(playerId))
        {
            RemoveActivePlayer(playerId, MatchBoardActionKind.LeftMatch, now);
        }
    }

    public Guid? TryExpireTurn(DateTimeOffset now, DateTimeOffset? confirmedThrough = null)
    {
        Guid? affectedPlayerId = null;
        if (!IsTerminal && !_recoveryPausedAt.HasValue && !_infrastructurePausedAt.HasValue)
        {
            DateTimeOffset cutoff = confirmedThrough.HasValue && confirmedThrough.Value < now
                ? confirmedThrough.Value : now;
            Guid expiredPlayerId = _presenceDeadlinesUtc
                .Where(entry => entry.Value <= cutoff)
                .OrderBy(entry => entry.Value)
                .Select(entry => entry.Key)
                .FirstOrDefault();
            if (expiredPlayerId != Guid.Empty)
            {
                ExpelForInactivity(expiredPlayerId, now);
                affectedPlayerId = expiredPlayerId;
            }
            else if (_turnDeadlineUtc is DateTimeOffset deadline && cutoff >= deadline
                && !HasUnconfirmedPresenceExpiry(cutoff, now))
            {
                affectedPlayerId = SkipExpiredTurn(deadline, now);
            }
        }

        return affectedPlayerId;
    }

    private bool HasUnconfirmedPresenceExpiry(DateTimeOffset cutoff, DateTimeOffset now)
    {
        return _hasIndependentTurnClock && cutoff < now
            && _presenceDeadlinesUtc.Values.Any(deadline => deadline <= now && deadline > cutoff);
    }

    private Guid SkipExpiredTurn(DateTimeOffset deadline, DateTimeOffset now)
    {
        Guid skippedPlayerId = _currentTurnPlayerId;
        TimeSpan grace = _hasIndependentTurnClock ? PresenceGraceDuration : LegacyClockDuration;
        _presenceDeadlinesUtc.Add(skippedPlayerId, deadline + grace);
        _presenceRevision++;
        RecordMove(skippedPlayerId, (MatchBoardActionKind.TurnSkipped, 0, null), Array.Empty<int>());
        AdvanceGameplayRevision();
        AdvanceAfterSkippedTurn(skippedPlayerId, now);
        return skippedPlayerId;
    }

    private void AdvanceAfterSkippedTurn(Guid skippedPlayerId, DateTimeOffset now)
    {
        if (MustDeferAbandonment())
        {
            BeginTurn(skippedPlayerId, now);
        }
        else
        {
            BeginEligibleTurn(GetActivePlayersAfter(skippedPlayerId).First(), now);
        }
    }

    public bool TryConfirmPresence(Guid playerId, DateTimeOffset now)
    {
        bool confirmed = !IsTerminal && !_infrastructurePausedAt.HasValue
            && (_hasIndependentTurnClock || playerId != _currentTurnPlayerId)
            && !_disconnectedPlayerIds.Contains(playerId)
            && _presenceDeadlinesUtc.TryGetValue(playerId, out DateTimeOffset deadline) && now < deadline;
        if (confirmed)
        {
            ClearPresenceDeadline(playerId);
            RecordMove(playerId, (MatchBoardActionKind.PresenceConfirmed, 0, null), Array.Empty<int>());
            _boardRevision++;
        }

        return confirmed;
    }

    public MatchExpulsionVoteResult TryVoteToExpel(Guid voterId, MatchExpulsionVote vote, DateTimeOffset now)
    {
        return TryVoteToExpel(voterId, vote, (now, IsReplay: false));
    }

    internal MatchExpulsionVoteResult ReplayExpulsionVote(Guid voterId, MatchExpulsionVote vote, DateTimeOffset now)
    {
        return TryVoteToExpel(voterId, vote, (now, IsReplay: true));
    }

    private MatchExpulsionVoteResult TryVoteToExpel(Guid voterId, MatchExpulsionVote vote,
        (DateTimeOffset Utc, bool IsReplay) occurrence)
    {
        DateTimeOffset now = occurrence.Utc;
        MatchExpulsionVoteResult result;
        if (LifecycleStatus != MatchLifecycleStatus.Running)
        {
            result = MatchExpulsionVoteResult.MatchUnavailable;
        }
        else if (IsTurnExpired(now) || HasPresenceExpired(voterId, now) || HasPresenceExpired(vote.TargetPlayerId, now))
        {
            result = MatchExpulsionVoteResult.TurnExpired;
        }
        else if (vote.ExpectedVotingRevision != _votingRevision)
        {
            result = MatchExpulsionVoteResult.StaleVotingRevision;
        }
        else if (!_activePlayerIds.Contains(voterId))
        {
            result = MatchExpulsionVoteResult.InvalidVoter;
        }
        else if (vote.TargetPlayerId == voterId || !_activePlayerIds.Contains(vote.TargetPlayerId))
        {
            result = MatchExpulsionVoteResult.InvalidTarget;
        }
        else if (_activePlayerIds.Count <= ExpulsionVotesRequired)
        {
            result = MatchExpulsionVoteResult.TooFewPlayers;
        }
        else
        {
            result = RecordExpulsionVote(voterId, vote, occurrence);
        }

        return result;
    }

    public MatchPrivateHand? ToPrivateHand(Guid playerId)
    {
        MatchPrivateHand? hand = null;
        if (_hands.TryGetValue(playerId, out IReadOnlyList<int>? cards))
        {
            hand = new MatchPrivateHand
            {
                MatchId = Creation.MatchId,
                PlayerId = playerId,
                Cards = cards.ToList(),
                MasterPlans = _masterPlans[playerId],
                RecyclesRemaining = _specialActions ? (IsTerminal ? 0 : _remainingRecycles[playerId]) : null,
                IsInversionAvailable = _inversions.Contains(playerId),
                AvailableActions = _specialActions ? ReadAvailableActions(playerId) : null,
                Revision = _boardRevision,
                VotingRevision = _votingRevision,
                VotedExpulsionTargetIds = Creation.PlayerIds.Where(targetId =>
                    _expulsionVotes.TryGetValue(
                        targetId,
                        out MatchExpulsionBallot? ballot) && ballot.HasVoted(playerId))
                    .ToList()
            };
        }

        return hand;
    }

    public IReadOnlyList<Guid> ReadDisconnectedPlayers()
    {
        return _disconnectedPlayerIds.OrderBy(id => id).ToArray();
    }

    public bool TrySetConnected(Guid playerId, bool isConnected, DateTimeOffset now)
    {
        bool changed = false;
        if (!IsTerminal && _activePlayerIds.Contains(playerId))
        {
            changed = isConnected ? _disconnectedPlayerIds.Remove(playerId) : _disconnectedPlayerIds.Add(playerId);
            if (changed)
            {
                AdvanceLifecycle(GetConnectedLifecycle(), now);
            }
        }

        return changed;
    }

    public MatchReconnectResult TryReconnect(Guid playerId, DateTimeOffset now)
    {
        MatchReconnectResult result = MatchReconnectResult.Rejected;
        if (!IsTerminal && _activePlayerIds.Contains(playerId)
            && !HasPresenceExpired(playerId, _infrastructurePausedAt ?? _recoveryPausedAt ?? now))
        {
            if (_disconnectedPlayerIds.Remove(playerId))
            {
                ResumeAfterRecovery(now);
                CompleteReconnection(now);
                result = MatchReconnectResult.Reconnected;
            }
            else
            {
                result = MatchReconnectResult.AlreadyConnected;
            }
        }

        return result;
    }

    private void CompleteReconnection(DateTimeOffset now)
    {
        if (_hasEarlyResultRules && _activePlayerIds.Count == 1 && !_infrastructurePausedAt.HasValue)
        {
            FinishByAbandonment(now);
        }
        else
        {
            AdvanceLifecycle(GetConnectedLifecycle(), now);
        }
    }

    public bool PauseForRecovery(DateTimeOffset lastEvent, bool preserveTurn = false)
    {
        bool paused = !IsTerminal && !_recoveryPausedAt.HasValue;
        if (paused)
        {
            if (_hasEarlyResultRules)
            {
                _departedPlayerIds.UnionWith(Creation.PlayerIds.Where(id => !_activePlayerIds.Contains(id)));
            }

            _disconnectedPlayerIds.UnionWith(_activePlayerIds);
            _recoveryPausedAt = lastEvent;
            _preserveTurnAfterRestart = preserveTurn;
            if (!preserveTurn && !_infrastructurePausedAt.HasValue)
            {
                _turnDeadlineUtc = null;
            }

            _turnRevision++;
            AdvanceGameplayRevision();
            AdvanceLifecycle(MatchLifecycleStatus.Suspended, lastEvent);
        }

        return paused;
    }

    public bool TryInvalidateGuestsForRestart(DateTimeOffset now)
    {
        Guid[] guests = Lobby?.Members
            .Where(member => member.IsGuest && !_departedPlayerIds.Contains(member.PlayerId))
            .Select(member => member.PlayerId).ToArray() ?? [];
        if (guests.Length == 0)
        {
            return false;
        }

        _departedPlayerIds.UnionWith(guests);
        if (!IsTerminal)
        {
            RemoveGuestsForRestart(guests, now);
        }

        LifecycleRevision++;
        return true;
    }

    private void RemoveGuestsForRestart(Guid[] guests, DateTimeOffset now)
    {
        Guid[] activeGuests = guests.Where(_activePlayerIds.Contains).ToArray();
        if (activeGuests.Length == 0)
        {
            return;
        }

        foreach (Guid guest in activeGuests)
        {
            DeactivatePlayer(guest, now);
        }

        if (_activePlayerIds.Count < 2)
        {
            _currentTurnPlayerId = Guid.Empty;
            TryTransition(MatchLifecycleStatus.Cancelled, now);
        }
        else if (!_activePlayerIds.Contains(_currentTurnPlayerId))
        {
            BeginEligibleTurn(GetActivePlayersAfter(_currentTurnPlayerId).First(), now);
        }
    }

    public bool SetInfrastructureAvailability(bool available, DateTimeOffset observedAt, DateTimeOffset now)
    {
        bool changed = false;
        if (!IsTerminal)
        {
            changed = available ? ResumeInfrastructure(now) : PauseInfrastructure(observedAt);
            if (changed)
            {
                _turnRevision++;
                _presenceRevision++;
                AdvanceGameplayRevision();
                if (available)
                {
                    CompleteReconnection(now);
                }
                else
                {
                    AdvanceLifecycle(GetConnectedLifecycle(), now);
                }
            }
        }

        return changed;
    }

    public bool TryTransition(MatchLifecycleStatus next, DateTimeOffset changedAtUtc)
    {
        bool changed = false;
        if (!IsTerminal && (next is MatchLifecycleStatus.Finished or MatchLifecycleStatus.Cancelled))
        {
            _turnDeadlineUtc = null;
            _infrastructurePausedAt = null;
            _turnRevision++;
            if (_specialActions)
            {
                DiscardRoundRewards();
            }

            ClearTransientGroups();
            AdvanceLifecycle(next, changedAtUtc);
            changed = true;
        }

        return changed;
    }

    private void DealRound(Guid opener, DateTimeOffset now)
    {
        foreach (Guid playerId in Creation.PlayerIds.Where(_activePlayerIds.Contains))
        {
            _hands[playerId] = _deck.Draw(MatchDeck.InitialHandSize);
            _personalFloors[playerId] = 0;
            _masterPlans[playerId] = 0;
            _handRevisions[playerId] = _handRevisions.GetValueOrDefault(playerId) + 1;
        }

        ResetSpecialActions();
        _piles.Clear();
        _pileRevision++;
        _playerRevision++;
        if (_legacyRound)
        {
            AddTower();
        }
        else
        {
            _piles.Add(new MatchBoardPile
            {
                Position = 1, TopCardNumber = MatchBoardLimits.OpeningModule, CardCount = 1
            });
        }

        _roundOpenerId = opener;
        BeginEligibleTurn(opener, now);
    }

    private MatchSyncUpdate ReadPublicGroups(MatchSyncCursor? known, MatchSyncCursor current)
    {
        bool boardChanged = known?.Piles != current.Piles;
        return new MatchSyncUpdate
        {
            BaseRevision = known?.Revision,
            Cursor = current,
            Piles = boardChanged ? ReadPiles() : null,
            RemainingDeckModules = boardChanged ? _deck.RemainingCount : null,
            PileLimit = boardChanged ? TowerLimit : null,
            Players = known?.Players == current.Players ? null : ReadPlayers(),
            RecentMoves = known?.RecentMoves == current.RecentMoves ? null : ReadMoves(),
            Rounds = known?.Rounds == current.Rounds ? null : _scoring.ToRoundSummaries(),
            Turn = known?.Turn == current.Turn ? null : ReadTurn(),
            Presence = known?.Presence == current.Presence ? null : ReadPresence(),
            Voting = known?.Voting == current.Voting ? null : ReadVoting()
        };
    }

    private MatchSyncCursor ReadCursor(Guid playerId)
    {
        return new MatchSyncCursor
        {
            MatchId = Creation.MatchId,
            PlayerId = playerId,
            Instance = _readInstance,
            Revision = _boardRevision,
            Piles = _pileRevision,
            Players = _playerRevision,
            RecentMoves = _moveRevision,
            Rounds = _scoring.RoundCount + 1L,
            Turn = _turnRevision,
            Presence = _presenceRevision,
            Voting = _ballotRevision,
            Hand = _handRevisions[playerId]
        };
    }

    private List<MatchBoardPile> ReadPiles()
    {
        return _piles.Select(pile => new MatchBoardPile
        {
            Position = pile.Position, TopCardNumber = pile.TopCardNumber, CardCount = pile.CardCount
        }).ToList();
    }

    private List<MatchBoardPlayer> ReadPlayers()
    {
        IReadOnlyList<Guid> active = ActivePlayers;
        Dictionary<Guid, int>? positions = _endReason == MatchEndReason.Completed
            ? _scoring.GetFinalPositions(active) : null;
        return active.Select(id => new MatchBoardPlayer
        {
            PlayerId = id,
            FloorsBuilt = _personalFloors[id],
            GlobalFloors = _scoring.GetGlobalFloors(id),
            FinalPosition = _endReason == MatchEndReason.Abandonment && _winnerIds.Contains(id) ? 1 : positions?[id]
        }).ToList();
    }

    private List<MatchBoardMove> ReadMoves()
    {
        return _recentMoves.Select(move => new MatchBoardMove
        {
            Revision = move.Revision,
            PlayerId = move.PlayerId,
            ActionKind = move.ActionKind,
            PilePosition = move.PilePosition,
            PreviousTop = move.PreviousTop,
            CardNumbers = move.CardNumbers.ToList()
        }).ToList();
    }

    private MatchTurn ReadTurn()
    {
        return new MatchTurn
        {
            RoundNumber = _roundNumber,
            TotalRounds = FinalRoundNumber,
            CurrentTurnPlayerId = _currentTurnPlayerId,
            DeadlineUtc = _infrastructurePausedAt.HasValue || _recoveryPausedAt.HasValue ? null : _turnDeadlineUtc,
            IsInfrastructureSuspended = _infrastructurePausedAt.HasValue,
            EndReason = _endReason,
            WinnerIds = _winnerIds.ToList()
        };
    }

    private MatchPresence ReadPresence()
    {
        return new MatchPresence
        {
            Expelled = Creation.PlayerIds.Where(id => !_activePlayerIds.Contains(id)).ToList(),
            Inactive = new(_inactivePlayerIds),
            ExpelledByVote = new(_expelledByVotePlayerIds),
            DeadlinesUtc = new(_presenceDeadlinesUtc),
            CanConfirmDuringTurn = _hasIndependentTurnClock
        };
    }

    private MatchVoting ReadVoting()
    {
        return new MatchVoting
        {
            Revision = _votingRevision,
            RequiredVotes = ExpulsionVotesRequired,
            Ballots = Creation.PlayerIds.Where(_expulsionVotes.ContainsKey)
                .Select(id => _expulsionVotes[id].ToSummary(id)).ToList()
        };
    }

    private MatchPlacementResult? GetTurnRejection(Guid playerId, long expectedRevision, DateTimeOffset now)
    {
        MatchPlacementResult? rejection = null;
        if (LifecycleStatus != MatchLifecycleStatus.Running)
        {
            rejection = MatchPlacementResult.MatchUnavailable;
        }
        else if (IsTurnExpired(now))
        {
            rejection = MatchPlacementResult.TurnExpired;
        }
        else if (expectedRevision < _latestGameplayRevision || expectedRevision > _boardRevision)
        {
            rejection = MatchPlacementResult.StaleRevision;
        }
        else if (playerId != _currentTurnPlayerId)
        {
            rejection = MatchPlacementResult.NotYourTurn;
        }

        return rejection;
    }

    private MatchPlacementResult TryApplyPlacement(Guid playerId, MatchPlacement move, DateTimeOffset now)
    {
        MatchPlacementResult result;
        if (!_hands.TryGetValue(playerId, out IReadOnlyList<int>? cards) || !cards.Contains(move.CardNumber))
        {
            result = MatchPlacementResult.CardNotOwned;
        }
        else if (move.PilePosition < 1 || move.PilePosition > _piles.Count)
        {
            result = MatchPlacementResult.InvalidPile;
        }
        else
        {
            MatchBoardPile pile = _piles[move.PilePosition - 1];
            if (!pile.TopCardNumber.HasValue
                || !MatchPlacementRules.IsValid(pile.TopCardNumber.Value, move.CardNumber))
            {
                result = MatchPlacementResult.InvalidPlacement;
            }
            else
            {
                ApplyModules(playerId, pile, (new[] { move.CardNumber }, MatchBoardActionKind.Placement));
                CompleteTurn(playerId, now);
                result = MatchPlacementResult.Applied;
            }
        }

        return result;
    }

    private MatchPlacementResult TryApplyMasterPlan(Guid playerId, MatchMasterPlan move, DateTimeOffset now)
    {
        IReadOnlyList<int> hand = _hands[playerId];
        IReadOnlyList<int> modules = move.CardNumbers;
        MatchPlacementResult result;
        if (_masterPlans[playerId] == 0)
        {
            result = MatchPlacementResult.MasterPlanRequired;
        }
        else if (modules is null || modules.Count < 2 || modules.Count > hand.Count
            || modules.Distinct().Count() != modules.Count)
        {
            result = MatchPlacementResult.InvalidMasterPlanChain;
        }
        else if (!modules.All(module => hand.Contains(module)))
        {
            result = MatchPlacementResult.CardNotOwned;
        }
        else if (move.PilePosition < 1 || move.PilePosition > _piles.Count)
        {
            result = MatchPlacementResult.InvalidPile;
        }
        else
        {
            result = PlayMasterPlan(playerId, _piles[move.PilePosition - 1], modules);
            if (result == MatchPlacementResult.Applied)
            {
                CompleteTurn(playerId, now);
            }
        }

        return result;
    }

    private MatchPlacementResult PlayMasterPlan(Guid playerId, MatchBoardPile pile, IReadOnlyList<int> modules)
    {
        MatchPlacementResult result = MatchPlacementResult.InvalidMasterPlanChain;
        if (pile.TopCardNumber is int top && IsValidChain(top, modules))
        {
            ApplyModules(playerId, pile, (modules, MatchBoardActionKind.MasterPlan));
            _masterPlans[playerId]--;
            result = MatchPlacementResult.Applied;
        }

        return result;
    }

    private static bool IsValidChain(int top, IReadOnlyList<int> modules)
    {
        bool valid = true;
        for (int index = 0; index < modules.Count && valid; index++)
        {
            int module = modules[index];
            valid = MatchPlacementRules.IsValid(top, module);
            top = module;
        }

        return valid;
    }

    private void ApplyModules(Guid playerId, MatchBoardPile pile,
        (IReadOnlyList<int> Modules, MatchBoardActionKind Kind) placement)
    {
        IReadOnlyList<int> modules = placement.Modules;
        RecordMove(playerId, (placement.Kind, pile.Position, pile.TopCardNumber), modules);
        _hands[playerId] = _hands[playerId].Where(card => !modules.Contains(card)).ToArray();
        pile.TopCardNumber = modules[^1];
        pile.CardCount += modules.Count;
        _pileRevision++;
        AdvanceActionHandRevisions(playerId);
    }

    private void RecordMove(Guid playerId, (MatchBoardActionKind Kind, int PilePosition, int? PreviousTop) action,
        IReadOnlyList<int> modules)
    {
        if (_recentMoves.Count == MaximumRecentMoves)
        {
            _recentMoves.Dequeue();
        }

        _moveRevision++;
        _recentMoves.Enqueue(new MatchBoardMove
        {
            Revision = _boardRevision + 1,
            PlayerId = playerId,
            ActionKind = action.Kind,
            PilePosition = action.PilePosition,
            PreviousTop = action.PreviousTop,
            CardNumbers = modules.ToList()
        });
    }

    private MatchDismantleResult TryApplyDismantle(Guid playerId, MatchDismantle move, DateTimeOffset now)
    {
        MatchDismantleResult result;
        if (move.PilePosition < 1 || move.PilePosition > _piles.Count)
        {
            result = MatchDismantleResult.InvalidPile;
        }
        else
        {
            MatchBoardPile pile = _piles[move.PilePosition - 1];
            if (pile.TopCardNumber is null)
            {
                result = MatchDismantleResult.EmptyPile;
            }
            else if (CanPlaceAnyModule(playerId))
            {
                result = MatchDismantleResult.PlacementAvailable;
            }
            else
            {
                RecordMove(playerId, (MatchBoardActionKind.Dismantle, pile.Position, pile.TopCardNumber),
                    Array.Empty<int>());
                DismantleTower(playerId, pile);
                CompleteTurn(playerId, now);
                result = MatchDismantleResult.Applied;
            }
        }

        return result;
    }

    private bool CanPlaceAnyModule(Guid playerId)
    {
        IReadOnlyList<int> hand = _hands[playerId];

        return _piles.Any(pile => pile.TopCardNumber is int top
            && hand.Any(module => MatchPlacementRules.IsValid(top, module)));
    }

    private void DismantleTower(Guid playerId, MatchBoardPile pile)
    {
        _playerRevision++;
        _pileRevision++;
        _personalFloors[playerId] += Math.Min(pile.CardCount, MaximumFloorsPerDismantle);
        if (pile.CardCount >= MinimumBlocksForMasterPlan)
        {
            _masterPlans[playerId]++;
            _handRevisions[playerId]++;
        }

        RefillTower(pile);
        OpenAdditionalTower();
        if (_specialActions)
        {
            AdvanceActiveHands();
        }
    }

    private void OpenAdditionalTower()
    {
        if (_deck.RemainingCount == 0)
        {
            return;
        }

        MatchBoardPile? vacant = _piles.Find(pile => pile.TopCardNumber is null);
        if (vacant is not null)
        {
            RefillTower(vacant);
        }
        else if (_piles.Count < TowerLimit)
        {
            AddTower();
        }
    }

    private void AddTower()
    {
        MatchBoardPile pile = new() { Position = _piles.Count + 1 };
        RefillTower(pile);
        _piles.Add(pile);
    }

    private void RefillTower(MatchBoardPile pile)
    {
        pile.TopCardNumber = _deck.RemainingCount > 0 ? _deck.Draw(1)[0] : null;
        pile.CardCount = pile.TopCardNumber.HasValue ? 1 : 0;
    }

    private MatchExpulsionVoteResult RecordExpulsionVote(Guid voterId, MatchExpulsionVote vote,
        (DateTimeOffset Utc, bool IsReplay) occurrence)
    {
        DateTimeOffset now = occurrence.Utc;
        Guid targetId = vote.TargetPlayerId;
        _expulsionVotes.TryGetValue(targetId, out MatchExpulsionBallot? ballot);
        if (!CanRecordVote(vote, ballot))
        {
            return MatchExpulsionVoteResult.StaleVotingRevision;
        }

        if (ballot is null or { IsRejected: true })
        {
            if (!occurrence.IsReplay && now < _nextExpulsionVoteAt)
            {
                return MatchExpulsionVoteResult.Cooldown;
            }

            ballot = new MatchExpulsionBallot(_boardRevision + 1, allowsLegacySupport: ballot is null);
            _expulsionVotes[targetId] = ballot;
        }

        if (!ballot.TryRecord(voterId, vote.Decision != MatchExpulsionDecision.Reject,
            _activePlayerIds.Count - 1 - ExpulsionVotesRequired))
        {
            return MatchExpulsionVoteResult.AlreadyVoted;
        }

        MatchExpulsionVoteResult result;
        if (ballot.AcceptedCount >= ExpulsionVotesRequired)
        {
            _nextExpulsionVoteAt = now + ExpulsionVoteWait;
            RemoveActivePlayer(targetId, MatchBoardActionKind.ExpelledByVote, now);
            result = MatchExpulsionVoteResult.Expelled;
        }
        else
        {
            _boardRevision++;
            _ballotRevision++;
            _handRevisions[voterId]++;
            if (ballot.IsRejected)
            {
                _nextExpulsionVoteAt = now + ExpulsionVoteWait;
            }

            result = MatchExpulsionVoteResult.Recorded;
        }

        return result;
    }

    private static bool CanRecordVote(MatchExpulsionVote vote, MatchExpulsionBallot? ballot)
    {
        return vote.Decision switch
        {
            MatchExpulsionDecision.Support => vote.BallotId == 0
                && (ballot is null or { IsRejected: false, HasLegacySupport: true }),
            MatchExpulsionDecision.Request => (ballot is null or { IsRejected: true })
                && vote.BallotId == (ballot?.Id ?? 0),
            MatchExpulsionDecision.Accept or MatchExpulsionDecision.Reject => ballot is { IsRejected: false }
                && vote.BallotId == ballot.Id,
            _ => false
        };
    }

    private bool HasPresenceExpired(Guid playerId, DateTimeOffset now)
    {
        return _presenceDeadlinesUtc.TryGetValue(playerId, out DateTimeOffset deadline) && now >= deadline;
    }

    private bool IsTurnExpired(DateTimeOffset now)
    {
        return !IsTerminal && _turnDeadlineUtc is DateTimeOffset deadline && now >= deadline;
    }

    private void ExpelForInactivity(Guid playerId, DateTimeOffset now)
    {
        _inactivePlayerIds.Add(playerId);
        RemoveActivePlayer(playerId, MatchBoardActionKind.TurnExpired, now);
    }

    private void RemoveActivePlayer(Guid playerId, MatchBoardActionKind kind, DateTimeOffset now)
    {
        bool wasCurrentPlayer = _currentTurnPlayerId == playerId;
        RecordMove(playerId, (kind, 0, null), Array.Empty<int>());
        if (kind == MatchBoardActionKind.ExpelledByVote)
        {
            _expelledByVotePlayerIds.Add(playerId);
        }

        DeactivatePlayer(playerId, now);
        ResolveDeparture(playerId, now, wasCurrentPlayer);
    }

    private void DeactivatePlayer(Guid playerId, DateTimeOffset now)
    {
        _deck.ReturnToBottom(_hands[playerId]);
        _pileRevision++;
        _hands.Remove(playerId);
        _remainingRecycles.Remove(playerId);
        _inversions.Remove(playerId);
        _activePlayerIds.Remove(playerId);
        _presenceDeadlinesUtc.Remove(playerId);
        _presenceRetryPlayerIds.Remove(playerId);
        _disconnectedPlayerIds.Remove(playerId);
        if (_expulsionVotes.Values.Any(ballot => !ballot.IsRejected))
        {
            _nextExpulsionVoteAt = now + ExpulsionVoteWait;
        }

        _expulsionVotes.Clear();
        _votingRevision++;
        _ballotRevision++;
        _presenceRevision++;
        _playerRevision++;
        _handRevisions[playerId]++;
        AdvanceActiveHands();
        AdvanceGameplayRevision();
    }

    private void ResolveDeparture(Guid playerId, DateTimeOffset now, bool wasCurrentPlayer)
    {
        if (MustDeferAbandonment())
        {
            if (wasCurrentPlayer)
            {
                BeginTurn(_activePlayerIds.Single(), now);
            }

            AdvanceLifecycle(GetConnectedLifecycle(), now);
        }
        else if (_activePlayerIds.Count <= 1)
        {
            FinishByAbandonment(now);
        }
        else
        {
            ContinueRound(playerId, now, advanceTurn: wasCurrentPlayer);
            if (!IsTerminal)
            {
                AdvanceLifecycle(GetConnectedLifecycle(), now);
            }
        }
    }

    private bool MustDeferAbandonment()
    {
        return _hasEarlyResultRules && _activePlayerIds.Count == 1
            && (_disconnectedPlayerIds.Count == 1 || _activePlayerIds.Overlaps(_departedPlayerIds));
    }

    private void FinishByAbandonment(DateTimeOffset now)
    {
        Guid[] winners = _scoring.HasCompletedRounds ? _activePlayerIds.ToArray() : Array.Empty<Guid>();
        FinishMatch(winners, MatchEndReason.Abandonment, now);
    }

    private void AdvanceActiveHands()
    {
        foreach (Guid playerId in _activePlayerIds)
        {
            _handRevisions[playerId]++;
        }
    }

    private void ClearPresenceDeadline(Guid playerId)
    {
        _presenceRetryPlayerIds.Remove(playerId);
        if (_presenceDeadlinesUtc.Remove(playerId))
        {
            _presenceRevision++;
        }
    }

    private void AdvanceGameplayRevision()
    {
        _boardRevision++;
        _latestGameplayRevision = _boardRevision;
    }

    private void CompleteTurn(Guid playerId, DateTimeOffset now)
    {
        ClearPresenceDeadline(playerId);
        AdvanceGameplayRevision();
        if (_hands[playerId].Count == 0)
        {
            CloseRound(playerId, now);
        }
        else
        {
            ContinueRound(playerId, now);
        }
    }

    private void ContinueRound(Guid after, DateTimeOffset now, bool advanceTurn = true)
    {
        if (_specialActions)
        {
            Guid next = advanceTurn ? GetActivePlayersAfter(after).First() : _currentTurnPlayerId;
            AdvanceToAvailableTurn(next, now, preserveDeadline: !advanceTurn);
        }
        else if (_deck.RemainingCount == 0 && IsRoundBlocked())
        {
            CloseRound(null, now);
        }
        else if (advanceTurn)
        {
            BeginTurn(GetActivePlayersAfter(after).First(), now);
        }
    }

    private bool IsRoundBlocked()
    {
        return _legacyRound ? !_activePlayerIds.Any(CanPlaceAnyModule) : _piles.All(pile => pile.TopCardNumber is null);
    }

    private void BeginTurn(Guid playerId, DateTimeOffset now)
    {
        _turnRevision++;
        _currentTurnPlayerId = playerId;
        bool awaitingPresence = _presenceDeadlinesUtc.TryGetValue(playerId, out DateTimeOffset deadline);
        if (!_hasIndependentTurnClock)
        {
            _turnDeadlineUtc = awaitingPresence ? deadline : now + LegacyClockDuration;
        }
        else if (awaitingPresence && deadline <= now)
        {
            ExpelForInactivity(playerId, now);
        }
        else
        {
            _turnDeadlineUtc = now + TurnDuration;
            if (awaitingPresence)
            {
                UseRetryDeadline(playerId, deadline);
            }
        }
    }

    private void UseRetryDeadline(Guid playerId, DateTimeOffset previousDeadline)
    {
        if (_presenceRetryPlayerIds.Add(playerId) && _turnDeadlineUtc is DateTimeOffset retryDeadline)
        {
            _presenceDeadlinesUtc[playerId] = retryDeadline;
            _presenceRevision++;
        }
        else
        {
            _turnDeadlineUtc = previousDeadline;
        }
    }

    private void CloseRound(Guid? closedBy, DateTimeOffset now)
    {
        Dictionary<Guid, int> floors = _activePlayerIds.ToDictionary(playerId => playerId,
            playerId => _personalFloors[playerId]);
        _scoring.AddRound(floors, closedBy, _specialActions && closedBy is null ? _boardRevision : null);
        if (_roundNumber == FinalRoundNumber)
        {
            IReadOnlyList<Guid> players = Creation.PlayerIds.Where(_activePlayerIds.Contains).ToArray();
            FinishMatch(_scoring.GetWinners(players), MatchEndReason.Completed, now);
        }
        else
        {
            Guid opener = GetActivePlayersAfter(_roundOpenerId).MinBy(_scoring.GetRoundOpeningPriority);
            _roundNumber++;
            if (_upgradeNextRound)
            {
                _legacyRound = false;
                _upgradeNextRound = false;
            }

            if (_upgradeSpecialActions)
            {
                _specialActions = true;
                _upgradeSpecialActions = false;
            }

            _deck = _createDeck(_legacyRound);
            DealRound(opener, now);
        }
    }

    private IEnumerable<Guid> GetActivePlayersAfter(Guid playerId)
    {
        IReadOnlyList<Guid> players = Creation.PlayerIds;
        int previous = players.ToList().IndexOf(playerId);

        return Enumerable.Range(1, players.Count)
            .Select(offset => players[(previous + offset) % players.Count])
            .Where(_activePlayerIds.Contains);
    }

    private void FinishMatch(Guid[] winnerIds, MatchEndReason reason, DateTimeOffset now)
    {
        _playerRevision++;
        _winnerIds = winnerIds;
        _endReason = reason;
        _currentTurnPlayerId = Guid.Empty;
        MatchLifecycleStatus status = _hasEarlyResultRules && reason == MatchEndReason.Abandonment
            && !_scoring.HasCompletedRounds ? MatchLifecycleStatus.Cancelled : MatchLifecycleStatus.Finished;
        TryTransition(status, now);
    }

    private void AdvanceLifecycle(MatchLifecycleStatus status, DateTimeOffset now)
    {
        LifecycleStatus = status;
        LifecycleRevision++;
        LifecycleUpdatedAt = now;
    }

    private void ResumeAfterRecovery(DateTimeOffset now)
    {
        if (_infrastructurePausedAt.HasValue)
        {
            _recoveryPausedAt = null;
        }
        else if (_recoveryPausedAt is DateTimeOffset pausedAt)
        {
            RestoreAfterHostPause(now, pausedAt);
        }

        _preserveTurnAfterRestart = false;
    }

    private void RestoreAfterHostPause(DateTimeOffset now, DateTimeOffset pausedAt)
    {
        _recoveryPausedAt = null;
        if (_preserveTurnAfterRestart)
        {
            RestoreDeadlines(now, pausedAt);
            _turnRevision++;
            _presenceRevision++;
            AdvanceGameplayRevision();
            return;
        }

        RestoreLegacyRecovery(now, pausedAt);
    }

    private void RestoreLegacyRecovery(DateTimeOffset now, DateTimeOffset pausedAt)
    {
        TimeSpan elapsed = now >= pausedAt ? now - pausedAt : TimeSpan.Zero;
        foreach (Guid playerId in _presenceDeadlinesUtc.Keys.ToArray())
        {
            _presenceDeadlinesUtc[playerId] += elapsed;
        }

        if (_presenceDeadlinesUtc.Count > 0 && elapsed > TimeSpan.Zero)
        {
            _presenceRevision++;
        }

        BeginTurn(_currentTurnPlayerId, now);
        AdvanceGameplayRevision();
    }

    private MatchLifecycleStatus GetConnectedLifecycle()
    {
        return _infrastructurePausedAt.HasValue || _disconnectedPlayerIds.Count == _activePlayerIds.Count
            ? MatchLifecycleStatus.Suspended : MatchLifecycleStatus.Running;
    }

    private bool PauseInfrastructure(DateTimeOffset observedAt)
    {
        bool changed = !_infrastructurePausedAt.HasValue && !_recoveryPausedAt.HasValue;
        if (changed)
        {
            _infrastructurePausedAt = observedAt;
        }

        return changed;
    }

    private bool ResumeInfrastructure(DateTimeOffset now)
    {
        bool resumed = _infrastructurePausedAt is not null && !_recoveryPausedAt.HasValue;
        if (resumed && _infrastructurePausedAt is DateTimeOffset pausedAt)
        {
            RestoreDeadlines(now, pausedAt);
            _infrastructurePausedAt = null;
        }

        return resumed;
    }

    private void RestoreDeadlines(DateTimeOffset now, DateTimeOffset pausedAt)
    {
        if (_turnDeadlineUtc is DateTimeOffset deadline)
        {
            TimeSpan duration = _hasIndependentTurnClock ? TurnDuration : LegacyClockDuration;
            _turnDeadlineUtc = now + Remaining(deadline, pausedAt, duration);
        }

        foreach (Guid playerId in _presenceDeadlinesUtc.Keys.ToArray())
        {
            TimeSpan maximum = GetPresenceDuration(playerId);
            _presenceDeadlinesUtc[playerId] = now + Remaining(_presenceDeadlinesUtc[playerId], pausedAt, maximum);
        }
    }

    private TimeSpan GetPresenceDuration(Guid playerId)
    {
        TimeSpan duration = LegacyClockDuration;
        if (_hasIndependentTurnClock)
        {
            duration = _presenceRetryPlayerIds.Contains(playerId) ? TurnDuration : PresenceGraceDuration;
        }

        return duration;
    }

    private static TimeSpan Remaining(DateTimeOffset deadline, DateTimeOffset pausedAt, TimeSpan maximum)
    {
        long ticks = Math.Clamp((deadline - pausedAt).Ticks, 0, maximum.Ticks);
        return TimeSpan.FromTicks(ticks);
    }
    private void ClearTransientGroups()
    {
        if (_presenceDeadlinesUtc.Count > 0)
        {
            _presenceDeadlinesUtc.Clear();
            _presenceRetryPlayerIds.Clear();
            _presenceRevision++;
        }

        if (_expulsionVotes.Count > 0)
        {
            foreach (Guid playerId in _activePlayerIds)
            {
                if (_expulsionVotes.Values.Any(ballot => ballot.HasVoted(playerId)))
                {
                    _handRevisions[playerId]++;
                }
            }

            _expulsionVotes.Clear();
            _ballotRevision++;
        }
    }
}
