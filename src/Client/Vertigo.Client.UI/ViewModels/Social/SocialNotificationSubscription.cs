using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed class SocialNotificationSubscription : IDisposable
{
    private readonly PlayerSession _session;
    private readonly IFriendshipNotificationClient _client;
    private (long Generation, Task<bool> Work)? _subscription;

    internal event EventHandler<FriendshipInvitationEntry>? FriendRequestReceived
    {
        add
        {
            _client.FriendRequestReceived += value;
        }
        remove
        {
            _client.FriendRequestReceived -= value;
        }
    }

    internal event EventHandler<FriendEntry>? FriendshipEstablished
    {
        add
        {
            _client.FriendshipEstablished += value;
        }
        remove
        {
            _client.FriendshipEstablished -= value;
        }
    }

    internal event EventHandler<LobbyInvitationEntry>? LobbyInvitationReceived
    {
        add
        {
            _client.LobbyInvitationReceived += value;
        }
        remove
        {
            _client.LobbyInvitationReceived -= value;
        }
    }

    internal event EventHandler<string>? LobbyInvitationWithdrawn
    {
        add
        {
            _client.LobbyInvitationWithdrawn += value;
        }
        remove
        {
            _client.LobbyInvitationWithdrawn -= value;
        }
    }

    internal event EventHandler? ConnectionLost
    {
        add
        {
            _client.ConnectionLost += value;
        }
        remove
        {
            _client.ConnectionLost -= value;
        }
    }

    public SocialNotificationSubscription(PlayerSession session, IFriendshipNotificationClient client)
    {
        _session = session;
        _client = client;
        _client.ConnectionLost += HandleClientConnectionLost;
    }

    internal Task<bool> EnsureAsync(long generation)
    {
        if (_subscription is not { } current || current.Generation != generation || IsRetryRequired(current.Work))
        {
            _subscription = (generation, Task.Run(() => _session.RunWithToken(generation, _client.Subscribe)));
        }

        return _subscription.Value.Work;
    }

    public void Dispose()
    {
        _client.ConnectionLost -= HandleClientConnectionLost;
    }

    private static bool IsRetryRequired(Task<bool> work)
    {
        return work.IsCompleted && (!work.IsCompletedSuccessfully || !work.Result);
    }

    private void HandleClientConnectionLost(object? sender, EventArgs eventArgs)
    {
        if (sender is FriendshipCallbackHandler { SessionGeneration: long generation })
        {
            Dispatcher.UIThread.Post(() => Invalidate(generation));
        }
    }

    private void Invalidate(long generation)
    {
        if (_subscription?.Generation == generation)
        {
            _subscription = null;
        }
    }
}
