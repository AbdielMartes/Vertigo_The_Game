using CoreWCF;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Tests.Lobbies;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class FriendshipCallbackFailureTests
{
    [Fact]
    public async Task Notify_FaultyCallback_RejectsIsOnline()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        IFriendshipNotifier notifier = server.Services.GetRequiredService<IFriendshipNotifier>();
        Guid interruptedPlayer = Guid.NewGuid();
        Guid otherPlayer = Guid.NewGuid();
        Callback interrupted = new() { HasFailure = true };
        Callback healthy = new();
        notifier.Subscribe(interruptedPlayer, interrupted, "interrupted-test-session");
        notifier.Subscribe(otherPlayer, healthy, "healthy-test-session");

        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(otherPlayer, "ABCDEF");

        Assert.False(notifier.IsOnline(interruptedPlayer));
    }

    [Fact]
    public async Task Notify_FaultyCallback_ConfirmsIsOnline()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        IFriendshipNotifier notifier = server.Services.GetRequiredService<IFriendshipNotifier>();
        Guid interruptedPlayer = Guid.NewGuid();
        Guid otherPlayer = Guid.NewGuid();
        Callback interrupted = new() { HasFailure = true };
        Callback healthy = new();
        notifier.Subscribe(interruptedPlayer, interrupted, "interrupted-test-session");
        notifier.Subscribe(otherPlayer, healthy, "healthy-test-session");

        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(otherPlayer, "ABCDEF");

        _ = notifier.IsOnline(interruptedPlayer);

        Assert.True(notifier.IsOnline(otherPlayer));
    }

    [Fact]
    public async Task Notify_FaultyCallback_MatchesCalls()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        IFriendshipNotifier notifier = server.Services.GetRequiredService<IFriendshipNotifier>();
        Guid interruptedPlayer = Guid.NewGuid();
        Guid otherPlayer = Guid.NewGuid();
        Callback interrupted = new() { HasFailure = true };
        Callback healthy = new();
        notifier.Subscribe(interruptedPlayer, interrupted, "interrupted-test-session");
        notifier.Subscribe(otherPlayer, healthy, "healthy-test-session");

        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(otherPlayer, "ABCDEF");

        _ = notifier.IsOnline(interruptedPlayer);
        _ = notifier.IsOnline(otherPlayer);

        Assert.Equal(1, interrupted.Calls);
    }

    [Fact]
    public async Task Notify_FaultyCallback_MatchesHealthyCalls()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        IFriendshipNotifier notifier = server.Services.GetRequiredService<IFriendshipNotifier>();
        Guid interruptedPlayer = Guid.NewGuid();
        Guid otherPlayer = Guid.NewGuid();
        Callback interrupted = new() { HasFailure = true };
        Callback healthy = new();
        notifier.Subscribe(interruptedPlayer, interrupted, "interrupted-test-session");
        notifier.Subscribe(otherPlayer, healthy, "healthy-test-session");

        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(otherPlayer, "ABCDEF");

        _ = notifier.IsOnline(interruptedPlayer);
        _ = notifier.IsOnline(otherPlayer);

        Assert.Equal(1, healthy.Calls);
    }

    [Fact]
    public async Task Notify_FaultyCallback_HasOneMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        IFriendshipNotifier notifier = server.Services.GetRequiredService<IFriendshipNotifier>();
        Guid interruptedPlayer = Guid.NewGuid();
        Guid otherPlayer = Guid.NewGuid();
        Callback interrupted = new() { HasFailure = true };
        Callback healthy = new();
        notifier.Subscribe(interruptedPlayer, interrupted, "interrupted-test-session");
        notifier.Subscribe(otherPlayer, healthy, "healthy-test-session");

        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(otherPlayer, "ABCDEF");

        _ = notifier.IsOnline(interruptedPlayer);
        _ = notifier.IsOnline(otherPlayer);
        string diagnostic = Assert.Single(server.Log.Messages(2203));
    }

    [Fact]
    public async Task Notify_FaultyCallback_ExcludesFictitiousSecret()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        IFriendshipNotifier notifier = server.Services.GetRequiredService<IFriendshipNotifier>();
        Guid interruptedPlayer = Guid.NewGuid();
        Guid otherPlayer = Guid.NewGuid();
        Callback interrupted = new() { HasFailure = true };
        Callback healthy = new();
        notifier.Subscribe(interruptedPlayer, interrupted, "interrupted-test-session");
        notifier.Subscribe(otherPlayer, healthy, "healthy-test-session");

        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(interruptedPlayer, "ABCDEF");
        notifier.NotifyLobbyInvitationWithdrawn(otherPlayer, "ABCDEF");

        _ = notifier.IsOnline(interruptedPlayer);
        _ = notifier.IsOnline(otherPlayer);
        string diagnostic = server.Log.Messages(2203).First();

        Assert.DoesNotContain(Callback.FictitiousSecret, diagnostic, StringComparison.Ordinal);
    }

    private sealed class Callback : IFriendshipCallback
    {
        internal const string FictitiousSecret = "FAKE_CALLBACK_PAYLOAD_624";

        internal bool HasFailure { get; init; }
        internal int Calls { get; private set; }

        public void Notify(FriendshipNotification notification)
        {
            Calls++;
            if (HasFailure)
            {
                throw new CommunicationException(FictitiousSecret);
            }
        }
    }
}
