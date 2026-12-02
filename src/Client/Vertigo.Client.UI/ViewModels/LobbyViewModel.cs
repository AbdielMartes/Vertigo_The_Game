using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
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

public sealed class LobbyViewModel : ObservableObject, IDisposable, INavigationAware
{
    private const int MaximumRetainedChatMessages = 100;

    private readonly ILobbyClient _lobbyClient;
    private readonly IChatClient _chatClient;
    private readonly PlayerSession _playerSession;
    private readonly INavigator _navigation;
    private readonly IClientErrorText _errors;
    private readonly ISessionGuard _coordinator;
    private readonly ITextLocalizer _text;
    private string _lobbyCode = string.Empty;
    private string _messageText = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isBusy;
    private Guid _hostPlayerId;
    private bool _isMatchStarted;
    private bool _disposed;
    private bool _isRefreshingInvalidPreparation;
    private long _lobbyGeneration;
    private readonly LobbyPreparationRevision _preparationRevision = new();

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
        Members.CollectionChanged += OnMembersChanged;
        _lobbyClient.PlayerJoined += OnPlayerJoined;
        _lobbyClient.PlayerLeft += OnPlayerLeft;
        _lobbyClient.MessageReceived += OnMessageReceived;
        _lobbyClient.PreparationChanged += OnPreparationChanged;
        _lobbyClient.StateInvalidated += HandleLobbyStateInvalidated;
        SendMessageCommand = new AsyncRelayCommand(SendMessageAsync, CanSendMessage);
        LeaveCommand = new AsyncRelayCommand(LeaveAsync);
        ToggleReadyCommand = new AsyncRelayCommand(ToggleReadyAsync);
        StartMatchCommand = new AsyncRelayCommand(StartMatchAsync);
    }

    public MatchViewModel Match { get; }

    public LobbyInvitePicker? InvitePicker { get; }

    private void OnMembersChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args)
    {
        RefreshMemberRows();
        if (InvitePicker is { } picker)
        {
            _ = picker.RefreshIfOpenAsync();
        }
    }

    public ObservableCollection<LobbyMember> Members { get; } = new();
    public ObservableCollection<LobbyMemberRow> MemberRows { get; } = new();
    public ObservableCollection<MatchChatRow> Messages { get; } = new();
    public ObservableCollection<Guid> ReadyPlayerIds { get; } = new();

    public Guid HostPlayerId
    {
        get => _hostPlayerId;
        private set => SetProperty(ref _hostPlayerId, value);
    }

    public bool IsMatchStarted
    {
        get => _isMatchStarted;
        private set
        {
            if (SetProperty(ref _isMatchStarted, value))
            {
                OnPropertyChanged(nameof(MatchStatusText));
                OnPropertyChanged(nameof(CanPrepare));
                if (value)
                {
                    InvitePicker?.SetRoom(null);
                }
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public string HostUsername => Members.FirstOrDefault(m => m.PlayerId == HostPlayerId)?.Username ?? string.Empty;
    public bool IsHost => _playerSession.PlayerId == HostPlayerId;
    public bool IsReady => _playerSession.PlayerId is Guid active && ReadyPlayerIds.Contains(active);

    public string LobbyCode
    {
        get => _lobbyCode;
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
        get => _messageText;
        set
        {
            if (SetProperty(ref _messageText, value))
            {
                SendMessageCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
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
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanPrepare));
                SendMessageCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool CanPrepare => !IsBusy && !IsMatchStarted;

    public string RoomTitleText => _text.Get("Room.Title");
    public string CodeTitleText => _text.Get("Room.Code");
    public string LeaveText => _text.Get("Room.Leave");
    public string MembersTitleText => _text.Get("Room.Members");
    public string MembersDescriptionText => _text.Get("Room.MembersDescription");
    public string PreparationTitleText => _text.Get("Room.Preparation");
    public string PreparationHintText => _text.Get("Room.PreparationHint");
    public string HostLabelText => _text.Get("Room.Host");
    public string MatchStatusText => _text.Get(IsMatchStarted ? "Room.InGame" : "Room.Waiting");
    public string ReadyActionText => _text.Get(IsReady ? "Room.NotReadyAction" : "Room.ReadyAction");
    public string StartText => _text.Get("Room.Start");
    public string ChatTitleText => _text.Get("Room.Chat");
    public string MessagePlaceholderText => _text.Get("Room.MessagePlaceholder");
    public string SendText => _text.Get("Room.Send");
    public string ErrorHeadingText => _text.Get("Room.ErrorHeading");

    public IAsyncRelayCommand SendMessageCommand { get; }
    public IAsyncRelayCommand LeaveCommand { get; }
    public IAsyncRelayCommand ToggleReadyCommand { get; }
    public IAsyncRelayCommand StartMatchCommand { get; }

    public async Task<bool> CreateAsync(bool isPublic, int maxPlayers, long? expectedGeneration = null)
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
                succeeded = await CreateForSessionAsync(session.Value, isPublic, maxPlayers);
            }
        }

        return succeeded;
    }

    private async Task<bool> CreateForSessionAsync(long session, bool isPublic, int maxPlayers)
    {
        bool succeeded = false;
        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            string code = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.CreateLobby(isPublic, maxPlayers, token)));
            if (IsCurrentSession(session))
            {
                Members.Clear();
                Messages.Clear();
                AddLocalMember(session);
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
            HandleServiceFailure(ex, session, "Lobby.CreateFailed");
        }
        finally
        {
            EndOperation(session);
        }

        return succeeded;
    }

    public async Task<bool> JoinAsync(string code, long? expectedGeneration = null)
    {
        bool succeeded = false;
        if (!IsBusy && string.IsNullOrEmpty(LobbyCode))
        {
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
                succeeded = await JoinForSessionAsync(session.Value, code);
            }
        }

        return succeeded;
    }

    private async Task<bool> JoinForSessionAsync(long session, string code)
    {
        bool succeeded = false;
        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            LobbyAdmission admission = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.JoinLobby(code.Trim(), token)));
            if (IsCurrentSession(session))
            {
                Members.Clear();
                Messages.Clear();
                foreach (LobbyMember member in admission.ExistingMembers) Members.Add(member);
                AddLocalMember(session);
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
            HandleServiceFailure(ex, session, "Lobby.JoinFailed");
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
        try
        {
            LobbyPreparation preparation = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.GetPreparation(code, token)));
            if (IsCurrentSession(session) && string.Equals(LobbyCode, code, StringComparison.OrdinalIgnoreCase))
            {
                ApplyPreparation(preparation);
            }
        }
        catch (Exception ex) when (ex is FaultException || CommunicationFailureClassifier.IsTransportFailure(ex))
        {
            HandleServiceFailure(ex, session, "Error.Unknown");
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
            string code = LobbyCode;
            bool ready = !IsReady;
            try
            {
                LobbyPreparation preparation = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.SetReady(code, ready, token)));
                if (IsCurrentSession(session) && string.Equals(LobbyCode, code, StringComparison.OrdinalIgnoreCase))
                {
                    ApplyPreparation(preparation);
                }
            }
            catch (Exception ex)
            {
                HandleServiceFailure(ex, session.Value, "Lobby.ReadyFailed");
            }
            finally
            {
                EndOperation(session);
            }
        }
    }

    private async Task StartMatchAsync()
    {
        if (IsBusy || !IsHost || IsMatchStarted || string.IsNullOrEmpty(LobbyCode))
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
            string code = LobbyCode;
            try
            {
                LobbyPreparation preparation = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.StartMatch(code, token)));
                if (IsCurrentSession(session) && string.Equals(LobbyCode, code, StringComparison.OrdinalIgnoreCase))
                {
                    ApplyPreparation(preparation);
                }
            }
            catch (Exception ex)
            {
                HandleServiceFailure(ex, session.Value, "Lobby.StartFailed");
            }
            finally
            {
                EndOperation(session);
            }
        }
    }

    private void OnPreparationChanged(object? sender, LobbyPreparation preparation)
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
                ApplyPreparation(preparation);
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
                HandleServiceFailure(ex, active, "Error.Unknown");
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
        if (!LobbyPreparationRules.IsValid(preparation) || !_preparationRevision.TryAdvance(preparation, LobbyCode))
        {
            return;
        }
        HostPlayerId = preparation.HostPlayerId;
        IsMatchStarted = preparation.IsInGame;
        ReadyPlayerIds.Clear();
        foreach (Guid playerId in preparation.ReadyPlayerIds)
        {
            ReadyPlayerIds.Add(playerId);
        }
        RefreshMemberRows();
        OnPropertyChanged(nameof(IsHost));
        OnPropertyChanged(nameof(IsReady));
        OnPropertyChanged(nameof(ReadyActionText));
        if (MatchEntryRules.CanEnter(preparation, LobbyCode))
        {
            bool activated = Match.Activate(preparation.MatchId, LobbyCode);
            if (activated)
            {
                _navigation.NavigateTo(NavigationPage.Match);
            }
        }
    }

    private bool CanSendMessage()
    {
        return !IsBusy && !string.IsNullOrEmpty(LobbyCode) && MatchChatRules.CanSend(MessageText);
    }

    private async Task SendMessageAsync()
    {
        if (!CanSendMessage())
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
            string text = MessageText;
            string lobbyCode = LobbyCode;
            long generation = _lobbyGeneration;
            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                var result = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _chatClient.SendMessage(lobbyCode, text, token)));
                ApplyChatResult(result, session.Value, (generation, text));
            }
            catch (Exception ex)
            {
                if (generation == _lobbyGeneration)
                {
                    HandleServiceFailure(ex, session.Value, "Lobby.MessageFailed");
                }
            }
            finally
            {
                EndOperation(session);
            }
        }
    }

    private void ApplyChatResult(ClientResult<bool> result, long session, (long Generation, string Text) sent)
    {
        if (_errors.IsUnauthorized(result))
        {
            _coordinator.Invalidate(session);
        }
        else if (IsCurrentSession(session) && sent.Generation == _lobbyGeneration)
        {
            bool blocked = result.ErrorCode == ServiceErrorCodes.ChatLanguageBlocked;
            if (blocked)
            {
                AddChatRow(MatchChatRow.Blocked(
                    _playerSession.GetUsername(session), _text.Get("Chat.ExplicitContent")));
            }

            if (blocked || (result.IsSuccess && result.Value))
            {
                if (MessageText == sent.Text)
                {
                    MessageText = string.Empty;
                }
            }
            else
            {
                ErrorMessage = _errors.FromResult(result, "Lobby.MessageFailed");
            }
        }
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
            string lobbyCode = LobbyCode;
            try
            {
                bool left = await Task.Run(() => _playerSession.RunWithToken(session,
                    token => _lobbyClient.LeaveLobby(lobbyCode, token)));
                if (IsCurrentSession(session))
                {
                    if (left)
                    {
                        _lobbyClient.Disconnect(session.Value);
                        if (IsCurrentSession(session))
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
            }
            catch (Exception ex)
            {
                HandleServiceFailure(ex, session.Value, "Lobby.LeaveFailed");
            }
            finally
            {
                EndOperation(session);
            }
        }
    }

    private void OnPlayerJoined(object? sender, LobbyMember member)
    {
        long? eventSession = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _playerSession.Generation;
        string eventLobby = LobbyCode;
        Dispatcher.UIThread.Post(() =>
        {
            if (eventSession is null || !(_playerSession.Generation == eventSession)
                || !string.Equals(LobbyCode, eventLobby, StringComparison.OrdinalIgnoreCase)
                || _disposed || string.IsNullOrEmpty(LobbyCode))
            {
                return;
            }
            if (Members.All(existing => existing.PlayerId != member.PlayerId))
            {
                Members.Add(member);
            }
        });
    }

    private void OnPlayerLeft(object? sender, Guid playerId)
    {
        long? eventSession = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _playerSession.Generation;
        string eventLobby = LobbyCode;
        Dispatcher.UIThread.Post(() =>
        {
            if (eventSession is null || !(_playerSession.Generation == eventSession)
                || !string.Equals(LobbyCode, eventLobby, StringComparison.OrdinalIgnoreCase)
                || _disposed || string.IsNullOrEmpty(LobbyCode))
            {
                return;
            }
            LobbyMember? member = Members.FirstOrDefault(existing => existing.PlayerId == playerId);
            if (member is not null)
            {
                Members.Remove(member);
            }
        });
    }

    private void OnMessageReceived(object? sender, LobbyChatMessage message)
    {
        if (message.MatchId.HasValue)
        {
            return;
        }

        long? eventSession = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _playerSession.Generation;
        string eventLobby = LobbyCode;
        Dispatcher.UIThread.Post(() =>
        {
            if (eventSession is null || !(_playerSession.Generation == eventSession)
                || !string.Equals(LobbyCode, eventLobby, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            if (!_disposed && string.Equals(LobbyCode, message.LobbyCode, StringComparison.OrdinalIgnoreCase))
            {
                AddChatRow(MatchChatRow.FromMessage(message));
            }
        });
    }

    private void AddChatRow(MatchChatRow row)
    {
        Messages.Add(row);
        if (Messages.Count > MaximumRetainedChatMessages)
        {
            Messages.RemoveAt(0);
        }
    }

    public void OnNavigatedTo()
    {
        RefreshRoomTexts();
        if (!_coordinator.HasActiveSession())
        {
            return;
        }
        InvitePicker?.SetRoom(IsMatchStarted ? null : LobbyCode);
        ErrorMessage = string.Empty;
    }

    public void OnNavigatedFrom()
    {
        InvitePicker?.SetRoom(null);
        // Keep the lobby connection only when moving back from a transient view.
        if (_navigation.CurrentPage == NavigationPage.Access)
        {
            ResetState();
        }
    }

    public void ResetState()
    {
        InvitePicker?.SetRoom(null);
        _lobbyGeneration++;
        IsBusy = false;
        _isRefreshingInvalidPreparation = false;
        _preparationRevision.Reset();
        Match.Reset();
        LobbyCode = string.Empty;
        MessageText = string.Empty;
        ErrorMessage = string.Empty;
        Members.Clear();
        Messages.Clear();
        ReadyPlayerIds.Clear();
        HostPlayerId = Guid.Empty;
        IsMatchStarted = false;
        RefreshMemberRows();
        OnPropertyChanged(nameof(IsHost));
        OnPropertyChanged(nameof(IsReady));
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
        foreach (LobbyMember member in Members)
        {
            bool host = member.PlayerId == HostPlayerId;
            bool ready = ReadyPlayerIds.Contains(member.PlayerId);
            MemberRows.Add(new LobbyMemberRow
            {
                Username = member.Username,
                Avatar = AvatarCatalog.Resolve(member.AvatarId),
                RoleText = _text.Get(host ? "Room.Host" : member.IsGuest ? "Room.Guest" : "Room.Player"),
                ReadyText = _text.Get(ready ? "Room.Ready" : "Room.NotReady"),
                IsReady = ready
            });
        }
        OnPropertyChanged(nameof(HostUsername));
    }

    private void RefreshRoomTexts()
    {
        OnPropertyChanged(nameof(RoomTitleText));
        OnPropertyChanged(nameof(CodeTitleText));
        OnPropertyChanged(nameof(LeaveText));
        OnPropertyChanged(nameof(MembersTitleText));
        OnPropertyChanged(nameof(MembersDescriptionText));
        OnPropertyChanged(nameof(PreparationTitleText));
        OnPropertyChanged(nameof(PreparationHintText));
        OnPropertyChanged(nameof(HostLabelText));
        OnPropertyChanged(nameof(MatchStatusText));
        OnPropertyChanged(nameof(ReadyActionText));
        OnPropertyChanged(nameof(StartText));
        OnPropertyChanged(nameof(ChatTitleText));
        OnPropertyChanged(nameof(MessagePlaceholderText));
        OnPropertyChanged(nameof(SendText));
        OnPropertyChanged(nameof(ErrorHeadingText));
        RefreshMemberRows();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _lobbyClient.PlayerJoined -= OnPlayerJoined;
        _lobbyClient.PlayerLeft -= OnPlayerLeft;
        _lobbyClient.MessageReceived -= OnMessageReceived;
        _lobbyClient.PreparationChanged -= OnPreparationChanged;
        _lobbyClient.StateInvalidated -= HandleLobbyStateInvalidated;
    }
}
