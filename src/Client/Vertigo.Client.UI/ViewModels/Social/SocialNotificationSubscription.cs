using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Interfaces;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed class SocialNotificationSubscription : IDisposable
{
    private readonly PlayerSession _session;
    private readonly IFriendshipNotificationClient _client;
    private (long Generation, Task<bool> Work)? _subscription;

    public SocialNotificationSubscription(PlayerSession session, IFriendshipNotificationClient client)
    {
        _session = session;
        _client = client;
        _client.ConnectionLost += OnConnectionLost;
    }

    internal Task<bool> EnsureAsync(long generation)
    {
        if (_subscription is not { } current || current.Generation != generation || ShouldRetry(current.Work))
        {
            _subscription = (generation, Task.Run(() => _session.RunWithToken(generation, _client.Subscribe)));
        }

        return _subscription.Value.Work;
    }

    private static bool ShouldRetry(Task<bool> work)
    {
        return work.IsCompleted && (!work.IsCompletedSuccessfully || !work.Result);
    }

    private void OnConnectionLost(object? sender, EventArgs args)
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

    public void Dispose()
    {
        _client.ConnectionLost -= OnConnectionLost;
    }
}
