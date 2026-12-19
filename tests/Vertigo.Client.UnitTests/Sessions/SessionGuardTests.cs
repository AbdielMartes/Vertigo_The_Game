using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Services;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Sessions;

public sealed class SessionGuardTests
{
    [Fact]
    public void Invalidate_CurrentGuestWithRejectedSession_ProvidesGuestAccessMessage()
    {
        PlayerSession sessions = new(TimeProvider.System);
        UserSession guest = PlayerSessionTests.CreateSession("guest-token");
        guest.IsGuest = true;
        sessions.SetSession(guest);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Match);
        SessionGuard guard = new(sessions, navigator, new FakeTransportCleaner());

        guard.Invalidate(sessions.Generation);

        Assert.Equal("Access.GuestSessionEnded", guard.TakeInvalidationMessage());
    }

    [Fact]
    public void Invalidate_CurrentSession_RejectsIsAuthenticated()
    {
        PlayerSession sessions = new(TimeProvider.System);
        UserSession current = PlayerSessionTests.CreateSession("token-1");
        sessions.SetSession(current);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(sessions.Generation, ServiceMessageKeys.Unauthorized);

        Assert.False(sessions.IsAuthenticated);
    }

    [Fact]
    public void Invalidate_CurrentSession_MatchesCurrentPage()
    {
        PlayerSession sessions = new(TimeProvider.System);
        UserSession current = PlayerSessionTests.CreateSession("token-1");
        sessions.SetSession(current);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(sessions.Generation, ServiceMessageKeys.Unauthorized);

        Assert.Equal(NavigationPage.Access, navigator.CurrentPage);
    }

    [Fact]
    public void Invalidate_CurrentSession_MatchesDisconnectCount()
    {
        PlayerSession sessions = new(TimeProvider.System);
        UserSession current = PlayerSessionTests.CreateSession("token-1");
        sessions.SetSession(current);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(sessions.Generation, ServiceMessageKeys.Unauthorized);

        Assert.Equal(1, transport.DisconnectCount);
    }

    [Fact]
    public void Invalidate_CurrentSession_MatchesTakeInvalidationMessage()
    {
        PlayerSession sessions = new(TimeProvider.System);
        UserSession current = PlayerSessionTests.CreateSession("token-1");
        sessions.SetSession(current);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(sessions.Generation, ServiceMessageKeys.Unauthorized);

        Assert.Equal(ServiceMessageKeys.Unauthorized, guard.TakeInvalidationMessage());
    }

    [Fact]
    public void Invalidate_CurrentSession_LeavesUnsetTakeInvalidationMessage()
    {
        PlayerSession sessions = new(TimeProvider.System);
        UserSession current = PlayerSessionTests.CreateSession("token-1");
        sessions.SetSession(current);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(sessions.Generation, ServiceMessageKeys.Unauthorized);
        _ = guard.TakeInvalidationMessage();

        Assert.Null(guard.TakeInvalidationMessage());
    }

    [Fact]
    public void Invalidate_StaleResponse_PreservesCurrentPlayer()
    {
        PlayerSession sessions = new(TimeProvider.System);
        UserSession previous = PlayerSessionTests.CreateSession("token-1");
        UserSession current = PlayerSessionTests.CreateSession("token-2");
        sessions.SetSession(previous);
        long? previousGeneration = sessions.Generation;
        sessions.SetSession(current);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(previousGeneration, ServiceMessageKeys.Unauthorized);

        Assert.Equal(current.PlayerId, sessions.PlayerId);
    }

    [Fact]
    public void Invalidate_StaleResponse_StaysOnHome()
    {
        PlayerSession sessions = new(TimeProvider.System);
        UserSession previous = PlayerSessionTests.CreateSession("token-1");
        UserSession current = PlayerSessionTests.CreateSession("token-2");
        sessions.SetSession(previous);
        long? previousGeneration = sessions.Generation;
        sessions.SetSession(current);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(previousGeneration, ServiceMessageKeys.Unauthorized);

        Assert.Equal(NavigationPage.Home, navigator.CurrentPage);
    }

    [Fact]
    public void Invalidate_StaleResponse_KeepsTransportOpen()
    {
        PlayerSession sessions = new(TimeProvider.System);
        UserSession previous = PlayerSessionTests.CreateSession("token-1");
        UserSession current = PlayerSessionTests.CreateSession("token-2");
        sessions.SetSession(previous);
        long? previousGeneration = sessions.Generation;
        sessions.SetSession(current);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(previousGeneration, ServiceMessageKeys.Unauthorized);

        Assert.Equal(0, transport.DisconnectCount);
    }

    [Fact]
    public void Invalidate_StaleResponse_SuppressesInvalidationMessage()
    {
        PlayerSession sessions = new(TimeProvider.System);
        UserSession previous = PlayerSessionTests.CreateSession("token-1");
        UserSession current = PlayerSessionTests.CreateSession("token-2");
        sessions.SetSession(previous);
        long? previousGeneration = sessions.Generation;
        sessions.SetSession(current);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(previousGeneration, ServiceMessageKeys.Unauthorized);

        Assert.Null(guard.TakeInvalidationMessage());
    }

    [Fact]
    public void HasActiveSession_WithoutSession_RejectsActive()
    {
        PlayerSession sessions = new(TimeProvider.System);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        bool active = guard.HasActiveSession();

        Assert.False(active);
    }

    [Fact]
    public void HasActiveSession_WithoutSession_MatchesCurrentPageAccess()
    {
        PlayerSession sessions = new(TimeProvider.System);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        bool active = guard.HasActiveSession();

        Assert.Equal(NavigationPage.Access, navigator.CurrentPage);
    }

    [Fact]
    public void HasActiveSession_WithoutSession_MatchesDisconnectCount()
    {
        PlayerSession sessions = new(TimeProvider.System);
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        FakeTransportCleaner transport = new();
        SessionGuard guard = new(sessions, navigator, transport);

        bool active = guard.HasActiveSession();

        Assert.Equal(1, transport.DisconnectCount);
    }

    [Fact]
    public void Invalidate_WhileDisconnecting_RejectsAcceptedDuringDisconnect()
    {
        PlayerSession sessions = new(TimeProvider.System);
        sessions.SetSession(PlayerSessionTests.CreateSession("token-1"));
        long? generation = sessions.Generation;
        UserSession replacement = PlayerSessionTests.CreateSession("token-2");
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        bool? acceptedDuringDisconnect = null;
        FakeTransportCleaner transport = new()
        {
            Disconnecting = () => acceptedDuringDisconnect = sessions.TrySetSession(replacement)
        };
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(generation);
        guard.Invalidate(generation);

        Assert.False(acceptedDuringDisconnect);
    }

    [Fact]
    public void Invalidate_WhileDisconnecting_ConfirmsTrySetSession()
    {
        PlayerSession sessions = new(TimeProvider.System);
        sessions.SetSession(PlayerSessionTests.CreateSession("token-1"));
        long? generation = sessions.Generation;
        UserSession replacement = PlayerSessionTests.CreateSession("token-2");
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        bool? acceptedDuringDisconnect = null;
        FakeTransportCleaner transport = new()
        {
            Disconnecting = () => acceptedDuringDisconnect = sessions.TrySetSession(replacement)
        };
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(generation);
        guard.Invalidate(generation);

        Assert.True(sessions.TrySetSession(replacement));
    }

    [Fact]
    public void Invalidate_WhileDisconnecting_MatchesCurrentPage()
    {
        PlayerSession sessions = new(TimeProvider.System);
        sessions.SetSession(PlayerSessionTests.CreateSession("token-1"));
        long? generation = sessions.Generation;
        UserSession replacement = PlayerSessionTests.CreateSession("token-2");
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        bool? acceptedDuringDisconnect = null;
        FakeTransportCleaner transport = new()
        {
            Disconnecting = () => acceptedDuringDisconnect = sessions.TrySetSession(replacement)
        };
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(generation);
        guard.Invalidate(generation);
        _ = sessions.TrySetSession(replacement);

        Assert.Equal(NavigationPage.Access, navigator.CurrentPage);
    }

    [Fact]
    public void Invalidate_WhileDisconnecting_MatchesDisconnectCount()
    {
        PlayerSession sessions = new(TimeProvider.System);
        sessions.SetSession(PlayerSessionTests.CreateSession("token-1"));
        long? generation = sessions.Generation;
        UserSession replacement = PlayerSessionTests.CreateSession("token-2");
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        bool? acceptedDuringDisconnect = null;
        FakeTransportCleaner transport = new()
        {
            Disconnecting = () => acceptedDuringDisconnect = sessions.TrySetSession(replacement)
        };
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(generation);
        guard.Invalidate(generation);
        _ = sessions.TrySetSession(replacement);

        Assert.Equal(1, transport.DisconnectCount);
    }

    [Fact]
    public void Invalidate_WhileDisconnecting_MatchesPlayerId()
    {
        PlayerSession sessions = new(TimeProvider.System);
        sessions.SetSession(PlayerSessionTests.CreateSession("token-1"));
        long? generation = sessions.Generation;
        UserSession replacement = PlayerSessionTests.CreateSession("token-2");
        Navigator navigator = new();
        navigator.NavigateTo(NavigationPage.Home);
        bool? acceptedDuringDisconnect = null;
        FakeTransportCleaner transport = new()
        {
            Disconnecting = () => acceptedDuringDisconnect = sessions.TrySetSession(replacement)
        };
        SessionGuard guard = new(sessions, navigator, transport);

        guard.Invalidate(generation);
        guard.Invalidate(generation);
        _ = sessions.TrySetSession(replacement);

        Assert.Equal(replacement.PlayerId, sessions.PlayerId);
    }

    private sealed class FakeTransportCleaner : ISessionTransportCleaner
    {
        public int DisconnectCount { get; private set; }
        public Action? Disconnecting { get; init; }

        public void DisconnectAll()
        {
            DisconnectCount++;
            Disconnecting?.Invoke();
        }
    }
}
