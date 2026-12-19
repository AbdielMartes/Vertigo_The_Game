using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using System.Globalization;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.Networking.Sessions.Trust;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Models;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Networking;

[Collection(nameof(ClientNetTcpEnvironment))]
public sealed class AccessConnectionTests
{
    [Fact]
    public async Task ObserveAccessResult_DependencyFailure_KeepsVerifiedDestination()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        using TransportOperation reservation = fixture.View.TryReserveAccess()
            ?? throw new InvalidOperationException("The test connection did not verify.");
        ClientResult<bool> failure = ClientResult<bool>.TechnicalFailure(FailureKind.DependencyUnavailable);

        fixture.View.ObserveAccessResult(failure, reservation);

        Assert.True(fixture.View.IsVerified);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_ConfirmsIsVerificationOpen()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        Assert.True(access.IsVerificationOpen);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_RejectsShowRegistrationForm()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        Assert.False(access.ShowRegistrationForm);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_RejectsCanAuthenticate()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        Assert.False(access.CanAuthenticate);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_RejectsCanOfferTrust()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        Assert.False(access.CanOfferTrust);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_LeavesEmptyRegisterPassword()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        Assert.Empty(access.RegisterPassword);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_AccessReportsOutcome()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        Assert.Contains("••••@example.test", access.VerificationAddress);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_RejectsCanVerifyCode()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        access.VerificationCode = "0123457";

        Assert.False(access.CanVerifyCode);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_LeavesUnsetConfirmation()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        access.VerificationCode = "0123457";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Null(accounts.Confirmation);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_ConfirmsCanVerifyCode()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        access.VerificationCode = "0123457";
        await access.VerifyCodeCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";

