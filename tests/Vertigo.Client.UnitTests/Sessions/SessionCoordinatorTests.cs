using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Sessions;

public sealed class SessionCoordinatorTests
{
    [Fact]
    public void Login_Failed_LeavesPreviousSessionUntouched()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession previous = PlayerSessionTests.CreateSession("old");
        state.SetSession(previous);
        FakeAuthClient client = new() { LoginResult = ClientResult<UserSession>.BusinessFailure(
            "INVALID_CREDENTIALS",
            "ErrorInvalidCredentials") };
        SessionCoordinator coordinator = new(client, state);

        ClientResult<UserSession> result = coordinator.Login("wrong", "wrong");

        Assert.False(result.IsSuccess);
        Assert.Equal(previous.PlayerId, state.PlayerId);
    }

    [Fact]
    public void Logout_Failed_KeepsSession()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession active = PlayerSessionTests.CreateSession("current");
        state.SetSession(active);
        FakeAuthClient client = new() { LogoutResult =
            ClientResult<bool>.TechnicalFailure(FailureKind.ServerUnreachable) };
        SessionCoordinator coordinator = new(client, state);

        ClientResult<bool> result = coordinator.Logout();

        Assert.False(result.IsSuccess);
        Assert.Equal(active.PlayerId, state.PlayerId);
    }

    [Fact]
    public async Task Logout_LateSuccess_DoesNotClearReplacementSession()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession oldSession = PlayerSessionTests.CreateSession("old");
        UserSession newSession = PlayerSessionTests.CreateSession("new");
        state.SetSession(oldSession);
        using ManualResetEventSlim started = new(false);
        using ManualResetEventSlim release = new(false);
        FakeAuthClient client = new()
        {
            OnLogout = _ =>
            {
                started.Set();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("Test synchronization timed out.");
                }
                return ClientResult<bool>.Success(true);
            }
        };
        SessionCoordinator coordinator = new(client, state);

        Task<ClientResult<bool>> pending = Task.Run(() => coordinator.Logout());
        Assert.True(started.Wait(TimeSpan.FromSeconds(5)));
        try
        {
            state.SetSession(newSession);
        }
        finally
        {
            release.Set();
        }
        ClientResult<bool> result = await pending;

        Assert.True(result.IsSuccess);
        Assert.Equal(newSession.PlayerId, state.PlayerId);
    }

    [Fact]
    public async Task Login_LateSuccess_DoesNotReplaceNewerGuestSession()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession oldSession = CreateSession("old");
        UserSession newSession = CreateSession("new");
        using ManualResetEventSlim started = new(false);
        using ManualResetEventSlim release = new(false);
        FakeAuthClient client = new()
        {
            LoginResult = ClientResult<UserSession>.Success(newSession),
            OnLogin = _ =>
            {
                started.Set();
                Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
                return ClientResult<UserSession>.Success(oldSession);
            }
        };
        SessionCoordinator coordinator = new(client, state);

        Task<ClientResult<UserSession>> pending = Task.Run(() => coordinator.Login("old", "old"));
        try
        {
            Assert.True(started.Wait(TimeSpan.FromSeconds(5)));
            Assert.True(coordinator.CreateGuestSession().IsSuccess);
        }
        finally
        {
            release.Set();
        }

        Assert.False((await pending).IsSuccess);
        Assert.Equal(newSession.PlayerId, state.PlayerId);
    }

    [Fact]
    public async Task Login_InvalidationDuringRequest_DoesNotResurrectSession()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(PlayerSessionTests.CreateSession("old"));
        long generation = state.Generation!.Value;
        TaskCompletionSource arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        FakeAuthClient client = new()
        {
            OnLogin = _ =>
            {
                arrived.SetResult();
                Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
                return ClientResult<UserSession>.Success(CreateSession("late"));
            }
        };
        SessionCoordinator coordinator = new(client, state);
        Task<ClientResult<UserSession>> pending = Task.Run(() => coordinator.Login("fixture", "test"));

        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using (state.TryBeginRetirement(generation))
        {
            Assert.False(state.IsAuthenticated);
        }
        release.Set();

        Assert.False((await pending).IsSuccess);
        Assert.False(state.IsAuthenticated);
    }

    private static UserSession CreateSession(string username)
    {
        return new UserSession
        {
            PlayerId = Guid.NewGuid(),
            Username = username,
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddMinutes(1)
        };
    }

    private sealed class FakeAuthClient : IAuthClient
    {
        public ClientResult<UserSession> LoginResult { get; set; } =
            ClientResult<UserSession>.TechnicalFailure(FailureKind.Unexpected);
        public ClientResult<bool> LogoutResult { get; set; } = ClientResult<bool>.Success(true);
        public Func<LoginCredentials, ClientResult<UserSession>>? OnLogin { get; set; }
        public Func<string, ClientResult<bool>>? OnLogout { get; set; }

        public ClientResult<UserSession> Login(LoginCredentials request)
        {
            return OnLogin?.Invoke(request) ?? LoginResult;
        }

        public ClientResult<UserSession> ResumeSession(string sessionToken)
        {
            return LoginResult;
        }

        public ClientResult<UserSession> CreateGuestSession()
        {
            return LoginResult;
        }

        public ClientResult<bool> Logout(string sessionToken)
        {
            return OnLogout?.Invoke(sessionToken) ?? LogoutResult;
        }
    }
}
