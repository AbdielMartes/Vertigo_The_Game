using Vertigo.Client.Core.Sessions;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Sessions;

public sealed class PlayerSessionTests
{
    [Fact]
    public void SetSession_ValidSession_MatchesPlayerIdPlayerId()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession response = CreateSession("token-a");

        state.SetSession(response);
        response.Token = "changed-after-login";

        Assert.Equal(response.PlayerId, state.PlayerId);
    }

    [Fact]
    public void SetSession_ValidSession_SetsFindGeneration()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession response = CreateSession("token-a");

        state.SetSession(response);
        response.Token = "changed-after-login";

        Assert.NotNull(state.FindGeneration("token-a"));
    }

    [Fact]
    public void SetSession_ValidSession_LeavesFindGenerationUnset()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession response = CreateSession("token-a");

        state.SetSession(response);
        response.Token = "changed-after-login";

        Assert.Null(state.FindGeneration(response.Token));
    }

    [Fact]
    public void SetSession_ExpiredSession_RejectsInvalidData()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession expired = CreateSession("token-a", DateTime.UtcNow.AddMinutes(-1));

        Assert.Throws<ArgumentException>(() => state.SetSession(expired));
    }

    [Fact]
    public void SetSession_ExpiredSession_LeavesSessionUnauthenticated()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession expired = CreateSession("token-a", DateTime.UtcNow.AddMinutes(-1));

        Record.Exception(() => state.SetSession(expired));

        Assert.False(state.IsAuthenticated);
    }

    [Fact]
    public void Clear_OlderGeneration_MatchesPlayerIdPlayerId()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(CreateSession("token-a"));
        long previous = TestValue.Require(state.Generation);
        UserSession next = CreateSession("token-b");
        state.SetSession(next);

        state.Clear(previous);

        Assert.Equal(next.PlayerId, state.PlayerId);
    }

    [Fact]
    public void Clear_OlderGeneration_MatchesGetTokenEmpty()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(CreateSession("token-a"));
        long previous = TestValue.Require(state.Generation);
        UserSession next = CreateSession("token-b");
        state.SetSession(next);

        state.Clear(previous);

        Assert.Equal(string.Empty, state.GetToken(previous));
    }

    [Fact]
    public void UpdateProfile_ActiveGeneration_RejectsUpdateProfile()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(CreateSession("token-a"));
        long previous = TestValue.Require(state.Generation);
        state.SetSession(CreateSession("token-b"));
        _ = TestValue.Require(state.Generation);

        Assert.False(state.UpdateProfile(previous, "Obsolete", 2));
    }

    [Fact]
    public void UpdateProfile_ActiveGeneration_ConfirmsUpdateProfile()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(CreateSession("token-a"));
        long previous = TestValue.Require(state.Generation);
        state.SetSession(CreateSession("token-b"));
        long current = TestValue.Require(state.Generation);

        _ = state.UpdateProfile(previous, "Obsolete", 2);

        Assert.True(state.UpdateProfile(current, "NewName", 6));
    }

    [Fact]
    public void UpdateProfile_ActiveGeneration_MatchesGeneration()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(CreateSession("token-a"));
        long previous = TestValue.Require(state.Generation);
        state.SetSession(CreateSession("token-b"));
        long current = TestValue.Require(state.Generation);

        _ = state.UpdateProfile(previous, "Obsolete", 2);
        _ = state.UpdateProfile(current, "NewName", 6);

        Assert.Equal(current, state.Generation);
    }

    [Fact]
    public void UpdateProfile_ActiveGeneration_MatchesUsername()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(CreateSession("token-a"));
        long previous = TestValue.Require(state.Generation);
        state.SetSession(CreateSession("token-b"));
        long current = TestValue.Require(state.Generation);

        _ = state.UpdateProfile(previous, "Obsolete", 2);
        _ = state.UpdateProfile(current, "NewName", 6);

        Assert.Equal("NewName", state.Username);
    }

    [Fact]
    public void UpdateProfile_ActiveGeneration_MatchesAvatarId()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(CreateSession("token-a"));
        long previous = TestValue.Require(state.Generation);
        state.SetSession(CreateSession("token-b"));
        long current = TestValue.Require(state.Generation);

        _ = state.UpdateProfile(previous, "Obsolete", 2);
        _ = state.UpdateProfile(current, "NewName", 6);

        Assert.Equal(6, state.AvatarId);
    }

    [Fact]
    public void UpdateProfile_ActiveGeneration_MatchesGetToken()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(CreateSession("token-a"));
        long previous = TestValue.Require(state.Generation);
        state.SetSession(CreateSession("token-b"));
        long current = TestValue.Require(state.Generation);

        _ = state.UpdateProfile(previous, "Obsolete", 2);
        _ = state.UpdateProfile(current, "NewName", 6);

        Assert.Equal("token-b", state.GetToken(current));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SetSession_SamePlayer_ChangesGeneration(bool replaceCredential)
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession response = CreateSession("token-a");
        state.SetSession(response);
        long first = TestValue.Require(state.Generation);
        if (replaceCredential)
        {
            response.Token = "token-b";
        }

        state.SetSession(response);

        Assert.NotEqual(first, state.Generation);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SetSession_SamePlayer_MatchesGetToken(bool replaceCredential)
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession response = CreateSession("token-a");
        state.SetSession(response);
        long first = TestValue.Require(state.Generation);
        if (replaceCredential)
        {
            response.Token = "token-b";
        }

        state.SetSession(response);

        Assert.Equal(string.Empty, state.GetToken(first));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SetSession_SamePlayer_MatchesGenerationGetToken(bool replaceCredential)
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession response = CreateSession("token-a");
        state.SetSession(response);
        long first = TestValue.Require(state.Generation);
        if (replaceCredential)
        {
            response.Token = "token-b";
        }

        state.SetSession(response);
        _ = state.GetToken(first);

        Assert.Equal(response.Token, state.GetToken(state.Generation));
    }

    [Fact]
    public void Clear_CurrentGeneration_RejectsIsAuthenticated()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(CreateSession("token-a"));
        long generation = TestValue.Require(state.Generation);

        state.Clear(generation);

        Assert.False(state.IsAuthenticated);
    }

    [Fact]
    public void Clear_CurrentGeneration_ConfirmsHasEnded()
    {
        PlayerSession state = new(TimeProvider.System);
        state.SetSession(CreateSession("token-a"));
        long generation = TestValue.Require(state.Generation);

        state.Clear(generation);

        Assert.True(state.HasEnded(generation));
    }

    [Fact]
    public void Expiration_WithControllableTime_LeavesUnsetGeneration()
    {
        ManualTimeProvider clock = new();
        PlayerSession state = new(clock);
        state.SetSession(CreateSession("token-a", clock.UtcNow.UtcDateTime.AddMinutes(1)));
        _ = TestValue.Require(state.Generation);

        clock.UtcNow = clock.UtcNow.AddMinutes(1);

        Assert.Null(state.Generation);
    }

    [Fact]
    public void Expiration_WithControllableTime_LeavesUnsetStateGeneration()
    {
        ManualTimeProvider clock = new();
        PlayerSession state = new(clock);
        state.SetSession(CreateSession("token-a", clock.UtcNow.UtcDateTime.AddMinutes(1)));
        _ = TestValue.Require(state.Generation);

        clock.UtcNow = clock.UtcNow.AddMinutes(1);

        Assert.Null(state.Generation);
    }

    [Fact]
    public void Expiration_WithControllableTime_ConfirmsHasEnded()
    {
        ManualTimeProvider clock = new();
        PlayerSession state = new(clock);
        state.SetSession(CreateSession("token-a", clock.UtcNow.UtcDateTime.AddMinutes(1)));
        long generation = TestValue.Require(state.Generation);

        clock.UtcNow = clock.UtcNow.AddMinutes(1);

        Assert.True(state.HasEnded(generation));
    }

    [Fact]
    public void Expiration_WithControllableTime_MatchesGetToken()
    {
        ManualTimeProvider clock = new();
        PlayerSession state = new(clock);
        state.SetSession(CreateSession("token-a", clock.UtcNow.UtcDateTime.AddMinutes(1)));
        long generation = TestValue.Require(state.Generation);

        clock.UtcNow = clock.UtcNow.AddMinutes(1);

        _ = state.HasEnded(generation);

        Assert.Equal(string.Empty, state.GetToken(generation));
    }

    [Fact]
    public void Expiration_WithControllableTime_MatchesGeneration()
    {
        ManualTimeProvider clock = new();
        PlayerSession state = new(clock);
        state.SetSession(CreateSession("token-a", clock.UtcNow.UtcDateTime.AddMinutes(1)));
        long generation = TestValue.Require(state.Generation);

        clock.UtcNow = clock.UtcNow.AddMinutes(1);

        _ = state.HasEnded(generation);
        _ = state.GetToken(generation);
        state.SetSession(CreateSession("token-b", clock.UtcNow.UtcDateTime.AddMinutes(1)));

        Assert.Equal(generation + 2, state.Generation);
    }

    [Fact]
    public void RunWithToken_AfterSameTokenReplacement_LeavesUnsetReserved()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession response = CreateSession("same-token");
        state.SetSession(response);
        long original = TestValue.Require(state.Generation);

        long? reserved = state.RunWithToken(original, token =>
        {
            state.SetSession(response);
            return state.FindGeneration(token);
        });

        Assert.Null(reserved);
    }

    [Fact]
    public void RunWithToken_AfterSameTokenReplacement_MatchesFindGeneration()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession response = CreateSession("same-token");
        state.SetSession(response);
        long original = TestValue.Require(state.Generation);

        _ = state.RunWithToken(original, token =>
        {
            state.SetSession(response);
            return state.FindGeneration(token);
        });

        Assert.Equal(state.Generation, state.FindGeneration(response.Token));
    }

    [Fact]
    public void RunWithToken_AfterSameTokenReplacement_ThrowsOperationCanceledException()
    {
        PlayerSession state = new(TimeProvider.System);
        UserSession response = CreateSession("same-token");
        state.SetSession(response);
        long original = TestValue.Require(state.Generation);

        _ = state.RunWithToken(original, token =>
        {
            state.SetSession(response);
            return state.FindGeneration(token);
        });
        _ = state.FindGeneration(response.Token);

        Assert.Throws<OperationCanceledException>(() => state.RunWithToken(original, _ => true));
    }

    internal static UserSession CreateSession(string token, DateTime? expiresAt = null)
    {
        return new UserSession
        {
            PlayerId = Guid.NewGuid(),
            Username = "test_player",
            Token = token,
            ExpiresAt = expiresAt ?? DateTime.UtcNow.AddMinutes(30),
            IsGuest = false
        };
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow()
        {
            return UtcNow;
        }
    }
}