        Assert.True(access.CanVerifyCode);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_MatchesConfirmation()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        access.VerificationCode = "0123457";
        await access.VerifyCodeCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Equal("012345", accounts.Confirmation?.Code);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_LeavesEmptyVerificationCode()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        access.VerificationCode = "0123457";
        await access.VerifyCodeCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Empty(access.VerificationCode);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_RejectsIsVerificationOpen()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        access.VerificationCode = "0123457";
        await access.VerifyCodeCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.False(access.IsVerificationOpen);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_MatchesUsername()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        access.VerificationCode = "0123457";
        await access.VerifyCodeCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Equal("Builder", access.Username);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_ConfirmsShowSignIn()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        access.VerificationCode = "0123457";
        await access.VerifyCodeCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.True(access.ShowSignIn);
    }

    [Fact]
    public async Task Register_ChallengeWithLeadingZeroes_RetainsRegistrationMessage()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);

        access.VerificationCode = "0123457";
        await access.VerifyCodeCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.NotEmpty(access.RegistrationMessage);
    }

    [Fact]
    public async Task Login_ResendAndCancel_ConfirmsIsVerificationOpen()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge(), Replacement = Challenge() };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);

        Assert.True(access.IsVerificationOpen);
    }

    [Fact]
    public async Task Login_ResendAndCancel_LeavesEmptyPassword()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge(), Replacement = Challenge() };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);

        Assert.Empty(access.Password);
    }

    [Fact]
    public async Task Login_ResendAndCancel_ConfirmsCanResendCode()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge(), Replacement = Challenge() };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);

        Assert.True(access.CanResendCode);
    }

    [Fact]
    public async Task Login_ResendAndCancel_MatchesResentOperation()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge(), Replacement = Challenge() };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.ResendCodeCommand.ExecuteAsync(null);

        Assert.Equal(sessions.Challenge.OperationId, sessions.ResentOperation);
    }

    [Fact]
    public async Task Login_ResendAndCancel_LeavesEmptyVerificationCode()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge(), Replacement = Challenge() };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.ResendCodeCommand.ExecuteAsync(null);

        Assert.Empty(access.VerificationCode);
    }

    [Fact]
    public async Task Login_ResendAndCancel_ConfirmsAccessIsVerificationOpen()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge(), Replacement = Challenge() };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.ResendCodeCommand.ExecuteAsync(null);

        Assert.True(access.IsVerificationOpen);
    }

    [Fact]
    public async Task Login_ResendAndCancel_RejectsIsVerificationOpen()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge(), Replacement = Challenge() };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.ResendCodeCommand.ExecuteAsync(null);

        await access.CancelVerificationCommand.ExecuteAsync(null);

        Assert.False(access.IsVerificationOpen);
    }

    [Fact]
    public async Task Login_ResendAndCancel_ConfirmsShowSignIn()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge(), Replacement = Challenge() };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.ResendCodeCommand.ExecuteAsync(null);

        await access.CancelVerificationCommand.ExecuteAsync(null);

        Assert.True(access.ShowSignIn);
    }

    [Fact]
    public async Task Login_ResendAndCancel_MatchesCancelledOperation()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge(), Replacement = Challenge() };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.ResendCodeCommand.ExecuteAsync(null);

        await access.CancelVerificationCommand.ExecuteAsync(null);

        Assert.Equal(sessions.Replacement.OperationId, sessions.CancelledOperation);
    }

    [Fact]
    public async Task Login_ResendAndCancel_RejectsIsAuthenticated()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge(), Replacement = Challenge() };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.ResendCodeCommand.ExecuteAsync(null);

        await access.CancelVerificationCommand.ExecuteAsync(null);

        Assert.False(fixture.Session.IsAuthenticated);
    }

    [Fact]
    public async Task Login_ResendAndCancel_ChangesCurrentPage()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge(), Replacement = Challenge() };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.ResendCodeCommand.ExecuteAsync(null);

        await access.CancelVerificationCommand.ExecuteAsync(null);

        Assert.NotEqual(NavigationPage.Home, navigation.CurrentPage);
    }

    [Fact]
    public async Task Login_CancelWhileConfirmationIsPending_RejectsIsVerificationOpen()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AccessStub sessions = new() { Challenge = Challenge() };
        sessions.Confirm = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<SignInStep>.Success(new SignInStep { Session = new UserSession() });
        };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        Task confirmation = access.VerifyCodeCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await access.CancelVerificationCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }
        await confirmation;

        Assert.False(access.IsVerificationOpen);
    }

    [Fact]
    public async Task Login_CancelWhileConfirmationIsPending_LeavesEmptyVerificationCode()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AccessStub sessions = new() { Challenge = Challenge() };
        sessions.Confirm = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<SignInStep>.Success(new SignInStep { Session = new UserSession() });
        };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        Task confirmation = access.VerifyCodeCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await access.CancelVerificationCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }
        await confirmation;

        Assert.Empty(access.VerificationCode);
    }

    [Fact]
    public async Task Login_CancelWhileConfirmationIsPending_ChangesCurrentPage()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AccessStub sessions = new() { Challenge = Challenge() };
        sessions.Confirm = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<SignInStep>.Success(new SignInStep { Session = new UserSession() });
        };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        Task confirmation = access.VerifyCodeCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await access.CancelVerificationCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }
        await confirmation;

        Assert.NotEqual(NavigationPage.Home, navigation.CurrentPage);
    }

    [Fact]
    public async Task Login_CancelWhileConfirmationIsPending_RejectsIsAuthenticated()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AccessStub sessions = new() { Challenge = Challenge() };
        sessions.Confirm = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<SignInStep>.Success(new SignInStep { Session = new UserSession() });
        };
        Navigator navigation = new();
        AccessViewModel access = new(new AccessContext(sessions, new(navigation, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Player";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        Task confirmation = access.VerifyCodeCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await access.CancelVerificationCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }
        await confirmation;

        Assert.False(fixture.Session.IsAuthenticated);
    }

    [Fact]
    public async Task Login_CorrectCodeWithTrustOptIn_ConfirmsCanOfferTrust()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        TestVault vault = new();
        DeviceTrustStore store = new(vault);
        Navigator navigation = new();
        UserSession session = new()
        {
            PlayerId = Guid.NewGuid(), Username = "Builder", Token = "session", ExpiresAt = DateTime.UtcNow.AddMinutes(
                1)
        };
        AccessStub sessions = new() { Challenge = Challenge() };
        bool? sentConsent = null;
        sessions.Confirm = request =>
        {
            sentConsent = request.HasDeviceTrustConsent;
            fixture.Session.SetSession(session);
            return ClientResult<SignInStep>.Success(new SignInStep { Session = session,
                DeviceCredential = "test-device" });
        };
        AccessContext context = new(sessions, new(navigation, fixture.Ui), fixture.Session) { DeviceTrust = store };
        AccessViewModel access = new(context, new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);

        Assert.True(access.CanOfferTrust);
    }

    [Fact]
    public async Task Login_CorrectCodeWithTrustOptIn_RejectsHasDeviceTrustConsent()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        TestVault vault = new();
        DeviceTrustStore store = new(vault);
        Navigator navigation = new();
        UserSession session = new()
        {
            PlayerId = Guid.NewGuid(), Username = "Builder", Token = "session", ExpiresAt = DateTime.UtcNow.AddMinutes(
                1)
        };
        AccessStub sessions = new() { Challenge = Challenge() };
        bool? sentConsent = null;
        sessions.Confirm = request =>
        {
            sentConsent = request.HasDeviceTrustConsent;
            fixture.Session.SetSession(session);
            return ClientResult<SignInStep>.Success(new SignInStep { Session = session,
                DeviceCredential = "test-device" });
        };
        AccessContext context = new(sessions, new(navigation, fixture.Ui), fixture.Session) { DeviceTrust = store };
        AccessViewModel access = new(context, new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);

        Assert.False(access.HasDeviceTrustConsent);
    }

    [Fact]
    public async Task Login_CorrectCodeWithTrustOptIn_ConfirmsSentConsent()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        TestVault vault = new();
        DeviceTrustStore store = new(vault);
        Navigator navigation = new();
        UserSession session = new()
        {
            PlayerId = Guid.NewGuid(), Username = "Builder", Token = "session", ExpiresAt = DateTime.UtcNow.AddMinutes(
                1)
        };
        AccessStub sessions = new() { Challenge = Challenge() };
        bool? sentConsent = null;
        sessions.Confirm = request =>
        {
            sentConsent = request.HasDeviceTrustConsent;
            fixture.Session.SetSession(session);
            return ClientResult<SignInStep>.Success(new SignInStep { Session = session,
                DeviceCredential = "test-device" });
        };
        AccessContext context = new(sessions, new(navigation, fixture.Ui), fixture.Session) { DeviceTrust = store };
        AccessViewModel access = new(context, new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.HasDeviceTrustConsent = true;
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.True(sentConsent);
    }

    [Fact]
    public async Task Login_CorrectCodeWithTrustOptIn_MatchesCurrentPage()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        TestVault vault = new();
        DeviceTrustStore store = new(vault);
        Navigator navigation = new();
        UserSession session = new()
        {
            PlayerId = Guid.NewGuid(), Username = "Builder", Token = "session", ExpiresAt = DateTime.UtcNow.AddMinutes(
                1)
        };
        AccessStub sessions = new() { Challenge = Challenge() };
        bool? sentConsent = null;
        sessions.Confirm = request =>
        {
            sentConsent = request.HasDeviceTrustConsent;
            fixture.Session.SetSession(session);
            return ClientResult<SignInStep>.Success(new SignInStep { Session = session,
                DeviceCredential = "test-device" });
        };
        AccessContext context = new(sessions, new(navigation, fixture.Ui), fixture.Session) { DeviceTrust = store };
        AccessViewModel access = new(context, new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.HasDeviceTrustConsent = true;
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Equal(NavigationPage.Home, navigation.CurrentPage);
    }

    [Fact]
    public async Task Login_CorrectCodeWithTrustOptIn_RejectsIsVerificationOpen()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        TestVault vault = new();
        DeviceTrustStore store = new(vault);
        Navigator navigation = new();
        UserSession session = new()
        {
            PlayerId = Guid.NewGuid(), Username = "Builder", Token = "session", ExpiresAt = DateTime.UtcNow.AddMinutes(
                1)
        };
        AccessStub sessions = new() { Challenge = Challenge() };
        bool? sentConsent = null;
        sessions.Confirm = request =>
        {
            sentConsent = request.HasDeviceTrustConsent;
            fixture.Session.SetSession(session);
            return ClientResult<SignInStep>.Success(new SignInStep { Session = session,
                DeviceCredential = "test-device" });
        };
        AccessContext context = new(sessions, new(navigation, fixture.Ui), fixture.Session) { DeviceTrust = store };
        AccessViewModel access = new(context, new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.HasDeviceTrustConsent = true;
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.False(access.IsVerificationOpen);
    }

    [Fact]
    public async Task Login_CorrectCodeWithTrustOptIn_MatchesRead()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        TestVault vault = new();
        DeviceTrustStore store = new(vault);
        Navigator navigation = new();
        UserSession session = new()
        {
            PlayerId = Guid.NewGuid(), Username = "Builder", Token = "session", ExpiresAt = DateTime.UtcNow.AddMinutes(
                1)
        };
        AccessStub sessions = new() { Challenge = Challenge() };
        bool? sentConsent = null;
        sessions.Confirm = request =>
        {
            sentConsent = request.HasDeviceTrustConsent;
            fixture.Session.SetSession(session);
            return ClientResult<SignInStep>.Success(new SignInStep { Session = session,
                DeviceCredential = "test-device" });
        };
        AccessContext context = new(sessions, new(navigation, fixture.Ui), fixture.Session) { DeviceTrust = store };
        AccessViewModel access = new(context, new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.HasDeviceTrustConsent = true;
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Equal("test-device", store.Read(TestValue.Require(fixture.Active.Destination), "Builder"));
    }

    [Fact]
    public async Task Login_ExpiredChallengeAndBusinessFailure_RejectsCanResendCode()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessChallenge expired = Challenge();
        expired.ExpiresAtUtc = expired.ServerTimeUtc.AddSeconds(-1);
        expired.ResendAtUtc = expired.ServerTimeUtc.AddMinutes(1);
        AccessStub sessions = new() { Challenge = expired };
        sessions.Confirm = _ => ClientResult<SignInStep>.BusinessFailure(
            "AccessVerification.Expired", "Access.Verification.Expired");
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);

        Assert.False(access.CanResendCode);
    }

    [Theory]
    [InlineData(true, "Access.Verification.RetryPreviousCode")]
    [InlineData(false, "Access.Verification.DeliveryUnconfirmed")]
    public async Task ResendCode_WhenReplyIsLost_SuggestsPreviousCodeOnlyWhileChallengeIsCurrent(
        bool isCurrent, string expectedKey)
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessChallenge challenge = Challenge();
        if (!isCurrent)
        {
            challenge.ExpiresAtUtc = challenge.ServerTimeUtc.AddMinutes(-1);
        }
        AccessStub sessions = new()
        {
            Challenge = challenge,
            ResendFailure = ClientResult<AccessChallenge>.TechnicalFailure(FailureKind.Timeout)
        };
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View) { Username = "Builder", Password = "Strong1!" };

        await access.LoginCommand.ExecuteAsync(null);
        await access.ResendCodeCommand.ExecuteAsync(null);

        Assert.Equal(new TextLocalizer().Get(expectedKey), access.ErrorMessage);
    }

    [Fact]
    public async Task Login_ExpiredChallengeAndBusinessFailure_RetainsResendStatusText()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessChallenge expired = Challenge();
        expired.ExpiresAtUtc = expired.ServerTimeUtc.AddSeconds(-1);
        expired.ResendAtUtc = expired.ServerTimeUtc.AddMinutes(1);
        AccessStub sessions = new() { Challenge = expired };
        sessions.Confirm = _ => ClientResult<SignInStep>.BusinessFailure(
            "AccessVerification.Expired", "Access.Verification.Expired");
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);

        Assert.NotEmpty(access.ResendStatusText);
    }

    [Fact]
    public async Task Login_ExpiredChallengeAndBusinessFailure_RetainsExpiryText()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessChallenge expired = Challenge();
        expired.ExpiresAtUtc = expired.ServerTimeUtc.AddSeconds(-1);
        expired.ResendAtUtc = expired.ServerTimeUtc.AddMinutes(1);
        AccessStub sessions = new() { Challenge = expired };
        sessions.Confirm = _ => ClientResult<SignInStep>.BusinessFailure(
            "AccessVerification.Expired", "Access.Verification.Expired");
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);

        Assert.NotEmpty(access.ExpiryText);
    }

    [Fact]
    public async Task Login_ExpiredChallengeAndBusinessFailure_ConfirmsIsVerificationOpen()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessChallenge expired = Challenge();
        expired.ExpiresAtUtc = expired.ServerTimeUtc.AddSeconds(-1);
        expired.ResendAtUtc = expired.ServerTimeUtc.AddMinutes(1);
        AccessStub sessions = new() { Challenge = expired };
        sessions.Confirm = _ => ClientResult<SignInStep>.BusinessFailure(
            "AccessVerification.Expired", "Access.Verification.Expired");
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.True(access.IsVerificationOpen);
    }

    [Fact]
    public async Task Login_ExpiredChallengeAndBusinessFailure_RetainsErrorMessage()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessChallenge expired = Challenge();
        expired.ExpiresAtUtc = expired.ServerTimeUtc.AddSeconds(-1);
        expired.ResendAtUtc = expired.ServerTimeUtc.AddMinutes(1);
        AccessStub sessions = new() { Challenge = expired };
        sessions.Confirm = _ => ClientResult<SignInStep>.BusinessFailure(
            "AccessVerification.Expired", "Access.Verification.Expired");
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.NotEmpty(access.ErrorMessage);
    }

    [Fact]
    public async Task Login_ExpiredChallengeAndBusinessFailure_RejectsIsAuthenticated()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessChallenge expired = Challenge();
        expired.ExpiresAtUtc = expired.ServerTimeUtc.AddSeconds(-1);
        expired.ResendAtUtc = expired.ServerTimeUtc.AddMinutes(1);
        AccessStub sessions = new() { Challenge = expired };
        sessions.Confirm = _ => ClientResult<SignInStep>.BusinessFailure(
            "AccessVerification.Expired", "Access.Verification.Expired");
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";

        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.False(fixture.Session.IsAuthenticated);
    }

    [Fact]
    public async Task Register_MailDeliveryRejected_KeepsVerificationClosed()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new();
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);
        Assert.False(access.IsVerificationOpen);
    }

    [Fact]
    public async Task Register_MailDeliveryRejected_LeavesRegistrationVisible()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new();
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);
        Assert.True(access.ShowRegistrationForm);
    }

    [Fact]
    public async Task Register_MailDeliveryRejected_ShowsErrorMessage()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new();
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);
        Assert.NotEmpty(access.ErrorMessage);
    }

    [Fact]
    public async Task Register_MailDeliveryRejected_ClearsPassword()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccountStub accounts = new();
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session),
            accounts, fixture.View);
        access.ShowRegistrationCommand.Execute(null);
        access.RegisterUsername = "Builder";
        access.RegisterEmail = "builder@example.test";
        access.RegisterPassword = "Strong1!";
        access.ConfirmPassword = access.RegisterPassword;

        await access.RegisterCommand.ExecuteAsync(null);
        Assert.Empty(access.RegisterPassword);
    }

    [Fact]
    public async Task CancelVerification_CompletedSessionBeforeNavigation_MatchesLoggedOutGeneration()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        fixture.Session.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "Builder", Token = "controlled-session",
            ExpiresAt = DateTime.UtcNow.AddMinutes(1)
        });
        long? generation = fixture.Session.Generation;

        await access.CancelVerificationCommand.ExecuteAsync(null);

        Assert.Equal(generation, sessions.LoggedOutGeneration);
    }

    [Fact]
    public async Task CancelVerification_CompletedSessionBeforeNavigation_RejectsIsAuthenticated()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        fixture.Session.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "Builder", Token = "controlled-session",
            ExpiresAt = DateTime.UtcNow.AddMinutes(1)
        });
        long? generation = fixture.Session.Generation;

        await access.CancelVerificationCommand.ExecuteAsync(null);

        Assert.False(fixture.Session.IsAuthenticated);
    }

    [Fact]
    public async Task CancelVerification_CompletedSessionBeforeNavigation_RejectsIsVerificationOpen()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        fixture.Session.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "Builder", Token = "controlled-session",
            ExpiresAt = DateTime.UtcNow.AddMinutes(1)
        });
        long? generation = fixture.Session.Generation;

        await access.CancelVerificationCommand.ExecuteAsync(null);

        Assert.False(access.IsVerificationOpen);
    }

    [Fact]
    public async Task CancelVerification_CompletedSessionBeforeNavigation_MatchesCancelledOperationOperationId()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        fixture.Session.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "Builder", Token = "controlled-session",
            ExpiresAt = DateTime.UtcNow.AddMinutes(1)
        });
        long? generation = fixture.Session.Generation;

        await access.CancelVerificationCommand.ExecuteAsync(null);

        Assert.Equal(sessions.Challenge.OperationId, sessions.CancelledOperation);
    }

    [Fact]
    public async Task VerifiedAccess_DestinationChanged_RejectsCanVerifyCode()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "127.0.0.1", ServerPort = 20205 });
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "０１２３４５";

        Assert.False(access.CanVerifyCode);
    }

    [Fact]
    public async Task VerifiedAccess_DestinationChanged_MatchesGuestCalls()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "127.0.0.1", ServerPort = 20205 });
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "０１２３４５";
        access.VerificationCode = "012345";
        await access.GuestCommand.ExecuteAsync(null);

        Assert.Equal(0, sessions.GuestCalls);
    }

    [Fact]
    public async Task VerifiedAccess_DestinationChanged_MatchesDestination()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "127.0.0.1", ServerPort = 20205 });
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "０１２３４５";
        access.VerificationCode = "012345";
        await access.GuestCommand.ExecuteAsync(null);

        fixture.View.Host = "other.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal("other.example", fixture.Active.Destination?.Host);
    }

    [Fact]
    public async Task VerifiedAccess_DestinationChanged_RejectsIsVerificationOpen()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "127.0.0.1", ServerPort = 20205 });
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "０１２３４５";
        access.VerificationCode = "012345";
        await access.GuestCommand.ExecuteAsync(null);

        fixture.View.Host = "other.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.False(access.IsVerificationOpen);
    }

    [Fact]
    public async Task VerifiedAccess_DestinationChanged_LeavesEmptyVerificationCode()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "127.0.0.1", ServerPort = 20205 });
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "０１２３４５";
        access.VerificationCode = "012345";
        await access.GuestCommand.ExecuteAsync(null);

        fixture.View.Host = "other.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Empty(access.VerificationCode);
    }

    [Fact]
    public async Task VerifiedAccess_DestinationChanged_MatchesCancelledOperation()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "127.0.0.1", ServerPort = 20205 });
        await fixture.View.InitializeAsync();
        AccessStub sessions = new() { Challenge = Challenge() };
        AccessViewModel access = new(new AccessContext(sessions, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        access.Username = "Builder";
        access.Password = "Strong1!";
        await access.LoginCommand.ExecuteAsync(null);
        access.VerificationCode = "０１２３４５";
        access.VerificationCode = "012345";
        await access.GuestCommand.ExecuteAsync(null);

        fixture.View.Host = "other.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal(Guid.Empty, sessions.CancelledOperation);
    }

    [Fact]
    public async Task SaveDestination_AfterFailedGuestAccess_ClearsPreviousServerError()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "127.0.0.1", ServerPort = 20205 });
        await fixture.View.InitializeAsync();
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session), new AccountStub(), fixture.View);
        await access.GuestCommand.ExecuteAsync(null);
        fixture.View.Host = "other.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Empty(access.ErrorMessage);
    }

    private sealed class TestVault : IDeviceVault
    {
        private string? _value;

        public bool IsAvailable()
        {
            return true;
        }
        public string? Read(string serverKey)
        {
            return _value;
        }
        public bool Save(string serverKey, string value)
        {
            _value = value;
            return true;
        }

        public bool Remove(string serverKey)
        {
            _value = null;
            return true;
        }
    }

    private static AccessChallenge Challenge()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return new AccessChallenge
        {
            OperationId = Guid.NewGuid(), ChallengeId = Guid.NewGuid(), MaskedEmail = "••••@example.test",
            ServerTimeUtc = now, ExpiresAtUtc = now.AddMinutes(5), ResendAtUtc = now
        };
    }

    [Fact]
    public async Task Access_WithoutDestination_RejectsCanAuthenticate()
    {
        using Fixture fixture = new();
        AccessStub access = new();
        AccessViewModel welcome = new(new AccessContext(access, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);

        await fixture.View.InitializeAsync();
        await welcome.GuestCommand.ExecuteAsync(null);

        Assert.False(welcome.CanAuthenticate);
    }

    [Fact]
    public async Task Access_WithoutDestination_MatchesGuestCalls()
    {
        using Fixture fixture = new();
        AccessStub access = new();
        AccessViewModel welcome = new(new AccessContext(access, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);

        await fixture.View.InitializeAsync();
        await welcome.GuestCommand.ExecuteAsync(null);

        Assert.Equal(0, access.GuestCalls);
    }

    [Fact]
    public async Task Access_WithoutDestination_MatchesCalls()
    {
        using Fixture fixture = new();
        AccessStub access = new();
        AccessViewModel welcome = new(new AccessContext(access, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);

        await fixture.View.InitializeAsync();
        await welcome.GuestCommand.ExecuteAsync(null);

        Assert.Equal(0, fixture.Probe.Calls);
    }

    [Fact]
    public async Task Access_WithoutDestination_MatchesPort()
    {
        using Fixture fixture = new();
        AccessStub access = new();
        AccessViewModel welcome = new(new AccessContext(access, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);

        await fixture.View.InitializeAsync();
        await welcome.GuestCommand.ExecuteAsync(null);

        Assert.Equal("8081", fixture.View.Port);
    }

    [Fact]
    public async Task Access_WithoutDestination_LeavesUnsetDestination()
    {
        using Fixture fixture = new();
        AccessStub access = new();
        AccessViewModel welcome = new(new AccessContext(access, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);

        await fixture.View.InitializeAsync();
        await welcome.GuestCommand.ExecuteAsync(null);

        welcome.Password = "previous-password";
        fixture.View.Host = "127.0.0.1";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        Assert.Null(fixture.Active.Destination);
    }

    [Fact]
    public async Task Access_WithoutDestination_LeavesUnsetServerHost()
    {
        using Fixture fixture = new();
        AccessStub access = new();
        AccessViewModel welcome = new(new AccessContext(access, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);

        await fixture.View.InitializeAsync();
        await welcome.GuestCommand.ExecuteAsync(null);

        welcome.Password = "previous-password";
        fixture.View.Host = "127.0.0.1";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        Assert.Null(fixture.Settings.Value.ServerHost);
    }

    [Fact]
    public async Task Access_WithoutDestination_RejectsWelcomeCanAuthenticate()
    {
        using Fixture fixture = new();
        AccessStub access = new();
        AccessViewModel welcome = new(new AccessContext(access, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);

        await fixture.View.InitializeAsync();
        await welcome.GuestCommand.ExecuteAsync(null);

        welcome.Password = "previous-password";
        fixture.View.Host = "127.0.0.1";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        Assert.False(welcome.CanAuthenticate);
    }

    [Fact]
    public async Task Access_WithoutDestination_ConfirmsCanAuthenticate()
    {
        using Fixture fixture = new();
        AccessStub access = new();
        AccessViewModel welcome = new(new AccessContext(access, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);

        await fixture.View.InitializeAsync();
        await welcome.GuestCommand.ExecuteAsync(null);

        welcome.Password = "previous-password";
        fixture.View.Host = "127.0.0.1";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.True(welcome.CanAuthenticate);
    }

    [Fact]
    public async Task Access_WithoutDestination_LeavesEmptyPassword()
    {
        using Fixture fixture = new();
        AccessStub access = new();
        AccessViewModel welcome = new(new AccessContext(access, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);

        await fixture.View.InitializeAsync();
        await welcome.GuestCommand.ExecuteAsync(null);

        welcome.Password = "previous-password";
        fixture.View.Host = "127.0.0.1";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Empty(welcome.Password);
    }

    [Fact]
    public async Task Access_WithoutDestination_MatchesAccessGuestCalls()
    {
        using Fixture fixture = new();
        AccessStub access = new();
        AccessViewModel welcome = new(new AccessContext(access, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);

        await fixture.View.InitializeAsync();
        await welcome.GuestCommand.ExecuteAsync(null);

        welcome.Password = "previous-password";
        fixture.View.Host = "127.0.0.1";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);
        await welcome.GuestCommand.ExecuteAsync(null);

        Assert.Equal(1, access.GuestCalls);
    }

    [Fact]
    public async Task Initialize_ExternalValuesOverrideSavedPreferences_MatchesCalls()
    {
        using Fixture fixture = new("127.0.0.1", "20205", new UserSettings
        {
            Language = "en", ServerHost = "old.example", ServerPort = 8081
        });
        await fixture.View.InitializeAsync();
        await fixture.View.InitializeAsync();

        Assert.Equal(1, fixture.Probe.Calls);
    }

    [Fact]
    public async Task Initialize_ExternalValuesOverrideSavedPreferences_MatchesDestination()
    {
        using Fixture fixture = new("127.0.0.1", "20205", new UserSettings
        {
            Language = "en", ServerHost = "old.example", ServerPort = 8081
        });
        await fixture.View.InitializeAsync();
        await fixture.View.InitializeAsync();

        Assert.Equal("127.0.0.1:20205", fixture.Active.Destination?.ToString());
    }

    [Fact]
    public async Task Initialize_ExternalValuesOverrideSavedPreferences_ConfirmsHostExternallyManaged()
    {
        using Fixture fixture = new("127.0.0.1", "20205", new UserSettings
        {
            Language = "en", ServerHost = "old.example", ServerPort = 8081
        });
        await fixture.View.InitializeAsync();
        await fixture.View.InitializeAsync();

        Assert.True(fixture.View.HostExternallyManaged);
    }

    [Fact]
    public async Task Initialize_ExternalValuesOverrideSavedPreferences_ConfirmsPortExternallyManaged()
    {
        using Fixture fixture = new("127.0.0.1", "20205", new UserSettings
        {
            Language = "en", ServerHost = "old.example", ServerPort = 8081
        });
        await fixture.View.InitializeAsync();
        await fixture.View.InitializeAsync();

        Assert.True(fixture.View.PortExternallyManaged);
    }

    [Fact]
    public async Task Initialize_ExternalValuesOverrideSavedPreferences_MatchesServerHost()
    {
        using Fixture fixture = new("127.0.0.1", "20205", new UserSettings
        {
            Language = "en", ServerHost = "old.example", ServerPort = 8081
        });
        await fixture.View.InitializeAsync();
        await fixture.View.InitializeAsync();

        Assert.Equal("old.example", fixture.Settings.Value.ServerHost);
    }

    [Fact]
    public async Task Initialize_ExternalValuesOverrideSavedPreferences_MatchesServerPort()
    {
        using Fixture fixture = new("127.0.0.1", "20205", new UserSettings
        {
            Language = "en", ServerHost = "old.example", ServerPort = 8081
        });
        await fixture.View.InitializeAsync();
        await fixture.View.InitializeAsync();

        Assert.Equal(8081, fixture.Settings.Value.ServerPort);
    }

    [Fact]
    public async Task Initialize_InvalidExternalPort_LeavesDestinationUnset()
    {
        using Fixture fixture = new(null, "invalid", new UserSettings { ServerHost = "127.0.0.1" });
        await fixture.View.InitializeAsync();

        Assert.Null(fixture.Active.Destination);
    }

    [Fact]
    public async Task Initialize_InvalidExternalPort_MatchesCalls()
    {
        using Fixture fixture = new(null, "invalid", new UserSettings { ServerHost = "127.0.0.1" });
        await fixture.View.InitializeAsync();

        Assert.Equal(0, fixture.Probe.Calls);
    }

    [Fact]
    public async Task Initialize_InvalidExternalPort_FillsErrorText()
    {
        using Fixture fixture = new(null, "invalid", new UserSettings { ServerHost = "127.0.0.1" });
        await fixture.View.InitializeAsync();

        Assert.NotEmpty(fixture.View.ErrorText);
    }

    [Fact]
    public async Task Connect_SaveErrorOrRejectedProbe_MatchesDestination()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);
        fixture.View.Host = "second.example";
        fixture.Settings.CanSave = false;

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal("first.example", fixture.Active.Destination?.Host);
    }

    [Fact]
    public async Task Connect_SaveErrorOrRejectedProbe_RetainsErrorText()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);
        fixture.View.Host = "second.example";
        fixture.Settings.CanSave = false;

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.NotEmpty(fixture.View.ErrorText);
    }

    [Fact]
    public async Task Connect_SaveErrorOrRejectedProbe_MatchesCalls()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);
        fixture.View.Host = "second.example";
        fixture.Settings.CanSave = false;

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal(0, fixture.ChannelCleaner.Calls);
    }

    [Fact]
    public async Task Connect_SaveErrorOrRejectedProbe_RejectsIsCandidateVerified()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);
        fixture.View.Host = "second.example";
        fixture.Settings.CanSave = false;

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        fixture.Probe.Run = _ => ClientResult<bool>.TechnicalFailure(FailureKind.CertificateFailure);
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        Assert.False(fixture.View.IsCandidateVerified);
    }

    [Fact]
    public async Task Connect_SaveErrorOrRejectedProbe_RejectsCanExecute()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);
        fixture.View.Host = "second.example";
        fixture.Settings.CanSave = false;

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        fixture.Probe.Run = _ => ClientResult<bool>.TechnicalFailure(FailureKind.CertificateFailure);
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        Assert.False(fixture.View.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task Connect_SaveErrorOrRejectedProbe_MatchesServerHost()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);
        fixture.View.Host = "second.example";
        fixture.Settings.CanSave = false;

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        fixture.Probe.Run = _ => ClientResult<bool>.TechnicalFailure(FailureKind.CertificateFailure);
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        _ = fixture.View.SaveCommand.CanExecute(null);

        Assert.Equal("first.example", fixture.Settings.Value.ServerHost);
    }

    [Fact]
    public async Task Connect_SaveErrorOrRejectedProbe_MatchesActiveDestination()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);
        fixture.View.Host = "second.example";
        fixture.Settings.CanSave = false;

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        fixture.Probe.Run = _ => ClientResult<bool>.TechnicalFailure(FailureKind.CertificateFailure);
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        _ = fixture.View.SaveCommand.CanExecute(null);

        Assert.Equal("first.example", fixture.Active.Destination?.Host);
    }

    [Fact]
    public async Task Connect_SaveErrorOrRejectedProbe_ConfirmsCanAuthenticate()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);
        fixture.View.Host = "second.example";
        fixture.Settings.CanSave = false;

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        fixture.Probe.Run = _ => ClientResult<bool>.TechnicalFailure(FailureKind.CertificateFailure);
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        _ = fixture.View.SaveCommand.CanExecute(null);

        Assert.True(fixture.View.CanAuthenticate);
    }

    [Fact]
    public async Task Connect_UnexpectedProbeFailure_RetainsErrorText()
    {
        const string InternalDetail = "private probe detail";
        using Fixture fixture = new();
        using ProbeDiagnostics diagnostics = new();
        fixture.View.Host = "test.example";
        fixture.Probe.Run = _ => throw new ArgumentException(InternalDetail);

        await fixture.View.ConnectCommand.ExecuteAsync(null);

        Assert.NotEmpty(fixture.View.ErrorText);
    }

    [Fact]
    public async Task Connect_UnexpectedProbeFailure_ExcludesInternalDetail()
    {
        const string InternalDetail = "private probe detail";
        using Fixture fixture = new();
        using ProbeDiagnostics diagnostics = new();
        fixture.View.Host = "test.example";
        fixture.Probe.Run = _ => throw new ArgumentException(InternalDetail);

        await fixture.View.ConnectCommand.ExecuteAsync(null);

        Assert.DoesNotContain(InternalDetail, fixture.View.ErrorText);
    }

    [Fact]
    public async Task Connect_UnexpectedProbeFailure_RejectsIsCandidateVerified()
    {
        const string InternalDetail = "private probe detail";
        using Fixture fixture = new();
        using ProbeDiagnostics diagnostics = new();
        fixture.View.Host = "test.example";
        fixture.Probe.Run = _ => throw new ArgumentException(InternalDetail);

        await fixture.View.ConnectCommand.ExecuteAsync(null);

        Assert.False(fixture.View.IsCandidateVerified);
    }

    [Fact]
    public async Task Connect_UnexpectedProbeFailure_HasOneFailures()
    {
        const string InternalDetail = "private probe detail";
        using Fixture fixture = new();
        using ProbeDiagnostics diagnostics = new();
        fixture.View.Host = "test.example";
        fixture.Probe.Run = _ => throw new ArgumentException(InternalDetail);

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        var entry = Assert.Single(diagnostics.Failures);
    }

    [Fact]
    public async Task Connect_UnexpectedProbeFailure_MatchesEntry()
    {
        const string InternalDetail = "private probe detail";
        using Fixture fixture = new();
        using ProbeDiagnostics diagnostics = new();
        fixture.View.Host = "test.example";
        fixture.Probe.Run = _ => throw new ArgumentException(InternalDetail);

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        var entry = diagnostics.Failures.First();

        Assert.Equal("ProbeCandidateAsync", entry[0]);
    }

    [Fact]
    public async Task Connect_UnexpectedProbeFailure_MatchesEntryArgumentException()
    {
        const string InternalDetail = "private probe detail";
        using Fixture fixture = new();
        using ProbeDiagnostics diagnostics = new();
        fixture.View.Host = "test.example";
        fixture.Probe.Run = _ => throw new ArgumentException(InternalDetail);

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        var entry = diagnostics.Failures.First();

        Assert.Equal(nameof(ArgumentException), entry[1]);
    }

    [Fact]
    public async Task Connect_UnexpectedProbeFailure_ExcludesInternalDetailInternalDetail()
    {
        const string InternalDetail = "private probe detail";
        using Fixture fixture = new();
        using ProbeDiagnostics diagnostics = new();
        fixture.View.Host = "test.example";
        fixture.Probe.Run = _ => throw new ArgumentException(InternalDetail);

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        var entry = diagnostics.Failures.First();
        Assert.DoesNotContain(InternalDetail, string.Join("\n", entry.OfType<string>()), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Connect_UnexpectedProbeFailure_PreservesSanitizedStack()
    {
        using Fixture fixture = new();
        using ProbeDiagnostics diagnostics = new();
        fixture.View.Host = "test.example";
        fixture.Probe.Run = _ => throw new ArgumentException("private probe detail");

        await fixture.View.ConnectCommand.ExecuteAsync(null);
        var entry = diagnostics.Failures.First();

        Assert.Contains(nameof(AccessConnectionTests), entry[3] as string, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Connect_InputChangesDuringProbe_LeavesUnsetTryReserveAccess()
    {
        using Fixture fixture = new();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<bool>.Success(true);
        };
        fixture.View.Host = "first.example";
        Task pending = fixture.View.ConnectCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            fixture.View.Host = "second.example";

            Assert.Null(fixture.Active.TryReserveAccess());
            _ = fixture.View.ConnectCommand.CanExecute(null);
        }
        finally
        {
            release.Set();
        }

        await pending;
    }

    [Fact]
    public async Task Connect_InputChangesDuringProbe_RejectsCanExecute()
    {
        using Fixture fixture = new();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<bool>.Success(true);
        };
        fixture.View.Host = "first.example";
        Task pending = fixture.View.ConnectCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            fixture.View.Host = "second.example";
            _ = fixture.Active.TryReserveAccess();

            Assert.False(fixture.View.ConnectCommand.CanExecute(null));
        }
        finally
        {
            release.Set();
        }

        await pending;
    }

    [Fact]
    public async Task Connect_InputChangesDuringProbe_LeavesUnsetDestination()
    {
        using Fixture fixture = new();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<bool>.Success(true);
        };
        fixture.View.Host = "first.example";
        Task pending = fixture.View.ConnectCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            fixture.View.Host = "second.example";
            _ = fixture.Active.TryReserveAccess();
            _ = fixture.View.ConnectCommand.CanExecute(null);
        }
        finally
        {
            release.Set();
        }

        await pending;

        Assert.Null(fixture.Active.Destination);
    }

    [Fact]
    public async Task Connect_InputChangesDuringProbe_LeavesUnsetServerHost()
    {
        using Fixture fixture = new();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<bool>.Success(true);
        };
        fixture.View.Host = "first.example";
        Task pending = fixture.View.ConnectCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            fixture.View.Host = "second.example";
            _ = fixture.Active.TryReserveAccess();
            _ = fixture.View.ConnectCommand.CanExecute(null);
        }
        finally
        {
            release.Set();
        }

        await pending;

        Assert.Null(fixture.Settings.Value.ServerHost);
    }

    [Fact]
    public async Task Connect_InputChangesDuringProbe_MatchesCalls()
    {
        using Fixture fixture = new();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<bool>.Success(true);
        };
        fixture.View.Host = "first.example";
        Task pending = fixture.View.ConnectCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            fixture.View.Host = "second.example";
            _ = fixture.Active.TryReserveAccess();
            _ = fixture.View.ConnectCommand.CanExecute(null);
        }
        finally
        {
            release.Set();
        }

        await pending;

        Assert.Equal(1, fixture.Probe.Calls);
    }

    [Fact]
    public async Task ChooseLanguage_NewCulture_MatchesEnglishConnectionStatus()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "server.example" });
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            fixture.View.ChooseLanguageCommand.Execute("en");
            await fixture.View.SaveCommand.ExecuteAsync(null);

            Assert.Equal("Offline", fixture.View.StatusText);
        }
        finally
        {
            UiLanguage.Apply(previous.TwoLetterISOLanguageName);
        }
    }

    [Fact]
    public async Task ChooseLanguage_NewCulture_MatchesSpanishConnectionStatus()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "server.example" });
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            fixture.View.ChooseLanguageCommand.Execute("en");
            await fixture.View.SaveCommand.ExecuteAsync(null);
            fixture.View.ChooseLanguageCommand.Execute("es");
            await fixture.View.SaveCommand.ExecuteAsync(null);

            Assert.Equal("Sin conexión", fixture.View.StatusText);
        }
        finally
        {
            UiLanguage.Apply(previous.TwoLetterISOLanguageName);
        }
    }

    [Fact]
    public async Task ChooseLanguage_NewCulture_MatchesServerHost()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "server.example" });
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            fixture.View.ChooseLanguageCommand.Execute("en");
            await fixture.View.SaveCommand.ExecuteAsync(null);
            fixture.View.ChooseLanguageCommand.Execute("es");
            await fixture.View.SaveCommand.ExecuteAsync(null);

            Assert.Equal("server.example", fixture.Settings.Value.ServerHost);
        }
        finally
        {
            UiLanguage.Apply(previous.TwoLetterISOLanguageName);
        }
    }

    [Fact]
    public async Task Check_ChangedDestinationThenCancel_ConfirmsIsCandidateVerified()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        Assert.True(fixture.View.IsCandidateVerified);
    }

    [Fact]
    public async Task Check_ChangedDestinationThenCancel_RejectsIsCandidateVerified()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        fixture.View.Port = "8082";

        Assert.False(fixture.View.IsCandidateVerified);
    }

    [Fact]
    public async Task Check_ChangedDestinationThenCancel_RejectsCanExecute()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        fixture.View.Port = "8082";

        Assert.False(fixture.View.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task Check_ChangedDestinationThenCancel_LeavesEmptyHost()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        fixture.View.Port = "8082";
        _ = fixture.View.SaveCommand.CanExecute(null);

        fixture.View.DiscardEdits();

        Assert.Empty(fixture.View.Host);
    }

    [Fact]
    public async Task Check_ChangedDestinationThenCancel_MatchesPort()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        fixture.View.Port = "8082";
        _ = fixture.View.SaveCommand.CanExecute(null);

        fixture.View.DiscardEdits();

        Assert.Equal("8081", fixture.View.Port);
    }

    [Fact]
    public async Task Check_ChangedDestinationThenCancel_LeavesUnsetDestination()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        fixture.View.Port = "8082";
        _ = fixture.View.SaveCommand.CanExecute(null);

        fixture.View.DiscardEdits();

        Assert.Null(fixture.Active.Destination);
    }

    [Fact]
    public async Task Check_ChangedDestinationThenCancel_LeavesUnsetServerHost()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        fixture.View.Port = "8082";
        _ = fixture.View.SaveCommand.CanExecute(null);

        fixture.View.DiscardEdits();

        Assert.Null(fixture.Settings.Value.ServerHost);
    }

    [Fact]
    public async Task Save_LanguageOnlyWithoutServer_MatchesLanguage()
    {
        using Fixture fixture = new();
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            fixture.View.ChooseLanguageCommand.Execute("en");

            Assert.Equal("es", fixture.Settings.Value.Language);
        }
        finally
        {
            UiLanguage.Apply(previous.TwoLetterISOLanguageName);
        }
    }

    [Fact]
    public async Task Save_LanguageOnlyWithoutServer_MatchesSettingsLanguage()
    {
        using Fixture fixture = new();
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            fixture.View.ChooseLanguageCommand.Execute("en");

            await fixture.View.SaveCommand.ExecuteAsync(null);

            Assert.Equal("en", fixture.Settings.Value.Language);
        }
        finally
        {
            UiLanguage.Apply(previous.TwoLetterISOLanguageName);
        }
    }

    [Fact]
    public async Task Save_LanguageOnlyWithoutServer_MatchesCalls()
    {
        using Fixture fixture = new();
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            fixture.View.ChooseLanguageCommand.Execute("en");

            await fixture.View.SaveCommand.ExecuteAsync(null);

            Assert.Equal(0, fixture.Probe.Calls);
        }
        finally
        {
            UiLanguage.Apply(previous.TwoLetterISOLanguageName);
        }
    }

    [Fact]
    public async Task Save_LanguageOnlyWithoutServer_LeavesUnsetDestination()
    {
        using Fixture fixture = new();
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            fixture.View.ChooseLanguageCommand.Execute("en");

            await fixture.View.SaveCommand.ExecuteAsync(null);

            Assert.Null(fixture.Active.Destination);
        }
        finally
        {
            UiLanguage.Apply(previous.TwoLetterISOLanguageName);
        }
    }

    [Fact]
    public async Task Initialize_SavedServerDoesNotRespond_ConfirmsCanExecute()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example", ServerPort = 8801 });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = candidate => candidate is ClientNetTcpTransport { Destination.Host: "old.example" }
            ? FinishAfterRelease(started, release) : ClientResult<bool>.Success(true);

        Task initial = fixture.View.InitializeAsync();
        Task edited;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "127.0.0.1";
            fixture.View.Port = "8081";

            Assert.True(fixture.View.ConnectCommand.CanExecute(null));
            edited = fixture.View.ConnectCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(initial, edited);
        await fixture.View.SaveCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Initialize_SavedServerDoesNotRespond_ConfirmsIsCancellationRequested()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example", ServerPort = 8801 });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = candidate => candidate is ClientNetTcpTransport { Destination.Host: "old.example" }
            ? FinishAfterRelease(started, release) : ClientResult<bool>.Success(true);

        Task initial = fixture.View.InitializeAsync();
        Task edited;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            CancellationToken obsolete = fixture.Probe.LastCancellation;
            fixture.View.Host = "127.0.0.1";
            fixture.View.Port = "8081";
            _ = fixture.View.ConnectCommand.CanExecute(null);
            edited = fixture.View.ConnectCommand.ExecuteAsync(null);

            Assert.True(obsolete.IsCancellationRequested);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(initial, edited);
        await fixture.View.SaveCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Initialize_SavedServerDoesNotRespond_MatchesCalls()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example", ServerPort = 8801 });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = candidate => candidate is ClientNetTcpTransport { Destination.Host: "old.example" }
            ? FinishAfterRelease(started, release) : ClientResult<bool>.Success(true);

        Task initial = fixture.View.InitializeAsync();
        Task edited;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "127.0.0.1";
            fixture.View.Port = "8081";
            _ = fixture.View.ConnectCommand.CanExecute(null);
            edited = fixture.View.ConnectCommand.ExecuteAsync(null);

            Assert.Equal(1, fixture.Probe.Calls);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(initial, edited);
        await fixture.View.SaveCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Initialize_SavedServerDoesNotRespond_ConfirmsIsCandidateVerified()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example", ServerPort = 8801 });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = candidate => candidate is ClientNetTcpTransport { Destination.Host: "old.example" }
            ? FinishAfterRelease(started, release) : ClientResult<bool>.Success(true);

        Task initial = fixture.View.InitializeAsync();
        Task edited;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "127.0.0.1";
            fixture.View.Port = "8081";
            _ = fixture.View.ConnectCommand.CanExecute(null);
            edited = fixture.View.ConnectCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(initial, edited);

        Assert.True(fixture.View.IsCandidateVerified);
        await fixture.View.SaveCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Initialize_SavedServerDoesNotRespond_LeavesUnsetDestination()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example", ServerPort = 8801 });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = candidate => candidate is ClientNetTcpTransport { Destination.Host: "old.example" }
            ? FinishAfterRelease(started, release) : ClientResult<bool>.Success(true);

        Task initial = fixture.View.InitializeAsync();
        Task edited;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "127.0.0.1";
            fixture.View.Port = "8081";
            _ = fixture.View.ConnectCommand.CanExecute(null);
            edited = fixture.View.ConnectCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(initial, edited);

        Assert.Null(fixture.Active.Destination);
        await fixture.View.SaveCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Initialize_SavedServerDoesNotRespond_MatchesServerHost()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example", ServerPort = 8801 });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = candidate => candidate is ClientNetTcpTransport { Destination.Host: "old.example" }
            ? FinishAfterRelease(started, release) : ClientResult<bool>.Success(true);

        Task initial = fixture.View.InitializeAsync();
        Task edited;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "127.0.0.1";
            fixture.View.Port = "8081";
            _ = fixture.View.ConnectCommand.CanExecute(null);
            edited = fixture.View.ConnectCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(initial, edited);

        Assert.Equal("old.example", fixture.Settings.Value.ServerHost);
        await fixture.View.SaveCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Initialize_SavedServerDoesNotRespond_MatchesDestination()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example", ServerPort = 8801 });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = candidate => candidate is ClientNetTcpTransport { Destination.Host: "old.example" }
            ? FinishAfterRelease(started, release) : ClientResult<bool>.Success(true);

        Task initial = fixture.View.InitializeAsync();
        Task edited;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "127.0.0.1";
            fixture.View.Port = "8081";
            _ = fixture.View.ConnectCommand.CanExecute(null);
            edited = fixture.View.ConnectCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(initial, edited);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal("127.0.0.1:8081", fixture.Active.Destination?.ToString());
    }

    [Fact]
    public async Task Initialize_SavedServerDoesNotRespond_MatchesSettingsServerHost()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example", ServerPort = 8801 });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = candidate => candidate is ClientNetTcpTransport { Destination.Host: "old.example" }
            ? FinishAfterRelease(started, release) : ClientResult<bool>.Success(true);

        Task initial = fixture.View.InitializeAsync();
        Task edited;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "127.0.0.1";
            fixture.View.Port = "8081";
            _ = fixture.View.ConnectCommand.CanExecute(null);
            edited = fixture.View.ConnectCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(initial, edited);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal("127.0.0.1", fixture.Settings.Value.ServerHost);
    }

    [Fact]
    public async Task Initialize_SavedServerDoesNotRespond_MatchesServerPort()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example", ServerPort = 8801 });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = candidate => candidate is ClientNetTcpTransport { Destination.Host: "old.example" }
            ? FinishAfterRelease(started, release) : ClientResult<bool>.Success(true);

        Task initial = fixture.View.InitializeAsync();
        Task edited;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "127.0.0.1";
            fixture.View.Port = "8081";
            _ = fixture.View.ConnectCommand.CanExecute(null);
            edited = fixture.View.ConnectCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(initial, edited);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal(8081, fixture.Settings.Value.ServerPort);
    }

    [Fact]
    public async Task Initialize_SavedServerDoesNotRespond_MatchesWrites()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example", ServerPort = 8801 });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = candidate => candidate is ClientNetTcpTransport { Destination.Host: "old.example" }
            ? FinishAfterRelease(started, release) : ClientResult<bool>.Success(true);

        Task initial = fixture.View.InitializeAsync();
        Task edited;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "127.0.0.1";
            fixture.View.Port = "8081";
            _ = fixture.View.ConnectCommand.CanExecute(null);
            edited = fixture.View.ConnectCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(initial, edited);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal(1, fixture.Settings.Writes);
    }

    [Fact]
    public async Task Initialize_CancelDuringProbe_RejectsIsChecking()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task initial = fixture.View.InitializeAsync();

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.CancelCheckCommand.Execute(null);

            Assert.False(fixture.View.IsChecking);
        }
        finally
        {
            release.Set();
        }

        await initial;
    }

    [Fact]
    public async Task Initialize_CancelDuringProbe_ConfirmsIsCancellationRequested()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task initial = fixture.View.InitializeAsync();

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.CancelCheckCommand.Execute(null);

            Assert.True(fixture.Probe.LastCancellation.IsCancellationRequested);
        }
        finally
        {
            release.Set();
        }

        await initial;
    }

    [Fact]
    public async Task Initialize_CancelDuringProbe_LeavesUnsetDestination()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task initial = fixture.View.InitializeAsync();

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.CancelCheckCommand.Execute(null);
        }
        finally
        {
            release.Set();
        }

        await initial;

        Assert.Null(fixture.Active.Destination);
    }

    [Fact]
    public async Task Initialize_CancelDuringProbe_MatchesServerHost()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task initial = fixture.View.InitializeAsync();

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.CancelCheckCommand.Execute(null);
        }
        finally
        {
            release.Set();
        }

        await initial;

        Assert.Equal("old.example", fixture.Settings.Value.ServerHost);
    }

    [Fact]
    public async Task Initialize_CancelDuringProbe_MatchesWrites()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task initial = fixture.View.InitializeAsync();

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.CancelCheckCommand.Execute(null);
        }
        finally
        {
            release.Set();
        }

        await initial;

        Assert.Equal(0, fixture.Settings.Writes);
    }

    [Fact]
    public async Task Dispose_PendingSavedDestination_ConfirmsIsCancellationRequested()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task initial = fixture.View.InitializeAsync();

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Dispose();

            Assert.True(fixture.Probe.LastCancellation.IsCancellationRequested);
        }
        finally
        {
            release.Set();
        }

        await initial;
    }

    [Fact]
    public async Task Dispose_PendingSavedDestination_LeavesUnsetDestination()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task initial = fixture.View.InitializeAsync();

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Dispose();
        }
        finally
        {
            release.Set();
        }

        await initial;

        Assert.Null(fixture.Active.Destination);
    }

    [Fact]
    public async Task Dispose_PendingSavedDestination_MatchesWrites()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "old.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task initial = fixture.View.InitializeAsync();

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Dispose();
        }
        finally
        {
            release.Set();
        }

        await initial;

        Assert.Equal(0, fixture.Settings.Writes);
    }

    [Fact]
    public async Task Initialize_ClosingFlyout_MatchesDestination()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task initialize = fixture.View.InitializeAsync();

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "pending.example";
            fixture.View.DiscardEdits();
        }
        finally
        {
            release.Set();
        }

        await initialize;

        Assert.Equal("saved.example", fixture.Active.Destination?.Host);
    }

    [Fact]
    public async Task Initialize_ClosingFlyout_MatchesHost()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task initialize = fixture.View.InitializeAsync();

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "pending.example";
            fixture.View.DiscardEdits();
        }
        finally
        {
            release.Set();
        }

        await initialize;

        Assert.Equal("saved.example", fixture.View.Host);
    }

    [Fact]
    public async Task Initialize_ClosingFlyout_MatchesWrites()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task initialize = fixture.View.InitializeAsync();

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.Host = "pending.example";
            fixture.View.DiscardEdits();
        }
        finally
        {
            release.Set();
        }

        await initialize;

        Assert.Equal(0, fixture.Settings.Writes);
    }

    [Fact]
    public async Task Save_CancelDuringRecheck_LeavesUnsetTryReserveAccess()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task save = fixture.View.SaveCommand.ExecuteAsync(null);

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.DiscardEdits();

            Assert.Null(fixture.Active.TryReserveAccess());
        }
        finally
        {
            release.Set();
        }

        await save;
    }

    [Fact]
    public async Task Save_CancelDuringRecheck_MatchesDestination()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task save = fixture.View.SaveCommand.ExecuteAsync(null);

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.DiscardEdits();
            _ = fixture.Active.TryReserveAccess();
        }
        finally
        {
            release.Set();
        }

        await save;

        Assert.Equal("first.example", fixture.Active.Destination?.Host);
    }

    [Fact]
    public async Task Save_CancelDuringRecheck_MatchesHost()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task save = fixture.View.SaveCommand.ExecuteAsync(null);

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.DiscardEdits();
            _ = fixture.Active.TryReserveAccess();
        }
        finally
        {
            release.Set();
        }

        await save;

        Assert.Equal("first.example", fixture.View.Host);
    }

    [Fact]
    public async Task Save_CancelDuringRecheck_MatchesWrites()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task save = fixture.View.SaveCommand.ExecuteAsync(null);

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.DiscardEdits();
            _ = fixture.Active.TryReserveAccess();
        }
        finally
        {
            release.Set();
        }

        await save;

        Assert.Equal(0, fixture.Settings.Writes);
    }

    [Fact]
    public async Task Save_CancelDuringRecheck_MatchesCalls()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        Task save = fixture.View.SaveCommand.ExecuteAsync(null);

        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.DiscardEdits();
            _ = fixture.Active.TryReserveAccess();
        }
        finally
        {
            release.Set();
        }

        await save;

        Assert.Equal(0, fixture.ChannelCleaner.Calls);
    }

    [Fact]
    public async Task Save_CloseAfterCommit_MatchesHost()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        TaskCompletionSource cleanup = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        fixture.ChannelCleaner.Run = () => FinishAfterRelease(cleanup, release);
        Task save = fixture.View.SaveCommand.ExecuteAsync(null);

        try
        {
            await cleanup.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.DiscardEdits();

            Assert.Equal("second.example", fixture.View.Host);
        }
        finally
        {
            release.Set();
        }

        await save;
    }

    [Fact]
    public async Task Save_CloseAfterCommit_MatchesServerHost()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        TaskCompletionSource cleanup = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        fixture.ChannelCleaner.Run = () => FinishAfterRelease(cleanup, release);
        Task save = fixture.View.SaveCommand.ExecuteAsync(null);

        try
        {
            await cleanup.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.DiscardEdits();
        }
        finally
        {
            release.Set();
        }

        await save;

        Assert.Equal("second.example", fixture.Settings.Value.ServerHost);
    }

    [Fact]
    public async Task Save_CloseAfterCommit_MatchesDestination()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        TaskCompletionSource cleanup = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        fixture.ChannelCleaner.Run = () => FinishAfterRelease(cleanup, release);
        Task save = fixture.View.SaveCommand.ExecuteAsync(null);

        try
        {
            await cleanup.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.DiscardEdits();
        }
        finally
        {
            release.Set();
        }

        await save;

        Assert.Equal("second.example", fixture.Active.Destination?.Host);
    }

    [Fact]
    public async Task Save_CloseAfterCommit_MatchesWrites()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        TaskCompletionSource cleanup = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        fixture.ChannelCleaner.Run = () => FinishAfterRelease(cleanup, release);
        Task save = fixture.View.SaveCommand.ExecuteAsync(null);

        try
        {
            await cleanup.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.DiscardEdits();
        }
        finally
        {
            release.Set();
        }

        await save;

        Assert.Equal(1, fixture.Settings.Writes);
    }

    [Fact]
    public async Task Save_CloseAfterCommit_MatchesCalls()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        TaskCompletionSource cleanup = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        fixture.ChannelCleaner.Run = () => FinishAfterRelease(cleanup, release);
        Task save = fixture.View.SaveCommand.ExecuteAsync(null);

        try
        {
            await cleanup.Task.WaitAsync(TimeSpan.FromSeconds(5));
            fixture.View.DiscardEdits();
        }
        finally
        {
            release.Set();
        }

        await save;

        Assert.Equal(1, fixture.ChannelCleaner.Calls);
    }

    [Fact]
    public async Task Save_AuthenticationAlreadyReserved_ReturnsOperation()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        using TransportOperation? operation = fixture.Active.TryReserveAccess();

        Assert.NotNull(operation);
    }

    [Fact]
    public async Task Save_AuthenticationAlreadyReserved_ConfirmsIsCandidateVerified()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        using TransportOperation? operation = fixture.Active.TryReserveAccess();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.True(fixture.View.IsCandidateVerified);
    }

    [Fact]
    public async Task Save_AuthenticationAlreadyReserved_MatchesDestination()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        using TransportOperation? operation = fixture.Active.TryReserveAccess();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal("first.example", fixture.Active.Destination?.Host);
    }

    [Fact]
    public async Task Save_AuthenticationAlreadyReserved_MatchesWrites()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        using TransportOperation? operation = fixture.Active.TryReserveAccess();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal(0, fixture.Settings.Writes);
    }

    [Fact]
    public async Task Save_AuthenticationAlreadyReserved_MatchesCalls()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        using TransportOperation? operation = fixture.Active.TryReserveAccess();
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal(0, fixture.ChannelCleaner.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Save_WithExternalField_MatchesServerHost(bool externalHost)
    {
        using Fixture fixture = new(externalHost ? "managed.example" : null, externalHost ? null : "7777",
            new UserSettings { ServerHost = "local.example", ServerPort = 8081 });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "changed.example";
        fixture.View.Port = "9090";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal(externalHost ? "local.example" : "changed.example", fixture.Settings.Value.ServerHost);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Save_WithExternalField_MatchesServerPort(bool externalHost)
    {
        using Fixture fixture = new(externalHost ? "managed.example" : null, externalHost ? null : "7777",
            new UserSettings { ServerHost = "local.example", ServerPort = 8081 });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "changed.example";
        fixture.View.Port = "9090";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal(externalHost ? 9090 : 8081, fixture.Settings.Value.ServerPort);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Save_WithExternalField_MatchesDestination(bool externalHost)
    {
        using Fixture fixture = new(externalHost ? "managed.example" : null, externalHost ? null : "7777",
            new UserSettings { ServerHost = "local.example", ServerPort = 8081 });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "changed.example";
        fixture.View.Port = "9090";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal(externalHost ? "managed.example:9090" : "changed.example:7777",
            fixture.Active.Destination?.ToString());
    }

    [Fact]
    public async Task PrepareToCloseAsync_SavedDestinationPending_ConfirmsIsChecking()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session), new AccountStub(), fixture.View);
        access.OnNavigatedTo();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(access.Connection.IsChecking);

        Task closing = access.PrepareToCloseAsync();
        try
        {
        }
        finally
        {
            release.Set();
        }

        await closing.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PrepareToCloseAsync_SavedDestinationPending_RejectsIsConnectedStatus()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session), new AccountStub(), fixture.View);
        access.OnNavigatedTo();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(access.Connection.IsConnectedStatus);

        Task closing = access.PrepareToCloseAsync();
        try
        {
        }
        finally
        {
            release.Set();
        }

        await closing.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PrepareToCloseAsync_SavedDestinationPending_RejectsIsOfflineStatus()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session), new AccountStub(), fixture.View);
        access.OnNavigatedTo();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(access.Connection.IsOfflineStatus);

        Task closing = access.PrepareToCloseAsync();
        try
        {
        }
        finally
        {
            release.Set();
        }

        await closing.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PrepareToCloseAsync_SavedDestinationPending_ConfirmsIsClosing()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session), new AccountStub(), fixture.View);
        access.OnNavigatedTo();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Task closing = access.PrepareToCloseAsync();
        try
        {
            Assert.True(access.IsClosing);
        }
        finally
        {
            release.Set();
        }

        await closing.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PrepareToCloseAsync_SavedDestinationPending_ConfirmsIsCancellationRequested()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session), new AccountStub(), fixture.View);
        access.OnNavigatedTo();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Task closing = access.PrepareToCloseAsync();
        try
        {
            Assert.True(fixture.Probe.LastCancellation.IsCancellationRequested);
        }
        finally
        {
            release.Set();
        }

        await closing.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PrepareToCloseAsync_SavedDestinationPending_RejectsIsCompleted()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session), new AccountStub(), fixture.View);
        access.OnNavigatedTo();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Task closing = access.PrepareToCloseAsync();
        try
        {
            Assert.False(closing.IsCompleted);
        }
        finally
        {
            release.Set();
        }

        await closing.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PrepareToCloseAsync_SavedDestinationPending_ConfirmsIsOfflineStatus()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session), new AccountStub(), fixture.View);
        access.OnNavigatedTo();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Task closing = access.PrepareToCloseAsync();
        try
        {
        }
        finally
        {
            release.Set();
        }

        await closing.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(access.Connection.IsOfflineStatus);
    }

    [Fact]
    public async Task PrepareToCloseAsync_SavedDestinationPending_LeavesUnsetDestination()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ => FinishAfterRelease(started, release);
        AccessViewModel access = new(new AccessContext(new AccessStub(), new(new Navigator(), fixture.Ui),
            fixture.Session), new AccountStub(), fixture.View);
        access.OnNavigatedTo();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Task closing = access.PrepareToCloseAsync();
        try
        {
        }
        finally
        {
            release.Set();
        }

        await closing.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Null(fixture.Active.Destination);
    }

    [Fact]
    public async Task PrepareToCloseAsync_GuestCompletesDuringShutdown_RejectsIsCompleted()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        await fixture.View.InitializeAsync();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AccessStub coordinator = new();
        coordinator.Guest = () =>
        {
            FinishAfterRelease(started, release);
            UserSession session = new()
            {
                PlayerId = Guid.NewGuid(),
                Username = "Guest",
                Token = "test-session",
                IsGuest = true,
                ExpiresAt = DateTime.UtcNow.AddMinutes(5)
            };
            if (!fixture.Session.TrySetSession(session, fixture.Session.Version))
            {
                throw new InvalidOperationException("The guest fixture could not prepare a replacement session.");
            }
            return ClientResult<UserSession>.Success(session);
        };
        Navigator navigator = new();
        AccessViewModel access = new(new AccessContext(coordinator, new(navigator, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        Task guest = access.GuestCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Task closing = access.PrepareToCloseAsync();
        try
        {
            Assert.False(closing.IsCompleted);
        }
        finally
        {
            release.Set();
        }

        await guest.WaitAsync(TimeSpan.FromSeconds(5));
        await closing.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PrepareToCloseAsync_GuestCompletesDuringShutdown_RejectsCanAuthenticate()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        await fixture.View.InitializeAsync();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AccessStub coordinator = new();
        coordinator.Guest = () =>
        {
            FinishAfterRelease(started, release);
            UserSession session = new()
            {
                PlayerId = Guid.NewGuid(),
                Username = "Guest",
                Token = "test-session",
                IsGuest = true,
                ExpiresAt = DateTime.UtcNow.AddMinutes(5)
            };
            if (!fixture.Session.TrySetSession(session, fixture.Session.Version))
            {
                throw new InvalidOperationException("The guest fixture could not prepare a replacement session.");
            }
            return ClientResult<UserSession>.Success(session);
        };
        Navigator navigator = new();
        AccessViewModel access = new(new AccessContext(coordinator, new(navigator, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        Task guest = access.GuestCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Task closing = access.PrepareToCloseAsync();
        try
        {
            Assert.False(access.CanAuthenticate);
        }
        finally
        {
            release.Set();
        }

        await guest.WaitAsync(TimeSpan.FromSeconds(5));
        await closing.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PrepareToCloseAsync_GuestCompletesDuringShutdown_MatchesLoggedOutGeneration()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        await fixture.View.InitializeAsync();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AccessStub coordinator = new();
        coordinator.Guest = () =>
        {
            FinishAfterRelease(started, release);
            UserSession session = new()
            {
                PlayerId = Guid.NewGuid(),
                Username = "Guest",
                Token = "test-session",
                IsGuest = true,
                ExpiresAt = DateTime.UtcNow.AddMinutes(5)
            };
            if (!fixture.Session.TrySetSession(session, fixture.Session.Version))
            {
                throw new InvalidOperationException("The guest fixture could not prepare a replacement session.");
            }
            return ClientResult<UserSession>.Success(session);
        };
        Navigator navigator = new();
        AccessViewModel access = new(new AccessContext(coordinator, new(navigator, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        Task guest = access.GuestCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Task closing = access.PrepareToCloseAsync();
        try
        {
        }
        finally
        {
            release.Set();
        }

        await guest.WaitAsync(TimeSpan.FromSeconds(5));
        await closing.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(fixture.Session.Generation, coordinator.LoggedOutGeneration);
    }

    [Fact]
    public async Task PrepareToCloseAsync_GuestCompletesDuringShutdown_ReturnsLoggedOutGeneration()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        await fixture.View.InitializeAsync();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AccessStub coordinator = new();
        coordinator.Guest = () =>
        {
            FinishAfterRelease(started, release);
            UserSession session = new()
            {
                PlayerId = Guid.NewGuid(),
                Username = "Guest",
                Token = "test-session",
                IsGuest = true,
                ExpiresAt = DateTime.UtcNow.AddMinutes(5)
            };
            if (!fixture.Session.TrySetSession(session, fixture.Session.Version))
            {
                throw new InvalidOperationException("The guest fixture could not prepare a replacement session.");
            }
            return ClientResult<UserSession>.Success(session);
        };
        Navigator navigator = new();
        AccessViewModel access = new(new AccessContext(coordinator, new(navigator, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        Task guest = access.GuestCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Task closing = access.PrepareToCloseAsync();
        try
        {
        }
        finally
        {
            release.Set();
        }

        await guest.WaitAsync(TimeSpan.FromSeconds(5));
        await closing.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.NotNull(coordinator.LoggedOutGeneration);
    }

    [Fact]
    public async Task PrepareToCloseAsync_GuestCompletesDuringShutdown_MatchesCurrentPage()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "saved.example" });
        await fixture.View.InitializeAsync();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AccessStub coordinator = new();
        coordinator.Guest = () =>
        {
            FinishAfterRelease(started, release);
            UserSession session = new()
            {
                PlayerId = Guid.NewGuid(),
                Username = "Guest",
                Token = "test-session",
                IsGuest = true,
                ExpiresAt = DateTime.UtcNow.AddMinutes(5)
            };
            if (!fixture.Session.TrySetSession(session, fixture.Session.Version))
            {
                throw new InvalidOperationException("The guest fixture could not prepare a replacement session.");
            }
            return ClientResult<UserSession>.Success(session);
        };
        Navigator navigator = new();
        AccessViewModel access = new(new AccessContext(coordinator, new(navigator, fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);
        Task guest = access.GuestCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Task closing = access.PrepareToCloseAsync();
        try
        {
        }
        finally
        {
            release.Set();
        }

        await guest.WaitAsync(TimeSpan.FromSeconds(5));
        await closing.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(NavigationPage.Access, navigator.CurrentPage);
    }


    [Fact]
    public void AccessViewModel_SessionRecovery_ExposesNoManualControls()
    {
        Assert.DoesNotContain(typeof(AccessViewModel).GetMembers(), member =>
            member.Name.StartsWith("Resume", StringComparison.Ordinal)
            || member.Name.Contains("Token", StringComparison.Ordinal));
    }

    private static ClientResult<bool> FinishAfterRelease(TaskCompletionSource started, ManualResetEventSlim release)
    {
        started.SetResult();
        if (!release.Wait(TimeSpan.FromSeconds(5)))
        {
            throw new TimeoutException("The test did not release the pending operation.");
        }
        return ClientResult<bool>.Success(true);
    }

    internal sealed class Fixture : IDisposable
    {
        private const string HostKey = "VERTIGO_SERVER_HOST";
        private const string PortKey = "VERTIGO_SERVER_PORT";
        private readonly string? _host = Environment.GetEnvironmentVariable(HostKey);
        private readonly string? _port = Environment.GetEnvironmentVariable(PortKey);

        internal Fixture(string? host = null, string? port = null, UserSettings? saved = null)
        {
            Environment.SetEnvironmentVariable(HostKey, host);
            Environment.SetEnvironmentVariable(PortKey, port);
            TextLocalizer text = new();
            Ui = new UiServices(new ClientErrorText(text), text, new Guard());
            Active = new ActiveServerConnection(Session);
            Settings = new SettingsStub { Value = saved ?? new UserSettings() };
            View = new AccessConnectionViewModel(Settings, new PreLoginConnection(Active, Probe, ChannelCleaner), Ui);
        }

        internal PlayerSession Session { get; } = new(TimeProvider.System);
        internal ActiveServerConnection Active { get; }
        internal ProbeStub Probe { get; } = new();
        internal Cleaner ChannelCleaner { get; } = new();
        internal SettingsStub Settings { get; }
        internal UiServices Ui { get; }
        internal AccessConnectionViewModel View { get; }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable(HostKey, _host);
            Environment.SetEnvironmentVariable(PortKey, _port);
        }
    }

    internal sealed class SettingsStub : IUserSettingsStore
    {
        public UserSettings Value { get; set; } = new();
        public bool CanSave { get; set; } = true;
        public int Writes { get; private set; }

        public UserSettings Load()
        {
            return Value;
        }

        public bool TrySave(UserSettings settings)
        {
            if (CanSave)
            {
                Value = settings;
                Writes++;
            }

            return CanSave;
        }

        public bool TrySaveLanguage(string language)
        {
            return TrySave(Value with { Language = language });
        }

        public bool TrySavePreferences(string language, string? host, int? port)
        {
            return TrySave(Value with
            {
                Language = language,
                ServerHost = host ?? Value.ServerHost,
                ServerPort = port ?? Value.ServerPort
            });
        }

        public bool TrySaveDestination(string? host, int? port)
        {
            return TrySave(Value with { ServerHost = host ?? Value.ServerHost, ServerPort = port ?? Value.ServerPort });
        }
    }

    private sealed class ProbeDiagnostics : EventListener
    {
        internal ConcurrentQueue<object?[]> Failures { get; } = new();

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (eventSource.Name == "Vertigo-Client")
            {
                EnableEvents(eventSource, EventLevel.Error);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventArgs)
        {
            if (eventArgs.EventId == 3105 && eventArgs.Payload is { Count: 4 } payload
                && Equals(payload[0], "ProbeCandidateAsync"))
            {
                Failures.Enqueue(payload.ToArray());
            }
        }
    }

    internal sealed class ProbeStub : IServerAvailabilityProbe
    {
        public int Calls { get; private set; }
        public CancellationToken LastCancellation { get; private set; }

        public Func<IClientNetTcpTransport, ClientResult<bool>> Run { get; set; }
            = _ => ClientResult<bool>.Success(true);

        public ClientResult<bool> Check(IClientNetTcpTransport candidate, CancellationToken cancellation = default)
        {
            LastCancellation = cancellation;
            Calls++;
            return Run(candidate);
        }
    }

    internal sealed class Cleaner : ISessionTransportCleaner
    {
        internal int Calls { get; private set; }
        internal Action? Run { get; set; }

        public void DisconnectAll()
        {
            Calls++;
            Run?.Invoke();
        }
    }

    private sealed class Guard : ISessionGuard
    {
        public bool HasActiveSession()
        {
            return false;
        }
        public bool IsCurrent(long session)
        {
            return false;
        }
        public string? TakeInvalidationMessage()
        {
            return null;
        }
        public void Invalidate(long? session = null, string? messageKey = null)
        {
        }
    }

    internal sealed class AccessStub : ISessionCoordinator
    {
        public AccessChallenge? Challenge { get; init; }
        public AccessChallenge? Replacement { get; init; }
        public ClientResult<AccessChallenge>? ResendFailure { get; init; }
        public Guid ResentOperation { get; private set; }
        public Guid CancelledOperation { get; private set; }
        public Func<AccessConfirmation, ClientResult<SignInStep>>? Confirm { get; set; }
        public int GuestCalls { get; private set; }
        public Func<LoginCredentials, ClientResult<SignInStep>>? Begin { get; set; }
        public ClientResult<SignInStep> BeginSignIn(LoginCredentials request)
        {
            return Begin?.Invoke(request) ?? ClientResult<SignInStep>.Success(new SignInStep { Challenge = Challenge });
        }
        public ClientResult<SignInStep> ConfirmSignIn(AccessConfirmation confirmation)
        {
            return TestValue.Require(Confirm)(confirmation);
        }
        public ClientResult<AccessChallenge> ResendAccess(Guid operationId)
        {
            ResentOperation = operationId;
            return ResendFailure ?? ClientResult<AccessChallenge>.Success(TestValue.Require(Replacement));
        }
        public ClientResult<bool> CancelAccess(Guid operationId)
        {
            CancelledOperation = operationId;
            return ClientResult<bool>.Success(true);
        }
        public Func<ClientResult<UserSession>>? Guest { get; set; }
        public long? LoggedOutGeneration { get; private set; }
        public void InvalidatePendingAccess() { }
        public ClientResult<UserSession> Login(string username, string password)
        {
            throw new NotSupportedException();
        }
        public ClientResult<UserSession> ResumeSession(string token)
        {
            throw new NotSupportedException();
        }
        public ClientResult<bool> Logout(long? generation = null)
        {
            LoggedOutGeneration = generation;
            return ClientResult<bool>.Success(true);
        }
        public ClientResult<UserSession> CreateGuestSession()
        {
            GuestCalls++;
            return Guest?.Invoke() ?? ClientResult<UserSession>.TechnicalFailure(FailureKind.Unexpected);
        }
    }

    internal sealed class AccountStub : IAccountClient
    {
        public AccessChallenge? Challenge { get; init; }
        public AccessConfirmation? Confirmation { get; private set; }
        public ClientResult<AccountSecurityStatus> GetAccountSecurity(string token)
        {
            throw new NotSupportedException();
        }

        public ClientResult<AccountSecurityStep> BeginPasswordChange(PasswordChange change, string token)
        {
            throw new NotSupportedException();
        }

        public ClientResult<AccountSecurityStep> BeginEmailChange(EmailChange change, string token)
        {
            throw new NotSupportedException();
        }

        public ClientResult<AccountSecurityStep> ConfirmSecurityChange(AccessConfirmation confirmation, string token)
        {
            throw new NotSupportedException();
        }

        public ClientResult<AccountSecurityStep> ResendSecurityChange(Guid operationId, string token)
        {
            throw new NotSupportedException();
        }

        public ClientResult<bool> CancelSecurityChange(Guid operationId, string token)
        {
            throw new NotSupportedException();
        }

        public ClientResult<bool> RevokeDeviceTrust(string token)
        {
            throw new NotSupportedException();
        }
        public ClientResult<bool> RegisterAccount(AccountRegistration request)
        {
            throw new NotSupportedException();
        }
        public ClientResult<AccessChallenge> BeginRegistration(AccountRegistration request)
        {
            return Challenge is null ? ClientResult<AccessChallenge>.BusinessFailure(
                    "AccessVerification.DeliveryFailed", "Access.Verification.DeliveryFailed")
                    : ClientResult<AccessChallenge>.Success(Challenge);
        }
        public ClientResult<bool> ConfirmRegistration(AccessConfirmation confirmation)
        {
            Confirmation = confirmation;
            return ClientResult<bool>.Success(true);
        }
        public ClientResult<bool> ChangePassword(PasswordChange change, string token)
        {
            throw new NotSupportedException();
        }
        public ClientResult<bool> UpdateProfile(ProfileUpdate profile, string token)
        {
            throw new NotSupportedException();
        }
    }
}
