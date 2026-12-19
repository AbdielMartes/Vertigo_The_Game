using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed class LobbyInvitePicker : SocialViewModelBase
{
    private readonly ILobbyInvitationClient _client;
    private readonly Dictionary<Guid, DateTimeOffset> _sent = new();
    private readonly DispatcherTimer _cooldownTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private string _lobbyCode = string.Empty;
    private bool _isOpen;
    private long _roomGeneration;
    private long? _sessionGeneration;
    private string _confirmation = string.Empty;

    public PagedDirectory<FriendEntry, PlayerDirectoryCursor> Page { get; }
    public IAsyncRelayCommand ToggleCommand { get; }
    public IAsyncRelayCommand<FriendEntry> InviteCommand { get; }
    public IAsyncRelayCommand RefreshCommand { get; }
    public string OpenText => Text.Get(IsOpen ? "Lobby.InviteClose" : "Lobby.InviteFriends");
    public string LoadingText => Text.Get("Lobby.InviteLoading");
    public string InviteText => Text.Get("Lobby.InvitePlayer");
    public string LoadMoreText => Text.Get("Directory.LoadMore");

    public bool CanInvite => _lobbyCode.Length > 0 && _sessionGeneration is long session && Operation.IsCurrent(
        session);

    public bool IsOpen
    {
        get
        {
            return _isOpen;
        }
        private set
        {
            if (SetProperty(ref _isOpen, value))
            {
                OnPropertyChanged(nameof(OpenText));
            }
        }
    }

    public string EmptyText => Text.Get("Lobby.InviteEmpty");
    public string RefreshText => Text.Get(Page.Error.Length > 0 ? "Lobby.InviteRetry" : "Play.Refresh");
    public string AvailableText => Text.Get("Lobby.InviteAvailable");
    public bool IsEmpty => IsOpen && !Page.IsLoading && Page.Items.Count == 0 && Page.Error.Length == 0;
    public bool HasAvailableFriends => !Page.IsLoading && Page.Items.Count > 0 && Page.Error.Length == 0;

    public string Confirmation
    {
        get
        {
            return _confirmation;
        }
        private set
        {
            SetProperty(ref _confirmation, value);
        }
    }

    public LobbyInvitePicker(ILobbyInvitationClient client, SocialOperation operation, ITextLocalizer text)
        : base(operation, text)
    {
        _client = client;
        Page = new(new(
            input => _client.GetInvitableFriendsPage(DirectoryPageItems.Request(input.Cursor), input.Scope,
                input.Token),
            friend => DirectoryPageItems.Player(friend.Username, friend.PlayerId),
            (cursor, friend, room) => DirectoryPageItems.IsMatchingPlayer(cursor, PlayerDirectoryKind.InvitableFriends,
                (friend.Username, friend.PlayerId, room))), operation, "Social.InvitationFailed");
        ToggleCommand = new AsyncRelayCommand(ToggleAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions);
        InviteCommand = new AsyncRelayCommand<FriendEntry>(InviteAsync, CanSend);
        RefreshCommand = new AsyncRelayCommand(RefreshIfOpenAsync);
        _cooldownTimer.Tick += (_, _) => UpdateCooldowns();
        Page.PropertyChanged += (_, _) => RefreshOptions();
        Page.Items.CollectionChanged += (_, _) => RefreshOptions();
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(IsBusy) or nameof(IsOpen))
            {
                RefreshOptions();
            }
        };
    }

    internal void SetRoom(string? code)
    {
        string room = string.Empty;
        long? session = null;
        if (LobbyCodeRules.TryNormalize(code, out string normalized))
        {
            session = Operation.GetRegisteredGeneration();
            room = session.HasValue ? normalized : string.Empty;
        }

        if (room != _lobbyCode || session != _sessionGeneration)
        {
            _lobbyCode = room;
            _sessionGeneration = session;
            _sent.Clear();
            Close();
            OnPropertyChanged(nameof(CanInvite));
        }

        OnPropertyChanged(nameof(OpenText));
        OnPropertyChanged(nameof(InviteText));
        OnPropertyChanged(nameof(LoadMoreText));
    }

    internal Task RefreshIfOpenAsync()
    {
        return IsOpen && CanInvite && _sessionGeneration is { } session
            ? Page.RefreshAsync(session, _lobbyCode) : Task.CompletedTask;
    }

    private Task ToggleAsync()
    {
        Task refresh = Task.CompletedTask;
        if (IsOpen || !CanInvite)
        {
            Close();
        }
        else
        {
            IsOpen = true;
            _cooldownTimer.Start();
            refresh = RefreshIfOpenAsync();
        }

        return refresh;
    }

    private void Close()
    {
        _roomGeneration++;
        _cooldownTimer.Stop();
        IsOpen = false;
        IsBusy = false;
        Confirmation = string.Empty;
        Page.Reset();
        ClearError();
    }

    private void RefreshOptions()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasAvailableFriends));
        OnPropertyChanged(nameof(RefreshText));
        InviteCommand.NotifyCanExecuteChanged();
    }

    private async Task InviteAsync(FriendEntry? friend)
    {
        string room = _lobbyCode;
        long generation = _roomGeneration;
        if (friend is not null && CanSend(friend) && _sessionGeneration is { } session)
        {
            IsBusy = true;
            Confirmation = string.Empty;
            ClearError();
            try
            {
                ClientResult<List<Guid>> result = await Operation.RunAsync(session,
                    token => _client.SendLobbyInvitations(room, [friend.PlayerId], token));
                await ApplyInvitationResultAsync(result, friend, (session, generation));
            }
            catch (Exception ex)
            {
                ClientDiagnostics.Log.UnexpectedFailure(nameof(InviteAsync), ex.GetType().Name, ex.HResult);
                if (generation == _roomGeneration && IsOpen && Operation.IsCurrent(session))
                {
                    FailureKind failure = CommunicationFailureClassifier.Classify(ex);
                    ErrorMessage = Operation.Error(ClientResult<List<Guid>>.TechnicalFailure(failure),
                        "Social.InvitationFailed");
                }
            }
            finally
            {
                if (generation == _roomGeneration)
                {
                    CompleteOperation(session);
                }
            }
        }
    }

    private bool CanSend(FriendEntry? friend)
    {
        return friend is not null && CanInvite && IsOpen && !IsBusy && !Page.IsLoading
            && Page.Error.Length == 0 && Page.Items.Contains(friend) && !IsCoolingDown(friend);
    }

    private bool IsCoolingDown(FriendEntry friend)
    {
        DateTimeOffset deadline = friend.InvitationAvailableAt ?? _sent.GetValueOrDefault(friend.PlayerId);
        return deadline > DateTimeOffset.UtcNow;
    }

    private void UpdateCooldowns()
    {
        FriendEntry? pending = Page.Items.LastOrDefault(IsCoolingDown);
        if (!IsBusy && !Page.IsLoading)
        {
            Confirmation = pending is null
                ? string.Empty : string.Format(Text.Get("Lobby.InviteSent"), pending.Username);
        }
        InviteCommand.NotifyCanExecuteChanged();
    }

    private async Task ApplyInvitationResultAsync(ClientResult<List<Guid>> result, FriendEntry friend,
        (long Session, long RoomGeneration) request)
    {
        if (request.RoomGeneration == _roomGeneration && Operation.Check(result, request.Session) && IsOpen)
        {
            if (result.IsSuccess && result.Value?.Contains(friend.PlayerId) == true)
            {
                _sent[friend.PlayerId] = DateTimeOffset.UtcNow + LobbyInvitationEntry.ResendInterval;
                Confirmation = string.Format(Text.Get("Lobby.InviteSent"), friend.Username);
            }
            else if (result.IsSuccess)
            {
                ErrorMessage = Text.Get("Lobby.InviteUnavailable");
            }
            else
            {
                ErrorMessage = Operation.Error(result, "Social.InvitationFailed");
            }

            await RefreshIfOpenAsync();
            if (result.HasUnconfirmedOutcome && CanApplyInviteRefresh(request))
            {
                ApplyConfirmedCooldown(friend.PlayerId);
            }
        }
    }
    private bool CanApplyInviteRefresh((long Session, long RoomGeneration) request)
    {
        return request.RoomGeneration == _roomGeneration && IsOpen && Operation.IsCurrent(request.Session);
    }

    private void ApplyConfirmedCooldown(Guid playerId)
    {
        if (Page.Error.Length == 0 && Page.Items.FirstOrDefault(entry => entry.PlayerId == playerId
            && entry.InvitationAvailableAt > DateTimeOffset.UtcNow) is { } confirmed)
        {
            ErrorMessage = string.Empty;
            Confirmation = string.Format(Text.Get("Lobby.InviteSent"), confirmed.Username);
        }
    }
}
