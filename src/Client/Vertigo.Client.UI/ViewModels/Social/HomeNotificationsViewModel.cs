using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed partial class HomeNotificationsViewModel : ViewModelBase, IDisposable
{

    private readonly SocialNotificationSubscription _subscription;
    private readonly PendingSocialNotifications _pending;
    private readonly SocialNavigationContext _context;
    private IReadOnlyList<HomeNotification> _items = Array.Empty<HomeNotification>();
    private long? _activeGeneration;
    private int _revision;
    private bool _refreshRequested;
    private bool _isRefreshing;
    private LoadState _state;

    public IAsyncRelayCommand RefreshCommand { get; }

    public IReadOnlyList<HomeNotification> Items => _items;
    public int Count => _items.Count;
    public bool HasItems => Count > 0;
    public bool IsStatusVisible => _state != LoadState.Ready || !HasItems;
    public string Title => Text("Home.Notifications");
    public string RefreshText => Text("Home.NotificationsRefresh");
    public string AutomationName
    {
        get
        {
            string label = HasItems
                ? string.Format(CultureInfo.CurrentUICulture, Text("Home.NotificationsCount"), Count) : Title;
            return IsStatusVisible ? string.Concat(label, ". ", StatusText) : label;
        }
    }
    public string StatusText => Text(_state switch
    {
        LoadState.Ready => "Home.NotificationsEmpty",
        LoadState.Failed => "Home.NotificationsFailed",
        LoadState.Stale => "Home.NotificationsStale",
        _ => "Home.NotificationsLoading"
    });

    public HomeNotificationsViewModel(SocialNotificationSubscription subscription,
        PendingSocialNotifications pending, SocialNavigationContext context)
    {
        _subscription = subscription;
        _pending = pending;
        _context = context;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        _subscription.FriendRequestReceived += HandleSubscriptionFriendRequestReceived;
        _subscription.FriendshipEstablished += HandleSubscriptionFriendshipEstablished;
        _subscription.LobbyInvitationReceived += HandleSubscriptionLobbyInvitationReceived;
        _subscription.LobbyInvitationWithdrawn += HandleSubscriptionLobbyInvitationWithdrawn;
        _subscription.ConnectionLost += HandleSubscriptionConnectionLost;
    }

    internal Task ActivateAsync()
    {
        Deactivate();
        _activeGeneration = _context.Session.RegisteredGeneration;
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(RefreshText));
        OnPropertyChanged(nameof(AutomationName));
        return RefreshAsync();
    }

    internal void Deactivate()
    {
        _activeGeneration = null;
        _revision++;
        _refreshRequested = false;
        Present(LoadState.Idle, Array.Empty<HomeNotification>());
    }

    internal Task RefreshAsync()
    {
        Task work = Task.CompletedTask;
        if (_activeGeneration is long generation && _context.Session.RegisteredGeneration == generation)
        {
            _refreshRequested = true;
            if (!_isRefreshing)
            {
                work = DrainAsync();
            }
        }

        return work;
    }

    public void Dispose()
    {
        Deactivate();
        _subscription.FriendRequestReceived -= HandleSubscriptionFriendRequestReceived;
        _subscription.FriendshipEstablished -= HandleSubscriptionFriendshipEstablished;
        _subscription.LobbyInvitationReceived -= HandleSubscriptionLobbyInvitationReceived;
        _subscription.LobbyInvitationWithdrawn -= HandleSubscriptionLobbyInvitationWithdrawn;
        _subscription.ConnectionLost -= HandleSubscriptionConnectionLost;
    }

    private async Task DrainAsync()
    {
        _isRefreshing = true;
        try
        {
            while (_refreshRequested && _activeGeneration is long generation)
            {
                _refreshRequested = false;
                Present(LoadState.Loading);
                await ReadAsync(generation, _revision);
            }
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private async Task ReadAsync(long generation, int revision)
    {
        try
        {
            bool isSubscribed = await EnsureSubscribedAsync(generation, revision);
            if (IsCurrent(generation, revision))
            {
                ClientResult<List<HomeNotification>> result = await _pending.ReadAsync(generation);
                if (IsCurrent(generation, revision) && !_refreshRequested)
                {
                    ApplyResult(generation, result, isSubscribed);
                }
            }
        }
        catch (Exception ex)
        {
            SocialOperation.RecordUnexpected(ex, nameof(ReadAsync));
            if (IsCurrent(generation, revision))
            {
                Present(LoadState.Failed);
            }
        }
    }

    private async Task<bool> EnsureSubscribedAsync(long generation, int revision)
    {
        bool isSubscribed;
        try
        {
            isSubscribed = await _subscription.EnsureAsync(generation);
        }
        catch (Exception ex)
        {
            if (_context.Ui.Services.Errors.IsUnauthorized(ex))
            {
                if (IsCurrent(generation, revision))
                {
                    _context.Ui.Services.SessionGuard.Invalidate(generation);
                }
            }
            else
            {
                SocialOperation.RecordUnexpected(ex, nameof(EnsureSubscribedAsync));
            }

            isSubscribed = false;
        }

        return isSubscribed;
    }

    private void ApplyResult(long generation, ClientResult<List<HomeNotification>> result, bool isSubscribed)
    {
        if (_context.Ui.Services.Errors.IsUnauthorized(result))
        {
            _context.Ui.Services.SessionGuard.Invalidate(generation);
        }
        else if (result.IsSuccess && result.Value is { } items)
        {
            Present(isSubscribed ? LoadState.Ready : LoadState.Stale, items);
        }
        else
        {
            Present(LoadState.Failed);
        }
    }

    private bool IsCurrent(long generation, int revision)
    {
        return _activeGeneration == generation && revision == _revision
            && _context.Session.RegisteredGeneration == generation;
    }

    private void Present(LoadState state, IReadOnlyList<HomeNotification>? items = null)
    {
        _state = state;
        _items = items ?? _items;
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsStatusVisible));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(AutomationName));
    }

    private string Text(string key)
    {
        return _context.Ui.Services.Text.Get(key);
    }

    private void HandleSubscriptionFriendRequestReceived(object? sender, FriendshipInvitationEntry eventArgs)
    {
        RequestUpdate(sender);
    }

    private void HandleSubscriptionFriendshipEstablished(object? sender, FriendEntry eventArgs)
    {
        RequestUpdate(sender);
    }

    private void HandleSubscriptionLobbyInvitationReceived(object? sender, LobbyInvitationEntry eventArgs)
    {
        RequestUpdate(sender);
    }

    private void HandleSubscriptionLobbyInvitationWithdrawn(object? sender, string eventArgs)
    {
        RequestUpdate(sender);
    }

    private void RequestUpdate(object? sender)
    {
        if (sender is FriendshipCallbackHandler { SessionGeneration: long generation })
        {
            Dispatcher.UIThread.Post(() => RefreshCurrent(generation));
        }
    }

    private void RefreshCurrent(long generation)
    {
        if (_activeGeneration == generation)
        {
            _ = RefreshAsync();
        }
    }

    private void HandleSubscriptionConnectionLost(object? sender, EventArgs eventArgs)
    {
        if (sender is FriendshipCallbackHandler { SessionGeneration: long generation })
        {
            Dispatcher.UIThread.Post(() => MarkStale(generation));
        }
    }

    private void MarkStale(long generation)
    {
        if (_activeGeneration == generation && _context.Session.RegisteredGeneration == generation)
        {
            _revision++;
            Present(LoadState.Stale);
        }
    }
    private enum LoadState
    {
        Idle,
        Loading,
        Ready,
        Failed,
        Stale
    }
}
