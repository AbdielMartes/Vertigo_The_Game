using System.Text.Json;
using Microsoft.Extensions.Logging;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Server.Game.Matches.Recovery;

namespace Vertigo.Server.Game.Matches.Implementations;

public sealed class InMemoryMatchSessionStarter :
    IMatchSessionStarter, IMatchLifecycle, IMatchPresence, IMatchStateReader, IMatchCommandService, IMatchRecovery,
    ICompletedMatchSource
{
    private static readonly TimeSpan ResultRecoveryPeriod = TimeSpan.FromMinutes(5);
    private static readonly EventId StartedEvent = new(2210, "MatchStarted");
    private static readonly EventId LifecycleEvent = new(2211, "MatchLifecycleChanged");
    private static readonly EventId RecoveredEvent = new(2212, "MatchRecovered");
    private static readonly EventId ResultPendingEvent = new(2213, "MatchResultPending");
    private static readonly EventId ResultPersistedEvent = new(2214, "MatchResultPersisted");
    private static readonly EventId MatchReleasedEvent = new(2215, "MatchReleased");
    private static readonly EventId InvalidJournalEvent = new(2216, "InvalidMatchJournal");
    private static readonly EventId RollbackFailureEvent = new(2218, "MatchJournalRollbackFailed");

    private readonly object _syncRoot = new();
    private readonly Dictionary<Guid, MatchRecord> _matchesByLobby = new();
    private readonly Dictionary<Guid, MatchRecord> _matchesById = new();
    private readonly OrderedDictionary<Guid, CompletedMatch> _pendingResults = new();
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<InMemoryMatchSessionStarter>? _logger;

    private readonly MatchJournal? _journal;
    private readonly Dictionary<Guid, (MatchJournal.Header Header, int Sequence,
        DateTimeOffset LastEvent)> _journalPositions = new();
    private readonly Dictionary<Guid, (MatchCreation Creation, RecoverableLobby Lobby,
        IReadOnlyList<Guid> ActivePlayers)> _recoveredMatches = new();

    public InMemoryMatchSessionStarter(TimeProvider timeProvider, RecoveryDirectory? recovery = null,
        ILogger<InMemoryMatchSessionStarter>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _timeProvider = timeProvider;
        _logger = logger;
        if (recovery is not null)
        {
            MatchJournal journal = new(recovery);
            _journal = journal;
            RecoverActiveMatches(journal);
        }
    }

    public IReadOnlyList<(MatchCreation Creation, RecoverableLobby Lobby, IReadOnlyList<Guid> ActivePlayers)>
        GetRecoveredMatches()
    {
        lock (_syncRoot)
        {
            return _recoveredMatches.Values.ToArray();
        }
    }

    public IReadOnlyList<CompletedMatch> GetPendingResults(int limit)
    {
        lock (_syncRoot)
        {
            return _pendingResults.Values.Take(limit).ToArray();
        }
    }

    public void AcknowledgeResult(Guid matchId)
    {
        lock (_syncRoot)
        {
            if (_pendingResults.ContainsKey(matchId))
            {
                _journal?.AcknowledgeStatistics(matchId);
                _pendingResults.Remove(matchId);
                if (_logger?.IsEnabled(LogLevel.Information) == true)
                {
                    _logger.LogInformation(ResultPersistedEvent, "Statistics recorded for match {MatchId}.", matchId);
                }
            }

            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                TryReleaseClosedMatch(record);
            }
        }
    }

    public void DeferResult(Guid matchId)
    {
        lock (_syncRoot)
        {
            if (_pendingResults.Remove(matchId, out CompletedMatch? result))
            {
                _pendingResults.Add(matchId, result);
            }
        }
    }

    public MatchCreation Start(MatchStartRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Validate(request);

        MatchCreation result;
        lock (_syncRoot)
        {
            if (_matchesByLobby.TryGetValue(request.LobbyInstanceId, out MatchRecord? existing))
            {
                if (!_matchesById.ContainsKey(existing.Creation.MatchId))
                {
                    throw new InvalidDataException("The existing match could not be restored.");
                }

                EnsureSameRequest(existing.Creation, request);
                result = existing.Creation;
            }
            else
            {
                MatchRecord created = CreateRecord(request);
                _matchesByLobby.Add(request.LobbyInstanceId, created);
                _matchesById.Add(created.Creation.MatchId, created);
                result = created.Creation;
                if (_logger?.IsEnabled(LogLevel.Information) == true)
                {
                    _logger.LogInformation(StartedEvent, "Match {MatchId} started with {PlayerCount} players.",
                        result.MatchId, request.PlayerIds.Count);
                }
            }
        }

        return result;
    }

    public MatchSyncUpdate? ReadUpdate(Guid matchId, Guid playerId, MatchSyncCursor? known)
    {
        lock (_syncRoot)
        {
            return _matchesById.GetValueOrDefault(matchId)?.ReadUpdate(playerId, known, _timeProvider.GetUtcNow());
        }
    }

    public (long Revision, Guid? PlayerId, MatchBoardActionKind? Kind)? ReadLatestActivity(Guid matchId)
    {
        lock (_syncRoot)
        {
            return _matchesById.GetValueOrDefault(matchId)?.ReadLatestActivity();
        }
    }

    public bool CanObserveAfterReconnect(Guid matchId, Guid playerId)
    {
        lock (_syncRoot)
        {
            return _matchesById.GetValueOrDefault(matchId)?.CanObserveAfterReconnect(playerId) == true;
        }
    }

    public long? ReadExpelledRevision(Guid matchId, Guid playerId)
    {
        lock (_syncRoot)
        {
            long? revision = null;
            if (_matchesById.GetValueOrDefault(matchId) is { } record && record.IsExpelled(playerId))
            {
                revision = record.BoardRevision;
            }

            return revision;
        }
    }

    public IReadOnlyList<Guid> ReadChatParticipants(Guid matchId)
    {
        lock (_syncRoot)
        {
            return _matchesById.GetValueOrDefault(matchId)?.ReadChatParticipants() ?? Array.Empty<Guid>();
        }
    }

    public MatchPrivateHand? GetPrivateHand(Guid matchId, Guid playerId)
    {
        MatchPrivateHand? result = null;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                result = record.ToPrivateHand(playerId);
            }
        }

        return result;
    }

    public MatchPlacementResult TryPlace(Guid matchId, Guid playerId, MatchPlacement move)
    {
        ArgumentNullException.ThrowIfNull(move);
        MatchPlacementResult result = MatchPlacementResult.MatchUnavailable;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                result = Apply(record, Entry(nameof(MatchRecord.TryPlace), playerId, move),
                    now => record.TryPlace(playerId, move, now));
            }
        }

        return result;
    }

    public MatchPlacementResult TryUseMasterPlan(Guid matchId, Guid playerId, MatchMasterPlan move)
    {
        ArgumentNullException.ThrowIfNull(move);
        MatchPlacementResult result = MatchPlacementResult.MatchUnavailable;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                result = Apply(record, Entry(nameof(MatchRecord.TryUseMasterPlan), playerId, move),
                    now => record.TryUseMasterPlan(playerId, move, now));
            }
        }

        return result;
    }

    public MatchPlacementResult TryRecycle(Guid matchId, Guid playerId, MatchRecycle move)
    {
        return ApplySpecialAction(matchId, (nameof(MatchRecord.TryRecycle), playerId, move),
            (record, now) => record.TryRecycle(playerId, move, now));
    }

    public MatchPlacementResult TryInvert(Guid matchId, Guid playerId, MatchInversion move)
    {
        return ApplySpecialAction(matchId, (nameof(MatchRecord.TryInvert), playerId, move),
            (record, now) => record.TryInvert(playerId, move, now));
    }

    public MatchDismantleResult TryDismantle(Guid matchId, Guid playerId, MatchDismantle move)
    {
        ArgumentNullException.ThrowIfNull(move);
        MatchDismantleResult result = MatchDismantleResult.MatchUnavailable;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                result = Apply(record, Entry(nameof(MatchRecord.TryDismantle), playerId, move),
                    now => record.TryDismantle(playerId, move, now));
            }
        }

        return result;
    }

    public MatchExpulsionVoteResult TryVoteToExpel(Guid matchId, Guid voterId, MatchExpulsionVote vote)
    {
        ArgumentNullException.ThrowIfNull(vote);
        MatchExpulsionVoteResult result = MatchExpulsionVoteResult.MatchUnavailable;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                result = Apply(record, Entry(nameof(MatchRecord.TryVoteToExpel), voterId, vote),
                    now => record.TryVoteToExpel(voterId, vote, now));
            }
        }

        return result;
    }

    public MatchDepartureResult TryLeaveMatch(Guid matchId, Guid playerId, bool expireDueTurn = true)
    {
        MatchDepartureResult result = default;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                MatchJournal.Entry entry = Entry(nameof(MatchRecord.TryLeaveMatch), playerId, expireDueTurn);
                result = Apply(record, entry, now => record.TryLeaveMatch(playerId, now, expireDueTurn));
                TryReleaseClosedMatch(record);
            }
        }

        return result;
    }

    public Guid? TryExpireTurn(Guid matchId, DateTimeOffset? confirmedThrough = null)
    {
        Guid? affectedPlayerId = null;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                MatchJournal.Entry entry = confirmedThrough.HasValue
                    ? Entry(nameof(MatchRecord.TryExpireTurn), Guid.Empty, confirmedThrough.Value)
                    : Entry(nameof(MatchRecord.TryExpireTurn), Guid.Empty);
                affectedPlayerId = Apply(record, entry, now => record.TryExpireTurn(now, confirmedThrough));
            }
        }

        return affectedPlayerId;
    }

    public void PauseForHostShutdown(Guid matchId)
    {
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                Apply(record, Entry(nameof(MatchRecord.PauseForRecovery), Guid.Empty, true),
                    now => record.PauseForRecovery(now, preserveTurn: true));
            }
        }
    }

    public bool TrySetInfrastructureAvailability(Guid matchId, bool available, DateTimeOffset observedAt)
    {
        bool changed = false;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record)
                && available == record.IsInfrastructureSuspended)
            {
                MatchInfrastructureChange change = new(available, observedAt);
                changed = Apply(record, Entry(nameof(MatchRecord.SetInfrastructureAvailability), Guid.Empty, change),
                    now => record.SetInfrastructureAvailability(change.IsAvailable, change.ObservedAt, now));
            }
        }

        return changed;
    }

    public (MatchLifecycleStatus Status, long Revision)? ReadLifecycle(Guid matchId)
    {
        (MatchLifecycleStatus Status, long Revision)? result = null;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                result = (record.LifecycleStatus, record.LifecycleRevision);
            }
        }

        return result;
    }

    public bool TryFinish(Guid matchId)
    {
        bool result = TryTransition(matchId, MatchLifecycleStatus.Finished);

        return result;
    }

    public bool TryCancel(Guid matchId)
    {
        bool result = TryTransition(matchId, MatchLifecycleStatus.Cancelled);

        return result;
    }

    public IReadOnlyList<Guid> ReadDisconnectedPlayers(Guid matchId)
    {
        IReadOnlyList<Guid> result = Array.Empty<Guid>();
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                result = record.ReadDisconnectedPlayers();
            }
        }

        return result;
    }

    public bool TryConfirmPresence(Guid matchId, Guid playerId)
    {
        lock (_syncRoot)
        {
            return _matchesById.TryGetValue(matchId, out MatchRecord? record)
                && Apply(record, Entry(nameof(MatchRecord.TryConfirmPresence), playerId),
                    now => record.TryConfirmPresence(playerId, now));
        }
    }

    public bool TryDisconnect(Guid matchId, Guid playerId)
    {
        return TrySetConnected(matchId, playerId, false);
    }

    public MatchReconnectResult TryReconnect(Guid matchId, Guid playerId)
    {
        MatchReconnectResult result = MatchReconnectResult.Rejected;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                result = Apply(record, Entry(nameof(MatchRecord.TryReconnect), playerId),
                    now => record.TryReconnect(playerId, now));
            }
        }

        return result;
    }

    public int PurgeTerminated(TimeSpan retention)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(retention.Ticks);
        int removed = 0;
        DateTimeOffset now = _timeProvider.GetUtcNow();
        TimeSpan maximumSubtractable = now - DateTimeOffset.MinValue;
        if (retention <= maximumSubtractable)
        {
            DateTimeOffset cutoff = now - retention;
            lock (_syncRoot)
            {
                Guid[] expiredIds = _matchesById.Values
                    .Where(record => record.IsTerminal && record.LifecycleUpdatedAt <= cutoff)
                    .Select(record => record.Creation.MatchId)
                    .ToArray();
                foreach (Guid matchId in expiredIds)
                {
                    MatchRecord record = _matchesById[matchId];
                    if (TryReleaseClosedMatch(record, includeForcedTransitions: true))
                    {
                        removed++;
                    }
                }
            }
        }

        return removed;
    }

    public bool HasResultExpired(Guid matchId)
    {
        lock (_syncRoot)
        {
            return _matchesById.TryGetValue(matchId, out MatchRecord? record) && HasResultExpired(record);
        }
    }

    private bool HasResultExpired(MatchRecord record)
    {
        return record.IsTerminal && _timeProvider.GetUtcNow() - record.LifecycleUpdatedAt >= ResultRecoveryPeriod;
    }

    private bool TryReleaseClosedMatch(MatchRecord record, bool includeForcedTransitions = false)
    {
        Guid matchId = record.Creation.MatchId;
        bool noObservers = !record.HasResultObservers || includeForcedTransitions && !record.HasAdjudicatedResult;
        bool released = record.IsTerminal && noObservers && !_pendingResults.ContainsKey(matchId);
        if (released)
        {
            _matchesById.Remove(matchId);
            _journalPositions.Remove(matchId);
            _matchesByLobby.Remove(record.Creation.LobbyInstanceId);
            _recoveredMatches.Remove(matchId);
            if (_logger?.IsEnabled(LogLevel.Information) == true)
            {
                _logger.LogInformation(MatchReleasedEvent, "Released terminal match {MatchId}.", matchId);
            }
        }

        return released;
    }

    private void RecoverActiveMatches(MatchJournal journal)
    {
        foreach (Guid matchId in journal.ReadStartedMatchIds())
        {
            try
            {
                if (journal.ReadHeader(matchId) is { } header)
                {
                    RecoverMatch(journal, header);
                }
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException)
            {
                _logger?.LogError(InvalidJournalEvent, ex,
                    "Cannot replay recovery journal for match {MatchId}.", matchId);
            }
        }
    }

    private void RecoverMatch(MatchJournal journal, MatchJournal.Header header)
    {
        MatchRecord record = Replay(journal, header);
        Guid id = header.Session.MatchId;
        DateTimeOffset lastEvent = _journalPositions[id].LastEvent;
        Apply(record, new(lastEvent, new(nameof(MatchRecord.TryInvalidateGuestsForRestart), Guid.Empty)),
            now => record.TryInvalidateGuestsForRestart(now));
        if (record.IsTerminal && !_pendingResults.ContainsKey(id) && !journal.AreStatisticsRecorded(id, _logger))
        {
            TrackCompletedResult(record);
        }

        if (record.IsTerminal && !CanRestoreResult(record))
        {
            _journalPositions.Remove(id);
        }
        else
        {
            RestoreMatch(record, header);
        }
    }

    private bool CanRestoreResult(MatchRecord record)
    {
        return record.HasEarlyResultRules && record.HasAdjudicatedResult && record.HasResultObservers
            && record.Lobby is not null && !HasResultExpired(record);
    }

    private void RestoreMatch(MatchRecord record, MatchJournal.Header header)
    {
        Guid id = header.Session.MatchId;
        _matchesById.Add(id, record);
        _matchesByLobby.Add(header.Session.LobbyInstanceId, record);
        if (!record.IsTerminal)
        {
            DateTimeOffset lastEvent = _journalPositions[id].LastEvent;
            MatchJournal.Entry pause = new(lastEvent, Entry(
                nameof(MatchRecord.PauseForRecovery), Guid.Empty, header.HasIndependentTurnClock).Action);
            Apply(record, pause, now => record.PauseForRecovery(now, header.HasIndependentTurnClock));
        }

        if (header.Lobby is not null)
        {
            _recoveredMatches.Add(id, (header.Session, header.Lobby,
                record.IsTerminal ? record.ReadResultObservers() : record.ActivePlayers));
            if (_logger?.IsEnabled(LogLevel.Information) == true)
            {
                _logger.LogInformation(RecoveredEvent, "Match {MatchId} restored pending reconnection.", id);
            }
        }
    }

    private MatchRecord Replay(MatchJournal journal, MatchJournal.Header header, int minimumSequence = 0)
    {
        MatchRecord record = MatchJournal.CreateRecord(header);
        int sequence = 0;
        DateTimeOffset lastEvent = header.Session.CreatedAtUtc;
        foreach (MatchJournal.Commit commit in journal.ReadEvents(header.Session.MatchId))
        {
            if (commit.HasNextRoundUpgrade)
            {
                record.ScheduleCurrentRules();
            }

            if (commit.HasSpecialActionsUpgrade)
            {
                record.ScheduleSpecialActions();
            }

            if (commit.HasEarlyResultRules)
            {
                record.EnableEarlyResultRules();
            }

            MatchJournal.Apply(record, commit.Entry);
            if (record.BoardRevision != commit.BoardRevision || record.LifecycleRevision != commit.LifecycleRevision)
            {
                throw new InvalidDataException("The match event replay produced a different revision.");
            }

            sequence++;
            lastEvent = commit.Entry.Time;
        }

        if (sequence < minimumSequence)
        {
            throw new InvalidDataException("The recovery journal lost committed events.");
        }

        _journalPositions[header.Session.MatchId] = (header, sequence, lastEvent);
        return record;
    }

    private T Apply<T>(MatchRecord record, MatchJournal.Entry entry, Func<DateTimeOffset, T> operation)
    {
        bool applyRuleUpgrades = entry.Action.Kind != nameof(MatchRecord.TryInvalidateGuestsForRestart);
        Guid id = record.Creation.MatchId;
        bool wasTerminal = record.IsTerminal;
        MatchLifecycleStatus previousStatus = record.LifecycleStatus;
        (long Board, long Lifecycle) previous = (record.BoardRevision, record.LifecycleRevision);
        T result;
        try
        {
            (bool upgradeNextRound, bool upgradeSpecial) = applyRuleUpgrades ? ScheduleRuleUpgrades(record) : default;
            result = operation(entry.Time);
            if (_journal is not null && previous != (record.BoardRevision, record.LifecycleRevision))
            {
                (MatchJournal.Header header, int sequence, _) = _journalPositions[id];
                _journal.Append(id, sequence + 1,
                    new MatchJournal.Commit(entry, record.BoardRevision, record.LifecycleRevision)
                    {
                        HasNextRoundUpgrade = upgradeNextRound,
                        HasSpecialActionsUpgrade = upgradeSpecial,
                        HasEarlyResultRules = applyRuleUpgrades
                    });
                _journalPositions[id] = (header, sequence + 1, entry.Time);
            }
        }
        catch
        {
            if (_journal is not null)
            {
                RestoreAfterFailedWrite(_journal, record);
            }

            throw;
        }

        if (previous != (record.BoardRevision, record.LifecycleRevision))
        {
            TraceTransition(record, entry.Action, previousStatus);
        }

        if (!wasTerminal && record.IsTerminal)
        {
            TrackCompletedResult(record);
        }

        return result;
    }

    private void RestoreAfterFailedWrite(MatchJournal journal, MatchRecord record)
    {
        Guid id = record.Creation.MatchId;
        try
        {
            (MatchJournal.Header header, int sequence, _) = _journalPositions[id];
            MatchRecord restored = Replay(journal, header, sequence);
            _matchesById[id] = restored;
            _matchesByLobby[record.Creation.LobbyInstanceId] = restored;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or JsonException or InvalidDataException)
        {
            _matchesById.Remove(id);
            _recoveredMatches.Remove(id);
            _logger?.LogError(RollbackFailureEvent, ex,
                "Cannot restore match {MatchId} after a failed journal write.", id);
        }
    }

    private static (bool NextRound, bool SpecialActions) ScheduleRuleUpgrades(MatchRecord record)
    {
        record.EnableEarlyResultRules();
        return (record.ScheduleCurrentRules(), record.ScheduleSpecialActions());
    }

    private void TraceTransition(MatchRecord record, MatchJournal.Action action, MatchLifecycleStatus previousStatus)
    {
        if (_logger?.IsEnabled(LogLevel.Information) != true)
        {
            return;
        }

        (long Revision, Guid? PlayerId, MatchBoardActionKind? Kind) activity = record.ReadLatestActivity();
        if (previousStatus != record.LifecycleStatus || action.Kind is nameof(MatchRecord.TryReconnect)
            or nameof(MatchRecord.TrySetConnected) or nameof(MatchRecord.TryLeaveMatch)
            or nameof(MatchRecord.TryInvalidateGuestsForRestart))
        {
            _logger.LogInformation(LifecycleEvent,
                "Match {MatchId} {PreviousStatus} to {MatchStatus}. Action {Operation}. Player {PlayerId}. "
                + "End reason {EndReason}. Winners {WinnerCount}.",
                record.Creation.MatchId, previousStatus, record.LifecycleStatus, action.Kind,
                action.PlayerId == Guid.Empty ? null : action.PlayerId, record.EndReason, record.WinnerCount);
        }
        else if ((action.Kind is nameof(MatchRecord.TryExpireTurn) or nameof(MatchRecord.TryVoteToExpel))
            && activity.Kind is MatchBoardActionKind.TurnExpired or MatchBoardActionKind.ExpelledByVote)
        {
            _logger.LogInformation(LifecycleEvent, "Match {MatchId}. Action {Action}. Player {PlayerId}.",
                record.Creation.MatchId, activity.Kind, activity.PlayerId);
        }
    }

    private void TrackCompletedResult(MatchRecord record)
    {
        if (record.ReadCompletedResult() is { } result)
        {
            _pendingResults[result.MatchId] = result;
            if (_logger?.IsEnabled(LogLevel.Information) == true)
            {
                _logger.LogInformation(ResultPendingEvent, "Result for match {MatchId} queued after {Rounds} rounds.",
                    result.MatchId, result.Rounds);
            }
        }
    }

    private MatchJournal.Entry Entry(string action, Guid player, object? payload = null)
    {
        JsonElement? data = _journal is not null && payload is not null
            ? JsonSerializer.SerializeToElement(payload)
            : null;
        return new MatchJournal.Entry(_timeProvider.GetUtcNow(), new MatchJournal.Action(action, player, data));
    }

    private MatchPlacementResult ApplySpecialAction(Guid matchId, (string Kind, Guid PlayerId, object Move) action,
        Func<MatchRecord, DateTimeOffset, MatchPlacementResult> apply)
    {
        MatchPlacementResult result = MatchPlacementResult.MatchUnavailable;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                result = Apply(record, Entry(action.Kind, action.PlayerId, action.Move), now => apply(record, now));
            }
        }

        return result;
    }

    private bool TrySetConnected(Guid matchId, Guid playerId, bool isConnected)
    {
        bool changed = false;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                changed = Apply(record, Entry(nameof(MatchRecord.TrySetConnected), playerId),
                    now => record.TrySetConnected(playerId, isConnected, now));
            }
        }

        return changed;
    }

    private bool TryTransition(Guid matchId, MatchLifecycleStatus next)
    {
        bool changed = false;
        lock (_syncRoot)
        {
            if (_matchesById.TryGetValue(matchId, out MatchRecord? record))
            {
                changed = Apply(record, Entry(nameof(MatchRecord.TryTransition), Guid.Empty, next),
                    now => record.TryTransition(next, now));
            }
        }

        return changed;
    }

    private MatchRecord CreateRecord(MatchStartRequest request)
    {
        Guid[] players = request.PlayerIds.ToArray();
        DateTimeOffset now = _timeProvider.GetUtcNow();
        MatchCreation session = new()
        {
            MatchId = Guid.NewGuid(),
            LobbyInstanceId = request.LobbyInstanceId,
            LobbyCode = request.LobbyCode,
            InitialHostPlayerId = request.HostPlayerId,
            PlayerIds = players,
            CreatedAtUtc = now.UtcDateTime
        };
        MatchRecord record;
        if (_journal is null)
        {
            record = new MatchRecord(session, now) { Lobby = request.Lobby };
        }
        else
        {
            MatchJournal.Header header = new(
                session,
                request.Lobby,
                Guid.NewGuid())
            {
                HasCurrentRules = true,
                HasSpecialActions = true,
                HasIndependentTurnClock = true
            };
            record = MatchJournal.CreateRecord(header);
            _journal.Start(header);
            _journalPositions.Add(session.MatchId, (header, 0, now));
        }

        return record;
    }

    private static void Validate(MatchStartRequest request)
    {
        if (request.LobbyInstanceId == Guid.Empty || string.IsNullOrWhiteSpace(request.LobbyCode)
            || !MatchRecord.HasValidPlayers(request.PlayerIds, request.HostPlayerId))
        {
            throw new ArgumentException("Invalid match initialization data.", nameof(request));
        }
    }

    private static void EnsureSameRequest(MatchCreation existing, MatchStartRequest request)
    {
        if (existing.LobbyCode != request.LobbyCode || existing.InitialHostPlayerId != request.HostPlayerId
            || !existing.PlayerIds.SequenceEqual(request.PlayerIds))
        {
            throw new InvalidOperationException("A match already exists for different lobby creation data.");
        }
    }
}
