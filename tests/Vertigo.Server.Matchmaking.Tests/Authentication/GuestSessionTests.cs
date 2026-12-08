using CoreWCF;
using Microsoft.Extensions.Logging.Abstractions;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Security.Interfaces;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Dependencies;
using Vertigo.Server.PlayerManagement.Authentication.Services;

namespace Vertigo.Server.Matchmaking.Tests.Authentication;

public sealed class GuestSessionTests
{
    [Fact]
    public void Constructor_NullClock_ThrowsArgumentNullException()
    {
        FakeTokenGenerator tokens = new();

        ArgumentNullException ex = Assert.Throws<ArgumentNullException>(
            () => new GuestSessionRegistry(tokens, null!));
    }

    [Fact]
    public void Constructor_NullClock_MatchesParamName()
    {
        FakeTokenGenerator tokens = new();

        ArgumentNullException ex = (ArgumentNullException)(Record.Exception(() =>
            new GuestSessionRegistry(tokens, null!)))!;

        Assert.Equal("timeProvider", ex.ParamName);
    }

    [Fact]
    public void Find_AtExactExpiration_ReturnsFind()
    {
        ControlledTimeProvider clock = new(new DateTimeOffset(2026, 11, 16, 12, 0, 0, TimeSpan.Zero));
        FakeTokenGenerator tokens = new();
        GuestSessionRegistry registry = new(tokens, clock);
        string hash = tokens.HashSessionToken(registry.Create().Token);

        Assert.NotNull(registry.Find(hash));
    }

    [Fact]
    public void Find_AtExactExpiration_LeavesUnsetFind()
    {
        ControlledTimeProvider clock = new(new DateTimeOffset(2026, 11, 16, 12, 0, 0, TimeSpan.Zero));
        FakeTokenGenerator tokens = new();
        GuestSessionRegistry registry = new(tokens, clock);
        string hash = tokens.HashSessionToken(registry.Create().Token);

        clock.Advance(TimeSpan.FromHours(12));

        Assert.Null(registry.Find(hash));
    }

    [Fact]
    public void Revoke_RegisteredGuestToken_RevokesToken()
    {
        ControlledTimeProvider clock = new(DateTimeOffset.UtcNow);
        FakeTokenGenerator tokens = new();
        GuestSessionRegistry registry = new(tokens, clock);
        string hash = tokens.HashSessionToken(registry.Create().Token);

        Assert.True(registry.Revoke(hash));
    }

    [Fact]
    public void Revoke_RegisteredGuestToken_RemovesSession()
    {
        ControlledTimeProvider clock = new(DateTimeOffset.UtcNow);
        FakeTokenGenerator tokens = new();
        GuestSessionRegistry registry = new(tokens, clock);
        string hash = tokens.HashSessionToken(registry.Create().Token);

        registry.Revoke(hash);

        Assert.Null(registry.Find(hash));
    }

