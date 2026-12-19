using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Social;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class SocialViewModel : ViewModelBase, INavigationAware, IDisposable
{
    private readonly ITextLocalizer _text;
    private readonly SocialNotificationSubscription _subscription;
    private readonly PlayerSession _session;
    private readonly INavigator _navigation;
    private readonly ISessionGuard _guard;
    private readonly IClientErrorText _errors;
    private FriendEntry? _selectedFriend;
    private PlayerSearchEntry? _selectedSearch;
    private FriendshipInvitationEntry? _selectedRequest;
    private LobbyInvitationEntry? _selectedInvitation;
    private BlockedPlayerSummary? _selectedBlocked;
    private bool _disposed;
    private bool _active;
    private bool _isRefreshing;
    private int _generation;
    private long? _subscribedSession;
    private int _selectedTabIndex;
    private string _errorMessage = string.Empty;
    private string _blockError = string.Empty;
    private bool _isConfirmingUnblock;
    public IAsyncRelayCommand<Guid?> BlockPlayerCommand { get; }
    public IRelayCommand ReviewUnblockCommand { get; }
    public IRelayCommand CancelUnblockCommand { get; }
    public IAsyncRelayCommand ConfirmUnblockCommand { get; }

    public FriendsViewModel Friends { get; }
    public BlockedPlayersViewModel Blocked { get; }
    public LobbyInvitationsViewModel Invitations { get; }
    public IRelayCommand BackCommand { get; }
    public IRelayCommand<Guid?> ViewProfileCommand { get; }
    public IAsyncRelayCommand RefreshCommand { get; }

    public string HeadingText => _text.Get("SocialUi.Title");
    public string BackText => _text.Get("Navigation.Back");
    public string LoadMoreText => _text.Get("Directory.LoadMore");
    public string RefreshText => _text.Get("Community.Retry");
    public string DirectoryLoadingText => _text.Get("Directory.Loading");
    public string DirectoryEmptyText => _text.Get("Directory.Empty");
    public string SearchHintText => _text.Get("SocialUi.SearchHint");
    public string BlockText => _text.Get("SocialUi.Block");
    public string UnblockConfirmationText => _text.Get("SocialUi.ConfirmUnblock");
    public string CancelText => _text.Get("Profile.Cancel");
    public bool CanHandleInvitation => !Invitations.IsBusy && SelectedInvitation is not null;
    public bool HasBlockedSelection => SelectedBlocked is not null;
    public string BlockError
    {
        get
        {
            return _blockError;
        }
        private set
        {
            SetProperty(ref _blockError, value);
        }
    }

    public bool IsConfirmingUnblock
    {
        get
        {
            return _isConfirmingUnblock;
        }
        private set
        {
            SetProperty(ref _isConfirmingUnblock, value);
        }
    }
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
        get
        {
            return _selectedFriend;
        }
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
        get
        {
            return _selectedSearch;
        }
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
        get
        {
            return _selectedRequest;
        }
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
        get
        {
            return _selectedInvitation;
        }
        set
        {
            if (SetProperty(ref _selectedInvitation, value))
            {
                string code = value?.LobbyCode ?? string.Empty;
                Invitations.AcceptedCode = code;
                Invitations.DeclinedCode = code;
                OnPropertyChanged(nameof(CanHandleInvitation));
            }
        }
    }

    public BlockedPlayerSummary? SelectedBlocked
    {
        get
        {
            return _selectedBlocked;
        }
        set
        {
            if (SetProperty(ref _selectedBlocked, value))
            {
                Blocked.SelectedPlayerId = value?.PlayerId ?? Guid.Empty;
                IsConfirmingUnblock = false;
                OnPropertyChanged(nameof(HasBlockedSelection));
            }
        }
    }
    public string ErrorMessage
    {
        get
        {
            return _errorMessage;
        }
        private set
        {
            SetProperty(ref _errorMessage, value);
        }
    }

    public int SelectedTabIndex
    {
        get
        {
            return _selectedTabIndex;
        }
        set
        {
            int previous = _selectedTabIndex;
            if (SetProperty(ref _selectedTabIndex, value) && _active)
            {
                ClearTabError(previous);
                if (value == 1 && !Friends.RequestsPage.IsLoading)
                {
                    _ = Friends.RefreshRequestsAsync();
                }
            }
        }
    }

    public SocialViewModel(FriendsViewModel friends, BlockedPlayersViewModel blocked,
        SocialViewModelContext context)
    {
        Friends = friends;
        Blocked = blocked;
        Invitations = context.Invitations;
        _text = context.NavigationContext.Ui.Services.Text;
        _subscription = context.Subscription;
        _session = context.NavigationContext.Session;
        _navigation = context.NavigationContext.Ui.Navigation;
        _guard = context.NavigationContext.Ui.Services.SessionGuard;
        _errors = context.NavigationContext.Ui.Services.Errors;
        Friends.FriendsPage.PreserveSelection(() => SelectedFriend, item => SelectedFriend = item);
        Friends.RequestsPage.PreserveSelection(() => SelectedRequest, item => SelectedRequest = item);
        Invitations.InvitationsPage.PreserveSelection(() => SelectedInvitation, item => SelectedInvitation = item);
        Blocked.PlayersPage.PreserveSelection(() => SelectedBlocked, item => SelectedBlocked = item);
        Invitations.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(Invitations.IsBusy))
            {
                OnPropertyChanged(nameof(CanHandleInvitation));
            }
        };
        BackCommand = new RelayCommand(() => _navigation.NavigateTo(NavigationPage.Home));
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        ViewProfileCommand = new RelayCommand<Guid?>(context.NavigationContext.Ui.OpenProfile);
        BlockPlayerCommand = new AsyncRelayCommand<Guid?>(BlockPlayerAsync);
        ReviewUnblockCommand = new RelayCommand(() => IsConfirmingUnblock = SelectedBlocked is not null);
        CancelUnblockCommand = new RelayCommand(() => IsConfirmingUnblock = false);
        ConfirmUnblockCommand = new AsyncRelayCommand(ConfirmUnblockAsync);
        _subscription.ConnectionLost += HandleSubscriptionConnectionLost;
        _subscription.FriendRequestReceived += HandleSubscriptionFriendRequestReceived;
        _subscription.FriendshipEstablished += HandleSubscriptionFriendshipEstablished;
        _subscription.LobbyInvitationReceived += HandleSubscriptionLobbyInvitationReceived;
        _subscription.LobbyInvitationWithdrawn += HandleSubscriptionLobbyInvitationWithdrawn;
    }

    internal void OpenNotifications(bool invitations)
    {
        SelectedTabIndex = invitations ? 2 : 1;
        _navigation.NavigateTo(NavigationPage.Social);
    }

    public void OnNavigatedTo()
    {
        RefreshViewText();
        _active = true;
        _ = RefreshAsync();
    }

    public void OnNavigatedFrom()
    {
        _active = false;
        SelectedTabIndex = 0;
        SelectedFriend = null;
        SelectedSearch = null;
        SelectedRequest = null;
        SelectedInvitation = null;
        SelectedBlocked = null;
        IsConfirmingUnblock = false;
        ErrorMessage = string.Empty;
        BlockError = string.Empty;
        _generation++;
        _isRefreshing = false;
        ResetSubscription();
        Friends.ResetPages();
        Blocked.Reset();
        Invitations.Reset();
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
            else
            {
                await Task.WhenAll(EnsureSubscribedAsync(session.Value, generation),
                    RefreshSectionsAsync(session.Value, generation));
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

    public void Reset()
    {
        _active = false;
        _generation++;
        _isRefreshing = false;
        ResetSubscription();
        ErrorMessage = string.Empty;
        Friends.Reset();
        Blocked.Reset();
        Invitations.Reset();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _subscription.ConnectionLost -= HandleSubscriptionConnectionLost;
        _subscription.FriendRequestReceived -= HandleSubscriptionFriendRequestReceived;
        _subscription.FriendshipEstablished -= HandleSubscriptionFriendshipEstablished;
        _subscription.LobbyInvitationReceived -= HandleSubscriptionLobbyInvitationReceived;
        _subscription.LobbyInvitationWithdrawn -= HandleSubscriptionLobbyInvitationWithdrawn;
    }

    private void RefreshViewText()
    {
        OnPropertyChanged(nameof(HeadingText));
        OnPropertyChanged(nameof(BackText));
        OnPropertyChanged(nameof(RefreshText));
        OnPropertyChanged(nameof(DirectoryLoadingText));
        OnPropertyChanged(nameof(DirectoryEmptyText));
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
        OnPropertyChanged(nameof(SearchHintText));
        OnPropertyChanged(nameof(BlockText));
        OnPropertyChanged(nameof(UnblockConfirmationText));
        OnPropertyChanged(nameof(CancelText));
        OnPropertyChanged(nameof(ViewProfileText));
    }

    private async Task EnsureSubscribedAsync(long session, int generation)
    {
        try
        {
            bool accepted = await _subscription.EnsureAsync(session);
            if (IsActive(session, generation))
            {
                if (accepted)
                {
                    _subscribedSession = session;
                    ErrorMessage = string.Empty;
                }
                else
                {
                    ErrorMessage = _text.Get("Social.NotificationsFailed");
                }
            }
        }
        catch (Exception ex)
        {
            if (IsActive(session, generation))
            {
                if (_errors.IsUnauthorized(ex))
                {
                    _guard.Invalidate(session);
                }
                else
                {
                    ErrorMessage = _errors.FromException(ex, "Social.NotificationsFailed");
                }
            }
        }

    }

    private Task RefreshSectionsAsync(long session, int generation)
    {
        return IsActive(session, generation)
            ? Task.WhenAll(Friends.RefreshAsync(), Blocked.RefreshAsync(), Invitations.RefreshAsync())
            : Task.CompletedTask;
    }

    private bool IsActive(long session, int generation)
    {
        return !_disposed && _active && generation == _generation
            && (_session.Generation == session);
    }

    private void ClearTabError(int previous)
    {
        switch (previous)
        {
            case 0 when !Friends.IsBusy && !Blocked.IsBusy:
                Friends.ClearError();
                BlockError = string.Empty;
                break;
            case 1:
                Friends.ClearRequestError();
                break;
            case 2 when !Invitations.IsBusy:
                Invitations.ClearError();
                break;
            case 3 when !Blocked.IsBusy:
                Blocked.ClearError();
                IsConfirmingUnblock = false;
                break;
        }
    }

    private async Task BlockPlayerAsync(Guid? playerId)
    {
        bool isSelected = SelectedFriend?.PlayerId == playerId || SelectedSearch?.PlayerId == playerId;
        if (isSelected && playerId is Guid target && !Blocked.IsBusy && !Friends.IsBusy
            && _session.RegisteredGeneration is long session)
        {
            int generation = _generation;
            await Blocked.BlockPlayerAsync(target, error => ApplyBlockError(session, generation, error),
                () => RefreshAfterBlockAsync(session, generation));
        }
    }

    private async Task RefreshAfterBlockAsync(long session, int generation)
    {
        if (IsActive(session, generation))
        {
            await Friends.RefreshAsync();
            if (IsActive(session, generation) && SelectedTabIndex == 0 && Friends.SearchTerm.Trim().Length >= 3)
            {
                await Friends.SearchCommand.ExecuteAsync(null);
            }
        }
    }

    private void ApplyBlockError(long session, int generation, string error)
    {
        if (IsActive(session, generation))
        {
            BlockError = error;
        }
    }

    private async Task ConfirmUnblockAsync()
    {
        if (IsConfirmingUnblock && SelectedBlocked is not null)
        {
            IsConfirmingUnblock = false;
            await Blocked.UnblockCommand.ExecuteAsync(null);
        }
    }

    private void HandleSubscriptionConnectionLost(object? sender, EventArgs eventArgs)
    {
        if (sender is FriendshipCallbackHandler { SessionGeneration: long session })
        {
            Dispatcher.UIThread.Post(() => ShowSubscriptionFailure(session));
        }
    }

    private void ShowSubscriptionFailure(long session)
    {
        if (_active && _session.RegisteredGeneration == session)
        {
            ResetSubscription();
            ErrorMessage = _text.Get("Social.NotificationsFailed");
        }
    }

    private void HandleSubscriptionFriendRequestReceived(object? sender, FriendshipInvitationEntry eventArgs)
    {
        RefreshOnNotification(sender, session => Friends.RequestsPage.RefreshAsync(session));
    }

    private void HandleSubscriptionFriendshipEstablished(object? sender, FriendEntry eventArgs)
    {
        RefreshOnNotification(sender, session => Task.WhenAll(
            Friends.FriendsPage.RefreshAsync(session), Friends.RequestsPage.RefreshAsync(session)));
    }

    private void HandleSubscriptionLobbyInvitationReceived(object? sender, LobbyInvitationEntry eventArgs)
    {
        RefreshOnNotification(sender, session => Invitations.InvitationsPage.RefreshAsync(session));
    }

    private void HandleSubscriptionLobbyInvitationWithdrawn(object? sender, string eventArgs)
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

    private void ResetSubscription()
    {
        _subscribedSession = null;
    }
}
