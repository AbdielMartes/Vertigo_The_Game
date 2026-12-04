using System.Globalization;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Social;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Social;

public sealed class HomeNotificationsTests
{
    [Fact]
    public async Task RefreshAsync_PendingAcrossPages_CountsDistinctItemsAndReusesSubscription()
    {
        using Fixture fixture = new();
        fixture.SignIn();
        FriendshipInvitationEntry request = Request("Builder");
        fixture.Services.Friends = cursor => cursor is null
            ? Page<FriendshipInvitationEntry, PlayerDirectoryCursor>([request], new PlayerDirectoryCursor())
            : Page<FriendshipInvitationEntry, PlayerDirectoryCursor>([request, Request("Engineer")]);
        fixture.Services.Invitations = _ => Page<LobbyInvitationEntry, LobbyInvitationCursor>(
            [new LobbyInvitationEntry { LobbyCode = "ABC234", SenderUsername = "Builder",
                SenderId = request.SenderId, CurrentPlayers = 1, MaxPlayers = 3 }]);

        await fixture.Model.ActivateAsync();
        await fixture.Model.RefreshAsync();

        Assert.Equal(3, fixture.Model.Count);
        Assert.Equal(1, fixture.Services.Subscriptions);
        Assert.Single(fixture.Model.Items, item => item.IsInvitation && item.LobbyCode == "ABC234");
    }

    [Fact]
    public async Task RefreshAsync_FailedOrEmptyQuery_ClearsPreviousCountAndShowsDistinctStatus()
    {
        using Fixture fixture = new();
        fixture.SignIn();
        fixture.Services.Friends = _ => Page<FriendshipInvitationEntry, PlayerDirectoryCursor>([Request("Builder")]);
        await fixture.Model.ActivateAsync();
        Assert.True(fixture.Model.HasItems);

        fixture.Services.Friends = _ => ClientResult<DirectoryPage<FriendshipInvitationEntry, PlayerDirectoryCursor>>
            .TechnicalFailure(FailureKind.ServerUnreachable);
        await fixture.Model.RefreshAsync();
        string failed = fixture.Model.StatusText;
        Assert.Equal(0, fixture.Model.Count);

        fixture.Services.Friends = _ => Page<FriendshipInvitationEntry, PlayerDirectoryCursor>([]);
        await fixture.Model.RefreshAsync();

        Assert.Empty(fixture.Model.Items);
        Assert.Equal("You have no pending notifications.", fixture.Model.StatusText);
        Assert.Equal("Could not load notifications.", failed);
    }

    [Fact]
    public async Task RefreshAsync_RepeatedInvalidationsDuringLoad_ReReadsOnce()
    {
        using Fixture fixture = new();
        fixture.SignIn();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int reads = 0;
        fixture.Services.Friends = _ =>
        {
            if (Interlocked.Increment(ref reads) == 1)
            {
                entered.SetResult();
                Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
            }

            return Page<FriendshipInvitationEntry, PlayerDirectoryCursor>([Request("Builder")]);
        };
        Task work = fixture.Model.ActivateAsync();
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await fixture.Model.RefreshAsync();
            await fixture.Model.RefreshAsync();
        }
        finally
        {
            release.Set();
        }

