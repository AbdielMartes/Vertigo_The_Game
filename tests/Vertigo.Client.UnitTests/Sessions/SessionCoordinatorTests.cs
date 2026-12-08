using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Sessions;

public sealed class SessionCoordinatorTests
{
    [Fact]
    public void Login_RejectedCredentials_ReturnsFailure()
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
    }

    [Fact]
    public void Login_RejectedCredentials_PreservesPreviousPlayer()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession previous = PlayerSessionTests.CreateSession("old");
        state.SetSession(previous);
        FakeAuthClient client = new() { LoginResult = ClientResult<UserSession>.BusinessFailure(
            "INVALID_CREDENTIALS",
            "ErrorInvalidCredentials") };
        SessionCoordinator coordinator = new(client, state);

        ClientResult<UserSession> result = coordinator.Login("wrong", "wrong");

        Assert.Equal(previous.PlayerId, state.PlayerId);
    }

    [Fact]
    public void Logout_Failed_RejectsIsSuccess()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession active = PlayerSessionTests.CreateSession("current");
        state.SetSession(active);
        FakeAuthClient client = new() { LogoutResult =
            ClientResult<bool>.TechnicalFailure(FailureKind.ServerUnreachable) };
        SessionCoordinator coordinator = new(client, state);

        ClientResult<bool> result = coordinator.Logout();

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Logout_ServerUnreachable_ClearsLocalSession()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession active = PlayerSessionTests.CreateSession("current");
        state.SetSession(active);
        FakeAuthClient client = new() { LogoutResult =
            ClientResult<bool>.TechnicalFailure(FailureKind.ServerUnreachable) };
        SessionCoordinator coordinator = new(client, state);

        ClientResult<bool> result = coordinator.Logout();

        Assert.Null(state.PlayerId);
    }

    [Fact]
    public async Task Logout_LateSuccess_ConfirmsWait()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession oldSession = PlayerSessionTests.CreateSession("old");
        _ = PlayerSessionTests.CreateSession("new");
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

        var pending = Task.Run(() => coordinator.Logout());

        bool reached = started.Wait(TimeSpan.FromSeconds(5));
        release.Set();
        await pending;

        Assert.True(reached);
    }

    [Fact]
    public async Task Logout_LateSuccess_ConfirmsIsSuccess()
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
        _ = started.Wait(TimeSpan.FromSeconds(5));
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
    }

    [Fact]
    public async Task Logout_LateSuccess_MatchesPlayerId()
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
        _ = started.Wait(TimeSpan.FromSeconds(5));
        try
        {
            state.SetSession(newSession);
        }
        finally
        {
            release.Set();
        }
        _ = await pending;

        Assert.Equal(newSession.PlayerId, state.PlayerId);
    }

    [Fact]
    public async Task Login_LateSuccess_ConfirmsIsSuccess()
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
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
                return ClientResult<UserSession>.Success(oldSession);
            }
        };
        SessionCoordinator coordinator = new(client, state);

        _ = Task.Run(() => coordinator.Login("old", "old"));
        try
        {
            if (!started.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }

            Assert.True(coordinator.CreateGuestSession().IsSuccess);
        }
        finally
        {
            release.Set();
        }
    }

    [Fact]
    public async Task Login_LateSuccess_RejectsIsSuccess()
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
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
                return ClientResult<UserSession>.Success(oldSession);
            }
        };
        SessionCoordinator coordinator = new(client, state);

        Task<ClientResult<UserSession>> pending = Task.Run(() => coordinator.Login("old", "old"));
        try
        {
            if (!started.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
            _ = coordinator.CreateGuestSession().IsSuccess;
        }
        finally
        {
            release.Set();
        }

        Assert.False((await pending).IsSuccess);
    }

    [Fact]
    public async Task Login_LateSuccess_MatchesPlayerId()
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
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
                return ClientResult<UserSession>.Success(oldSession);
            }
        };
        SessionCoordinator coordinator = new(client, state);

        _ = Task.Run(() => coordinator.Login("old", "old"));
        try
        {
            if (!started.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
            _ = coordinator.CreateGuestSession().IsSuccess;
        }
        finally
        {
            release.Set();
        }

        Assert.Equal(newSession.PlayerId, state.PlayerId);
    }

    [Fact]
    public async Task Login_InvalidationDuringRequest_RejectsIsAuthenticated()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(PlayerSessionTests.CreateSession("old"));
        long generation = TestValue.Require(state.Generation);
        TaskCompletionSource arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        FakeAuthClient client = new()
        {
            OnLogin = _ =>
            {
                arrived.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
                return ClientResult<UserSession>.Success(CreateSession("late"));
            }
        };
        SessionCoordinator coordinator = new(client, state);
        _ = Task.Run(() => coordinator.Login("fixture", "test"));

        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using (state.TryBeginRetirement(generation))
        {
            Assert.False(state.IsAuthenticated);
        }
        release.Set();
    }

    [Fact]
    public async Task Login_InvalidationDuringRequest_RejectsIsSuccess()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(PlayerSessionTests.CreateSession("old"));
        long generation = TestValue.Require(state.Generation);
        TaskCompletionSource arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        FakeAuthClient client = new()
        {
            OnLogin = _ =>
            {
                arrived.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
                return ClientResult<UserSession>.Success(CreateSession("late"));
            }
        };
        SessionCoordinator coordinator = new(client, state);
        Task<ClientResult<UserSession>> pending = Task.Run(() => coordinator.Login("fixture", "test"));

        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using (state.TryBeginRetirement(generation))
        {
        }
        release.Set();

        Assert.False((await pending).IsSuccess);
    }

    [Fact]
    public async Task Login_InvalidationDuringRequest_RejectsStateIsAuthenticated()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(PlayerSessionTests.CreateSession("old"));
        long generation = TestValue.Require(state.Generation);
        TaskCompletionSource arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        FakeAuthClient client = new()
        {
            OnLogin = _ =>
            {
                arrived.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
                return ClientResult<UserSession>.Success(CreateSession("late"));
            }
        };
        SessionCoordinator coordinator = new(client, state);
        Task pending = Task.Run(() => coordinator.Login("fixture", "test"));

        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using (state.TryBeginRetirement(generation))
        {
        }
        release.Set();

        await pending;

        Assert.False(state.IsAuthenticated);
    }

    [Fact]
    public void BeginSignIn_ProvisionalChallenge_ReusesBeginSignIn()
    {
        PlayerSession state = new(TimeProvider.System);
        AccessChallenge challenge = new() { OperationId = Guid.NewGuid(), ChallengeId = Guid.NewGuid() };
        UserSession completed = CreateSession("Builder");
        FakeAuthClient remote = new()
        {
            BeginResult = ClientResult<SignInStep>.Success(new SignInStep { Challenge = challenge }),
            OnConfirm = _ => ClientResult<SignInStep>.Success(new SignInStep { Session = completed })
        };
        SessionCoordinator coordinator = new(remote, state);

        Assert.Same(challenge, coordinator.BeginSignIn(new LoginCredentials()).Value?.Challenge);
    }

    [Fact]
    public void BeginSignIn_ProvisionalChallenge_RejectsIsAuthenticated()
    {
        PlayerSession state = new(TimeProvider.System);
        AccessChallenge challenge = new() { OperationId = Guid.NewGuid(), ChallengeId = Guid.NewGuid() };
        UserSession completed = CreateSession("Builder");
        FakeAuthClient remote = new()
        {
            BeginResult = ClientResult<SignInStep>.Success(new SignInStep { Challenge = challenge }),
            OnConfirm = _ => ClientResult<SignInStep>.Success(new SignInStep { Session = completed })
        };
        SessionCoordinator coordinator = new(remote, state);

        _ = coordinator.BeginSignIn(new LoginCredentials()).Value?.Challenge;

        Assert.False(state.IsAuthenticated);
    }

    [Fact]
    public void BeginSignIn_ProvisionalChallenge_ConfirmsIsSuccess()
    {
        PlayerSession state = new(TimeProvider.System);
        AccessChallenge challenge = new() { OperationId = Guid.NewGuid(), ChallengeId = Guid.NewGuid() };
        UserSession completed = CreateSession("Builder");
        FakeAuthClient remote = new()
        {
            BeginResult = ClientResult<SignInStep>.Success(new SignInStep { Challenge = challenge }),
            OnConfirm = _ => ClientResult<SignInStep>.Success(new SignInStep { Session = completed })
        };
        SessionCoordinator coordinator = new(remote, state);

        _ = coordinator.BeginSignIn(new LoginCredentials()).Value?.Challenge;

        Assert.True(coordinator.ResendAccess(challenge.OperationId).IsSuccess);
    }

    [Fact]
    public void BeginSignIn_ProvisionalChallenge_ConfirmsCancelAccessIsSuccess()
    {
        PlayerSession state = new(TimeProvider.System);
        AccessChallenge challenge = new() { OperationId = Guid.NewGuid(), ChallengeId = Guid.NewGuid() };
        UserSession completed = CreateSession("Builder");
        FakeAuthClient remote = new()
        {
            BeginResult = ClientResult<SignInStep>.Success(new SignInStep { Challenge = challenge }),
            OnConfirm = _ => ClientResult<SignInStep>.Success(new SignInStep { Session = completed })
        };
        SessionCoordinator coordinator = new(remote, state);

        _ = coordinator.BeginSignIn(new LoginCredentials()).Value?.Challenge;
        _ = coordinator.ResendAccess(challenge.OperationId).IsSuccess;

        Assert.True(coordinator.CancelAccess(challenge.OperationId).IsSuccess);
    }

    [Fact]
    public void BeginSignIn_ProvisionalChallenge_ConfirmsConfirmSignInIsSuccess()
    {
        PlayerSession state = new(TimeProvider.System);
        AccessChallenge challenge = new() { OperationId = Guid.NewGuid(), ChallengeId = Guid.NewGuid() };
        UserSession completed = CreateSession("Builder");
        FakeAuthClient remote = new()
        {
            BeginResult = ClientResult<SignInStep>.Success(new SignInStep { Challenge = challenge }),
            OnConfirm = _ => ClientResult<SignInStep>.Success(new SignInStep { Session = completed })
        };
        SessionCoordinator coordinator = new(remote, state);

        _ = coordinator.BeginSignIn(new LoginCredentials()).Value?.Challenge;
        _ = coordinator.ResendAccess(challenge.OperationId).IsSuccess;
        _ = coordinator.CancelAccess(challenge.OperationId).IsSuccess;

        Assert.True(coordinator.ConfirmSignIn(new AccessConfirmation()).IsSuccess);
    }

    [Fact]
    public void BeginSignIn_ProvisionalChallenge_MatchesPlayerId()
    {
        PlayerSession state = new(TimeProvider.System);
        AccessChallenge challenge = new() { OperationId = Guid.NewGuid(), ChallengeId = Guid.NewGuid() };
        UserSession completed = CreateSession("Builder");
        FakeAuthClient remote = new()
        {
            BeginResult = ClientResult<SignInStep>.Success(new SignInStep { Challenge = challenge }),
            OnConfirm = _ => ClientResult<SignInStep>.Success(new SignInStep { Session = completed })
        };
        SessionCoordinator coordinator = new(remote, state);

        _ = coordinator.BeginSignIn(new LoginCredentials()).Value?.Challenge;
        _ = coordinator.ResendAccess(challenge.OperationId).IsSuccess;
        _ = coordinator.CancelAccess(challenge.OperationId).IsSuccess;
        _ = coordinator.ConfirmSignIn(new AccessConfirmation()).IsSuccess;

        Assert.Equal(completed.PlayerId, state.PlayerId);
    }

    [Fact]
    public async Task ConfirmSignIn_AfterCancellation_RejectsIsSuccess()
    {
        PlayerSession state = new(TimeProvider.System);
        TaskCompletionSource arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        UserSession late = CreateSession("Builder");
        FakeAuthClient remote = new()
        {
            OnConfirm = _ =>
            {
                arrived.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
                return ClientResult<SignInStep>.Success(new SignInStep { Session = late });
            }
        };
        SessionCoordinator coordinator = new(remote, state);
        Task<ClientResult<SignInStep>> pending = Task.Run(() => coordinator.ConfirmSignIn(new AccessConfirmation()));
        try
        {
            await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
            coordinator.InvalidatePendingAccess();
        }
        finally
        {
            release.Set();
        }

        Assert.False((await pending).IsSuccess);
    }

    [Fact]
    public async Task ConfirmSignIn_AfterCancellation_RejectsIsAuthenticated()
    {
        PlayerSession state = new(TimeProvider.System);
        TaskCompletionSource arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        UserSession late = CreateSession("Builder");
        FakeAuthClient remote = new()
        {
            OnConfirm = _ =>
            {
                arrived.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
                return ClientResult<SignInStep>.Success(new SignInStep { Session = late });
            }
        };
        SessionCoordinator coordinator = new(remote, state);
        Task pending = Task.Run(() => coordinator.ConfirmSignIn(new AccessConfirmation()));
        try
        {
            await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
            coordinator.InvalidatePendingAccess();
        }
        finally
        {
            release.Set();
        }

        await pending;

        Assert.False(state.IsAuthenticated);
    }

    [Fact]
    public async Task ConfirmSignIn_AfterCancellation_MatchesDiscarded()
    {
        PlayerSession state = new(TimeProvider.System);
        TaskCompletionSource arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        UserSession late = CreateSession("Builder");
        FakeAuthClient remote = new()
        {
            OnConfirm = _ =>
            {
                arrived.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
                return ClientResult<SignInStep>.Success(new SignInStep { Session = late });
            }
        };
        SessionCoordinator coordinator = new(remote, state);
        Task pending = Task.Run(() => coordinator.ConfirmSignIn(new AccessConfirmation()));
        try
        {
            await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
            coordinator.InvalidatePendingAccess();
        }
        finally
        {
            release.Set();
        }

        await pending;

        Assert.Equal(late.Token, remote.Discarded);
    }

    [Fact]
    public void BeginSignIn_UnverifiedDestination_MatchesFailure()
    {
        PlayerSession state = new(TimeProvider.System);
        FakeAuthClient remote = new();
        SessionCoordinator coordinator = new(remote, state,
            new Vertigo.Client.Networking.Transport.ActiveServerConnection(state));

        Assert.Equal(FailureKind.ConfigurationFailure, coordinator.BeginSignIn(new LoginCredentials()).Failure);
    }

    [Fact]
    public void BeginSignIn_UnverifiedDestination_RejectsIsAuthenticated()
    {
        PlayerSession state = new(TimeProvider.System);
        FakeAuthClient remote = new();
        SessionCoordinator coordinator = new(remote, state,
            new Vertigo.Client.Networking.Transport.ActiveServerConnection(state));

        _ = coordinator.BeginSignIn(new LoginCredentials()).Failure;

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
        public ClientResult<SignInStep> BeginResult { get; init; } =
            ClientResult<SignInStep>.TechnicalFailure(FailureKind.Unexpected);
        public Func<AccessConfirmation, ClientResult<SignInStep>>? OnConfirm { get; init; }
        public string? Discarded { get; private set; }

        public ClientResult<SignInStep> BeginSignIn(LoginCredentials request)
        {
            return BeginResult;
        }
        public ClientResult<SignInStep> ConfirmSignIn(AccessConfirmation request)
        {
            return TestValue.Require(OnConfirm)(request);
        }
        public ClientResult<AccessChallenge> ResendAccess(Guid operationId)
        {
            return ClientResult<AccessChallenge>.Success(new());
        }
        public ClientResult<bool> CancelAccess(Guid operationId)
        {
            return ClientResult<bool>.Success(true);
        }
        public ClientResult<bool> DiscardSession(string sessionToken)
        {
            Discarded = sessionToken;
            return ClientResult<bool>.Success(true);
        }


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
