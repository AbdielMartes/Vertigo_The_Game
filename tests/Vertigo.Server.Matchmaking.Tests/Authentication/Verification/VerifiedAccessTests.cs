using System.Net;
using System.Security.Cryptography;
using CoreWCF;
using Microsoft.EntityFrameworkCore;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.CrossCutting.Security.Implementations;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Implementations;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.Matchmaking.Tests.Email.Fakes;
using Vertigo.Server.Matchmaking.Tests.Email.Verification;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.PlayerManagement.Authentication.Services;
using Vertigo.Server.PlayerManagement.Authentication.Verification;
using Vertigo.Server.PlayerManagement.Verification;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Authentication.Verification;

public sealed class VerifiedAccessTests
{
    private static readonly IPAddress Source = IPAddress.Loopback;
    private static readonly TimeSpan CheckDeadline = TimeSpan.FromSeconds(15);

    [SqlServerFact]
    public void Register_PendingChallenge_LeavesEmptyPlayers()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        _ = service.BeginRegistration(input, Source);

        Assert.Empty(database.Players);
    }

    [SqlServerFact]
    public void Register_PendingChallenge_ExcludesEmail()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(input, Source);

        Assert.DoesNotContain(input.Email, challenge.MaskedEmail, StringComparison.Ordinal);
    }

    [SqlServerFact]
    public void Register_PendingChallenge_RejectsPasswordHash()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        _ = service.BeginRegistration(input, Source);

        Assert.False(database.PendingAccess.AsNoTracking().First().PasswordHash == input.Password);
    }

    [SqlServerFact]
    public void Register_PendingChallenge_HasOneAsNoTracking()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        _ = service.BeginRegistration(input, Source);

        Assert.Single(database.PendingAccess.AsNoTracking());
    }

    [SqlServerFact]
    public void Register_PendingChallenge_MatchesConfirmRegistration()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(input, Source);

        AccessConfirmation proof = fixture.Proof(challenge);

        Assert.Equal("AccessVerification.InvalidCode", ReadFaultCode(() =>
            service.ConfirmRegistration(new AccessConfirmation
        {
            OperationId = proof.OperationId, ChallengeId = proof.ChallengeId, Code = "invalid"
        })));
    }

    [SqlServerFact]
    public void Register_PendingChallenge_ConfirmsConfirmRegistration()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(input, Source);

        AccessConfirmation proof = fixture.Proof(challenge);
        _ = ReadFaultCode(() => service.ConfirmRegistration(new AccessConfirmation
        {
            OperationId = proof.OperationId, ChallengeId = proof.ChallengeId, Code = "invalid"
        }));

        Assert.True(service.ConfirmRegistration(proof));
    }

    [SqlServerFact]
    public void Register_PendingChallenge_ConfirmsIsEmailVerified()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(input, Source);

        AccessConfirmation proof = fixture.Proof(challenge);
        _ = ReadFaultCode(() => service.ConfirmRegistration(new AccessConfirmation
        {
            OperationId = proof.OperationId, ChallengeId = proof.ChallengeId, Code = "invalid"
        }));
        _ = service.ConfirmRegistration(proof);

        Assert.True(database.Players.AsNoTracking().First().IsEmailVerified);
    }

    [SqlServerFact]
    public void Register_PendingChallenge_HasOnePlayersAsNoTracking()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(input, Source);

        AccessConfirmation proof = fixture.Proof(challenge);
        _ = ReadFaultCode(() => service.ConfirmRegistration(new AccessConfirmation
        {
            OperationId = proof.OperationId, ChallengeId = proof.ChallengeId, Code = "invalid"
        }));
        _ = service.ConfirmRegistration(proof);

        Assert.Single(database.Players.AsNoTracking());
    }

    [SqlServerFact]
    public void Register_PendingChallenge_LeavesEmptySessionTokens()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(input, Source);

        AccessConfirmation proof = fixture.Proof(challenge);
        _ = ReadFaultCode(() => service.ConfirmRegistration(new AccessConfirmation
        {
            OperationId = proof.OperationId, ChallengeId = proof.ChallengeId, Code = "invalid"
        }));
        _ = service.ConfirmRegistration(proof);

        Assert.Empty(database.SessionTokens);
    }

    [SqlServerFact]
    public void Register_PendingChallenge_LeavesEmptyPendingAccess()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(input, Source);

        AccessConfirmation proof = fixture.Proof(challenge);
        _ = ReadFaultCode(() => service.ConfirmRegistration(new AccessConfirmation
        {
            OperationId = proof.OperationId, ChallengeId = proof.ChallengeId, Code = "invalid"
        }));
        _ = service.ConfirmRegistration(proof);

        Assert.Empty(database.PendingAccess);
    }

    [SqlServerFact]
    public void Register_PendingChallenge_MatchesReadFaultCodeConfirmRegistration()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(input, Source);

        AccessConfirmation proof = fixture.Proof(challenge);
        _ = ReadFaultCode(() => service.ConfirmRegistration(new AccessConfirmation
        {
            OperationId = proof.OperationId, ChallengeId = proof.ChallengeId, Code = "invalid"
        }));
        _ = service.ConfirmRegistration(proof);

        Assert.Equal("AccessVerification.InvalidContext", ReadFaultCode(() => service.ConfirmRegistration(proof)));
    }

    [SqlServerFact]
    public void Register_CancelAndExpiry_ConfirmsCancel()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = Registration();
        AccessChallenge first = service.BeginRegistration(input, Source);
        _ = fixture.Proof(first);

        Assert.True(service.Cancel(first.OperationId));
    }

    [SqlServerFact]
    public void Register_CancelAndExpiry_MatchesConfirmRegistration()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = Registration();
        AccessChallenge first = service.BeginRegistration(input, Source);
        AccessConfirmation proof = fixture.Proof(first);
        _ = service.Cancel(first.OperationId);

        Assert.Equal("AccessVerification.InvalidContext", ReadFaultCode(() => service.ConfirmRegistration(proof)));
    }

    [SqlServerFact]
    public void Register_CancelAndExpiry_MatchesBeginRegistration()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = Registration();
        AccessChallenge first = service.BeginRegistration(input, Source);
        AccessConfirmation proof = fixture.Proof(first);
        _ = service.Cancel(first.OperationId);
        _ = ReadFaultCode(() => service.ConfirmRegistration(proof));

        Assert.Equal("AccessVerification.TooSoon", ReadFaultCode(() => service.BeginRegistration(input, Source)));
    }

    [SqlServerFact]
    public void Register_CancelAndExpiry_MatchesProofConfirmRegistration()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = Registration();
        AccessChallenge first = service.BeginRegistration(input, Source);
        AccessConfirmation proof = fixture.Proof(first);
        _ = service.Cancel(first.OperationId);
        _ = ReadFaultCode(() => service.ConfirmRegistration(proof));
        _ = ReadFaultCode(() => service.BeginRegistration(input, Source));

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        AccessChallenge second = service.BeginRegistration(input, Source);
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal("AccessVerification.Expired", ReadFaultCode(() =>
            service.ConfirmRegistration(fixture.Proof(second))));
    }

    [SqlServerFact]
    public void Register_CancelAndExpiry_MatchesOperationIdConfirmRegistration()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = Registration();
        AccessChallenge first = service.BeginRegistration(input, Source);
        AccessConfirmation proof = fixture.Proof(first);
        _ = service.Cancel(first.OperationId);
        _ = ReadFaultCode(() => service.ConfirmRegistration(proof));
        _ = ReadFaultCode(() => service.BeginRegistration(input, Source));

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        AccessChallenge second = service.BeginRegistration(input, Source);
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        _ = ReadFaultCode(() => service.ConfirmRegistration(fixture.Proof(second)));
        _ = service.Resend(second.OperationId, Source);

        Assert.Equal("AccessVerification.Revoked", ReadFaultCode(() => service.ConfirmRegistration(
            new AccessConfirmation { OperationId = second.OperationId, ChallengeId = second.ChallengeId,
                Code = "invalid" })));
    }

    [SqlServerFact]
    public void Register_CancelAndExpiry_MatchesReadFaultCodeConfirmRegistration()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = Registration();
        AccessChallenge first = service.BeginRegistration(input, Source);
        AccessConfirmation proof = fixture.Proof(first);
        _ = service.Cancel(first.OperationId);
        _ = ReadFaultCode(() => service.ConfirmRegistration(proof));
        _ = ReadFaultCode(() => service.BeginRegistration(input, Source));

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        AccessChallenge second = service.BeginRegistration(input, Source);
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        _ = ReadFaultCode(() => service.ConfirmRegistration(fixture.Proof(second)));
        AccessChallenge retry = service.Resend(second.OperationId, Source);
        _ = ReadFaultCode(() => service.ConfirmRegistration(
            new AccessConfirmation { OperationId = second.OperationId, ChallengeId = second.ChallengeId,
                Code = "invalid" }));
        fixture.Clock.Advance(TimeSpan.FromMinutes(30));

        Assert.Equal("AccessVerification.InvalidContext", ReadFaultCode(() =>
            service.ConfirmRegistration(fixture.Proof(retry))));
    }

    [SqlServerFact]
    public void Register_CancelAndExpiry_LeavesEmptyPlayers()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = Registration();
        AccessChallenge first = service.BeginRegistration(input, Source);
        AccessConfirmation proof = fixture.Proof(first);
        _ = service.Cancel(first.OperationId);
        _ = ReadFaultCode(() => service.ConfirmRegistration(proof));
        _ = ReadFaultCode(() => service.BeginRegistration(input, Source));

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        AccessChallenge second = service.BeginRegistration(input, Source);
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        _ = ReadFaultCode(() => service.ConfirmRegistration(fixture.Proof(second)));
        AccessChallenge retry = service.Resend(second.OperationId, Source);
        _ = ReadFaultCode(() => service.ConfirmRegistration(
            new AccessConfirmation { OperationId = second.OperationId, ChallengeId = second.ChallengeId,
                Code = "invalid" }));
        fixture.Clock.Advance(TimeSpan.FromMinutes(30));
        _ = ReadFaultCode(() => service.ConfirmRegistration(fixture.Proof(retry)));

        Assert.Empty(database.Players);
    }

    [SqlServerFact]
    public void Register_CancelAndExpiry_LeavesEmptyPendingAccess()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = Registration();
        AccessChallenge first = service.BeginRegistration(input, Source);
        AccessConfirmation proof = fixture.Proof(first);
        _ = service.Cancel(first.OperationId);
        _ = ReadFaultCode(() => service.ConfirmRegistration(proof));
        _ = ReadFaultCode(() => service.BeginRegistration(input, Source));

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        AccessChallenge second = service.BeginRegistration(input, Source);
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        _ = ReadFaultCode(() => service.ConfirmRegistration(fixture.Proof(second)));
        AccessChallenge retry = service.Resend(second.OperationId, Source);
        _ = ReadFaultCode(() => service.ConfirmRegistration(
            new AccessConfirmation { OperationId = second.OperationId, ChallengeId = second.ChallengeId,
                Code = "invalid" }));
        fixture.Clock.Advance(TimeSpan.FromMinutes(30));
        _ = ReadFaultCode(() => service.ConfirmRegistration(fixture.Proof(retry)));
        fixture.Records.PurgeExpired();

        Assert.Empty(database.PendingAccess);
    }

    [SqlServerFact]
    public void Register_WhenUsernameOrEmailIsTakenDuringVerification_MatchesConfirmRegistration()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration first = Registration();
        AccessChallenge username = service.BeginRegistration(first, Source);
        fixture.Seed(first, email: Registration().Email);

        Assert.Equal(ServiceErrorCodes.UsernameAlreadyRegistered, ReadFaultCode(() =>
            service.ConfirmRegistration(fixture.Proof(
            username))));
    }

    [SqlServerFact]
    public void Register_WhenUsernameOrEmailIsTakenDuringVerification_MatchesProofConfirmRegistration()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration first = Registration();
        AccessChallenge username = service.BeginRegistration(first, Source);
        fixture.Seed(first, email: Registration().Email);
        _ = ReadFaultCode(() => service.ConfirmRegistration(fixture.Proof(
            username)));

        AccountRegistration second = Registration();
        AccessChallenge email = service.BeginRegistration(second, Source);
        fixture.Seed(Registration(), email: second.Email);

        Assert.Equal(ServiceErrorCodes.EmailAlreadyRegistered, ReadFaultCode(() =>
            service.ConfirmRegistration(fixture.Proof(email))));
    }

    [SqlServerFact]
    public void Register_WhenUsernameOrEmailIsTakenDuringVerification_MatchesPlayers()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration first = Registration();
        AccessChallenge username = service.BeginRegistration(first, Source);
        fixture.Seed(first, email: Registration().Email);
        _ = ReadFaultCode(() => service.ConfirmRegistration(fixture.Proof(
            username)));

        AccountRegistration second = Registration();
        AccessChallenge email = service.BeginRegistration(second, Source);
        fixture.Seed(Registration(), email: second.Email);
        _ = ReadFaultCode(() => service.ConfirmRegistration(fixture.Proof(email)));

        Assert.Equal(2, database.Players.Count());
    }

    [SqlServerFact]
    public void Register_WhenUsernameOrEmailIsTakenDuringVerification_LeavesEmptySessionTokens()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration first = Registration();
        AccessChallenge username = service.BeginRegistration(first, Source);
        fixture.Seed(first, email: Registration().Email);
        _ = ReadFaultCode(() => service.ConfirmRegistration(fixture.Proof(
            username)));

        AccountRegistration second = Registration();
        AccessChallenge email = service.BeginRegistration(second, Source);
        fixture.Seed(Registration(), email: second.Email);
        _ = ReadFaultCode(() => service.ConfirmRegistration(fixture.Proof(email)));

        Assert.Empty(database.SessionTokens);
    }

    [SqlServerFact]
    public async Task Register_IndependentChallengesWithSameIdentity_CreatesOneAccount()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration registration = Registration();
        AccessConfirmation first = fixture.Proof(service.BeginRegistration(registration, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        AccessConfirmation second = fixture.Proof(service.BeginRegistration(registration, Source));
        int next = 0;

        _ = await Race(fixture, access =>
            access.ConfirmRegistration(Interlocked.Increment(ref next) == 1 ? first : second));
        int accounts = await database.Players.CountAsync(player => player.Username == registration.Username);

        Assert.Equal(1, accounts);
    }

    [SqlServerFact]
    public async Task Register_ParallelConfirmations_HasOneOutcomes()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccessChallenge challenge = fixture.Service(database).BeginRegistration(Registration(), Source);
        AccessConfirmation proof = fixture.Proof(challenge);
        string[] outcomes = await Race(fixture, access => access.ConfirmRegistration(proof));

        Assert.Single(outcomes, result => result == "ok");
    }

    [SqlServerFact]
    public async Task Register_ParallelConfirmations_HasOneOutcomesOutcomes()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccessChallenge challenge = fixture.Service(database).BeginRegistration(Registration(), Source);
        AccessConfirmation proof = fixture.Proof(challenge);
        string[] outcomes = await Race(fixture, access => access.ConfirmRegistration(proof));

        Assert.Single(outcomes, result =>
            result is "AccessVerification.InvalidContext" or "AccessVerification.Consumed");
    }

    [SqlServerFact]
    public async Task Register_ParallelConfirmations_HasOnePlayers()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccessChallenge challenge = fixture.Service(database).BeginRegistration(Registration(), Source);
        AccessConfirmation proof = fixture.Proof(challenge);
        _ = await Race(fixture, access => access.ConfirmRegistration(proof));

        Assert.Single(database.Players);
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_MatchesBeginSignIn()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        Assert.Equal(ServiceErrorCodes.InvalidCredentials, ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source)));
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_LeavesEmptyMessages()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        _ = ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));

        Assert.Empty(fixture.Mail.Messages);
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_ReturnsChallenge()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        _ = ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));
        SignInStep begin = service.BeginSignIn(Login(input), Source);
        AccessChallenge challenge = Assert.IsType<AccessChallenge>(begin.Challenge);
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_LeavesUnsetSession()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        _ = ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));
        SignInStep begin = service.BeginSignIn(Login(input), Source);

        Assert.Null(begin.Session);
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_LeavesEmptySessionTokens()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        _ = ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));
        _ = service.BeginSignIn(Login(input), Source);

        Assert.Empty(database.SessionTokens);
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_LeavesUnsetGetActiveSessionToken()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        _ = ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));
        SignInStep begin = service.BeginSignIn(Login(input), Source);
        AccessChallenge challenge = ((AccessChallenge)begin.Challenge!);

        Assert.Null(new SessionTokenRepository(database).GetActiveSessionToken(challenge.OperationId.ToString("N")));
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_MatchesPlayerId()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        Guid playerId = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        _ = ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));
        SignInStep begin = service.BeginSignIn(Login(input), Source);
        AccessChallenge challenge = ((AccessChallenge)begin.Challenge!);
        _ = new SessionTokenRepository(database).GetActiveSessionToken(challenge.OperationId.ToString("N"));

        SignInStep result = service.ConfirmSignIn(fixture.Proof(challenge));

        Assert.Equal(playerId, ((UserSession)result.Session!).PlayerId);
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_ReturnsSession()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        _ = ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));
        SignInStep begin = service.BeginSignIn(Login(input), Source);
        AccessChallenge challenge = ((AccessChallenge)begin.Challenge!);
        _ = new SessionTokenRepository(database).GetActiveSessionToken(challenge.OperationId.ToString("N"));

        SignInStep result = service.ConfirmSignIn(fixture.Proof(challenge));

        Assert.IsType<UserSession>(result.Session);
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_LeavesUnsetDeviceCredential()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        _ = ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));
        SignInStep begin = service.BeginSignIn(Login(input), Source);
        AccessChallenge challenge = ((AccessChallenge)begin.Challenge!);
        _ = new SessionTokenRepository(database).GetActiveSessionToken(challenge.OperationId.ToString("N"));

        SignInStep result = service.ConfirmSignIn(fixture.Proof(challenge));

        Assert.Null(result.DeviceCredential);
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_ConfirmsIsEmailVerified()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        _ = ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));
        SignInStep begin = service.BeginSignIn(Login(input), Source);
        AccessChallenge challenge = ((AccessChallenge)begin.Challenge!);
        _ = new SessionTokenRepository(database).GetActiveSessionToken(challenge.OperationId.ToString("N"));

        _ = service.ConfirmSignIn(fixture.Proof(challenge));

        Assert.True(database.Players.AsNoTracking().Single().IsEmailVerified);
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_LeavesEmptyTrustedDevices()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        _ = ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));
        SignInStep begin = service.BeginSignIn(Login(input), Source);
        AccessChallenge challenge = ((AccessChallenge)begin.Challenge!);
        _ = new SessionTokenRepository(database).GetActiveSessionToken(challenge.OperationId.ToString("N"));

        _ = service.ConfirmSignIn(fixture.Proof(challenge));
        _ = database.Players.AsNoTracking().Single().IsEmailVerified;

        Assert.Empty(database.TrustedDevices);
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_HasOneSessionTokens()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        _ = ReadFaultCode(() => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));
        SignInStep begin = service.BeginSignIn(Login(input), Source);
        AccessChallenge challenge = ((AccessChallenge)begin.Challenge!);
        _ = new SessionTokenRepository(database).GetActiveSessionToken(challenge.OperationId.ToString("N"));

        _ = service.ConfirmSignIn(fixture.Proof(challenge));
        _ = database.Players.AsNoTracking().Single().IsEmailVerified;

        Assert.Single(database.SessionTokens);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_ReturnsChallenge()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = Assert.IsType<AccessChallenge>(service.BeginSignIn(Login(first), Source).Challenge);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_ReturnsDeviceCredential()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = ((AccessChallenge)service.BeginSignIn(Login(first), Source).Challenge!);
        SignInStep confirmed = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        string secret = Assert.IsType<string>(confirmed.DeviceCredential);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_RejectsCredentialKey()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = ((AccessChallenge)service.BeginSignIn(Login(first), Source).Challenge!);
        SignInStep confirmed = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        string secret = ((string)confirmed.DeviceCredential!);
        var trust = database.TrustedDevices.AsNoTracking().Single();

        Assert.False(secret == trust.CredentialKey);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_MatchesExpiresAtUtc()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = ((AccessChallenge)service.BeginSignIn(Login(first), Source).Challenge!);
        _ = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        var trust = database.TrustedDevices.AsNoTracking().Single();

        Assert.Equal(fixture.Clock.GetUtcNow().AddDays(7), trust.ExpiresAtUtc);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_ReturnsSession()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = ((AccessChallenge)service.BeginSignIn(Login(first), Source).Challenge!);
        SignInStep confirmed = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        string secret = ((string)confirmed.DeviceCredential!);
        var trust = database.TrustedDevices.AsNoTracking().Single();
        _ = fixture.Clock.GetUtcNow().AddDays(7);
        LoginCredentials remembered = Login(first, secret);

        Assert.NotNull(service.BeginSignIn(remembered, Source).Session);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_ReturnsBeginSignInChallenge()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = ((AccessChallenge)service.BeginSignIn(Login(first), Source).Challenge!);
        SignInStep confirmed = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        string secret = ((string)confirmed.DeviceCredential!);
        var trust = database.TrustedDevices.AsNoTracking().Single();
        _ = fixture.Clock.GetUtcNow().AddDays(7);
        LoginCredentials remembered = Login(first, secret);
        _ = service.BeginSignIn(remembered, Source).Session;

        Assert.NotNull(service.BeginSignIn(Login(second, secret), Source).Challenge);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_ReturnsOtherServerChallenge()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = ((AccessChallenge)service.BeginSignIn(Login(first), Source).Challenge!);
        SignInStep confirmed = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        string secret = ((string)confirmed.DeviceCredential!);
        var trust = database.TrustedDevices.AsNoTracking().Single();
        _ = fixture.Clock.GetUtcNow().AddDays(7);
        LoginCredentials remembered = Login(first, secret);
        _ = service.BeginSignIn(remembered, Source).Session;
        _ = service.BeginSignIn(Login(second, secret), Source).Challenge;

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        VerifiedAccessService otherServer = fixture.Service(database, new EmailVerificationCode(RandomNumberGenerator
            .GetBytes(32)));

        Assert.NotNull(otherServer.BeginSignIn(remembered, Source).Challenge);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_ReturnsBeginSignInSession()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = ((AccessChallenge)service.BeginSignIn(Login(first), Source).Challenge!);
        SignInStep confirmed = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        string secret = ((string)confirmed.DeviceCredential!);
        var trust = database.TrustedDevices.AsNoTracking().Single();
        _ = fixture.Clock.GetUtcNow().AddDays(7);
        LoginCredentials remembered = Login(first, secret);
        _ = service.BeginSignIn(remembered, Source).Session;
        _ = service.BeginSignIn(Login(second, secret), Source).Challenge;

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        VerifiedAccessService otherServer = fixture.Service(database, new EmailVerificationCode(RandomNumberGenerator
            .GetBytes(32)));
        _ = otherServer.BeginSignIn(remembered, Source).Challenge;
        fixture.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(1));

        Assert.NotNull(service.BeginSignIn(remembered, Source).Session);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_MatchesSingleExpiresAtUtc()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = ((AccessChallenge)service.BeginSignIn(Login(first), Source).Challenge!);
        SignInStep confirmed = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        string secret = ((string)confirmed.DeviceCredential!);
        var trust = database.TrustedDevices.AsNoTracking().Single();
        _ = fixture.Clock.GetUtcNow().AddDays(7);
        LoginCredentials remembered = Login(first, secret);
        _ = service.BeginSignIn(remembered, Source).Session;
        _ = service.BeginSignIn(Login(second, secret), Source).Challenge;

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        VerifiedAccessService otherServer = fixture.Service(database, new EmailVerificationCode(RandomNumberGenerator
            .GetBytes(32)));
        _ = otherServer.BeginSignIn(remembered, Source).Challenge;
        fixture.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(1));
        _ = service.BeginSignIn(remembered, Source).Session;

        Assert.Equal(trust.ExpiresAtUtc, database.TrustedDevices.AsNoTracking().Single().ExpiresAtUtc);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_ReturnsServiceChallenge()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = ((AccessChallenge)service.BeginSignIn(Login(first), Source).Challenge!);
        SignInStep confirmed = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        string secret = ((string)confirmed.DeviceCredential!);
        var trust = database.TrustedDevices.AsNoTracking().Single();
        _ = fixture.Clock.GetUtcNow().AddDays(7);
        LoginCredentials remembered = Login(first, secret);
        _ = service.BeginSignIn(remembered, Source).Session;
        _ = service.BeginSignIn(Login(second, secret), Source).Challenge;

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        VerifiedAccessService otherServer = fixture.Service(database, new EmailVerificationCode(RandomNumberGenerator
            .GetBytes(32)));
        _ = otherServer.BeginSignIn(remembered, Source).Challenge;
        fixture.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(1));
        _ = service.BeginSignIn(remembered, Source).Session;
        _ = database.TrustedDevices.AsNoTracking().Single().ExpiresAtUtc;

        fixture.Clock.Advance(TimeSpan.FromTicks(1));

        Assert.NotNull(service.BeginSignIn(remembered, Source).Challenge);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_MatchesTrustedDevices()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = ((AccessChallenge)service.BeginSignIn(Login(first), Source).Challenge!);
        SignInStep confirmed = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        string secret = ((string)confirmed.DeviceCredential!);
        var trust = database.TrustedDevices.AsNoTracking().Single();
        _ = fixture.Clock.GetUtcNow().AddDays(7);
        LoginCredentials remembered = Login(first, secret);
        _ = service.BeginSignIn(remembered, Source).Session;
        _ = service.BeginSignIn(Login(second, secret), Source).Challenge;

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        VerifiedAccessService otherServer = fixture.Service(database, new EmailVerificationCode(RandomNumberGenerator
            .GetBytes(32)));
        _ = otherServer.BeginSignIn(remembered, Source).Challenge;
        fixture.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(1));
        _ = service.BeginSignIn(remembered, Source).Session;
        _ = database.TrustedDevices.AsNoTracking().Single().ExpiresAtUtc;

        fixture.Clock.Advance(TimeSpan.FromTicks(1));
        _ = service.BeginSignIn(remembered, Source).Challenge;

        Assert.Equal(1, database.TrustedDevices.Count());
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_LeavesEmptyTrustedDevices()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = ((AccessChallenge)service.BeginSignIn(Login(first), Source).Challenge!);
        SignInStep confirmed = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        string secret = ((string)confirmed.DeviceCredential!);
        var trust = database.TrustedDevices.AsNoTracking().Single();
        _ = fixture.Clock.GetUtcNow().AddDays(7);
        LoginCredentials remembered = Login(first, secret);
        _ = service.BeginSignIn(remembered, Source).Session;
        _ = service.BeginSignIn(Login(second, secret), Source).Challenge;

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        VerifiedAccessService otherServer = fixture.Service(database, new EmailVerificationCode(RandomNumberGenerator
            .GetBytes(32)));
        _ = otherServer.BeginSignIn(remembered, Source).Challenge;
        fixture.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(1));
        _ = service.BeginSignIn(remembered, Source).Session;
        _ = database.TrustedDevices.AsNoTracking().Single().ExpiresAtUtc;

        fixture.Clock.Advance(TimeSpan.FromTicks(1));
        _ = service.BeginSignIn(remembered, Source).Challenge;
        fixture.Records.PurgeExpired();

        Assert.Empty(database.TrustedDevices);
    }

    [SqlServerFact]
    public async Task SignIn_ParallelConfirmations_ReturnsChallenge()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        SignInStep start = fixture.Service(database).BeginSignIn(Login(input), Source);
        AccessConfirmation proof = fixture.Proof(Assert.IsType<AccessChallenge>(start.Challenge), trust: true);
    }

    [SqlServerFact]
    public async Task SignIn_ParallelConfirmations_HasOneOutcomes()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        SignInStep start = fixture.Service(database).BeginSignIn(Login(input), Source);
        AccessConfirmation proof = fixture.Proof(((AccessChallenge)start.Challenge!), trust: true);

        string[] outcomes = await Race(fixture, access => access.ConfirmSignIn(proof));

        Assert.Single(outcomes, result => result == "ok");
    }

    [SqlServerFact]
    public async Task SignIn_ParallelConfirmations_HasOneOutcomesOutcomes()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        SignInStep start = fixture.Service(database).BeginSignIn(Login(input), Source);
        AccessConfirmation proof = fixture.Proof(((AccessChallenge)start.Challenge!), trust: true);

        string[] outcomes = await Race(fixture, access => access.ConfirmSignIn(proof));

        Assert.Single(outcomes, result =>
            result is "AccessVerification.InvalidContext" or "AccessVerification.Consumed");
    }

    [SqlServerFact]
    public async Task SignIn_ParallelConfirmations_HasOneSessionTokens()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        SignInStep start = fixture.Service(database).BeginSignIn(Login(input), Source);
        AccessConfirmation proof = fixture.Proof(((AccessChallenge)start.Challenge!), trust: true);

        _ = await Race(fixture, access => access.ConfirmSignIn(proof));

        Assert.Single(database.SessionTokens);
    }

    [SqlServerFact]
    public async Task SignIn_ParallelConfirmations_HasOneTrustedDevices()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        SignInStep start = fixture.Service(database).BeginSignIn(Login(input), Source);
        AccessConfirmation proof = fixture.Proof(((AccessChallenge)start.Challenge!), trust: true);

        _ = await Race(fixture, access => access.ConfirmSignIn(proof));

        Assert.Single(database.TrustedDevices);
    }

    [SqlServerFact]
    public void SignIn_ChangedPassword_ReturnsDeviceCredential()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        _ = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        SignInStep first = service.BeginSignIn(Login(input), Source);
        string trust = Assert.IsType<string>(service.ConfirmSignIn(fixture.Proof(TestValue.Require(first.Challenge),
            trust: true)).DeviceCredential);
    }

    [SqlServerFact]
    public void SignIn_ChangedPassword_ConfirmsUpdatePasswordAndRevokeSessions()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        Guid playerId = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        SignInStep first = service.BeginSignIn(Login(input), Source);
        string trust = ((string)service.ConfirmSignIn(fixture.Proof(TestValue.Require(first.Challenge),
            trust: true)).DeviceCredential!);
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        SignInStep second = service.BeginSignIn(Login(input), Source);
        _ = fixture.Proof(TestValue.Require(second.Challenge));

        string newPassword = StrongPassword();
        string salt = fixture.Hasher.GenerateSalt();

        Assert.True(new PlayerRepository(database).UpdatePasswordAndRevokeSessions(playerId,
            fixture.Hasher.HashPassword(newPassword, salt), salt));
    }

    [SqlServerFact]
    public void SignIn_ChangedPassword_LeavesEmptyTrustedDevices()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        Guid playerId = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        SignInStep first = service.BeginSignIn(Login(input), Source);
        string trust = ((string)service.ConfirmSignIn(fixture.Proof(TestValue.Require(first.Challenge),
            trust: true)).DeviceCredential!);
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        SignInStep second = service.BeginSignIn(Login(input), Source);
        _ = fixture.Proof(TestValue.Require(second.Challenge));

        string newPassword = StrongPassword();
        string salt = fixture.Hasher.GenerateSalt();
        _ = new PlayerRepository(database).UpdatePasswordAndRevokeSessions(playerId,
            fixture.Hasher.HashPassword(newPassword, salt), salt);

        Assert.Empty(database.TrustedDevices);
    }

    [SqlServerFact]
    public void SignIn_ChangedPassword_ConfirmsIsRevoked()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        Guid playerId = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        SignInStep first = service.BeginSignIn(Login(input), Source);
        string trust = ((string)service.ConfirmSignIn(fixture.Proof(TestValue.Require(first.Challenge),
            trust: true)).DeviceCredential!);
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        SignInStep second = service.BeginSignIn(Login(input), Source);
        _ = fixture.Proof(TestValue.Require(second.Challenge));

        string newPassword = StrongPassword();
        string salt = fixture.Hasher.GenerateSalt();
        _ = new PlayerRepository(database).UpdatePasswordAndRevokeSessions(playerId,
            fixture.Hasher.HashPassword(newPassword, salt), salt);

        Assert.True(database.SessionTokens.AsNoTracking().Single().IsRevoked);
    }

    [SqlServerFact]
    public void SignIn_ChangedPassword_MatchesConfirmSignIn()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        Guid playerId = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        SignInStep first = service.BeginSignIn(Login(input), Source);
        string trust = ((string)service.ConfirmSignIn(fixture.Proof(TestValue.Require(first.Challenge),
            trust: true)).DeviceCredential!);
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        SignInStep second = service.BeginSignIn(Login(input), Source);
        AccessConfirmation stale = fixture.Proof(TestValue.Require(second.Challenge));

        string newPassword = StrongPassword();
        string salt = fixture.Hasher.GenerateSalt();
        _ = new PlayerRepository(database).UpdatePasswordAndRevokeSessions(playerId,
            fixture.Hasher.HashPassword(newPassword, salt), salt);
        _ = database.SessionTokens.AsNoTracking().Single().IsRevoked;

        Assert.Equal("AccessVerification.InvalidContext", ReadFaultCode(() => service.ConfirmSignIn(stale)));
    }

    [SqlServerFact]
    public void SignIn_ChangedPassword_MatchesBeginSignIn()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        Guid playerId = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        SignInStep first = service.BeginSignIn(Login(input), Source);
        string trust = ((string)service.ConfirmSignIn(fixture.Proof(TestValue.Require(first.Challenge),
            trust: true)).DeviceCredential!);
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        SignInStep second = service.BeginSignIn(Login(input), Source);
        AccessConfirmation stale = fixture.Proof(TestValue.Require(second.Challenge));

        string newPassword = StrongPassword();
        string salt = fixture.Hasher.GenerateSalt();
        _ = new PlayerRepository(database).UpdatePasswordAndRevokeSessions(playerId,
            fixture.Hasher.HashPassword(newPassword, salt), salt);
        _ = database.SessionTokens.AsNoTracking().Single().IsRevoked;
        _ = ReadFaultCode(() => service.ConfirmSignIn(stale));

        Assert.Equal(ServiceErrorCodes.InvalidCredentials, ReadFaultCode(() =>
            service.BeginSignIn(Login(input, trust), Source)));
    }

    [SqlServerFact]
    public void SignIn_ChangedPassword_ReturnsChallenge()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        Guid playerId = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        SignInStep first = service.BeginSignIn(Login(input), Source);
        string trust = ((string)service.ConfirmSignIn(fixture.Proof(TestValue.Require(first.Challenge),
            trust: true)).DeviceCredential!);
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        SignInStep second = service.BeginSignIn(Login(input), Source);
        AccessConfirmation stale = fixture.Proof(TestValue.Require(second.Challenge));

        string newPassword = StrongPassword();
        string salt = fixture.Hasher.GenerateSalt();
        _ = new PlayerRepository(database).UpdatePasswordAndRevokeSessions(playerId,
            fixture.Hasher.HashPassword(newPassword, salt), salt);
        _ = database.SessionTokens.AsNoTracking().Single().IsRevoked;
        _ = ReadFaultCode(() => service.ConfirmSignIn(stale));
        _ = ReadFaultCode(() => service.BeginSignIn(Login(input, trust), Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));

        Assert.NotNull(service.BeginSignIn(new LoginCredentials
        {
            Username = input.Username, Password = newPassword, DeviceCredential = trust
        }, Source).Challenge);
    }

    [SqlServerFact]
    public void Register_DatabaseFailure_MatchesConfirmRegistration()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(Registration(), Source);
        AccessConfirmation proof = fixture.Proof(challenge);
        fixture.Execute("""
            CREATE TRIGGER dbo.RejectRegistration ON dbo.Players INSTEAD OF INSERT AS
                THROW 51242, 'Controlled registration failure.', 1;
            """);

        Assert.Equal("AccessVerification.StorageUnavailable", ReadFaultCode(() => service.ConfirmRegistration(proof)));
    }

    [SqlServerFact]
    public void Register_DatabaseFailure_LeavesEmptyPlayers()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(Registration(), Source);
        AccessConfirmation proof = fixture.Proof(challenge);
        fixture.Execute("""
            CREATE TRIGGER dbo.RejectRegistration ON dbo.Players INSTEAD OF INSERT AS
                THROW 51242, 'Controlled registration failure.', 1;
            """);

        _ = ReadFaultCode(() => service.ConfirmRegistration(proof));

        Assert.Empty(database.Players);
    }

    [SqlServerFact]
    public void Register_DatabaseFailure_MatchesState()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(Registration(), Source);
        AccessConfirmation proof = fixture.Proof(challenge);
        fixture.Execute("""
            CREATE TRIGGER dbo.RejectRegistration ON dbo.Players INSTEAD OF INSERT AS
                THROW 51242, 'Controlled registration failure.', 1;
            """);

        _ = ReadFaultCode(() => service.ConfirmRegistration(proof));

        Assert.Equal(EmailVerificationState.Active,
            database.EmailVerificationChallenges.AsNoTracking().Single().State);
    }

    [SqlServerFact]
    public void Register_DatabaseFailure_ConfirmsConfirmRegistration()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(Registration(), Source);
        AccessConfirmation proof = fixture.Proof(challenge);
        fixture.Execute("""
            CREATE TRIGGER dbo.RejectRegistration ON dbo.Players INSTEAD OF INSERT AS
                THROW 51242, 'Controlled registration failure.', 1;
            """);

        _ = ReadFaultCode(() => service.ConfirmRegistration(proof));
        _ = database.EmailVerificationChallenges.AsNoTracking().Single().State;
        fixture.Execute("DROP TRIGGER dbo.RejectRegistration;");

        Assert.True(service.ConfirmRegistration(proof));
    }

    [SqlServerFact]
    public void Register_MailDeliveryRejected_MatchesBeginRegistration()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database, sender: new FakeEmailSender
        {
            Failure = new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535)
        });

        Assert.Equal("AccessVerification.DeliveryFailed", ReadFaultCode(() =>
            service.BeginRegistration(Registration(), Source)));
    }

    [SqlServerFact]
    public void Register_MailDeliveryRejected_LeavesEmptyPlayers()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database, sender: new FakeEmailSender
        {
            Failure = new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535)
        });

        _ = ReadFaultCode(() => service.BeginRegistration(Registration(), Source));

        Assert.Empty(database.Players);
    }

    [SqlServerFact]
    public void Register_MailDeliveryRejected_MatchesState()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database, sender: new FakeEmailSender
        {
            Failure = new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535)
        });

        _ = ReadFaultCode(() => service.BeginRegistration(Registration(), Source));

        Assert.Equal(EmailVerificationState.Revoked, database.EmailVerificationChallenges.AsNoTracking().Single(
            ).State);
    }

    private static async Task<string[]> Race(Fixture fixture, Action<VerifiedAccessService> confirm)
    {
        using Barrier start = new(2);
        Task<string> Run()
        {
            return Task.Run(() =>
            {
                using VertigoDatabaseContext database = fixture.Open();
                if (!start.SignalAndWait(CheckDeadline))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
                try
                {
                    confirm(fixture.Service(database));
                    return "ok";
                }
                catch (FaultException<ServiceFault> ex)
                {
                    return ex.Detail.ErrorCode;
                }
            });
        }

        return await Task.WhenAll(Run(), Run()).WaitAsync(CheckDeadline);
    }

    private static string? ReadFaultCode(Action action)
    {
        return (Record.Exception(action) as FaultException<ServiceFault>)?.Detail.ErrorCode;
    }

    private static string StrongPassword()
    {
        return "Ab2!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
    }

    private static AccountRegistration Registration()
    {
        string username = $"Player{Guid.NewGuid():N}"[..18];
        string password = StrongPassword();
        return new AccountRegistration
        {
            Username = username, Email = username + "@example.test", Password = password,
                PasswordConfirmation = password
        };
    }

    private static LoginCredentials Login(AccountRegistration account, string? trust = null)
    {
        return new() { Username = account.Username, Password = account.Password, DeviceCredential = trust };
    }

    private sealed class Fixture : IDisposable
    {
        private readonly MigrationDatabase _lab = new();
        private readonly EmailVerificationPolicy _policy = new();
        private readonly EmailVerificationCode _key = new(RandomNumberGenerator.GetBytes(32));

        internal VerificationTestClock Clock { get; } = new();
        internal FakeEmailSender Mail { get; } = new();
        internal PasswordHasher Hasher { get; } = new();
        internal VerifiedAccessRepository Records => new(Options, Clock, new EmailVerificationRepository(Options,
            _policy, Clock));
        internal DbContextOptions<VertigoDatabaseContext> Options =>
            new DbContextOptionsBuilder<VertigoDatabaseContext>().UseSqlServer(_lab.RuntimeConnection).Options;

        internal Fixture()
        {
            _lab.Prepare();
        }

        internal VertigoDatabaseContext Open()
        {
            return new(Options);
        }

        internal VerifiedAccessService Service(VertigoDatabaseContext database, EmailVerificationCode? serverKey = null,
            IEmailSender? sender = null)
        {
            EmailVerificationCode key = serverKey ?? _key;
            EmailVerificationRepository verificationStore = new(Options, _policy, Clock);
            EmailVerificationService verification = new(verificationStore, key,
                new EmailVerificationDelivery(sender ?? Mail, new EmailTemplates(), _policy));
            AccessCredentials credentials = new(Hasher, new PlayerCredentialsVerifier(new PlayerRepository(database),
                Hasher), key);
            RegisteredPlayerSessions sessions = new(new SessionTokenRepository(database), new TokenGenerator(), Clock);
            return new VerifiedAccessService(new AccessChallengeFlow(Records, verification, _policy),
                credentials, new VerifiedSessionIssuer(sessions, credentials, Clock));
        }

        internal AccessConfirmation Proof(AccessChallenge challenge, bool trust = false)
        {
            return new()
            {
                OperationId = challenge.OperationId,
                ChallengeId = challenge.ChallengeId,
                Code = VerificationTestFixture.ReadCode(Mail.Messages[^1].Content.PlainText),
                HasDeviceTrustConsent = trust
            };
        }

        internal Guid Seed(AccountRegistration account, string? email = null)
        {
            using VertigoDatabaseContext db = Open();
            string salt = Hasher.GenerateSalt();
            Player player = new()
            {
                Username = account.Username, Email = email ?? account.Email,
                PasswordHash = Hasher.HashPassword(account.Password, salt), PasswordSalt = salt
            };
            db.Players.Add(player);
            db.SaveChanges();
            return player.PlayerId;
        }

        internal void Execute(string sql)
        {
            _lab.Execute(sql);
        }

        public void Dispose()
        {
            _lab.Dispose();
        }
    }
}