        await work.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(2, reads);
        Assert.Equal(1, fixture.Model.Count);
    }

    [Fact]
    public async Task ActivateAsync_DifferentGeneration_IgnoresLateResponseFromEarlierAccount()
    {
        using Fixture fixture = new();
        fixture.SignIn();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Services.Friends = _ =>
        {
            entered.TrySetResult();
            Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
            return Page<FriendshipInvitationEntry, PlayerDirectoryCursor>([Request("OldAccount")]);
        };

        Task first = fixture.Model.ActivateAsync();
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.Model.Deactivate();
            fixture.SignIn();
            fixture.Services.Friends = _ => Page<FriendshipInvitationEntry, PlayerDirectoryCursor>([]);
            await fixture.Model.ActivateAsync();
        }
        finally
        {
            release.Set();
        }

        await first.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Empty(fixture.Model.Items);
        Assert.Equal(2, fixture.Services.Subscriptions);
        Assert.Equal("You have no pending notifications.", fixture.Model.StatusText);
    }

    [Fact]
    public async Task ActivateAsync_Guest_MatchesSubscriptions()
    {
        using Fixture fixture = new();
        fixture.SignIn(guest: true);

        await fixture.Model.ActivateAsync();

        Assert.Equal(0, fixture.Services.Subscriptions);
    }

    [Fact]
    public async Task ActivateAsync_Guest_MatchesFriendReads()
    {
        using Fixture fixture = new();
        fixture.SignIn(guest: true);

        await fixture.Model.ActivateAsync();

        Assert.Equal(0, fixture.Services.FriendReads);
    }

    [Fact]
    public async Task ActivateAsync_Guest_LeavesItemsEmpty()
    {
        using Fixture fixture = new();
        fixture.SignIn(guest: true);

        await fixture.Model.ActivateAsync();

        Assert.Empty(fixture.Model.Items);
    }

    private static FriendshipInvitationEntry Request(string name)
    {
        return new() { SenderId = Guid.NewGuid(), SenderUsername = name };
    }

    private static ClientResult<DirectoryPage<TItem, TCursor>> Page<TItem, TCursor>(
        List<TItem> items, TCursor? cursor = null) where TCursor : class
    {
        return ClientResult<DirectoryPage<TItem, TCursor>>.Success(new() { Items = items, NextCursor = cursor });
    }

    private sealed class Fixture : IDisposable
    {
        private readonly PlayerSession _session = new(TimeProvider.System);
        private readonly SocialNotificationSubscription _subscription;

        internal Fixture()
        {
            TextLocalizer text = new(() => CultureInfo.GetCultureInfo("en"));
            ClientErrorText errors = new(text);
            Guard guard = new(_session);
            SocialNavigationContext context = new(_session, new UiNavigationContext(new Navigator(), new UiServices(
                errors, text, guard)));
            _subscription = new(_session, Services);
            PendingSocialNotifications pending = new(Services, Services, new SocialOperation(_session, guard, errors));
            Model = new HomeNotificationsViewModel(_subscription, pending, context);
        }

        internal ServicesStub Services { get; } = new();
        internal HomeNotificationsViewModel Model { get; }

        internal void SignIn(bool guest = false)
        {
            _session.SetSession(new UserSession
            {
                PlayerId = Guid.NewGuid(), Username = "Viewer", Token = Guid.NewGuid().ToString(),
                ExpiresAt = DateTime.UtcNow.AddMinutes(10), IsGuest = guest
            });
        }

        public void Dispose()
        {
            Model.Dispose();
            _subscription.Dispose();
        }
    }

    private sealed class Guard(PlayerSession session) : ISessionGuard
    {
        public bool HasActiveSession()
        {
            return session.IsAuthenticated;
        }
        public bool IsCurrent(long generation)
        {
            return session.IsCurrent(generation);
        }
        public string? TakeInvalidationMessage()
        {
            return null;
        }
        public void Invalidate(long? generation = null, string? messageKey = null)
        {
            throw new InvalidOperationException("The fixture is not expected to invalidate a session.");
        }
    }

    private sealed class ServicesStub : IFriendshipClient, ILobbyInvitationClient, IFriendshipNotificationClient
    {
        internal int Subscriptions { get; private set; }
        internal int FriendReads { get; private set; }
        internal Func<PlayerDirectoryCursor?, ClientResult<DirectoryPage<FriendshipInvitationEntry,
            PlayerDirectoryCursor>>> Friends { get; set; } =
            _ => Page<FriendshipInvitationEntry, PlayerDirectoryCursor>([]);
        internal Func<LobbyInvitationCursor?, ClientResult<DirectoryPage<LobbyInvitationEntry,
            LobbyInvitationCursor>>> Invitations { get; set; } =
            _ => Page<LobbyInvitationEntry, LobbyInvitationCursor>([]);

        public event EventHandler<FriendshipInvitationEntry>? FriendRequestReceived { add { } remove { } }
        public event EventHandler<FriendEntry>? FriendshipEstablished { add { } remove { } }
        public event EventHandler<LobbyInvitationEntry>? LobbyInvitationReceived { add { } remove { } }
        public event EventHandler<string>? LobbyInvitationWithdrawn { add { } remove { } }
        public event EventHandler? ConnectionLost { add { } remove { } }

        public bool Subscribe(string sessionToken)
        {
            Subscriptions++;
            return true;
        }

        public ClientResult<DirectoryPage<FriendshipInvitationEntry, PlayerDirectoryCursor>>
            GetPendingFriendRequestsPage(DirectoryPageRequest<PlayerDirectoryCursor> request, string sessionToken)
        {
            FriendReads++;
            return Friends(request.Cursor);
        }

        public ClientResult<DirectoryPage<LobbyInvitationEntry, LobbyInvitationCursor>> GetPendingLobbyInvitationsPage(
            DirectoryPageRequest<LobbyInvitationCursor> request, string sessionToken)
        {
            return Invitations(request.Cursor);
        }

        public ClientResult<List<FriendEntry>> GetFriends(string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<List<PlayerSearchEntry>> SearchPlayers(string searchTerm, string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<PlayerRelation> SendFriendRequest(Guid targetPlayerId, string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<List<FriendshipInvitationEntry>> GetPendingFriendRequests(string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<bool> RespondToFriendship(Guid senderPlayerId, bool accept, string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<bool> RemoveFriendship(Guid otherPlayerId, string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>> GetFriendsPage(
            DirectoryPageRequest<PlayerDirectoryCursor> request, string sessionToken)
        {
            throw new NotSupportedException();
        }

        public ClientResult<List<FriendEntry>> GetInvitableFriends(string lobbyCode, string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<List<Guid>> SendLobbyInvitations(string lobbyCode, List<Guid> targetIds,
            string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<List<LobbyInvitationEntry>> GetPendingLobbyInvitations(string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<bool> DeclineLobbyInvitation(string lobbyCode, string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>> GetInvitableFriendsPage(
            DirectoryPageRequest<PlayerDirectoryCursor> request, string lobbyCode, string sessionToken)
        {
            throw new NotSupportedException();
        }

        public void Disconnect()
        {
            throw new NotSupportedException();
        }
        public void Unsubscribe()
        {
            throw new NotSupportedException();
        }
        public void Dispose()
        {
            throw new NotSupportedException();
        }
    }
}
