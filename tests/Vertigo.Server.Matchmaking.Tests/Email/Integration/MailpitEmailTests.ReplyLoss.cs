using Microsoft.EntityFrameworkCore;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Sessions;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.Matchmaking.Tests.Email.Verification;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.Matchmaking.Tests.Transport;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Email.Integration;

public sealed partial class MailpitEmailTests
{
    [VerificationMailpitFact]
    public async Task ConfirmRegistration_ReplyDiscardedAfterCommit_SignsInToTheOnlyAccount()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        ReplyLossProbe probe = new();
        await using LobbyHarness server = await StartReplyLossAccessAsync(database, probe);
        using HttpClient mail = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        AccessNetworkFixture access = new(server, mail);
        AccountRegistration account = NewRegistration();
        AccessChallenge challenge = TestValue.Require(access.Accounts.BeginRegistration(account).Value);
        AccessConfirmation proof = access.ReadProof(challenge, account.Email);
        probe.Arm(nameof(IAccountService.ConfirmRegistration));

        var reply = access.Accounts.ConfirmRegistration(proof);
        probe.RequireUnconfirmed(reply.HasUnconfirmedOutcome);
        UserSession signedIn = TestValue.Require(access.VerifySignIn(account).Session);
        using VertigoDatabaseContext store = database.Open(runtime: true);

        Assert.Equal(new[] { signedIn.PlayerId }, await store.Players.Where(p => p.Email == account.Email)
            .Select(p => p.PlayerId).ToArrayAsync());
    }

    [VerificationMailpitFact]
    public async Task ConfirmSignIn_ReplyDiscardedAfterIssuance_LeavesTheLocalSessionUnauthenticated()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        ReplyLossProbe probe = new();
        await using LobbyHarness server = await StartReplyLossAccessAsync(database, probe);
        using HttpClient mail = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        AccessNetworkFixture access = new(server, mail);
        AccountRegistration account = NewRegistration();
        PrepareVerifiedAccount(access, account);
        var challenge = TestValue.Require(access.Auth.BeginSignIn(Credentials(account)).Value?.Challenge);
        AccessConfirmation proof = access.ReadProof(challenge, account.Email);
        PlayerSession local = new(TimeProvider.System);
        SessionCoordinator coordinator = new(access.Auth, local);
        probe.Arm(nameof(IAuthService.ConfirmSignIn));

        var reply = coordinator.ConfirmSignIn(proof);
        probe.RequireUnconfirmed(reply.HasUnconfirmedOutcome);

        Assert.False(local.IsAuthenticated);
    }

    [VerificationMailpitFact]
    public async Task ConfirmPasswordChange_ReplyDiscardedAfterCommit_VerifiesNewCredentialsWithoutResendingChange()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        ReplyLossProbe probe = new();
        VerificationTestClock clock = new(DateTimeOffset.UtcNow);
        await using LobbyHarness server = await StartReplyLossAccessAsync(database, probe, clock);
        using HttpClient mail = new() { BaseAddress = new Uri(MailpitHttpAddress) };
        AccessNetworkFixture access = new(server, mail);
        AccountRegistration account = NewRegistration();
        PrepareVerifiedAccount(access, account);
        UserSession before = TestValue.Require(access.VerifySignIn(account).Session);
        string updated = NewRegistration().Password;
        AccessChallenge challenge = StartPasswordChange(access, (account.Password, updated), before.Token);
        AccessConfirmation proof = access.ReadProof(challenge, account.Email);
        probe.Arm(nameof(IAccountService.ConfirmSecurityChange));

        var reply = access.Accounts.ConfirmSecurityChange(proof, before.Token);
        probe.RequireUnconfirmed(reply.HasUnconfirmedOutcome);
        account.Password = updated;
        clock.Advance(TimeSpan.FromMinutes(1));
        UserSession recovered = TestValue.Require(access.VerifySignIn(account).Session);

        Assert.Equal(before.PlayerId, recovered.PlayerId);
    }

    private static Task<LobbyHarness> StartReplyLossAccessAsync(MigrationDatabase database, ReplyLossProbe probe,
        TimeProvider? clock = null)
    {
        return LobbyHarness.StartVerifiedAccessAsync((database.RuntimeConnection, false, probe.Register),
            (clock ?? TimeProvider.System, null, null), CreateSender());
    }

    private static void PrepareVerifiedAccount(AccessNetworkFixture access, AccountRegistration account)
    {
        if (!access.Register(account))
        {
            throw new InvalidOperationException("The laboratory account was not registered.");
        }
    }

    private static AccessChallenge StartPasswordChange(AccessNetworkFixture access,
        (string Current, string Replacement) password, string token)
    {
        PasswordChange change = new()
        {
            CurrentPassword = password.Current,
            NewPassword = password.Replacement,
            NewPasswordConfirmation = password.Replacement,
            Language = "en"
        };
        return TestValue.Require(access.Accounts.BeginPasswordChange(change, token).Value?.Challenge);
    }

}
