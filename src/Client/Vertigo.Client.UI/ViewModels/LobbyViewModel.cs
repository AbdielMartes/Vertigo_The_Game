using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Resources;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Client.UI.ViewModels.Social;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class LobbyViewModel : ViewModelBase, IDisposable, INavigationAware
{
    private const int MinimumPlayersToStart = 2;

    private readonly ILobbyClient _lobbyClient;
    private readonly IChatClient _chatClient;
    private readonly PlayerSession _playerSession;
    private readonly INavigator _navigation;
    private readonly IClientErrorText _errors;
    private readonly ISessionGuard _coordinator;
    private readonly ITextLocalizer _text;
    private readonly ChatTimeline _chatTimeline = new();
    private readonly LobbyPreparationRevision _preparationRevision = new();
    private string _lobbyCode = string.Empty;
    private string _messageText = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isBusy;
    private Guid _hostPlayerId;
    private bool _isMatchStarted;
    private bool _disposed;
    private bool _isRefreshingInvalidPreparation;
    private bool _closedWaitingRoom;
    private long _lobbyGeneration;
    private int _capacity;
    private bool _isPublicRoom;
    private ChatValidation _messageValidation = MatchChatRules.Validate(null);
    private bool _isSendingMessage;
    private long _messageRevision;
    private string _chatError = string.Empty;

    public MatchViewModel Match { get; }

    public LobbyInvitePicker? InvitePicker { get; }

    public ObservableCollection<LobbyMember> Members { get; } = new();
    public ObservableCollection<LobbyMemberRow> MemberRows { get; } = new();
    public ObservableCollection<Guid> ReadyPlayerIds { get; } = new();

    internal string? LastJoinErrorCode { get; private set; }

    public IAsyncRelayCommand SendMessageCommand { get; }
    public IAsyncRelayCommand LeaveCommand { get; }
    public IAsyncRelayCommand ToggleReadyCommand { get; }
    public IAsyncRelayCommand StartMatchCommand { get; }
    public ObservableCollection<MatchChatRow> Messages => _chatTimeline.Rows;

    public Guid HostPlayerId
    {
        get
        {
            return _hostPlayerId;
        }
        private set
        {
            if (SetProperty(ref _hostPlayerId, value))
            {
                OnPropertyChanged(nameof(IsHost));
                OnPropertyChanged(nameof(CanStart));
            }
        }
    }

    public bool IsMatchStarted
    {
        get
        {
            return _isMatchStarted;
        }
        private set
        {
            if (SetProperty(ref _isMatchStarted, value))
            {
                OnPropertyChanged(nameof(MatchStatusText));
                SendMessageCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(CanPrepare));
                OnPropertyChanged(nameof(CanStart));
                if (value)
                {
                    InvitePicker?.SetRoom(null);
                }
            }
        }
    }
    public string VisibilityText => _text.Get(_isPublicRoom ? "Play.Public" : "Play.Private");
    public bool HasRoomDetails => _capacity > 0;
    public bool IsPublicRoom => _isPublicRoom;
    public bool IsPrivateRoom => !_isPublicRoom;
    public int FreePlaces => Math.Max(0, _capacity - Members.Count);
    public bool HasFreePlaces => FreePlaces > 0;
    public string FreePlacesText => string.Format(_text.Get("Room.FreePlaces"), FreePlaces);
    public string CopyText => _text.Get("Room.Copy");
    public string CopiedText => _text.Get("Room.Copied");
    public string CopyFailedText => _text.Get("Room.CopyFailed");
    public string MyReadyText => _text.Get(IsReady ? "Room.Ready" : "Room.NotReady");

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool IsHost => _playerSession.PlayerId == HostPlayerId;
    public bool IsReady => _playerSession.PlayerId is Guid active && ReadyPlayerIds.Contains(active);

    public string LobbyCode
    {
        get
        {
            return _lobbyCode;
        }
        private set
        {
            if (SetProperty(ref _lobbyCode, value))
            {
                SendMessageCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string MessageText
    {
        get
        {
            return _messageText;
        }
        set
        {
            if (SetProperty(ref _messageText, value ?? string.Empty))
            {
                _messageRevision++;
                _messageValidation = MatchChatRules.Validate(_messageText);
                _chatError = string.Empty;
                RefreshChatComposer();
            }
        }
    }

    public string ChatLengthLabel => ChatComposerText.Counter(_messageValidation);
    public string ChatStatus => ChatComposerText.Status(_text, _messageValidation, (_isSendingMessage, _chatError));
    public bool HasChatStatus => !string.IsNullOrEmpty(ChatStatus);

    public string ErrorMessage
    {
        get
        {
            return _errorMessage;
        }
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool IsBusy
    {
        get
        {
            return _isBusy;
        }
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanPrepare));
                OnPropertyChanged(nameof(CanStart));
                SendMessageCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool CanPrepare => !IsBusy && !IsMatchStarted;
    public bool CanStart => CanPrepare && IsHost && Members.Count >= MinimumPlayersToStart
        && Members.All(member => ReadyPlayerIds.Contains(member.PlayerId));

    public string RoomTitleText => _text.Get("Room.Title");
    public string CodeTitleText => _text.Get("Room.Code");
    public string LeaveText => _text.Get("Room.Leave");
    public string MembersTitleText => _text.Get("Room.Members");
    public string PreparationTitleText => _text.Get("Room.Preparation");
    public string PreparationHintText => _text.Get("Room.PreparationHint");
    public string MatchStatusText => _text.Get(IsMatchStarted ? "Room.InGame" : "Room.Waiting");
    public string ReadyActionText => _text.Get(IsReady ? "Room.NotReadyAction" : "Room.ReadyAction");
    public string StartText => _text.Get("Room.Start");
    public string ChatTitleText => _text.Get("Room.Chat");
    public string MessagePlaceholderText => _text.Get("Chat.DraftLabel");
    public string SendText => _text.Get("Room.Send");

    public LobbyViewModel(ILobbyClient lobbyClient, IChatClient chatClient, LobbyContext context)
    {
        ArgumentNullException.ThrowIfNull(lobbyClient);
        ArgumentNullException.ThrowIfNull(chatClient);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(context.PlayerSession);
        ArgumentNullException.ThrowIfNull(context.Ui);
        ArgumentNullException.ThrowIfNull(context.Ui.Navigation);
        ArgumentNullException.ThrowIfNull(context.Ui.Services);
        ArgumentNullException.ThrowIfNull(context.Ui.Services.Errors);
        ArgumentNullException.ThrowIfNull(context.Ui.Services.SessionGuard);
        ArgumentNullException.ThrowIfNull(context.Ui.Services.Text);
        ArgumentNullException.ThrowIfNull(context.Match);
        _lobbyClient = lobbyClient;
        _chatClient = chatClient;
        _playerSession = context.PlayerSession;
        _navigation = context.Ui.Navigation;
        _errors = context.Ui.Services.Errors;
        _coordinator = context.Ui.Services.SessionGuard;
        _text = context.Ui.Services.Text;
        Match = context.Match;
        InvitePicker = context.InvitePicker;
        Members.CollectionChanged += HandleMembersCollectionChanged;
        _lobbyClient.PlayerJoined += HandleLobbyPlayerJoined;
        _lobbyClient.PlayerLeft += HandleLobbyPlayerLeft;
        _lobbyClient.MessageReceived += HandleLobbyMessageReceived;
        _lobbyClient.PreparationChanged += HandleLobbyPreparationChanged;
        _lobbyClient.StateInvalidated += HandleLobbyStateInvalidated;
        SendMessageCommand = new AsyncRelayCommand(SendMessageAsync, CanSendMessage);
        LeaveCommand = new AsyncRelayCommand(LeaveAsync);
        ToggleReadyCommand = new AsyncRelayCommand(ToggleReadyAsync);
        StartMatchCommand = new AsyncRelayCommand(StartMatchAsync);
    }

    public async Task<bool> CreateAsync((bool IsPublic, int MaxPlayers) options, long? expectedGeneration = null,
        Func<bool>? isActive = null)
    {
        bool succeeded = false;
        if (!IsBusy && string.IsNullOrEmpty(LobbyCode))
        {
            long? session = expectedGeneration ?? _playerSession.Generation;
            if (session is null)
            {
                _coordinator.Invalidate();
            }
            else if (_playerSession.IsCurrent(session.Value))
            {
                succeeded = await CreateForSessionAsync(session.Value, options, isActive);
            }
        }

        return succeeded;
    }

    public async Task<bool> JoinAsync(string code, long? expectedGeneration = null, Func<bool>? isActive = null)
    {
        bool succeeded = false;
        if (!IsBusy && string.IsNullOrEmpty(LobbyCode))
        {
            LastJoinErrorCode = null;
            long? session = expectedGeneration ?? _playerSession.Generation;
            if (session is null)
            {
                _coordinator.Invalidate();
            }
            else if (_playerSession.IsCurrent(session.Value) && string.IsNullOrWhiteSpace(code))
            {
                Fail("Lobby.CodeRequired");
            }
            else if (_playerSession.IsCurrent(session.Value))
            {
                succeeded = await JoinForSessionAsync(session.Value, code, isActive);
            }
        }

        return succeeded;
    }

    public void OnNavigatedTo()
    {
        RefreshRoomTexts();
        if (!_coordinator.HasActiveSession())
        {
            return;
        }
        UpdateInviteRoom();
        ErrorMessage = string.Empty;
    }

    public void OnNavigatedFrom()
    {
        InvitePicker?.SetRoom(null);
        if (_navigation.CurrentPage == NavigationPage.Access)
        {
            ResetState();
        }
    }

    public void ResetState()
    {
        _closedWaitingRoom = false;
        InvitePicker?.SetRoom(null);
        _lobbyGeneration++;
        IsBusy = false;
        _isRefreshingInvalidPreparation = false;
        _preparationRevision.Reset();
        Match.Reset();
        LobbyCode = string.Empty;
        _isSendingMessage = false;
        _chatError = string.Empty;
        _messageValidation = MatchChatRules.Validate(null);
        MessageText = string.Empty;
        RefreshChatComposer();
        ErrorMessage = string.Empty;
        Members.Clear();
        _chatTimeline.Clear();
        SetRoomDetails(false, 0);
        ReadyPlayerIds.Clear();
        HostPlayerId = Guid.Empty;
        IsMatchStarted = false;
        RefreshMemberRows();
        OnPropertyChanged(nameof(IsHost));
        OnPropertyChanged(nameof(IsReady));
    }

    internal bool ConsumeWaitingRoomClosure()
    {
        bool wasClosed = _closedWaitingRoom;
        _closedWaitingRoom = false;
        return wasClosed;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        InvitePicker?.SetRoom(null);
        Members.CollectionChanged -= HandleMembersCollectionChanged;
        _lobbyClient.PlayerJoined -= HandleLobbyPlayerJoined;
        _lobbyClient.PlayerLeft -= HandleLobbyPlayerLeft;
        _lobbyClient.MessageReceived -= HandleLobbyMessageReceived;
        _lobbyClient.PreparationChanged -= HandleLobbyPreparationChanged;
        _lobbyClient.StateInvalidated -= HandleLobbyStateInvalidated;
    }

    private void HandleMembersCollectionChanged(object? sender,
        System.Collections.Specialized.NotifyCollectionChangedEventArgs eventArgs)
    {
        RefreshMemberRows();
        UpdateInviteRoom();
        if (InvitePicker is { } picker)
        {
            _ = picker.RefreshIfOpenAsync();
        }
    }

    private async Task<bool> CreateForSessionAsync(long session, (bool IsPublic, int MaxPlayers) options,
        Func<bool>? isActive)
    {
        bool succeeded = false;
        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            string code = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.CreateLobby(options.IsPublic, options.MaxPlayers, token)));
            if (IsCurrentSession(session) && (isActive?.Invoke() ?? true))
            {
                Members.Clear();
                _chatTimeline.Clear();
                AddLocalMember(session);
                SetRoomDetails(options.IsPublic, options.MaxPlayers);
                LobbyCode = code;
                HostPlayerId = _playerSession.GetPlayerId(session);
                ReadyPlayerIds.Clear();
                _preparationRevision.Reset();
                IsMatchStarted = false;
                _navigation.NavigateTo(NavigationPage.Lobby);
                _lobbyClient.ReplayPendingEvents();
                await RefreshPreparationAsync(session);
                succeeded = IsCurrentSession(session);
            }
        }
        catch (Exception ex)
        {
            if (isActive?.Invoke() ?? true)
            {
                HandleServiceFailure(ex, session, "Lobby.CreateFailed");
            }
        }
        finally
        {
            EndOperation(session);
        }

        return succeeded;
    }

    private async Task<bool> JoinForSessionAsync(long session, string code, Func<bool>? isActive)
    {
        bool succeeded = false;
        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            LobbyAdmission admission = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.JoinLobby(code.Trim(), token)));
            if (IsCurrentSession(session) && (isActive?.Invoke() ?? true))
            {
                Members.Clear();
                _chatTimeline.Clear();
                foreach (LobbyMember member in admission.ExistingMembers) Members.Add(member);
                AddLocalMember(session);
                SetRoomDetails(admission.IsPublic, admission.MaxPlayers);
                LobbyCode = admission.LobbyCode;
                HostPlayerId = admission.HostPlayerId;
                ReadyPlayerIds.Clear();
                _preparationRevision.Reset();
                IsMatchStarted = false;
                _navigation.NavigateTo(NavigationPage.Lobby);
                _lobbyClient.ReplayPendingEvents();
                await RefreshPreparationAsync(session);
                succeeded = IsCurrentSession(session);
            }
        }
        catch (Exception ex)
        {
            if (isActive?.Invoke() ?? true)
            {
                LastJoinErrorCode = (ex as FaultException<ServiceFault>)?.Detail?.ErrorCode;
                HandleServiceFailure(ex, session, "Lobby.JoinFailed");
            }
        }
        finally
        {
            EndOperation(session);
        }

        return succeeded;
    }

    private async Task RefreshPreparationAsync(long session)
    {
        string code = LobbyCode;
        long generation = _lobbyGeneration;
        try
        {
            LobbyPreparation preparation = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.GetPreparation(code, token)));
            if (generation == _lobbyGeneration && IsCurrentSession(session) && string.Equals(LobbyCode, code,
                StringComparison.OrdinalIgnoreCase))
            {
                ApplyPreparation(preparation);
            }
        }
        catch (Exception ex) when (ex is FaultException || CommunicationFailureClassifier.IsTransportFailure(ex))
        {
            if (generation == _lobbyGeneration && IsCurrentSession(session))
            {
                if (ex is FaultException<ServiceFault> { Detail.ErrorCode: ServiceErrorCodes.LobbyNotFound }
                    && !IsMatchStarted)
                {
                    ReturnFromClosedRoom();
                }
                else
                {
                    HandleServiceFailure(ex, session, "Error.Unknown");
                }
            }
        }
    }

    private async Task ToggleReadyAsync()
    {
        if (IsBusy || string.IsNullOrEmpty(LobbyCode) || IsMatchStarted)
        {
            return;
        }
        long? session = _playerSession.Generation;
        if (session is null)
        {
            _coordinator.Invalidate();
        }
        else
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            long generation = _lobbyGeneration;
            string code = LobbyCode;
            bool ready = !IsReady;
            try
            {
                LobbyPreparation preparation = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.SetReady(code, ready, token)));
                if (generation == _lobbyGeneration && IsCurrentSession(session) && string.Equals(LobbyCode, code,
                    StringComparison.OrdinalIgnoreCase))
                {
                    ApplyPreparation(preparation);
                }
            }
            catch (Exception ex)
            {
                if (generation == _lobbyGeneration)
                {
                    HandleServiceFailure(ex, session.Value, "Lobby.ReadyFailed");
                }
            }
            finally
            {
                EndOperation(session);
            }
        }
    }

    private async Task StartMatchAsync()
    {
        if (!CanStart || string.IsNullOrEmpty(LobbyCode))
        {
            return;
        }
        long? session = _playerSession.Generation;
        if (session is null)
        {
            _coordinator.Invalidate();
        }
        else
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            long generation = _lobbyGeneration;
            string code = LobbyCode;
            try
            {
                LobbyPreparation preparation = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.StartMatch(code, token)));
                if (generation == _lobbyGeneration && IsCurrentSession(session) && string.Equals(LobbyCode, code,
                    StringComparison.OrdinalIgnoreCase))
                {
                    ApplyPreparation(preparation);
                }
            }
            catch (Exception ex)
            {
                if (generation == _lobbyGeneration)
                {
                    HandleServiceFailure(ex, session.Value, "Lobby.StartFailed");
                }
            }
            finally
            {
                EndOperation(session);
            }
        }
    }

    private void HandleLobbyPreparationChanged(object? sender, LobbyPreparation eventArgs)
    {
        long? eventSession = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _playerSession.Generation;
        string eventLobby = LobbyCode;
        long eventGeneration = _lobbyGeneration;
        Dispatcher.UIThread.Post(() =>
        {
            if (!_disposed && eventSession is not null && IsCurrentSession(eventSession)
                && eventGeneration == _lobbyGeneration
                && string.Equals(LobbyCode, eventLobby, StringComparison.OrdinalIgnoreCase))
            {
                ApplyPreparation(eventArgs);
            }
        });
    }

    private void HandleLobbyStateInvalidated(object? sender, EventArgs eventArgs)
    {
        long? session = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _playerSession.Generation;
        long generation = _lobbyGeneration;
        Dispatcher.UIThread.Post(() => _ = RefreshInvalidatedPreparationAsync(session, generation));
    }

    private async Task RefreshInvalidatedPreparationAsync(long? session, long generation)
    {
        if (session is long active && CanRefreshInvalidatedPreparation(active, generation))
        {
            _isRefreshingInvalidPreparation = true;
            try
            {
                LobbyPreparation? preparation = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.GetCurrentLobby(token)));
                if (preparation is not null && generation == _lobbyGeneration && IsCurrentSession(session))
                {
                    ApplyPreparation(preparation);
                }
            }
            catch (Exception ex)
            {
                if (generation == _lobbyGeneration)
                {
                    HandleServiceFailure(ex, active, "Error.Unknown");
                }
            }
            finally
            {
                if (generation == _lobbyGeneration)
                {
                    _isRefreshingInvalidPreparation = false;
                }
            }
        }
    }

    private bool CanRefreshInvalidatedPreparation(long session, long generation)
    {
        return !_disposed && !_isRefreshingInvalidPreparation && IsCurrentSession(session)
            && generation == _lobbyGeneration && !string.IsNullOrEmpty(LobbyCode);
    }

    private void ApplyPreparation(LobbyPreparation preparation)
    {
        if (!LobbyPreparationRules.IsValid(preparation) || (preparation.IsClosed && IsMatchStarted)
            || !_preparationRevision.TryAdvance(preparation, LobbyCode))
        {
            return;
        }
        if (preparation.IsClosed)
        {
            ReturnFromClosedRoom();
            return;
        }
        ReceiveParticipantHistory(preparation.ParticipantHistory);
        HostPlayerId = preparation.HostPlayerId;
        IsMatchStarted = preparation.IsInGame;
        ReadyPlayerIds.Clear();
        foreach (Guid playerId in preparation.ReadyPlayerIds)
        {
            ReadyPlayerIds.Add(playerId);
        }
        RefreshMemberRows();
        OnPropertyChanged(nameof(IsReady));
        OnPropertyChanged(nameof(ReadyActionText));
        OnPropertyChanged(nameof(MyReadyText));
        if (MatchEntryRules.CanEnter(preparation, LobbyCode))
        {
            bool activated = Match.Activate(preparation.MatchId, LobbyCode);
            if (activated)
            {
                _navigation.NavigateTo(NavigationPage.Match);
            }
        }
    }

    private void ReceiveParticipantHistory(List<LobbyChatMessage>? history)
    {
        if (history is null)
        {
            return;
        }

        foreach (LobbyChatMessage message in history)
        {
            if (message.MessageKey is ServiceMessageKeys.LobbyParticipantJoined
                or ServiceMessageKeys.LobbyParticipantLeft)
            {
                string formatted = string.Format(_text.Get(message.MessageKey), message.SenderUsername);
                _chatTimeline.Receive(message, formatted);
            }
        }
    }

    private bool CanSendMessage()
    {
        return !IsBusy && !IsMatchStarted && !string.IsNullOrEmpty(LobbyCode) && _messageValidation.IsValid;
    }

    private async Task SendMessageAsync()
    {
        if (!CanSendMessage())
        {
            return;
        }

        if (_playerSession.Generation is not long session)
        {
            _coordinator.Invalidate();
        }
        else
        {
            await SendLobbyChatAsync(session);
        }
    }

    private async Task SendLobbyChatAsync(long session)
    {
        string code = LobbyCode;
        string text = _messageValidation.Text;
        (long Generation, long Draft) sent = (_lobbyGeneration, _messageRevision);
        _isSendingMessage = true;
        IsBusy = true;
        _chatError = string.Empty;
        RefreshChatComposer();
        try
        {
            ClientResult<bool> result = await Task.Run(() => _playerSession.RunWithToken(session,
                token => _chatClient.SendMessage(code, text, token)));
            ApplyChatResult(result, session, sent);
        }
        catch (Exception ex)
        {
            if (IsCurrentChat(session, sent.Generation))
            {
                if (_errors.IsUnauthorized(ex))
                {
                    _coordinator.Invalidate(session, ServiceMessageKeys.Unauthorized);
                }
                else
                {
                    _chatError = _errors.FromException(ex, "Lobby.MessageFailed");
                }
            }
        }
        finally
        {
            if (IsCurrentSession(session) && sent.Generation == _lobbyGeneration)
            {
                _isSendingMessage = false;
                EndOperation(session);
                RefreshChatComposer();
            }
        }
    }

    private bool IsCurrentChat(long session, long generation)
    {
        return IsCurrentSession(session) && generation == _lobbyGeneration
            && _navigation.CurrentPage == NavigationPage.Lobby;
    }

    private void ApplyChatResult(ClientResult<bool> result, long session, (long Generation, long Draft) sent)
    {
        if (_errors.IsUnauthorized(result))
        {
            _coordinator.Invalidate(session);
        }
        else if (IsCurrentChat(session, sent.Generation))
        {
            if (result.ErrorCode == ServiceErrorCodes.ChatLanguageBlocked)
            {
                _chatTimeline.Add(MatchChatRow.Blocked(
                    _playerSession.GetUsername(session), _text.Get("Chat.ExplicitContent")));
            }

            if (!result.IsSuccess || !result.Value)
            {
                _chatError = _errors.FromResult(result, "Lobby.MessageFailed");
            }
            else if (_messageRevision == sent.Draft)
            {
                MessageText = string.Empty;
            }
        }
    }

    private void RefreshChatComposer()
    {
        OnPropertyChanged(nameof(ChatLengthLabel));
        OnPropertyChanged(nameof(ChatStatus));
        OnPropertyChanged(nameof(HasChatStatus));
        SendMessageCommand.NotifyCanExecuteChanged();
    }

    private async Task LeaveAsync()
    {
        if (IsBusy || string.IsNullOrEmpty(LobbyCode))
        {
            return;
        }
        long? session = _playerSession.Generation;
        if (session is null)
        {
            _coordinator.Invalidate();
        }
        else
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            long generation = _lobbyGeneration;
            string lobbyCode = LobbyCode;
            try
            {
                bool left = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.LeaveLobby(lobbyCode, token)));
                ApplyLeaveResult(left, session.Value, generation);
            }
            catch (Exception ex)
            {
                if (generation == _lobbyGeneration)
                {
                    HandleServiceFailure(ex, session.Value, "Lobby.LeaveFailed");
                }
            }
            finally
            {
                EndOperation(session);
            }
        }
    }

    private void ApplyLeaveResult(bool left, long session, long generation)
    {
        if (generation != _lobbyGeneration || !IsCurrentSession(session))
        {
            return;
        }

        if (left)
        {
            _lobbyClient.Disconnect(session);
            if (generation == _lobbyGeneration && IsCurrentSession(session))
            {
                ResetState();
                _navigation.NavigateTo(NavigationPage.Home);
            }
        }
        else
        {
            Fail("Lobby.LeaveFailed");
        }
    }

    private void HandleLobbyPlayerJoined(object? sender, LobbyMember eventArgs)
    {
        long? eventSession = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _playerSession.Generation;
        string eventLobby = LobbyCode;
        long generation = _lobbyGeneration;
        Dispatcher.UIThread.Post(() =>
        {
            if (generation != _lobbyGeneration || eventSession is null || !(_playerSession.Generation == eventSession)
                || !string.Equals(LobbyCode, eventLobby, StringComparison.OrdinalIgnoreCase)
                || _disposed || string.IsNullOrEmpty(LobbyCode))
            {
                return;
            }
            if (Members.All(existing => existing.PlayerId != eventArgs.PlayerId))
            {
                Members.Add(eventArgs);
            }
        });
    }

    private void HandleLobbyPlayerLeft(object? sender, Guid eventArgs)
    {
        long? eventSession = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _playerSession.Generation;
        string eventLobby = LobbyCode;
        long generation = _lobbyGeneration;
        Dispatcher.UIThread.Post(() =>
        {
            if (generation != _lobbyGeneration || eventSession is null || !(_playerSession.Generation == eventSession)
                || !string.Equals(LobbyCode, eventLobby, StringComparison.OrdinalIgnoreCase)
                || _disposed || string.IsNullOrEmpty(LobbyCode))
            {
                return;
            }
            LobbyMember? member = Members.FirstOrDefault(existing => existing.PlayerId == eventArgs);
            if (member is not null)
            {
                Members.Remove(member);
            }
        });
    }

    private void HandleLobbyMessageReceived(object? sender, LobbyChatMessage eventArgs)
    {
        if (eventArgs.MatchId.HasValue)
        {
            return;
        }

        long? eventSession = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _playerSession.Generation;
        string eventLobby = LobbyCode;
        long generation = _lobbyGeneration;
        Dispatcher.UIThread.Post(() =>
        {
            if (generation != _lobbyGeneration || eventSession is null || !(_playerSession.Generation == eventSession)
                || !string.Equals(LobbyCode, eventLobby, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            if (!_disposed && string.Equals(LobbyCode, eventArgs.LobbyCode, StringComparison.OrdinalIgnoreCase))
            {
                _chatTimeline.Receive(eventArgs);
            }
        });
    }

    private void ReturnFromClosedRoom()
    {
        if (!IsMatchStarted && _navigation.CurrentPage == NavigationPage.Lobby
            && _playerSession.Generation is long session)
        {
            _lobbyClient.Disconnect(session);
            ResetState();
            _closedWaitingRoom = true;
            _navigation.NavigateTo(NavigationPage.Play);
        }
    }

    private void EndOperation(long? generation)
    {
        if (generation is long active && _playerSession.IsCurrent(active))
        {
            IsBusy = false;
        }
    }

    private void AddLocalMember(long generation)
    {
        if (_playerSession.GetLobbyMember(generation) is { } member)
        {
            Members.Add(member);
        }
    }

    private bool IsCurrentSession(long? previous)
    {
        long? current = _playerSession.Generation;
        return previous.HasValue && current == previous;
    }

    private void HandleServiceFailure(Exception ex, long session, string fallbackKey)
    {
        if (_errors.IsUnauthorized(ex))
        {
            _coordinator.Invalidate(session, ServiceMessageKeys.Unauthorized);
        }
        else if (_coordinator.IsCurrent(session))
        {
            ErrorMessage = _errors.FromException(ex, fallbackKey);
        }
        else if (_playerSession.Generation is null)
        {
            _coordinator.Invalidate(session);
        }
    }

    private bool Fail(string key)
    {
        ErrorMessage = _text.Get(key);
        return false;
    }

    private void RefreshMemberRows()
    {
        MemberRows.Clear();
        Guid? activePlayer = _playerSession.PlayerId;
        foreach (LobbyMember member in Members)
        {
            bool host = member.PlayerId == HostPlayerId;
            bool ready = ReadyPlayerIds.Contains(member.PlayerId);
            string role = member.IsGuest ? "Room.Guest" : "Room.Player";
            MemberRows.Add(new LobbyMemberRow
            {
                Username = member.Username,
                Avatar = AvatarCatalog.Resolve(member.AvatarId),
                RoleText = _text.Get(host ? "Room.Host" : role),
                IsHost = host,
                IsSelf = member.PlayerId == activePlayer,
                SelfText = member.PlayerId == activePlayer ? _text.Get("Room.Self") : string.Empty,
                ReadyText = _text.Get(ready ? "Room.Ready" : "Room.NotReady"),
                IsReady = ready
            });
        }
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(FreePlaces));
        OnPropertyChanged(nameof(HasFreePlaces));
        OnPropertyChanged(nameof(FreePlacesText));
    }

    private void UpdateInviteRoom()
    {
        bool available = !_disposed && _navigation.CurrentPage == NavigationPage.Lobby
            && !IsMatchStarted && HasFreePlaces;
        InvitePicker?.SetRoom(available ? LobbyCode : null);
    }

    private void SetRoomDetails(bool isPublic, int capacity)
    {
        _isPublicRoom = isPublic;
        _capacity = PlayViewModel.Capacities.Contains(capacity) ? capacity : 0;
        OnPropertyChanged(nameof(VisibilityText));
        OnPropertyChanged(nameof(IsPublicRoom));
        OnPropertyChanged(nameof(IsPrivateRoom));
        OnPropertyChanged(nameof(HasRoomDetails));
        OnPropertyChanged(nameof(HasFreePlaces));
        OnPropertyChanged(nameof(FreePlacesText));
    }

    private void RefreshRoomTexts()
    {
        OnPropertyChanged(nameof(RoomTitleText));
        OnPropertyChanged(nameof(CodeTitleText));
        OnPropertyChanged(nameof(VisibilityText));
        OnPropertyChanged(nameof(CopyText));
        OnPropertyChanged(nameof(LeaveText));
        OnPropertyChanged(nameof(MembersTitleText));
        OnPropertyChanged(nameof(PreparationTitleText));
        OnPropertyChanged(nameof(PreparationHintText));
        OnPropertyChanged(nameof(MatchStatusText));
        OnPropertyChanged(nameof(ReadyActionText));
        OnPropertyChanged(nameof(MyReadyText));
        OnPropertyChanged(nameof(StartText));
        OnPropertyChanged(nameof(ChatTitleText));
        OnPropertyChanged(nameof(MessagePlaceholderText));
        OnPropertyChanged(nameof(SendText));
        RefreshChatComposer();
        RefreshMemberRows();
    }
}
