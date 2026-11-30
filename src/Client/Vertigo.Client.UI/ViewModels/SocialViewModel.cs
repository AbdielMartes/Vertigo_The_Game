using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Social;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed class SocialViewModel : ObservableObject, INavigationAware, IDisposable
{
    private readonly ITextLocalizer _text;
    private FriendEntry? _selectedFriend;
    private PlayerSearchEntry? _selectedSearch;
    private FriendshipInvitationEntry? _selectedRequest;
    private LobbyInvitationEntry? _selectedInvitation;
    private BlockedPlayerSummary? _selectedBlocked;
    private readonly IFriendshipNotificationClient _notifications;
    private readonly PlayerSession _session;
    private readonly INavigator _navigation;
    private readonly ISessionGuard _guard;
    private readonly IClientErrorText _errors;
    private bool _disposed;
    private bool _active;
    private bool _subscribed;
    private bool _isRefreshing;
    private int _generation;
    private long? _subscribedSession;
    private long? _pendingSubscription;
    private string _errorMessage = string.Empty;

    public SocialViewModel(FriendsViewModel friends, BlockedPlayersViewModel blocked,
        SocialViewModelContext context, ProfileNavigation profileNavigation)
    {
        Friends = friends;
        Blocked = blocked;
        Invitations = context.Invitations;
        _text = context.NavigationContext.Services.Text;
        _notifications = context.Notifications;
        _session = context.NavigationContext.Session;
        _navigation = context.NavigationContext.Navigation;
        _guard = context.NavigationContext.Services.SessionGuard;
        _errors = context.NavigationContext.Services.Errors;
        Friends.FriendsPage.PreserveSelection(() => SelectedFriend, item => SelectedFriend = item);
        Friends.RequestsPage.PreserveSelection(() => SelectedRequest, item => SelectedRequest = item);
        Invitations.InvitationsPage.PreserveSelection(() => SelectedInvitation, item => SelectedInvitation = item);
        Blocked.PlayersPage.PreserveSelection(() => SelectedBlocked, item => SelectedBlocked = item);
        BackCommand = new RelayCommand(() => _navigation.NavigateTo(NavigationPage.Home));
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        ViewProfileCommand = new RelayCommand<Guid?>(profileNavigation.Open);
        _notifications.FriendRequestReceived += OnFriendRequest;
        _notifications.FriendshipEstablished += OnFriendship;
        _notifications.LobbyInvitationReceived += OnInvitation;
        _notifications.LobbyInvitationWithdrawn += OnInvitationWithdrawn;
    }

    public string HeadingText => _text.Get("SocialUi.Title");
    public string BackText => _text.Get("Navigation.Back");
    public string LoadMoreText => _text.Get("Directory.LoadMore");
    public string RefreshText => _text.Get("SocialUi.Refresh");
    public string FriendsTabText => _text.Get("SocialUi.Friends");
    public string RequestsTabText => _text.Get("SocialUi.Requests");
    public string InvitationsTabText => _text.Get("SocialUi.Invitations");
    public string BlockedTabText => _text.Get("SocialUi.Blocked");
    public string SearchText => _text.Get("SocialUi.Search");
    public string SearchResultsText => _text.Get("SocialUi.SearchResults");
    public string RemoveFriendText => _text.Get("SocialUi.RemoveFriend");
    public string SendRequestText => _text.Get("SocialUi.SendRequest");
    public string AcceptText => _text.Get("SocialUi.Accept");
    public string RejectText => _text.Get("SocialUi.Reject");
    public string ViewProfileText => _text.Get("Profile.View");
    public string UnblockText => _text.Get("SocialUi.Unblock");

    public FriendEntry? SelectedFriend
    {
        get => _selectedFriend;
        set
        {
            if (SetProperty(ref _selectedFriend, value))
            {
                Friends.SelectedPlayerId = value?.PlayerId ?? Guid.Empty;
            }
        }
    }

    public PlayerSearchEntry? SelectedSearch
    {
        get => _selectedSearch;
        set
        {
            if (SetProperty(ref _selectedSearch, value))
            {
                Friends.SelectedSearchPlayerId = value?.PlayerId ?? Guid.Empty;
            }
        }
    }

    public FriendshipInvitationEntry? SelectedRequest
    {
        get => _selectedRequest;
        set
        {
            if (SetProperty(ref _selectedRequest, value))
            {
                Friends.PendingSenderId = value?.SenderId ?? Guid.Empty;
            }
        }
    }

    public LobbyInvitationEntry? SelectedInvitation
    {
        get => _selectedInvitation;
        set
        {
            if (SetProperty(ref _selectedInvitation, value))
            {
                string code = value?.LobbyCode ?? string.Empty;
                Invitations.AcceptedCode = code;
                Invitations.DeclinedCode = code;
            }
        }
    }

    public BlockedPlayerSummary? SelectedBlocked
    {
        get => _selectedBlocked;
        set
        {
            if (SetProperty(ref _selectedBlocked, value))
            {
                Blocked.SelectedPlayerId = value?.PlayerId ?? Guid.Empty;
            }
        }
    }

    private void RefreshViewText()
    {
        OnPropertyChanged(nameof(HeadingText));
        OnPropertyChanged(nameof(BackText));
        OnPropertyChanged(nameof(RefreshText));
        OnPropertyChanged(nameof(LoadMoreText));
        OnPropertyChanged(nameof(FriendsTabText));
        OnPropertyChanged(nameof(RequestsTabText));
        OnPropertyChanged(nameof(InvitationsTabText));
        OnPropertyChanged(nameof(BlockedTabText));
        OnPropertyChanged(nameof(SearchText));
        OnPropertyChanged(nameof(SearchResultsText));
        OnPropertyChanged(nameof(RemoveFriendText));
        OnPropertyChanged(nameof(SendRequestText));
        OnPropertyChanged(nameof(AcceptText));
        OnPropertyChanged(nameof(RejectText));
        OnPropertyChanged(nameof(UnblockText));
        OnPropertyChanged(nameof(ViewProfileText));
    }

    public FriendsViewModel Friends { get; }
    public BlockedPlayersViewModel Blocked { get; }
    public LobbyInvitationsViewModel Invitations { get; }
    public string ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }
    public IRelayCommand BackCommand { get; }
    public IRelayCommand<Guid?> ViewProfileCommand { get; }
    public IAsyncRelayCommand RefreshCommand { get; }

    public void OnNavigatedTo()
    {
        RefreshViewText();
        _active = true;
        _ = RefreshAsync(); // Every exception is handled inside RefreshAsync.
    }

    public void OnNavigatedFrom()
    {
        SelectedFriend = null;
        SelectedSearch = null;
        SelectedRequest = null;
        SelectedInvitation = null;
        SelectedBlocked = null;
        _active = false;
        _generation++;
        _isRefreshing = false;
        DisconnectSubscription();
        Friends.ResetPages();
        Blocked.PlayersPage.Reset();
        Invitations.InvitationsPage.Reset();
    }

    public async Task RefreshAsync()
    {
        if (_disposed || !_active || _isRefreshing)
        {
            return;
        }
        _isRefreshing = true;
        int generation = _generation;
        try
        {
            long? session = _session.Generation;
            if (session is null)
            {
                _guard.Invalidate();
            }
            else if (_session.IsGuest)
            {
                _navigation.NavigateTo(NavigationPage.Home);
            }
            else if (await EnsureSubscribedAsync(session.Value, generation))
            {
                await RefreshSectionsAsync(session.Value, generation);
            }
        }
        finally
        {
            if (generation == _generation)
            {
                _isRefreshing = false;
            }
        }
    }

    private async Task<bool> EnsureSubscribedAsync(long session, int generation)
    {
        bool isSubscribed = _subscribed && (session == _subscribedSession);
        if (!isSubscribed)
        {
            _pendingSubscription = session;
            try
            {
                bool accepted = await Task.Run(() => _session.RunWithToken(session,
                    token => _notifications.Subscribe(token)));
                if (IsActive(session, generation))
                {
                    if (accepted)
                    {
                        _subscribed = true;
                        _subscribedSession = session;
                        isSubscribed = true;
                    }
                    else
                    {
                        ErrorMessage = _errors.FromException(new InvalidOperationException(),
                            "Social.NotificationsFailed");
                    }
                }
            }
            catch (Exception exception)
            {
                if (IsActive(session, generation))
                {
                    if (_errors.IsUnauthorized(exception))
                    {
                        _guard.Invalidate(session);
                    }
                    else
                    {
                        ErrorMessage = _errors.FromException(exception, "Social.NotificationsFailed");
                    }
                }
            }
            finally
            {
                if (generation == _generation)
                {
                    _pendingSubscription = null;
                }
            }
        }

        return isSubscribed;
    }

    private async Task RefreshSectionsAsync(long session, int generation)
    {
        if (!IsActive(session, generation))
        {
            return;
        }

        await Friends.RefreshAsync();
        if (IsActive(session, generation))
        {
            await Blocked.RefreshAsync();
            if (IsActive(session, generation))
            {
                await Invitations.RefreshAsync();
            }
        }
    }

    private bool IsActive(long session, int generation)
    {
        return !_disposed && _active && generation == _generation
            && (_session.Generation == session);
    }

    private void OnFriendRequest(object? sender, FriendshipInvitationEntry entry)
    {
        RefreshOnNotification(sender, session => Friends.RequestsPage.RefreshAsync(session));
    }

    private void OnFriendship(object? sender, FriendEntry friend)
    {
        RefreshOnNotification(sender, session => Task.WhenAll(
            Friends.FriendsPage.RefreshAsync(session), Friends.RequestsPage.RefreshAsync(session)));
    }

    private void OnInvitation(object? sender, LobbyInvitationEntry invitation)
    {
        RefreshOnNotification(sender, session => Invitations.InvitationsPage.RefreshAsync(session));
    }

    private void OnInvitationWithdrawn(object? sender, string code)
    {
        RefreshOnNotification(sender, session => Invitations.InvitationsPage.RefreshAsync(session));
    }

    private void RefreshOnNotification(object? sender, Func<long, Task> refresh)
    {
        long? eventSession = (sender as FriendshipCallbackHandler)?.SessionGeneration ?? _subscribedSession;
        int generation = _generation;
        Dispatcher.UIThread.Post(() =>
        {
            if (eventSession is long active && _subscribedSession == active && IsActive(active, generation))
            {
                _ = refresh(active);
            }
        });
    }

    private void DisconnectSubscription()
    {
        long? generation = _pendingSubscription ?? _subscribedSession;
        _subscribed = false;
        _pendingSubscription = null;
        _subscribedSession = null;
        if (generation is long previous)
        {
            _notifications.Disconnect(previous);
        }
    }

    public void Reset()
    {
        _active = false;
        _generation++;
        _isRefreshing = false;
        DisconnectSubscription();
        ErrorMessage = string.Empty;
        Friends.Reset(); Blocked.Reset(); Invitations.Reset();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _notifications.FriendRequestReceived -= OnFriendRequest;
        _notifications.FriendshipEstablished -= OnFriendship;
        _notifications.LobbyInvitationReceived -= OnInvitation;
        _notifications.LobbyInvitationWithdrawn -= OnInvitationWithdrawn;
    }
}
