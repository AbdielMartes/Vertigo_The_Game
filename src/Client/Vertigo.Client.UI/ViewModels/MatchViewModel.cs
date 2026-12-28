using System;
using Vertigo.Client.UI.Utilities.Audio;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Resources;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.Utilities.Validation;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Contracts.Synchronization;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class MatchViewModel : ViewModelBase, INavigationAware
{
    private static readonly TimeSpan LocalNetworkObservationInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan CountdownInterval = TimeSpan.FromMilliseconds(200);
    private readonly ITextLocalizer _text;
    private readonly ILobbyClient? _lobbies;
    private readonly INavigator? _navigation;
    private readonly PlayerSession? _session;
    private readonly ISessionGuard? _guard;
    private readonly IClientErrorText? _errors;
    private readonly MatchBoardRetry _boardRetry;
    private readonly MatchTurnClock _turnClock;
    private readonly MatchTurnClock _presenceClock;
    private readonly ActiveServerConnection? _serverConnection;
    private readonly TimeProvider _timeProvider;
    private readonly MatchMasterPlanDraft _masterPlanDraft = new();
    private readonly MatchExpulsionVoting _voting = new();
    private readonly MatchRoster _roster = new();
    private readonly MatchAudioCues? _audioCues;
    private readonly MatchReadDemand _readDemand = new();
    private long _requiredTurnRevision;
    private int? _presenceSeconds;
    private bool _wasExpelledForInactivity;
    private bool _isReconnectRequired;
    private bool _isInfrastructureSuspended;
    private long _infrastructureRevision;
    private bool _replaceMatchChannel;
    private bool _localNetworkUnavailable;
    private long? _lastNetworkObservation;
    private int? _remainingDeckModules;
    private int _boardPileLimit = MatchBoardLimits.MaximumPiles;
    private bool _isMatchUnavailable;
    private int _connectionLossCount;
    private DateTimeOffset? _turnDeadlineUtc;
    private int _masterPlanCount;
    private bool _hasSpentMasterPlan;
    private int _generation;
    private bool _isLoadingBoard;
    private bool _isExitConfirmationOpen;
    private bool _isLeavingMatch;
    private string _exitErrorMessage = string.Empty;
    private string _roundLabel = "—";
    private string? _turnPlayerName;
    private DispatcherTimer? _countdownTimer;
    private int? _turnSeconds;
    private bool _isMyTurn;
    private bool _hasCurrentHand;
    private bool _hasLegalPlacement;
    private bool _isSubmittingTurn;
    private bool _isTurnOutcomeUnconfirmed;
    private string _turnError = string.Empty;
    private string _errorMessage = string.Empty;
    private MatchCardRow? _selectedCard;
    private MatchPileRow? _selectedPile;
    private MatchPlayerRow? _selectedPlayer;
    private long _currentBoardRevision;
    private (long Session, MatchSyncCursor Cursor)? _syncCursor;
    private MatchTurn _turn = new();
    private MatchPresence _presence = new();
    private bool _isBoardInvalidated;
    private IReadOnlyList<MatchBoardMove> _recentMoves = Array.Empty<MatchBoardMove>();
    private int? _recyclesRemaining;
    private bool _isInversionAvailable;
    private MatchAvailableActions? _availableActions;
    private Guid _matchId;
    private string _lobbyCode = string.Empty;

    public IRelayCommand ReturnToMenuCommand { get; }
    public IAsyncRelayCommand ReconnectCommand { get; }
    public IAsyncRelayCommand ConfirmPresenceCommand { get; }
    public IAsyncRelayCommand RefreshBoardCommand { get; }
    public IRelayCommand ToggleRoundSummaryCommand { get; }
    public IAsyncRelayCommand PlaceCardCommand { get; }
    public IAsyncRelayCommand DismantleTowerCommand { get; }
    public IAsyncRelayCommand RecycleModuleCommand { get; }
    public IAsyncRelayCommand UseInversionCommand { get; }

    public IRelayCommand AddMasterPlanModuleCommand { get; }
    public IRelayCommand SelectMasterPlanCommand { get; }
    public IRelayCommand CancelMasterPlanCommand { get; }
    public IRelayCommand RemoveMasterPlanModuleCommand { get; }
    public IAsyncRelayCommand PlayMasterPlanCommand { get; }

    public ObservableCollection<MatchMoveRow> RecentMoves { get; } = new();

    public MatchResultsViewModel Results { get; }

    public ObservableCollection<MatchPlayerRow> Players { get; } = new();
    public ObservableCollection<MatchPileRow> Piles { get; } = new();
    public ObservableCollection<MatchCardRow> Hand { get; } = new();

    public IRelayCommand RequestExitCommand { get; }
    public IRelayCommand CancelExitCommand { get; }
    public IAsyncRelayCommand ConfirmExitCommand { get; }
    public int? RecyclesRemaining => _recyclesRemaining;
    public bool IsInversionAvailable => _isInversionAvailable;
    public MatchAvailableActions? AvailableActions => _availableActions;
    public string InversionRewardText => _text.Get("Match.Round.InversionReward");
    public string RoundClosedWithoutMovesText => _text.Get("Match.Round.ClosedWithoutMoves");
    public MatchPileRow? SelectedPile
    {
        get
        {
            return _selectedPile;
        }
        set
        {
            if (SetProperty(ref _selectedPile, value))
            {
                ClearMasterPlanDraft();
                RefreshTurnCommands();
            }
        }
    }

    public MatchPlayerRow? SelectedPlayer
    {
        get
        {
            return _selectedPlayer;
        }
        set
        {
            SetProperty(ref _selectedPlayer, value);
        }
    }

    public bool IsLoadingBoard
    {
        get
        {
            return _isLoadingBoard;
        }
        private set
        {
            if (SetProperty(ref _isLoadingBoard, value))
            {
                RefreshTurnCommands();
            }
        }
    }
    public IReadOnlyList<MatchRoundSummary> RoundSummaries => Results.RoundSummaries;

    public Guid MatchId => _matchId;
    public string LobbyCode => _lobbyCode;

    public MatchPlayerRow? OwnPlayer => Players.FirstOrDefault(player => player.IsMe);
    public string OwnPlayerText => _text.Get("Room.Self");
    public string ActivePlayerText => _text.Get("Match.Player.ActiveTurn");

    public bool IsReconnectRequired => _isReconnectRequired && !IsMatchUnavailable;
    public bool IsResultConnectionLost { get; private set; }
    public string ResultConnectionLostText => _text.Get("Match.Results.ConnectionLost");
    public bool IsMatchUnavailable => _isMatchUnavailable;
    public string MatchUnavailableText => _text.Get("Match.Connection.Unavailable");
    public string ReturnToMenuText => _text.Get("Match.Exit.ReturnHome");
    public string ReconnectText => _text.Get(_localNetworkUnavailable && !_isInfrastructureSuspended
        ? "Match.Connection.Local.Retry" : "Match.Connection.Reconnect");

    public string ConnectionTitle => RecoveryText("Title");
    public string ConnectionText => _isTurnOutcomeUnconfirmed && !_isInfrastructureSuspended
        ? _text.Get("Match.Action.OutcomeUnknown") : RecoveryText("Message");
    public string ConnectionStatus => RecoveryText("Status");
    public string ConfirmPresenceText => _text.Get("Match.Presence.Confirm");
    public bool IsConfirmPresenceVisible => _presenceSeconds is > 0 && (!_isMyTurn || _presence.CanConfirmDuringTurn)
        && !IsReconnectRequired && !IsMatchUnavailable;
    public bool HasPresenceNotice => !IsMatchUnavailable && (_wasExpelledForInactivity || _presenceSeconds.HasValue);
    public string PresenceNotice
    {
        get
        {
            string notice;
            if (_wasExpelledForInactivity)
            {
                notice = _text.Get("Match.Presence.Expelled");
            }
            else if (_presenceSeconds == 0)
            {
                notice = _text.Get(_isMyTurn ? "Match.Presence.TurnPending" : "Match.Presence.Pending");
            }
            else if (_isMyTurn)
            {
                string key = _presence.CanConfirmDuringTurn ? "Match.Presence.Play" : "Match.Presence.LegacyPlay";
                notice = _text.Get(key);
            }
            else
            {
                notice = string.Format(_text.Get("Match.Presence.Skipped"), _presenceSeconds);
            }

            return notice;
        }
    }

    public string RoundLabel
    {
        get
        {
            return _roundLabel;
        }
        set
        {
            SetProperty(ref _roundLabel, value);
        }
    }

    public string CurrentTurnLabel
    {
        get
        {
            string label = "—";
            if (_isMyTurn)
            {
                label = _text.Get("Match.Turn.YourTurn");
            }
            else if (_turnPlayerName is not null)
            {
                label = string.Format(_text.Get("Match.Turn.OtherPlayer"), _turnPlayerName);
            }

            return label;
        }
    }

    public string TurnSecondsLabel => _turnSeconds is int seconds
        ? string.Format(_text.Get("Match.Turn.Seconds"), seconds) : string.Empty;

    public bool HasTurnCountdown => _turnSeconds.HasValue && (_isMyTurn || !_presenceSeconds.HasValue);

    public string ErrorMessage
    {
        get
        {
            return _errorMessage;
        }
        set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public string TurnError => _turnError;
    public bool HasTurnError => _turnError.Length > 0
        && !IsReconnectRequired && !IsMatchUnavailable && !IsReturningToMenu;

    public MatchCardRow? SelectedCard
    {
        get
        {
            return _selectedCard;
        }
        set
        {
            if (SetProperty(ref _selectedCard, value))
            {
                ResetSpecialSelection();
                RefreshTurnCommands();
            }
        }
    }

    public bool IsExitConfirmationOpen
    {
        get
        {
            return _isExitConfirmationOpen;
        }
        private set
        {
            if (SetProperty(ref _isExitConfirmationOpen, value))
            {
                RefreshTurnCommands();
            }
        }
    }

    public string ExitErrorMessage
    {
        get
        {
            return _exitErrorMessage;
        }
        private set
        {
            if (SetProperty(ref _exitErrorMessage, value))
            {
                OnPropertyChanged(nameof(HasExitError));
            }
        }
    }

    public bool HasExitError => !string.IsNullOrEmpty(ExitErrorMessage);

    public string TitleText => _text.Get("Match.Title");
    public string RoundText => _text.Get("Match.Round");
    public string PlayersText => _text.Get("Match.Players");
    public string FloorsText => _text.Get("Match.Floors");
    public string BoardText => _text.Get("Match.Board");
    public string BoardHintText => IsSpecialActionSelected ? string.Empty : _text.Get("Match.BoardHint");
    public string BoardCapacityText => string.Format(_text.Get("Match.BoardCapacity"),
        Piles.Count(pile => !pile.IsEmpty),
        _boardPileLimit);
    public bool IsCentralDeckEmpty => _remainingDeckModules == 0;
    public string DeckEmptyText => _text.Get("Match.DeckEmpty");
    public string ModulePlacementHintText => _text.Get("Match.ModulePlacementHint");
    public bool IsModulePlacementHintVisible => _isMyTurn && _hasCurrentHand && !IsReconnectRequired
        && SelectedCard is { } card && !Piles.Any(pile => MatchTurnRules.CanPlace(pile.TopCardNumber, card.CardNumber));
    public string HandText => _text.Get("Match.Hand");
    public int MasterPlanCount => _masterPlanCount;
    public string MasterPlanTitle => _text.Get("Match.MasterPlan.Title");
    public bool HasMasterPlans => MasterPlanCount > 0;
    public string MasterPlanCountLabel => string.Format(_text.Get("Match.MasterPlan.Count"), _masterPlanCount);
    public bool IsActionPending => _isSubmittingTurn;
    public bool IsMasterPlanSelectionVisible => IsPreparingMasterPlan && !_isSubmittingTurn;
    public string MasterPlanStatusText => _text.Get(ReadMasterPlanStatusKey());

    public bool HasMasterPlanDraft => _masterPlanDraft.Modules.Count > 0;
    public string MasterPlanPreview => SelectedPile?.TopCardNumber is int top && _masterPlanDraft.Modules.Count > 0
        ? string.Join(" → ", _masterPlanDraft.Modules.Prepend(top)) : _text.Get("Match.MasterPlan.Hint");
    public IReadOnlyList<MatchMasterPlanStep> MasterPlanSteps =>
        HasMasterPlanDraft && SelectedPile?.TopCardNumber is int top
            ? _masterPlanDraft.Modules.Select(number => new MatchMasterPlanStep(number, IsTowerTop: false))
                .Prepend(new MatchMasterPlanStep(top, IsTowerTop: true)).ToArray()
            : Array.Empty<MatchMasterPlanStep>();

    public string AddMasterPlanModuleText => _text.Get("Match.MasterPlan.AddModule");
    public string StartMasterPlanText => _text.Get("Match.MasterPlan.Start");
    public string CancelMasterPlanText => _text.Get("Match.MasterPlan.Cancel");
    public string RemoveMasterPlanModuleText => _text.Get("Match.MasterPlan.RemoveModule");
    public string PlayMasterPlanText => _text.Get("Match.MasterPlan.Play");
    public string RecentMovesText => _text.Get("Match.RecentMoves");
    public string ChatText => _text.Get("Match.Chat");
    public string MessageHintText => _text.Get("Chat.DraftLabel");
    public string SendText => _text.Get("Match.Send");
    public string PlayCardText => _text.Get("Match.PlayCard");
    public string DismantleTowerText => _text.Get("Match.DismantleTower");
    private bool IsReturningToMenu => Results.HasFinalResult
        || (_session?.PlayerId is Guid playerId
            && _presence.Expelled.Contains(playerId));

    public string ExitText
    {
        get
        {
            string key = "Match.Exit";
            if (Results.HasFinalResult)
            {
                key = "Match.Results.Continue";
            }
            else if (IsReturningToMenu)
            {
                key = "Match.Exit.ReturnHome";
            }

            return _text.Get(key);
        }
    }
    public string ExitConfirmTitleText => _text.Get(IsReturningToMenu
        ? "Match.Exit.ReturnHome" : "Match.ExitConfirmTitle");
    public string ExitConfirmBodyText => _text.Get(IsReturningToMenu
        ? "Match.Exit.FinalBody" : "Match.ExitConfirmBody");
    public string CancelText => _text.Get("Match.Cancel");
    public string ConfirmText => _text.Get("Match.Confirm");
    public string ErrorTitleText => _text.Get("Room.ErrorHeading");

    public MatchViewModel(ITextLocalizer text) : this(text, null, TimeProvider.System)
    {
    }

    internal MatchViewModel(ITextLocalizer text, PlayerSession? session, TimeProvider timeProvider)
    {
        _text = text;
        _timeProvider = timeProvider;
        _boardRetry = new MatchBoardRetry(timeProvider);
        Results = new MatchResultsViewModel(text, timeProvider, _roster);
        ToggleRoundSummaryCommand = new RelayCommand(Results.ToggleRoundSummary);
        SendChatCommand = new AsyncRelayCommand(SendChatAsync, CanSendChat);
        _session = session;
        _turnClock = new MatchTurnClock(timeProvider);
        _presenceClock = new MatchTurnClock(timeProvider);
        ReconnectCommand = new AsyncRelayCommand(ReconnectAsync, () => IsReconnectRequired && !IsLoadingBoard
            && !_isSubmittingTurn && !_isLeavingMatch);
        ConfirmPresenceCommand = new AsyncRelayCommand(ConfirmPresenceAsync, CanConfirmPresence);
        ReturnToMenuCommand = new RelayCommand(() => ReturnToMenu(_session?.Generation));
        RefreshBoardCommand = new AsyncRelayCommand(RefreshBoardAsync);
        PlaceCardCommand = new AsyncRelayCommand(PlaceCardAsync, CanPlaceSelectedCard);
        DismantleTowerCommand = new AsyncRelayCommand(DismantleTowerAsync, CanDismantleSelectedTower);
        SelectRecycleCommand = new RelayCommand(() => SelectSpecialAction(SpecialAction.Recycle), CanInspectRecycle);
        SelectInversionCommand = new RelayCommand(
            () => SelectSpecialAction(SpecialAction.Inversion),
            CanInspectInversion);
        CancelMatchInteractionCommand = new RelayCommand(CancelMatchInteraction);
        ClearModuleSelectionCommand = new RelayCommand(ClearModuleSelection, CanClearModuleSelection);
        ConfirmSpecialActionCommand = new AsyncRelayCommand(ConfirmSpecialActionAsync, CanConfirmSpecialAction);
        RecycleModuleCommand = new AsyncRelayCommand(RecycleModuleAsync, CanRecycleSelectedModule);
        UseInversionCommand = new AsyncRelayCommand(UseInversionAsync, CanInvertSelectedTower);
        AddMasterPlanModuleCommand = new RelayCommand(AddMasterPlanModule, CanAddMasterPlanModule);
        SelectMasterPlanCommand = new RelayCommand(SelectMasterPlan, CanSelectMasterPlan);
        CancelMasterPlanCommand = new RelayCommand(CancelMasterPlan, () => IsPreparingMasterPlan && !_isSubmittingTurn);
        RemoveMasterPlanModuleCommand = new RelayCommand(RemoveMasterPlanModule, CanRemoveMasterPlanModule);
        PlayMasterPlanCommand = new AsyncRelayCommand(PlayMasterPlanAsync, CanPlayMasterPlan);
        ShowExpulsionPromptsCommand = new RelayCommand(ShowHiddenExpulsionPrompts);
        RequestExitCommand = new RelayCommand(RequestExit);
        CancelExitCommand = new RelayCommand(CancelExit, () => !_isLeavingMatch);
        ConfirmExitCommand = new AsyncRelayCommand(ConfirmExitAsync, CanConfirmExit);
    }

    public MatchViewModel(MatchBoardContext context, IChatClient chatClient)
        : this(context.Text, context.Session, TimeProvider.System)
    {
        _lobbies = context.Lobbies;
        _serverConnection = context.ServerConnection;
        _chatClient = chatClient;
        _guard = context.Guard;
        _errors = context.Errors;
        _navigation = context.Ui.Navigation;
        if (context.PlaySound is { } play)
        {
            _audioCues = new MatchAudioCues(play);
        }
    }

    public bool Activate(Guid matchId, string lobbyCode)
    {
        bool activated = matchId != Guid.Empty
            && !string.IsNullOrWhiteSpace(lobbyCode)
            && (_matchId != matchId
                || !string.Equals(_lobbyCode, lobbyCode, StringComparison.OrdinalIgnoreCase));
        if (activated)
        {
            Reset();
            _matchId = matchId;
            _lobbyCode = lobbyCode;
            OnPropertyChanged(nameof(MatchId));
            OnPropertyChanged(nameof(LobbyCode));
        }

        return activated;
    }

    public void Reset()
    {
        _generation++;
        ResetSpecialSelection();
        CancelMasterPlan();
        _matchId = Guid.Empty;
        _lobbyCode = string.Empty;
        SelectedPlayer = null;
        Players.Clear();
        OnPropertyChanged(nameof(OwnPlayer));
        _voting.Reset();
        _roster.Clear();
        ApplySpecialActions(null);
        _turn = new();
        _presence = new();
        _hiddenBallots.Clear();
        RefreshExpulsionPrompts();
        Piles.Clear();
        SetRemainingDeckModules(null);
        _boardPileLimit = MatchBoardLimits.MaximumPiles;
        OnPropertyChanged(nameof(BoardCapacityText));
        Hand.Clear();
        ResetChat();
        SelectedCard = null;
        SelectedPile = null;
        _currentBoardRevision = 0;
        _syncCursor = null;
        _readDemand.Reset();
        _audioCues?.Reset();
        _requiredTurnRevision = 0;
        _isBoardInvalidated = false;
        _boardRetry.Reset();
        _recentMoves = Array.Empty<MatchBoardMove>();
        RecentMoves.Clear();
        Results.Reset();
        SetResultConnectionLost(false);
        RefreshExitLabels();
        OnPropertyChanged(nameof(RoundSummaries));
        RoundLabel = "—";
        _turnPlayerName = null;
        _isMyTurn = false;
        _hasCurrentHand = false;
        _hasLegalPlacement = false;
        _isSubmittingTurn = false;
        SetTurnError(string.Empty);
        _turnDeadlineUtc = null;
        _hasSpentMasterPlan = false;
        SetMasterPlanCount(0);
        ClearMasterPlanDraft();
        _turnClock.SetDeadline(null, null);
        _presenceClock.SetDeadline(null, null);
        _wasExpelledForInactivity = false;
        SetMatchUnavailable(false);
        _infrastructureRevision = 0;
        SetInfrastructureSuspended(false);
        SetNeedsReconnect(false);
        RefreshTurnCountdown();
        OnPropertyChanged(nameof(CurrentTurnLabel));
        RefreshTurnCommands();
        ErrorMessage = string.Empty;
        SetLeavingMatch(false);
        IsExitConfirmationOpen = false;
        ExitErrorMessage = string.Empty;
        IsLoadingBoard = false;
        OnPropertyChanged(nameof(MatchId));
        OnPropertyChanged(nameof(LobbyCode));
    }

    public void OnNavigatedTo()
    {
        if (_lobbies is not null)
        {
            _lobbies.MatchBoardUpdated -= HandleLobbyMatchBoardUpdated;
            _lobbies.MatchBoardUpdated += HandleLobbyMatchBoardUpdated;
            _lobbies.StateInvalidated -= HandleLobbyStateInvalidated;
            _lobbies.StateInvalidated += HandleLobbyStateInvalidated;
            _lobbies.ConnectionLost -= HandleLobbyConnectionLost;
            _lobbies.ConnectionLost += HandleLobbyConnectionLost;
            _lobbies.MessageReceived -= HandleLobbyMessageReceived;
            _lobbies.MessageReceived += HandleLobbyMessageReceived;
        }
        StartCountdownTimer();
        RefreshLocalization();
        _ = RefreshBoardAsync();
    }

    public void OnNavigatedFrom()
    {
        if (_lobbies is not null)
        {
            _lobbies.MatchBoardUpdated -= HandleLobbyMatchBoardUpdated;
            _lobbies.StateInvalidated -= HandleLobbyStateInvalidated;
            _lobbies.ConnectionLost -= HandleLobbyConnectionLost;
            _lobbies.MessageReceived -= HandleLobbyMessageReceived;
        }
        StopCountdownTimer();
        ResetSpecialSelection();
        CancelMasterPlan();
        Results.StopRoundAnnouncements();
        ObserveLocalConnectivity(false);
        _lastNetworkObservation = null;
        ClearMasterPlanDraft();
        _generation++;
        _readDemand.Reset();
        _requiredTurnRevision = 0;
        _isBoardInvalidated = false;
        _boardRetry.Reset();
        _hasCurrentHand = false;
        _voting.ApplyPrivateHand(null);
        ApplySpecialActions(null);
        _syncCursor = null;
        _isSubmittingTurn = false;
        IsLoadingBoard = false;
        SetLeavingMatch(false);
        RefreshTurnCommands();
        IsExitConfirmationOpen = false;
        ExitErrorMessage = string.Empty;
    }

    internal void ObserveInfrastructureTransition(MatchBoardChanged change)
    {
        if (Results.HasFinalResult)
        {
            return;
        }

        if (change.ActionKind == MatchBoardActionKind.IsInfrastructureSuspended)
        {
            _infrastructureRevision = change.Revision;
            SetInfrastructureSuspended(true);
            BeginBoardRecovery(replaceChannel: false);
        }
        else if (change.ActionKind == MatchBoardActionKind.InfrastructureRestored && IsReconnectRequired)
        {
            _infrastructureRevision = change.Revision;
            _ = ReconnectAsync();
        }
    }

    public Task RefreshBoardAsync()
    {
        return IsReconnectRequired || IsMatchUnavailable ? Task.CompletedTask : RequestBoardAsync(reconnect: false);
    }

    internal bool ApplyMatchUpdate(MatchSyncUpdate update, long? receivedAt, MatchSyncCursor? known)
    {
        bool allowed = MatchBoardRevision.CanApply((update.MatchId, update.Revision),
            (_matchId, _currentBoardRevision), update.BaseRevision is null
                && known?.Revision == _currentBoardRevision && known?.Instance != update.Cursor?.Instance);
        if (allowed)
        {
            try
            {
                ApplyGroups(update, receivedAt);
            }
            catch (Exception ex)
            {
                RecordLocalBoardFailure(nameof(ApplyMatchUpdate), ex);
                throw;
            }
        }

        return allowed;
    }

    internal void ApplyBoardFailure(Exception exception, long session, bool isBoardRead)
    {
        FailureKind failure = CommunicationFailureClassifier.Classify(exception);
        if (Results.HasFinalResult)
        {
            if (CommunicationFailureClassifier.CanReconnect(failure) && failure != FailureKind.DependencyUnavailable)
            {
                SetResultConnectionLost(true);
            }

            return;
        }

        if (CommunicationFailureClassifier.CanReconnect(failure)
            || (!isBoardRead && failure == FailureKind.Timeout))
        {
            BeginBoardRecovery(failure != FailureKind.DependencyUnavailable);
        }
        else if (!IsReconnectRequired && IsRetryableBoardFailure(exception, isBoardRead,
            _readDemand.RequiredRevision > _currentBoardRevision) && _boardRetry.TrySchedule())
        {
            ErrorMessage = _text.Get("Match.Connection.SyncRetry");
        }
        else
        {
            StopBoardRecovery(exception, session);
        }
    }

    internal static bool IsRetryableBoardFailure(Exception exception, bool isBoardRead, bool awaitingNotifiedRevision)
    {
        return isBoardRead && (exception is FaultException<ServiceFault>
            { Detail.ErrorCode: ServiceErrorCodes.UnexpectedError }
            || (CommunicationFailureClassifier.Classify(exception) == FailureKind.Timeout && awaitingNotifiedRevision));
    }

    internal bool ObserveLocalConnectivity(bool unavailable)
    {
        bool restored = _localNetworkUnavailable && !unavailable;
        if (_localNetworkUnavailable != unavailable)
        {
            _localNetworkUnavailable = unavailable;
            NotifyConnectionTextChanged();
        }

        return restored && IsReconnectRequired && !_isInfrastructureSuspended;
    }

    public void RefreshLocalization()
    {
        Results.RefreshLocalization();
        OnPropertyChanged(nameof(ResultConnectionLostText));
        OnPropertyChanged(nameof(OwnPlayerText));
        OnPropertyChanged(nameof(ActivePlayerText));
        NotifyConnectionTextChanged();
        OnPropertyChanged(nameof(MatchUnavailableText));
        OnPropertyChanged(nameof(ReturnToMenuText));
        OnPropertyChanged(nameof(ConfirmPresenceText));
        RefreshPresenceNotice();
        RefreshPlayers();
        RefreshExpulsionPrompts();
        OnPropertyChanged(nameof(ShowExpulsionPromptsText));
        OnPropertyChanged(nameof(TitleText));
        OnPropertyChanged(nameof(RoundText));
        OnPropertyChanged(nameof(CurrentTurnLabel));
        OnPropertyChanged(nameof(TurnSecondsLabel));
        OnPropertyChanged(nameof(PlayersText));
        OnPropertyChanged(nameof(FloorsText));
        OnPropertyChanged(nameof(BoardText));
        OnPropertyChanged(nameof(BoardHintText));
        OnPropertyChanged(nameof(BoardCapacityText));
        OnPropertyChanged(nameof(DeckEmptyText));
        OnPropertyChanged(nameof(ModulePlacementHintText));
        OnPropertyChanged(nameof(HandText));
        OnPropertyChanged(nameof(MasterPlanCountLabel));
        OnPropertyChanged(nameof(MasterPlanTitle));
        OnPropertyChanged(nameof(MasterPlanPreview));
        OnPropertyChanged(nameof(AddMasterPlanModuleText));
        OnPropertyChanged(nameof(StartMasterPlanText));
        OnPropertyChanged(nameof(CancelMasterPlanText));
        OnPropertyChanged(nameof(RemoveMasterPlanModuleText));
        OnPropertyChanged(nameof(PlayMasterPlanText));
        OnPropertyChanged(nameof(ChatText));
        OnPropertyChanged(nameof(RecentMovesText));
        RefreshMoveHistory();
        OnPropertyChanged(nameof(MessageHintText));
        OnPropertyChanged(nameof(SendText));
        OnPropertyChanged(nameof(PlayCardText));
        OnPropertyChanged(nameof(DismantleTowerText));
        OnPropertyChanged(nameof(InversionRewardText));
        OnPropertyChanged(nameof(RoundClosedWithoutMovesText));
        RefreshExitLabels();
        OnPropertyChanged(nameof(RecycleText));
        OnPropertyChanged(nameof(InversionText));
        OnPropertyChanged(nameof(ClearSelectionText));
        RefreshSpecialActionPresentation();
        OnPropertyChanged(nameof(CancelText));
        OnPropertyChanged(nameof(ConfirmText));
        OnPropertyChanged(nameof(ErrorTitleText));
    }

    private void HandleLobbyConnectionLost(object? sender, EventArgs eventArgs)
    {
        int generation = _generation;
        long? session = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _session?.Generation;
        Dispatcher.UIThread.Post(() =>
        {
            if (IsCurrent(session, _matchId, generation) && _matchId != Guid.Empty)
            {
                ObserveMatchChannelLoss();
            }
        });
    }

    internal void ObserveMatchChannelLoss()
    {
        _connectionLossCount++;
        if (Results.HasFinalResult)
        {
            SetResultConnectionLost(true);
        }
        else
        {
            BeginBoardRecovery(replaceChannel: true);
        }
    }

    private void HandleLobbyMatchBoardUpdated(object? sender, MatchBoardChanged eventArgs)
    {
        int generation = _generation;
        long? session = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _session?.Generation;
        Dispatcher.UIThread.Post(() =>
        {
            if (session is not null && IsCurrent(session, eventArgs.MatchId, generation)
                && MatchBoardNotificationRules.IsRefreshRequired(
                    eventArgs,
                    new MatchBoardIdentity(_lobbyCode, _matchId),
                    Math.Max(_currentBoardRevision, _readDemand.RequiredRevision)))
            {
                if (CanPlayLiveMove())
                {
                    _audioCues?.ConfirmMove(eventArgs.Revision, eventArgs.ActionKind);
                }

                RequireBoardNotice(eventArgs);
                ObserveInfrastructureTransition(eventArgs);
                QueueBoardRefresh();
            }
        });
    }

    private void RequireBoardNotice(MatchBoardChanged change)
    {
        long previous = Math.Max(_currentBoardRevision, _readDemand.RequiredRevision);
        _readDemand.Require(change.Revision);
        if (change.Revision - previous != 1 || change.ActionKind is not
            (MatchBoardActionKind.ExpulsionVoteRecorded or MatchBoardActionKind.PresenceConfirmed))
        {
            _requiredTurnRevision = change.Revision;
            RefreshTurnCommands();
        }
    }

    private void QueueBoardRefresh()
    {
        if (IsLoadingBoard)
        {
            _readDemand.Defer();
        }
        else if (!_boardRetry.IsPending)
        {
            _ = RefreshBoardAsync();
        }
    }

    private void HandleLobbyStateInvalidated(object? sender, EventArgs eventArgs)
    {
        int generation = _generation;
        Guid matchId = _matchId;
        long? session = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _session?.Generation;
        Dispatcher.UIThread.Post(() => RefreshInvalidatedBoard(session, matchId, generation));
    }

    private void RefreshInvalidatedBoard(long? session, Guid matchId, int generation)
    {
        if (session is not null && IsCurrent(session, matchId, generation))
        {
            _isBoardInvalidated = true;
            _hasCurrentHand = false;
            RefreshTurnCommands();
            if (!IsLoadingBoard && !_boardRetry.IsPending)
            {
                _ = RefreshBoardAsync();
            }
        }
    }

    private Task ReconnectAsync()
    {
        return _isSubmittingTurn || _isLeavingMatch ? Task.CompletedTask : RequestBoardAsync(reconnect: true);
    }

    private async Task RequestBoardAsync(bool reconnect)
    {
        long? original = _session?.Generation;
        Guid matchId = _matchId;
        string lobbyCode = _lobbyCode;
        int generation = _generation;
        if (!Results.HasFinalResult && !IsLoadingBoard && matchId != Guid.Empty
            && _guard is not null && _lobbies is not null
            && _guard.HasActiveSession() && original is not null)
        {
            BoardRequestIdentity request = new(original.Value, matchId, generation);
            await LoadBoardAsync((lobbyCode, reconnect), request);
        }
    }

    private async Task LoadBoardAsync((string LobbyCode, bool Reconnect) options,
        BoardRequestIdentity request)
    {
        if (_session is not { } playerSession || _lobbies is not { } lobbies)
        {
            return;
        }

        _boardRetry.CancelPending();
        bool forceInitial = _isBoardInvalidated;
        _isBoardInvalidated = false;

        MatchSyncCursor? known = !forceInitial && _syncCursor is { } cached && cached.Session == request.Session
            ? cached.Cursor : null;
        if (known is null || options.Reconnect)
        {
            _hasCurrentHand = false;
        }
        IsLoadingBoard = true;
        int lossCount = _connectionLossCount;
        try
        {
            bool replaceChannel = options.Reconnect && _replaceMatchChannel;
            (MatchSyncUpdate Update, long ReceivedAt) state = await Task.Run(() => playerSession.RunWithToken(
                request.Session, token =>
                ReadBoard((options.LobbyCode, replaceChannel, known),
                    (lobbies, request.MatchId, playerSession.GetPlayerId(request.Session)), token)));
            await Dispatcher.UIThread.InvokeAsync(() =>
                ApplyLoadedBoard(state, request, (options.Reconnect, lossCount)));
        }
        catch (Exception ex)
        {
            await Dispatcher.UIThread.InvokeAsync(() => ApplyBoardLoadFailure(ex, request,
                (options.Reconnect, lossCount)));
        }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() => CompleteBoardRefresh(request));
        }
    }

    private void ApplyBoardLoadFailure(Exception ex, BoardRequestIdentity request,
        (bool Reconnect, int LossCount) attempt)
    {
        if (IsCurrentBoardReply(request, attempt.LossCount))
        {
            _hasCurrentHand = false;
            if (attempt.Reconnect && ex is FaultException<ServiceFault>
                { Detail.ErrorCode: ServiceErrorCodes.LobbyNotFound })
            {
                SetMatchUnavailable(true);
                SetInfrastructureSuspended(false);
                SetNeedsReconnect(false);
                ErrorMessage = string.Empty;
            }
            else
            {
                ApplyBoardFailure(ex, request.Session, isBoardRead: !attempt.Reconnect);
            }
        }
    }

    internal void ApplyLoadedBoard(
        (MatchSyncUpdate Update, long ReceivedAt) response,
        BoardRequestIdentity request,
        (bool Requested, int LossCount) reconnect)
    {
        if (IsCurrentBoardReply(request, reconnect.LossCount))
        {
            MatchSyncUpdate update = response.Update;
            MatchSyncCursor? previous = _syncCursor is { } cached && cached.Session == request.Session
                ? cached.Cursor : null;
            if (ApplyMatchUpdate(update, response.ReceivedAt, previous) && update.Cursor is { } cursor)
            {
                _syncCursor = (request.Session, cursor);
                CompleteBoardRecovery(reconnect.Requested);
            }
        }
    }

    private bool IsCurrentBoardReply(BoardRequestIdentity request, int lossCount)
    {
        return lossCount == _connectionLossCount && IsCurrent(request.Session, request.MatchId, request.Generation);
    }

    private void CompleteBoardRecovery(bool reconnected)
    {
        if (_isInfrastructureSuspended)
        {
            BeginBoardRecovery(replaceChannel: false);
        }
        else if (reconnected)
        {
            SetNeedsReconnect(false);
        }
        else if (IsReconnectRequired)
        {
            _hasCurrentHand = false;
        }
        else
        {
            _boardRetry.Reset();
        }
    }

    private (MatchSyncUpdate Update, long ReceivedAt) ReadBoard(
        (string LobbyCode, bool Reconnect, MatchSyncCursor? Known) options,
        (ILobbyClient Lobbies, Guid MatchId, Guid PlayerId) access, string token)
    {
        if (options.Reconnect)
        {
            access.Lobbies.ReconnectMatch(CreatePresenceRequest(options.LobbyCode, access.MatchId, token));
        }

        MatchSyncRequest sync = new()
        {
            LobbyCode = options.LobbyCode,
            MatchId = access.MatchId,
            SessionToken = token,
            Known = options.Known
        };
        MatchSyncUpdate update = access.Lobbies.GetMatchUpdate(sync);
        long receivedAt = _turnClock.GetTimestamp();
        try
        {
            MatchUpdateRules.Validate(update, (access.MatchId, access.PlayerId), options.Known);
        }
        catch (InvalidDataException ex)
        {
            RecordLocalBoardFailure(nameof(MatchUpdateRules.Validate), ex);
            throw;
        }

        return (update, receivedAt);
    }

    private static void RecordLocalBoardFailure(string operation, Exception ex)
    {
        ClientDiagnostics.Log.RecordUnexpectedFailure(operation, ex);
    }

    private void ValidatePresentation(MatchSyncUpdate update, Guid playerId)
    {
        List<MatchBoardPlayer> players = update.Players ?? _voting.Players;
        MatchTurn turn = update.Turn ?? _turn;
        MatchPresence presence = update.Presence ?? _presence;
        if ((turn.DeadlineUtc.HasValue && !players.Exists(player => player.PlayerId == turn.CurrentTurnPlayerId))
            || (update.Hand is { } hand && (presence.Expelled.Contains(playerId)
                || hand.VotingRevision != (update.Voting?.Revision ?? _voting.Revision))))
        {
            throw new InvalidDataException("The match groups contradict the current presentation.");
        }
    }

    private void ApplyGroups(MatchSyncUpdate update, long? receivedAt)
    {
        Guid localPlayer = _session?.PlayerId ?? update.PlayerId;
        ValidatePresentation(update, localPlayer);
        if (update.BaseRevision is null)
        {
            ResetSpecialSelection();
        }

        MatchSyncCursor? previous = _syncCursor?.Cursor;
        _syncCursor = null;
        bool wasFinal = Results.HasFinalResult;
        bool liveAudio = IsLiveAudioUpdate(update.BaseRevision);
        PrepareGroups(update, localPlayer);
        ApplyBoardPresentation(update, localPlayer);
        bool refreshHand = update.BaseRevision is null || update.Cursor?.Hand != previous?.Hand;
        ApplyHandPresentation(update, (refreshHand, localPlayer));
        Results.SetRoundReward(_turn.RoundNumber, RecyclesRemaining.HasValue && _hasCurrentHand);
        if (update.RecentMoves is not null || update.Rounds is not null)
        {
            RefreshMoveHistory();
        }
        SetBoardClocks(localPlayer, update.ServerTimeUtc, receivedAt);
        ObserveBoardAudio(liveAudio, wasFinal);
        RefreshTurnCountdown();
        if (update.Presence is not null || update.Turn is not null)
        {
            RefreshPresenceNotice();
        }

        _currentBoardRevision = update.Revision;
        RefreshTurnCommands();
        ErrorMessage = string.Empty;
    }

    private bool IsLiveAudioUpdate(long? baseRevision)
    {
        return !IsReconnectRequired && !_isInfrastructureSuspended
            && (baseRevision.HasValue || _currentBoardRevision == 0);
    }

    private void ObserveBoardAudio(bool live, bool wasFinal)
    {
        bool canPlay = live && !_isInfrastructureSuspended;
        DateTimeOffset? deadline = _isMyTurn && !Results.HasFinalResult ? _turnDeadlineUtc : null;
        _audioCues?.ObserveTurn(deadline, canPlay);
        if (canPlay && !wasFinal && Results.HasFinalResult && _currentBoardRevision > 0)
        {
            _audioCues?.Finish(Results.IsLocalWinner);
        }
    }

    private bool CanPlayLiveMove()
    {
        return _currentBoardRevision > 0 && !IsReconnectRequired && !_isInfrastructureSuspended
            && !_isBoardInvalidated && !IsMatchUnavailable;
    }

    private void PrepareGroups(MatchSyncUpdate update, Guid localPlayer)
    {
        if (update.Revision < _currentBoardRevision)
        {
            _readDemand.Reset(update.Revision);
            _requiredTurnRevision = 0;
            _infrastructureRevision = 0;
        }

        _turn = update.Turn ?? _turn;
        if (update.Turn is not null && update.Revision >= _infrastructureRevision)
        {
            _infrastructureRevision = update.Revision;
            SetInfrastructureSuspended(_turn.IsInfrastructureSuspended);
        }

        _presence = update.Presence ?? _presence;
        _voting.ApplyGroups(update, localPlayer);
        if (update.Players is not null)
        {
            _roster.Update(update.Players);
        }
    }

    private void ApplyBoardPresentation(MatchSyncUpdate update, Guid localPlayer)
    {
        bool turnOrPlayersChanged = update.Turn is not null || update.Players is not null;
        if (turnOrPlayersChanged)
        {
            ApplyTurnPresentation(localPlayer);
        }

        if (turnOrPlayersChanged || update.Voting is not null || update.Presence is not null)
        {
            RefreshPlayers();
        }

        if (update.Piles is not null)
        {
            SetProperty(ref _boardPileLimit, update.PileLimit ?? MatchBoardLimits.LegacyMaximumPiles,
                nameof(BoardCapacityText));
            UpdatePiles(update.Piles);
            SetRemainingDeckModules(update.RemainingDeckModules);
        }

        if (update.RecentMoves is not null)
        {
            _recentMoves = update.RecentMoves;
            _hasSpentMasterPlan |= _recentMoves.Any(move => move.PlayerId == localPlayer
                && move.ActionKind == MatchBoardActionKind.MasterPlan);
        }

        ApplyResults(update, localPlayer);
    }

    private void ApplyResults(MatchSyncUpdate update, Guid localPlayer)
    {
        if (update.Rounds is not null || update.Players is not null
            || update.Turn?.EndReason is not null and not MatchEndReason.None
            || (update.BaseRevision is null && Results.HasFinalResult))
        {
            int previousRoundCount = RoundSummaries.Count;
            Results.ApplyGroups(update, localPlayer, CanAnnounceRound(update));
            if (Results.HasFinalResult)
            {
                _boardRetry.Reset();
                SetInfrastructureSuspended(false);
                SetNeedsReconnect(false);
            }
            if (previousRoundCount != RoundSummaries.Count)
            {
                OnPropertyChanged(nameof(RoundSummaries));
            }
        }

        if (update.Turn is not null || update.Presence is not null)
        {
            RefreshExitLabels();
        }
    }

    private bool CanAnnounceRound(MatchSyncUpdate update)
    {
        return !IsReconnectRequired && !_isInfrastructureSuspended
            && (update.BaseRevision.HasValue || _currentBoardRevision == 0 && update.Revision == 1);
    }

    private void ApplyHandPresentation(MatchSyncUpdate update, (bool Changed, Guid LocalPlayer) hand)
    {
        bool expelled = _presence.Expelled.Contains(hand.LocalPlayer);
        if (hand.Changed)
        {
            ReplacePrivateHand(expelled ? null : update.Hand);
        }
        else
        {
            _hasCurrentHand = !expelled;
            if (update.Piles is not null)
            {
                RefreshLegalPlacement();
            }

            if (update.Turn is not null || update.Players is not null || update.Voting is not null
                || update.Presence is not null)
            {
                RefreshExpulsionPrompts();
            }
        }
    }

    private void CompleteBoardRefresh(BoardRequestIdentity request)
    {
        if (request.Generation == _generation)
        {
            IsLoadingBoard = false;
            bool needsRefresh = _readDemand.Complete(_currentBoardRevision, HasCurrentPrivateGroup());
            if ((needsRefresh || _isBoardInvalidated) && !_boardRetry.IsPending
                && IsCurrent(request.Session, request.MatchId, request.Generation))
            {
                _ = RefreshBoardAsync();
            }
        }
    }

    private void StopBoardRecovery(Exception exception, long session)
    {
        SetNeedsReconnect(false);
        _readDemand.ClearPending();
        _isBoardInvalidated = false;
        ErrorMessage = _errors?.FromException(exception, "Error.Unknown") ?? _text.Get("Error.Unknown");
        if (_errors?.IsUnauthorized(exception) == true)
        {
            _guard?.Invalidate(session);
        }
    }

    private void BeginBoardRecovery(bool replaceChannel)
    {
        SetTurnError(string.Empty);
        _replaceMatchChannel |= replaceChannel;
        SetNeedsReconnect(true);
        if (_lastNetworkObservation is null)
        {
            RefreshLocalConnectivity();
        }

        ErrorMessage = string.Empty;
        if (!_boardRetry.IsPending)
        {
            _boardRetry.TrySchedule(reconnecting: true);
        }
    }

    private void ApplyTurnPresentation(Guid localPlayer)
    {
        string round = _turn.RoundNumber?.ToString() ?? "—";
        bool changedRound = round != RoundLabel;
        RoundLabel = round;
        MatchBoardPlayer? current = _voting.Players.Find(player => player.PlayerId == _turn.CurrentTurnPlayerId);
        _turnPlayerName = current?.Username;
        _isMyTurn = current is not null && current.PlayerId == localPlayer;
        if (!_isMyTurn || changedRound || _turnDeadlineUtc != _turn.DeadlineUtc)
        {
            ResetSpecialSelection();
            CancelMasterPlan();
            SelectedCard = null;
            SelectedPile = null;
            ClearMasterPlanDraft();
        }

        _turnDeadlineUtc = _turn.DeadlineUtc;
        OnPropertyChanged(nameof(CurrentTurnLabel));
    }

    private void RefreshPlayers()
    {
        Guid? selectedPlayerId = SelectedPlayer?.PlayerId;
        Players.Clear();
        Guid? localPlayerId = _session?.PlayerId ?? _voting.LocalPlayerId;
        foreach (MatchBoardPlayer player in _voting.Players)
        {
            Players.Add(CreatePlayerRow(player, localPlayerId));
        }

        foreach (MatchBoardPlayer player in _roster.Players)
        {
            if (_presence.Expelled.Contains(player.PlayerId)
                && !_voting.Players.Exists(active => active.PlayerId == player.PlayerId))
            {
                Players.Add(CreatePlayerRow(player, localPlayerId));
            }
        }
        OnPropertyChanged(nameof(OwnPlayer));

        SelectedPlayer = Players.FirstOrDefault(player => !player.IsUnavailable && player.PlayerId == selectedPlayerId);
    }

    private MatchPlayerRow CreatePlayerRow(MatchBoardPlayer player, Guid? localPlayerId)
    {
        Guid targetId = player.PlayerId;
        MatchExpulsionVoteSummary? ballot = _voting.FindBallot(targetId);
        long ballotId = ballot?.BallotId ?? 0;
        bool legacyBallot = ballot is { BallotId: 0, IsRejected: false };
        bool canShowVote = _voting.IsEligibleTarget(targetId)
            && (legacyBallot || CanRequestExpulsion(targetId, ballotId));
        MatchExpulsionDecision decision =
            legacyBallot ? MatchExpulsionDecision.Support : MatchExpulsionDecision.Request;
        return new MatchPlayerRow
        {
            PlayerId = targetId,
            Username = player.Username,
            Avatar = AvatarCatalog.Resolve(player.AvatarId),
            FloorsBuilt = player.FloorsBuilt,
            SeatBrush = _roster.GetBrush(targetId, 0),
            StatusText = GetPlayerStatus(targetId),
            IsUnavailable = _presence.Expelled.Contains(targetId),
            IsCurrentTurn = targetId == _turn.CurrentTurnPlayerId,
            IsMe = targetId == localPlayerId,
            VoteText = _text.Get("Match.Expulsion.Vote"),
            VoteCommand = canShowVote
                ? new AsyncRelayCommand(
                    () => SubmitExpulsionAsync(targetId, decision, ballotId),
                    () => CanSubmitExpulsionDecision(targetId, decision, ballotId))
                : null
        };
    }

    private string GetPlayerStatus(Guid playerId)
    {
        string key = string.Empty;
        if (_presence.Expelled.Contains(playerId))
        {
            key = _presence.ExpelledByVote.Contains(playerId) ? "Match.Player.Expelled" : "Match.Player.Unavailable";
        }
        else if (playerId == (_session?.PlayerId ?? _voting.LocalPlayerId) && IsReconnectRequired)
        {
            key = "Match.Player.Disconnected";
        }
        else if (_presence.DeadlinesUtc.ContainsKey(playerId))
        {
            key = "Match.Player.Grace";
        }

        return key.Length == 0 ? string.Empty : _text.Get(key);
    }

    private static MatchPresenceRequest CreatePresenceRequest(string lobbyCode, Guid matchId, string token)
    {
        return new MatchPresenceRequest { LobbyCode = lobbyCode, MatchId = matchId, SessionToken = token };
    }

    private void SetMatchUnavailable(bool value)
    {
        if (SetProperty(ref _isMatchUnavailable, value, nameof(IsMatchUnavailable)))
        {
            OnPropertyChanged(nameof(IsReconnectRequired));
            RefreshPresenceNotice();
            RefreshTurnCommands();
        }
    }

    private void SetResultConnectionLost(bool value)
    {
        if (IsResultConnectionLost != value)
        {
            IsResultConnectionLost = value;
            OnPropertyChanged(nameof(IsResultConnectionLost));
        }
    }

    private string RecoveryText(string part)
    {
        string category = (_isInfrastructureSuspended, _localNetworkUnavailable) switch
        {
            (true, _) => "Infrastructure",
            (false, true) => "Local",
            _ => "Interrupted"
        };
        return _text.Get($"Match.Connection.{category}.{part}");
    }

    private bool RefreshLocalConnectivity()
    {
        bool restored = false;
        if (IsReconnectRequired && _replaceMatchChannel && !_isInfrastructureSuspended && _serverConnection is not null)
        {
            long now = _timeProvider.GetTimestamp();
            if (_lastNetworkObservation is null
                || _timeProvider.GetElapsedTime(_lastNetworkObservation.Value, now) >= LocalNetworkObservationInterval)
            {
                _lastNetworkObservation = now;
                restored = ObserveLocalConnectivity(_serverConnection.IsLocalNetworkUnavailable());
            }
        }

        return restored;
    }

    private void NotifyConnectionTextChanged()
    {
        OnPropertyChanged(nameof(ReconnectText));
        OnPropertyChanged(nameof(ConnectionTitle));
        OnPropertyChanged(nameof(ConnectionText));
        OnPropertyChanged(nameof(ConnectionStatus));
    }

    private void SetInfrastructureSuspended(bool value)
    {
        if (_isInfrastructureSuspended != value)
        {
            _isInfrastructureSuspended = value;
            NotifyConnectionTextChanged();
            if (value)
            {
                CancelMasterPlan();
                Results.StopRoundAnnouncements();
                _turnClock.SetDeadline(null, null);
                _presenceClock.SetDeadline(null, null);
                RefreshTurnCountdown();
            }
        }
    }

    private void SetNeedsReconnect(bool value)
    {
        if (!value)
        {
            _isTurnOutcomeUnconfirmed = false;
            NotifyConnectionTextChanged();
            _boardRetry.Reset();
            _replaceMatchChannel = false;
            _lastNetworkObservation = null;
            ObserveLocalConnectivity(false);
        }
        else
        {
            _hasCurrentHand = false;
            ResetSpecialSelection();
            CancelMasterPlan();
            Results.StopRoundAnnouncements();
        }

        if (SetProperty(ref _isReconnectRequired, value, nameof(IsReconnectRequired)))
        {
            RefreshPlayers();
            RefreshPresenceNotice();
            RefreshTurnCommands();
        }
    }

    private void RefreshPresenceNotice()
    {
        OnPropertyChanged(nameof(HasPresenceNotice));
        OnPropertyChanged(nameof(PresenceNotice));
        OnPropertyChanged(nameof(IsConfirmPresenceVisible));
        OnPropertyChanged(nameof(HasTurnCountdown));
        ConfirmPresenceCommand.NotifyCanExecuteChanged();
    }

    private bool CanConfirmPresence()
    {
        return IsConfirmPresenceVisible && _presenceClock.GetRemainingSeconds() is > 0
            && !IsLoadingBoard && !_isSubmittingTurn && !_isLeavingMatch;
    }

    private Task ConfirmPresenceAsync()
    {
        string lobbyCode = _lobbyCode;
        Guid matchId = _matchId;
        return CanConfirmPresence()
            ? SubmitTurnAsync((lobbies, token) =>
                lobbies.ConfirmMatchPresence(CreatePresenceRequest(lobbyCode, matchId, token)))
            : Task.CompletedTask;
    }

    private void UpdatePiles(IReadOnlyList<MatchBoardPile> piles)
    {
        bool unchanged = Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.Count))
            .SequenceEqual(piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)));
        if (!unchanged)
        {
            SelectedPile = null;
            Piles.Clear();
            foreach (MatchBoardPile pile in piles)
            {
                Piles.Add(new MatchPileRow
                {
                    Position = pile.Position,
                    TopCardNumber = pile.TopCardNumber,
                    Label = pile.Position.ToString(),
                    Count = pile.CardCount,
                    TopCardText = pile.TopCardNumber?.ToString() ?? "—"
                });
            }
            OnPropertyChanged(nameof(BoardCapacityText));
        }
    }

    private void SetRemainingDeckModules(int? count)
    {
        SetProperty(ref _remainingDeckModules, count, nameof(IsCentralDeckEmpty));
    }

    private bool CanSubmitTurn()
    {
        return _isMyTurn && _hasCurrentHand && !_isInfrastructureSuspended
            && !IsReconnectRequired && !IsMatchUnavailable && _currentBoardRevision >= _requiredTurnRevision
            && !_isSubmittingTurn && !_isLeavingMatch && !IsExitConfirmationOpen
            && _turnClock.GetRemainingSeconds() is > 0;
    }

    private bool CanPlaceSelectedCard()
    {
        return CanSubmitTurn() && !IsSpecialActionSelected && !IsPreparingMasterPlan && !HasMasterPlanDraft
            && SelectedPile is { } pile && Piles.Contains(pile)
            && SelectedCard is { } card && Hand.Contains(card)
            && MatchTurnRules.CanPlace(pile.TopCardNumber, card.CardNumber);
    }

    private bool CanDismantleSelectedTower()
    {
        return CanSubmitTurn() && CanDismantlePile
            && SelectedPile is { TopCardNumber: not null } pile && Piles.Contains(pile);
    }

    private Task PlaceCardAsync()
    {
        MatchPileRow? pile = SelectedPile;
        int? card = SelectedCard?.CardNumber;
        string lobbyCode = _lobbyCode;
        long revision = _currentBoardRevision;
        return CanPlaceSelectedCard() && pile is not null && card is int module
            ? SubmitTurnAsync((lobbies, token) => lobbies.PlaceMatchCard(new MatchPlaceRequest
            {
                LobbyCode = lobbyCode,
                SessionToken = token,
                CardNumber = module,
                PilePosition = pile.Position,
                ExpectedRevision = revision
            }), MatchBoardActionKind.Placement)
            : Task.CompletedTask;
    }

    private Task DismantleTowerAsync()
    {
        MatchPileRow? pile = SelectedPile;
        string lobbyCode = _lobbyCode;
        long revision = _currentBoardRevision;
        return CanDismantleSelectedTower() && pile is not null
            ? SubmitTurnAsync((lobbies, token) => lobbies.DismantleMatchTower(new MatchDismantleRequest
            {
                LobbyCode = lobbyCode,
                SessionToken = token,
                PilePosition = pile.Position,
                ExpectedRevision = revision
            }), MatchBoardActionKind.Dismantle)
            : Task.CompletedTask;
    }

    private bool CanRecycleSelectedModule()
    {
        return CanSubmitTurn() && _masterPlanDraft.Modules.Count == 0
            && RecyclesRemaining > 0 && !IsCentralDeckEmpty
            && AvailableActions is { } actions && actions.HasFlag(MatchAvailableActions.Recycle)
            && SelectedCard is { } card && Hand.Contains(card)
            && Piles.All(pile => !MatchTurnRules.CanPlace(pile.TopCardNumber, card.CardNumber));
    }

    private bool CanInvertSelectedTower()
    {
        return CanSelectInversion()
            && SelectedPile is { } pile && Piles.Contains(pile)
            && SelectedCard is { } card && Hand.Contains(card)
            && card.CardNumber is int module && MatchModuleRules.IsValidInversion(pile.TopCardNumber, module);
    }

    private bool CanSelectInversion()
    {
        return CanSubmitTurn() && _masterPlanDraft.Modules.Count == 0 && IsInversionAvailable
            && AvailableActions is { } actions && actions.HasFlag(MatchAvailableActions.Inversion);
    }

    private Task RecycleModuleAsync()
    {
        MatchRecycleRequest request = new()
        {
            LobbyCode = _lobbyCode,
            MatchId = _matchId,
            CardNumber = SelectedCard?.CardNumber ?? 0,
            ExpectedRevision = _currentBoardRevision
        };
        return CanRecycleSelectedModule()
            ? SubmitTurnAsync((lobbies, token) =>
            {
                request.SessionToken = token;
                return lobbies.RecycleMatchModule(request);
            }, MatchBoardActionKind.Recycled)
            : Task.CompletedTask;
    }

    private Task UseInversionAsync()
    {
        MatchInversionRequest request = new()
        {
            LobbyCode = _lobbyCode,
            MatchId = _matchId,
            CardNumber = SelectedCard?.CardNumber ?? 0,
            PilePosition = SelectedPile?.Position ?? 0,
            ExpectedRevision = _currentBoardRevision
        };
        return CanInvertSelectedTower()
            ? SubmitTurnAsync((lobbies, token) =>
            {
                request.SessionToken = token;
                return lobbies.UseMatchInversion(request);
            }, MatchBoardActionKind.StructuralInversion)
            : Task.CompletedTask;
    }

    private bool CanAddMasterPlanModule()
    {
        return CanPreparePlan()
            && SelectedPile is { } pile && Piles.Contains(pile)
            && SelectedCard is { } card && Hand.Contains(card)
            && _masterPlanDraft.CanAppend(pile.TopCardNumber, card.CardNumber);
    }

    private bool CanPreparePlan()
    {
        return CanSubmitTurn() && IsPreparingMasterPlan && HasMasterPlans && HasCurrentPlanSession();
    }

    private void AddMasterPlanModule()
    {
        if (CanAddMasterPlanModule() && SelectedCard?.CardNumber is int card
            && _masterPlanDraft.TryAppend(SelectedPile?.TopCardNumber, card))
        {
            OnMasterPlanDraftChanged();
        }
    }

    private bool CanRemoveMasterPlanModule()
    {
        return !_isSubmittingTurn && _masterPlanDraft.Modules.Count > 0;
    }

    private void RemoveMasterPlanModule()
    {
        if (CanRemoveMasterPlanModule() && _masterPlanDraft.RemoveLast())
        {
            OnMasterPlanDraftChanged();
        }
    }

    private bool CanPlayMasterPlan()
    {
        return CanPreparePlan() && _masterPlanDraft.CanPlay
            && SelectedPile is { TopCardNumber: not null } pile && Piles.Contains(pile);
    }

    private Task PlayMasterPlanAsync()
    {
        MatchPileRow? pile = SelectedPile;
        string lobbyCode = _lobbyCode;
        long revision = _currentBoardRevision;
        List<int> modules = new(_masterPlanDraft.Modules);

        return CanPlayMasterPlan() && pile is not null
            ? SubmitTurnAsync((lobbies, token) => lobbies.UseMatchMasterPlan(new MatchMasterPlanRequest
            {
                LobbyCode = lobbyCode,
                SessionToken = token,
                CardNumbers = modules,
                PilePosition = pile.Position,
                ExpectedRevision = revision
            }), MatchBoardActionKind.MasterPlan)
            : Task.CompletedTask;
    }

    private async Task SubmitTurnAsync(Func<ILobbyClient, string, MatchActionReceipt> submit,
        MatchBoardActionKind? kind = null)
    {
        if (_session is { } playerSession && playerSession.Generation is long session
            && _lobbies is { } lobbies && _guard?.HasActiveSession() == true)
        {
            BoardRequestIdentity request = new(session, _matchId, _generation);
            _isSubmittingTurn = true;
            SetTurnError(string.Empty);
            RefreshTurnCommands();
            try
            {
                MatchActionReceipt receipt = await Task.Run(() =>
                    playerSession.RunWithToken(session, token => submit(lobbies, token)));
                await Dispatcher.UIThread.InvokeAsync(() => ApplyTurnResult(receipt, request, kind));
            }
            catch (Exception ex)
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (IsCurrent(request.Session, request.MatchId, request.Generation))
                    {
                        ApplyTurnFailure(ex, request.Session);
                    }
                });
            }
            finally
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (request.Generation == _generation)
                    {
                        _isSubmittingTurn = false;
                        RefreshTurnCommands();
                    }
                });
            }
        }
    }

    internal void ApplyTurnFailure(Exception exception, long session)
    {
        if (_errors?.IsUnauthorized(exception) == true)
        {
            _guard?.Invalidate(session);
        }
        else if (!IsReturningToMenu && !IsMatchUnavailable)
        {
            if (CommunicationFailureClassifier.CanReconnect(CommunicationFailureClassifier.Classify(exception)))
            {
                _isTurnOutcomeUnconfirmed |= CommunicationFailureClassifier.HasUnconfirmedOutcome(exception);
                NotifyConnectionTextChanged();
                ApplyBoardFailure(exception, session, isBoardRead: false);
            }
            else if (!IsReconnectRequired && exception is not OperationCanceledException)
            {
                SetTurnError(_errors?.FromException(exception, "Error.Unknown") ?? _text.Get("Error.Unknown"));
                RefreshAfterTurnRejection((exception as FaultException<ServiceFault>)?.Detail?.ErrorCode);
            }
        }
    }

    private void RefreshAfterTurnRejection(string? errorCode)
    {
        if (errorCode is ServiceErrorCodes.MatchStaleRevision or ServiceErrorCodes.MatchTurnExpired
            or ServiceErrorCodes.MatchStaleVote or ServiceErrorCodes.MatchAlreadyVoted)
        {
            _hasCurrentHand = false;
            QueueBoardRefresh();
        }
    }

    private void SetTurnError(string value)
    {
        if (SetProperty(ref _turnError, value, nameof(TurnError)))
        {
            OnPropertyChanged(nameof(HasTurnError));
        }
    }

    private void ApplyTurnResult(MatchActionReceipt receipt, BoardRequestIdentity request, MatchBoardActionKind? kind)
    {
        if (receipt.MatchId == request.MatchId && IsCurrent(request.Session, request.MatchId, request.Generation))
        {
            if (kind is { } action && receipt.Revision >= _currentBoardRevision && CanPlayLiveMove())
            {
                _audioCues?.ConfirmMove(receipt.Revision, action);
            }

            if (receipt.Revision > _currentBoardRevision || !HasCurrentPrivateGroup())
            {
                _readDemand.Require(receipt.Revision);
                _requiredTurnRevision = Math.Max(_requiredTurnRevision, receipt.Revision);
                _hasCurrentHand = false;
                QueueBoardRefresh();
            }
        }
    }

    private bool HasCurrentPrivateGroup()
    {
        return _hasCurrentHand || (_session?.PlayerId is Guid playerId && _presence.Expelled.Contains(playerId));
    }

    private void ReplacePrivateHand(MatchPrivateHand? hand)
    {
        _hasCurrentHand = hand is not null;
        _voting.ApplyPrivateHand(hand);
        ApplySpecialActions(hand);
        RefreshExpulsionPrompts();
        SetMasterPlanCount(hand?.MasterPlans ?? 0);
        if (hand is null || !HasMasterPlans || !_masterPlanDraft.IsStillInHand(hand.Cards))
        {
            CancelMasterPlan();
            ClearMasterPlanDraft();
        }

        ReplaceModules(hand?.Cards);
        RefreshLegalPlacement();
    }

    private void ReplaceModules(IReadOnlyList<int>? cards)
    {
        if (cards is not null && Hand.Select(card => card.CardNumber).SequenceEqual(cards.Select(card => (int?)card)))
        {
            return;
        }

        int? previouslySelected = SelectedCard?.CardNumber;
        SelectedCard = null;
        Hand.Clear();
        if (cards is not null)
        {
            foreach (int card in cards)
            {
                Hand.Add(new MatchCardRow
                {
                    DisplayValue = card.ToString(),
                    CardNumber = card,
                    PlanOrder = _masterPlanDraft.GetOrder(card)
                });
            }
        }

        if (previouslySelected.HasValue)
        {
            SelectedCard = Hand.FirstOrDefault(card => card.CardNumber == previouslySelected);
        }

    }

    private void ApplySpecialActions(MatchPrivateHand? hand)
    {
        SetProperty(ref _recyclesRemaining, hand?.RecyclesRemaining, nameof(RecyclesRemaining));
        SetProperty(ref _isInversionAvailable, hand?.IsInversionAvailable ?? false, nameof(IsInversionAvailable));
        SetProperty(ref _availableActions, hand?.AvailableActions, nameof(AvailableActions));
    }

    private void RefreshLegalPlacement()
    {
        _hasLegalPlacement = Piles.Any(pile =>
            Hand.Any(card => MatchTurnRules.CanPlace(pile.TopCardNumber, card.CardNumber)));
    }

    private void RefreshTurnCommands()
    {
        OnPropertyChanged(nameof(HasTurnError));
        OnPropertyChanged(nameof(IsModulePlacementHintVisible));
        OnPropertyChanged(nameof(IsActionPending));
        OnPropertyChanged(nameof(IsMasterPlanSelectionVisible));
        OnPropertyChanged(nameof(MasterPlanStatusText));
        SendChatCommand.NotifyCanExecuteChanged();
        ReconnectCommand.NotifyCanExecuteChanged();
        ConfirmPresenceCommand.NotifyCanExecuteChanged();
        ConfirmExitCommand.NotifyCanExecuteChanged();
        PlaceCardCommand.NotifyCanExecuteChanged();
        DismantleTowerCommand.NotifyCanExecuteChanged();
        RecycleModuleCommand.NotifyCanExecuteChanged();
        UseInversionCommand.NotifyCanExecuteChanged();
        RefreshSpecialActionPresentation();
        AddMasterPlanModuleCommand.NotifyCanExecuteChanged();
        SelectMasterPlanCommand.NotifyCanExecuteChanged();
        CancelMasterPlanCommand.NotifyCanExecuteChanged();
        RemoveMasterPlanModuleCommand.NotifyCanExecuteChanged();
        PlayMasterPlanCommand.NotifyCanExecuteChanged();
        foreach (MatchExpulsionPrompt prompt in ExpulsionPrompts)
        {
            prompt.AcceptCommand.NotifyCanExecuteChanged();
            prompt.RejectCommand.NotifyCanExecuteChanged();
        }

        foreach (MatchPlayerRow player in Players)
        {
            player.VoteCommand?.NotifyCanExecuteChanged();
        }
    }

    private void SetMasterPlanCount(int count)
    {
        if (SetProperty(ref _masterPlanCount, count, nameof(MasterPlanCountLabel)))
        {
            OnPropertyChanged(nameof(HasMasterPlans));
            OnPropertyChanged(nameof(MasterPlanCount));
        }
    }

    private void ClearMasterPlanDraft()
    {
        if (_masterPlanDraft.Modules.Count > 0)
        {
            _masterPlanDraft.Clear();
            OnMasterPlanDraftChanged();
        }
    }

    private void OnMasterPlanDraftChanged()
    {
        foreach (MatchCardRow card in Hand)
        {
            card.PlanOrder = _masterPlanDraft.GetOrder(card.CardNumber);
        }

        OnPropertyChanged(nameof(MasterPlanPreview));
        OnPropertyChanged(nameof(HasMasterPlanDraft));
        OnPropertyChanged(nameof(MasterPlanSteps));
        UpdatePilePlanPreview();
        RefreshTurnCommands();
    }

    private void StartCountdownTimer()
    {
        if (_countdownTimer is null)
        {
            _countdownTimer = new DispatcherTimer { Interval = CountdownInterval };
            _countdownTimer.Tick += HandleCountdownTick;
            _countdownTimer.Start();
        }

        RefreshTurnCountdown();
    }

    private void StopCountdownTimer()
    {
        if (_countdownTimer is not null)
        {
            _countdownTimer.Stop();
            _countdownTimer.Tick -= HandleCountdownTick;
            _countdownTimer = null;
        }
    }

    private void HandleCountdownTick(object? sender, EventArgs eventArgs)
    {
        RefreshTurnCountdown();
        if (CanPlayLiveMove() && _currentBoardRevision >= _requiredTurnRevision)
        {
            _audioCues?.ObserveSeconds(_turnSeconds);
        }

        Results.UpdateRoundPreview();
        bool connectionRestored = RefreshLocalConnectivity();
        if (!IsLoadingBoard && !IsMatchUnavailable && !_isLeavingMatch && !_isSubmittingTurn
            && (connectionRestored || _boardRetry.IsDue))
        {
            _ = IsReconnectRequired ? ReconnectAsync() : RefreshBoardAsync();
        }
    }

    private void SetBoardClocks(Guid playerId, DateTimeOffset? serverTime, long? receivedAt)
    {
        if (_isInfrastructureSuspended)
        {
            _turnClock.SetDeadline(null, null);
            _presenceClock.SetDeadline(null, null);
            return;
        }

        _turnClock.SetDeadline(_turn.DeadlineUtc, serverTime, receivedAt);
        DateTimeOffset? presenceDeadline = null;
        if (_presence.DeadlinesUtc.TryGetValue(playerId, out DateTimeOffset deadline))
        {
            presenceDeadline = deadline;
        }

        _wasExpelledForInactivity = _presence.Inactive.Contains(playerId);
        _presenceClock.SetDeadline(presenceDeadline, serverTime, receivedAt);
    }

    private void RefreshTurnCountdown()
    {
        if (IsPreparingMasterPlan && !HasCurrentPlanSession())
        {
            CancelMasterPlan();
        }

        int? presenceSeconds = _presenceClock.GetRemainingSeconds();
        if (presenceSeconds != _presenceSeconds)
        {
            _presenceSeconds = presenceSeconds;
            RefreshPresenceNotice();
        }

        if (SetProperty(ref _turnSeconds, _turnClock.GetRemainingSeconds(), nameof(TurnSecondsLabel)))
        {
            OnPropertyChanged(nameof(HasTurnCountdown));
            if (_turnSeconds == 0)
            {
                CancelMasterPlan();
                ClearMasterPlanDraft();
            }

            RefreshTurnCommands();
        }
    }

    private bool IsCurrent(long? original, Guid matchId, int generation)
    {
        return generation == _generation && _matchId == matchId
            && _guard is not null && original is long active && _guard.IsCurrent(active);
    }

    private string ReadMasterPlanStatusKey()
    {
        string key = "Match.Action.Unavailable";
        if (_isSubmittingTurn)
        {
            key = "Match.Action.Pending";
        }
        else if (_hasCurrentHand && !HasMasterPlans && _hasSpentMasterPlan)
        {
            key = "Match.Action.Spent";
        }
        else if (HasMasterPlanDraft)
        {
            key = "Match.Action.Selected";
        }
        else if (HasMasterPlans && CanSubmitTurn())
        {
            key = "Match.Action.Available";
        }

        return key;
    }

    private void RefreshMoveHistory()
    {
        List<MatchMoveRow> history = _recentMoves.Select(move => new MatchMoveRow(
            FormatMove(move),
            move.Revision)).ToList();
        AddGlobalClosures(history);
        MatchMoveRow[] rows = history.OrderBy(move => move.Revision).TakeLast(VisibleMoveLimit).ToArray();
        if (!RecentMoves.SequenceEqual(rows))
        {
            RecentMoves.Clear();
            foreach (MatchMoveRow row in rows)
            {
                RecentMoves.Add(row);
            }
        }
    }

    private string FormatMove(MatchBoardMove move)
    {
        return move.ActionKind switch
        {
            MatchBoardActionKind.Dismantle => string.Format(_text.Get("Match.Move.Dismantle"),
                move.PlayerUsername, move.PilePosition),
            MatchBoardActionKind.TurnExpired => FormatPlayerMove("Match.Move.TurnExpired", move),
            MatchBoardActionKind.TurnSkipped => FormatPlayerMove("Match.Move.TurnSkipped", move),
            MatchBoardActionKind.TurnSkippedNoMoves => FormatPlayerMove("Match.Move.SkippedNoMoves", move),
            MatchBoardActionKind.Recycled => FormatPlayerMove("Match.Move.Recycled", move),
            MatchBoardActionKind.PresenceConfirmed => FormatPlayerMove("Match.Move.PresenceConfirmed", move),
            MatchBoardActionKind.LeftMatch => FormatPlayerMove("Match.Move.LeftMatch", move),
            MatchBoardActionKind.ExpelledByVote => FormatPlayerMove("Match.Move.ExpelledByVote", move),
            _ => FormatPlacementMove(move)
        };
    }

    private string FormatPlayerMove(string key, MatchBoardMove move)
    {
        return string.Format(_text.Get(key), move.PlayerUsername);
    }

    private string FormatPlacementMove(MatchBoardMove move)
    {
        string key = move.ActionKind switch
        {
            MatchBoardActionKind.MasterPlan => "Match.Move.MasterPlan",
            MatchBoardActionKind.StructuralInversion => "Match.Move.StructuralInversion",
            _ => "Match.Move.Placement"
        };
        IEnumerable<int> chain = move.PreviousTop is int top ? move.CardNumbers.Prepend(top) : move.CardNumbers;
        return string.Format(_text.Get(key), move.PlayerUsername, string.Join(" → ", chain), move.PilePosition);
    }

    private void RefreshExitLabels()
    {
        OnPropertyChanged(nameof(IsExpelledByVote));
        OnPropertyChanged(nameof(ExpelledByVoteText));
        OnPropertyChanged(nameof(ExitText));
        OnPropertyChanged(nameof(ExitConfirmTitleText));
        OnPropertyChanged(nameof(ExitConfirmBodyText));
    }

    private void RequestExit()
    {
        if (Results.HasFinalResult && IsResultConnectionLost)
        {
            ReturnToMenu(_session?.Generation);
            return;
        }

        ExitErrorMessage = string.Empty;
        IsExitConfirmationOpen = true;
    }

    private void CancelExit()
    {
        if (!_isLeavingMatch)
        {
            IsExitConfirmationOpen = false;
        }
    }

    private bool CanConfirmExit()
    {
        return IsExitConfirmationOpen && !_isLeavingMatch && !_isSubmittingTurn && _matchId != Guid.Empty
            && _lobbies is not null && _navigation is not null;
    }

    private async Task ConfirmExitAsync()
    {
        PlayerSession? playerSession = _session;
        long? session = playerSession?.Generation;
        if (CanConfirmExit() && playerSession is not null && session is not null
            && _guard?.HasActiveSession() == true && _lobbies is not null)
        {
            BoardRequestIdentity identity = new(session.Value, _matchId, _generation);
            MatchLeaveRequest request = new()
            {
                MatchId = _matchId,
                LobbyCode = _lobbyCode
            };
            ExitErrorMessage = string.Empty;
            SetLeavingMatch(true);
            try
            {
                bool left = await Task.Run(() => playerSession.RunWithToken(session, token =>
                {
                    request.SessionToken = token;
                    return _lobbies.LeaveMatch(request);
                }));
                await Dispatcher.UIThread.InvokeAsync(() => ApplyExitResult(identity, left));
            }
            catch (Exception ex)
            {
                await RecoverExitOutcomeAsync(identity, ex);
            }
            finally
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (identity.Generation == _generation)
                    {
                        SetLeavingMatch(false);
                    }
                });
            }
        }
    }

    private async Task RecoverExitOutcomeAsync(BoardRequestIdentity identity, Exception exception)
    {
        if (!CommunicationFailureClassifier.HasUnconfirmedOutcome(exception) || Results.HasFinalResult
            || !IsCurrent(identity.Session, identity.MatchId, identity.Generation)
            || _session is not { } session || _lobbies is not { } lobbies)
        {
            await Dispatcher.UIThread.InvokeAsync(() => ShowExitError(identity, exception));
            return;
        }

        try
        {
            LobbyPreparation? current = await Task.Run(() => session.RunWithToken(identity.Session,
                lobbies.GetCurrentLobby));
            bool hasLeft = current?.MatchId != identity.MatchId;
            await Dispatcher.UIThread.InvokeAsync(() => ApplyExitResult(identity, hasLeft));
        }
        catch (Exception ex)
        {
            await Dispatcher.UIThread.InvokeAsync(() => ShowExitError(identity, ex));
        }
    }

    private void ApplyExitResult(BoardRequestIdentity identity, bool left)
    {
        if (IsCurrent(identity.Session, identity.MatchId, identity.Generation))
        {
            if (left || Results.HasFinalResult)
            {
                ReturnToMenu(identity.Session);
            }
            else
            {
                ExitErrorMessage = _text.Get("Match.Exit.Failed");
            }
        }
    }

    private void ReturnToMenu(long? generation)
    {
        try
        {
            if (generation is long current)
            {
                _lobbies?.Disconnect(current);
            }
        }
        finally
        {
            if (generation is long current && _session?.IsCurrent(current) == true)
            {
                _navigation?.NavigateTo(NavigationPage.Home);
            }
        }
    }

    private void ShowExitError(BoardRequestIdentity identity, Exception exception)
    {
        if (IsCurrent(identity.Session, identity.MatchId, identity.Generation))
        {
            if (Results.HasFinalResult)
            {
                ReturnToMenu(identity.Session);
                return;
            }

            ExitErrorMessage = _errors?.FromException(exception, "Match.Exit.Failed") ?? _text.Get("Match.Exit.Failed");
            if (_errors?.IsUnauthorized(exception) == true)
            {
                _guard?.Invalidate(identity.Session);
            }
        }
    }

    private void SetLeavingMatch(bool value)
    {
        _isLeavingMatch = value;
        CancelExitCommand.NotifyCanExecuteChanged();
        RefreshTurnCommands();
    }

    internal sealed record BoardRequestIdentity(long Session, Guid MatchId, int Generation);
}
