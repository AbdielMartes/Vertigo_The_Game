using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.UI.Utilities.Audio;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed class SocialNotificationSubscription : IDisposable
{
    private static readonly TimeSpan DuplicateSoundWindow = TimeSpan.FromSeconds(5);
    private readonly PlayerSession _session;
    private readonly IFriendshipNotificationClient _client;
    private readonly Dictionary<(AudioCue Cue, Guid Sender, string Lobby), long> _recentSounds = new();
    private (long Generation, Task<bool> Work)? _subscription;
    private long? _soundGeneration;

    internal Action<AudioCue>? PlaySound { get; init; }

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
        _client.FriendRequestReceived += HandleFriendSound;
        _client.LobbyInvitationReceived += HandleLobbySound;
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
        _client.FriendRequestReceived -= HandleFriendSound;
        _client.LobbyInvitationReceived -= HandleLobbySound;
    }

    private static bool IsRetryRequired(Task<bool> work)
    {
        return work.IsCompleted && (!work.IsCompletedSuccessfully || !work.Result);
    }

    private void HandleFriendSound(object? sender, FriendshipInvitationEntry request)
    {
        QueueSound(sender, (AudioCue.FriendRequest, request.SenderId, string.Empty));
    }

    private void HandleLobbySound(object? sender, LobbyInvitationEntry invitation)
    {
        QueueSound(sender, (AudioCue.LobbyInvitation, invitation.SenderId, invitation.LobbyCode));
    }

    private void QueueSound(object? sender, (AudioCue Cue, Guid Sender, string Lobby) key)
    {
        if (PlaySound is not null && sender is FriendshipCallbackHandler { SessionGeneration: long generation })
        {
            Dispatcher.UIThread.Post(() => PlayCurrentSound(key, generation));
        }
    }

    private void PlayCurrentSound((AudioCue Cue, Guid Sender, string Lobby) key, long generation)
    {
        if (_session.RegisteredGeneration != generation)
        {
            return;
        }

        if (_soundGeneration != generation)
        {
            _soundGeneration = generation;
            _recentSounds.Clear();
        }

        long now = Stopwatch.GetTimestamp();
        foreach (var previous in _recentSounds.Where(item =>
                     Stopwatch.GetElapsedTime(item.Value, now) >= DuplicateSoundWindow).ToArray())
        {
            _recentSounds.Remove(previous.Key);
        }

        if (_recentSounds.TryAdd(key, now))
        {
            PlaySound?.Invoke(key.Cue);
        }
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
