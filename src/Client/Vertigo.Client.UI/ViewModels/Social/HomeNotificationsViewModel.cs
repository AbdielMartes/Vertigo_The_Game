using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed class HomeNotificationsViewModel : ObservableObject, IDisposable
{
    private enum LoadState
    {
        Idle,
        Loading,
        Ready,
        Failed,
        Stale
    }

    private readonly IFriendshipNotificationClient _client;
    private readonly SocialNotificationSubscription _subscription;
    private readonly PendingSocialNotifications _pending;
    private readonly SocialNavigationContext _context;
    private IReadOnlyList<HomeNotification> _items = Array.Empty<HomeNotification>();
    private long? _activeGeneration;
    private int _revision;
    private bool _refreshRequested;
    private bool _isRefreshing;
    private LoadState _state;

    public HomeNotificationsViewModel(IFriendshipNotificationClient client, SocialNotificationSubscription subscription,
        PendingSocialNotifications pending, SocialNavigationContext context)
    {
        _client = client;
        _subscription = subscription;
        _pending = pending;
        _context = context;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        _client.FriendRequestReceived += OnFriendRequest;
        _client.FriendshipEstablished += OnFriendship;
        _client.LobbyInvitationReceived += OnInvitation;
        _client.LobbyInvitationWithdrawn += OnInvitationWithdrawn;
        _client.ConnectionLost += OnConnectionLost;
    }

    public IReadOnlyList<HomeNotification> Items => _items;
    public int Count => _items.Count;
    public bool HasItems => _state == LoadState.Ready && Count > 0;
    public bool ShowStatus => !HasItems;
    public string Title => Text("Home.Notifications");
    public string RefreshText => Text("Home.NotificationsRefresh");
    public string AutomationName => Count == 0 ? Title
        : string.Format(CultureInfo.CurrentUICulture, Text("Home.NotificationsCount"), Count);
    public string StatusText => Text(_state switch
    {
        LoadState.Ready => "Home.NotificationsEmpty",
        LoadState.Failed => "Home.NotificationsFailed",
        LoadState.Stale => "Home.NotificationsStale",
        _ => "Home.NotificationsLoading"
    });

    public IAsyncRelayCommand RefreshCommand { get; }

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
        Present(LoadState.Idle);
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
            bool subscribed = await _subscription.EnsureAsync(generation);
            if (IsCurrent(generation, revision) && subscribed)
            {
                ClientResult<List<HomeNotification>> result = await _pending.ReadAsync(generation);
                if (IsCurrent(generation, revision) && !_refreshRequested)
                {
                    ApplyResult(generation, result);
                }
            }
            else if (IsCurrent(generation, revision))
            {
                Present(LoadState.Failed);
            }
        }
        catch (Exception ex)
        {
            if (IsCurrent(generation, revision))
            {
                if (_context.Services.Errors.IsUnauthorized(ex))
                {
                    _context.Services.SessionGuard.Invalidate(generation);
                }
                else
                {
                    Present(LoadState.Failed);
                }
            }
        }
    }

    private void ApplyResult(long generation, ClientResult<List<HomeNotification>> result)
    {
        if (_context.Services.Errors.IsUnauthorized(result))
        {
            _context.Services.SessionGuard.Invalidate(generation);
        }
        else if (result.IsSuccess && result.Value is { } items)
        {
            Present(LoadState.Ready, items);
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
        _items = items ?? Array.Empty<HomeNotification>();
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(ShowStatus));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(AutomationName));
    }

    private string Text(string key)
    {
        return _context.Services.Text.Get(key);
    }

    private void OnFriendRequest(object? sender, FriendshipInvitationEntry entry)
    {
        RequestUpdate(sender);
    }

    private void OnFriendship(object? sender, FriendEntry entry)
    {
        RequestUpdate(sender);
    }

    private void OnInvitation(object? sender, LobbyInvitationEntry entry)
    {
        RequestUpdate(sender);
    }

    private void OnInvitationWithdrawn(object? sender, string code)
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

    private void OnConnectionLost(object? sender, EventArgs args)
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

    public void Dispose()
    {
        Deactivate();
        _client.FriendRequestReceived -= OnFriendRequest;
        _client.FriendshipEstablished -= OnFriendship;
        _client.LobbyInvitationReceived -= OnInvitation;
        _client.LobbyInvitationWithdrawn -= OnInvitationWithdrawn;
        _client.ConnectionLost -= OnConnectionLost;
    }
}