    [Fact]
    public void RequireRegistered_GuestSession_ThrowsServiceFault()
    {
        ControlledTimeProvider clock = new(DateTimeOffset.UtcNow);
        FakeTokenGenerator tokens = new();
        GuestSessionRegistry registry = new(tokens, clock);
        string raw = registry.Create().Token;
        SessionIdentityResolverDependencies dependencies = new(new FakeSessionTokenRepository(), tokens, registry);
        SessionIdentityResolver resolver = new(dependencies, NullLogger<SessionIdentityResolver>.Instance);

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => resolver.RequireRegistered(raw));
    }

    [Fact]
    public void RequireRegistered_GuestSession_MatchesErrorCode()
    {
        ControlledTimeProvider clock = new(DateTimeOffset.UtcNow);
        FakeTokenGenerator tokens = new();
        GuestSessionRegistry registry = new(tokens, clock);
        string raw = registry.Create().Token;
        SessionIdentityResolverDependencies dependencies = new(new FakeSessionTokenRepository(), tokens, registry);
        SessionIdentityResolver resolver = new(dependencies, NullLogger<SessionIdentityResolver>.Instance);

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            resolver.RequireRegistered(raw)))!;

        Assert.Equal(ServiceErrorCodes.Unauthorized, fault.Detail.ErrorCode);
    }

    [Fact]
    public void Require_RevokedGuestSession_ThrowsServiceFault()
    {
        ControlledTimeProvider clock = new(DateTimeOffset.UtcNow);
        FakeTokenGenerator tokens = new();
        GuestSessionRegistry registry = new(tokens, clock);
        string raw = registry.Create().Token;
        registry.Revoke(tokens.HashSessionToken(raw));
        SessionIdentityResolverDependencies dependencies = new(new FakeSessionTokenRepository(), tokens, registry);
        SessionIdentityResolver resolver = new(dependencies, NullLogger<SessionIdentityResolver>.Instance);

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => resolver.Require(raw));
    }

    [Fact]
    public void Require_RevokedGuestSession_MatchesErrorCode()
    {
        ControlledTimeProvider clock = new(DateTimeOffset.UtcNow);
        FakeTokenGenerator tokens = new();
        GuestSessionRegistry registry = new(tokens, clock);
        string raw = registry.Create().Token;
        registry.Revoke(tokens.HashSessionToken(raw));
        SessionIdentityResolverDependencies dependencies = new(new FakeSessionTokenRepository(), tokens, registry);
        SessionIdentityResolver resolver = new(dependencies, NullLogger<SessionIdentityResolver>.Instance);

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            resolver.Require(raw)))!;

        Assert.Equal(ServiceErrorCodes.Unauthorized, fault.Detail.ErrorCode);
    }

    [Fact]
    public void Require_MalformedToken_ThrowsServiceFault()
    {
        FakeTokenGenerator tokens = new();
        FakeSessionTokenRepository repository = new();
        GuestSessionRegistry guests = new(tokens, TimeProvider.System);
        SessionIdentityResolverDependencies dependencies = new(repository, tokens, guests);
        SessionIdentityResolver resolver = new(dependencies, NullLogger<SessionIdentityResolver>.Instance);

        FaultException<ServiceFault> failure = Assert.Throws<FaultException<ServiceFault>>(
            () => resolver.Require("invalid-test-token"));
    }

    [Fact]
    public void Require_MalformedToken_MatchesErrorCode()
    {
        FakeTokenGenerator tokens = new();
        FakeSessionTokenRepository repository = new();
        GuestSessionRegistry guests = new(tokens, TimeProvider.System);
        SessionIdentityResolverDependencies dependencies = new(repository, tokens, guests);
        SessionIdentityResolver resolver = new(dependencies, NullLogger<SessionIdentityResolver>.Instance);

        FaultException<ServiceFault> failure = (FaultException<ServiceFault>)(Record.Exception(() =>
            resolver.Require("invalid-test-token")))!;

        Assert.Equal(ServiceErrorCodes.Unauthorized, failure.Detail.ErrorCode);
    }

    [Fact]
    public void Require_MalformedToken_MatchesHashCalls()
    {
        FakeTokenGenerator tokens = new();
        FakeSessionTokenRepository repository = new();
        GuestSessionRegistry guests = new(tokens, TimeProvider.System);
        SessionIdentityResolverDependencies dependencies = new(repository, tokens, guests);
        SessionIdentityResolver resolver = new(dependencies, NullLogger<SessionIdentityResolver>.Instance);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => resolver.Require("invalid-test-token")))!;

        Assert.Equal(0, tokens.HashCalls);
    }

    [Fact]
    public void Require_MalformedToken_MatchesReads()
    {
        FakeTokenGenerator tokens = new();
        FakeSessionTokenRepository repository = new();
        GuestSessionRegistry guests = new(tokens, TimeProvider.System);
        SessionIdentityResolverDependencies dependencies = new(repository, tokens, guests);
        SessionIdentityResolver resolver = new(dependencies, NullLogger<SessionIdentityResolver>.Instance);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => resolver.Require("invalid-test-token")))!;

        Assert.Equal(0, repository.Reads);
    }

    private sealed class ControlledTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public ControlledTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return _utcNow;
        }

        public void Advance(TimeSpan amount)
        {
            _utcNow += amount;
        }
    }

    private sealed class FakeTokenGenerator : ITokenGenerator
    {
        public int HashCalls { get; private set; }

        public string GenerateSessionToken()
        {
            return new string('A', 64);
        }

        public string GenerateVerificationCode()
        {
            return "123456";
        }

        public string HashSessionToken(string sessionToken)
        {
            HashCalls++;
            return sessionToken;
        }
    }

    private sealed class FakeSessionTokenRepository : ISessionTokenRepository
    {
        public int Reads { get; private set; }

        public bool CreateSessionToken(SessionToken token)
        {
            return false;
        }

        public SessionToken? GetActiveSessionToken(string tokenHash)
        {
            Reads++;
            return null;
        }

        public bool RevokeSessionToken(string tokenHash)
        {
            return false;
        }

        public int RevokePlayerSessions(Guid playerId)
        {
            return 0;
        }
    }
}
