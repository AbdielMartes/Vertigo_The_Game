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
    public async Task Register_ChallengeWithLeadingZeroes_ConfirmsThroughSharedFlow()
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
        Assert.False(access.ShowRegistrationForm);
        Assert.False(access.CanAuthenticate);
        Assert.False(access.CanOfferTrust);
        Assert.Empty(access.RegisterPassword);
        Assert.Contains("••••@example.test", access.VerificationAddress);

        access.VerificationCode = "0123457";
        Assert.False(access.CanVerifyCode);
        await access.VerifyCodeCommand.ExecuteAsync(null);
        Assert.Null(accounts.Confirmation);
        access.VerificationCode = "012345";
        Assert.True(access.CanVerifyCode);
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Equal("012345", accounts.Confirmation?.Code);
        Assert.Empty(access.VerificationCode);
        Assert.False(access.IsVerificationOpen);
        Assert.Equal("Builder", access.Username);
        Assert.True(access.ShowSignIn);
        Assert.NotEmpty(access.RegistrationMessage);
    }

    [Fact]
    public async Task Login_ResendAndCancel_ClearCodeAndEndProvisionalAccess()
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
        Assert.Empty(access.Password);
        Assert.True(access.CanResendCode);
        access.VerificationCode = "012345";
        await access.ResendCodeCommand.ExecuteAsync(null);
        Assert.Equal(sessions.Challenge.OperationId, sessions.ResentOperation);
        Assert.Empty(access.VerificationCode);
        Assert.True(access.IsVerificationOpen);

        await access.CancelVerificationCommand.ExecuteAsync(null);
        Assert.False(access.IsVerificationOpen);
        Assert.True(access.ShowSignIn);
        Assert.Equal(sessions.Replacement.OperationId, sessions.CancelledOperation);
        Assert.False(fixture.Session.IsAuthenticated);
        Assert.NotEqual(NavigationPage.Home, navigation.CurrentPage);
    }

    [Fact]
    public async Task Login_CancelWhileConfirmationIsPending_IgnoresLateResult()
    {
        using Fixture fixture = new("127.0.0.1", "20205");
        await fixture.View.InitializeAsync();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AccessStub sessions = new() { Challenge = Challenge() };
        sessions.Confirm = _ =>
        {
            started.SetResult();
            Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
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
        Assert.Empty(access.VerificationCode);
        Assert.NotEqual(NavigationPage.Home, navigation.CurrentPage);
        Assert.False(fixture.Session.IsAuthenticated);
    }

    [Fact]
    public async Task Login_CorrectCodeWithTrustOptIn_StoresTrustAndNavigatesHome()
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
        sessions.Confirm = request =>
        {
            Assert.True(request.HasDeviceTrustConsent);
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
        Assert.False(access.HasDeviceTrustConsent);
        access.HasDeviceTrustConsent = true;
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Equal(NavigationPage.Home, navigation.CurrentPage);
        Assert.False(access.IsVerificationOpen);
        Assert.Equal("test-device", store.Read(TestValue.Require(fixture.Active.Destination), "Builder"));
    }

    [Fact]
    public async Task Login_ExpiredChallengeAndBusinessFailure_AllowsRetryAndCancel()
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
        Assert.NotEmpty(access.ResendStatusText);
        Assert.NotEmpty(access.ExpiryText);
        access.VerificationCode = "012345";
        await access.VerifyCodeCommand.ExecuteAsync(null);
        Assert.True(access.IsVerificationOpen);
        Assert.NotEmpty(access.ErrorMessage);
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
    public async Task VerifiedAccess_DestinationChanged_DiscardsPreviousChallengeAndCode()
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
        access.VerificationCode = "012345";
        await access.GuestCommand.ExecuteAsync(null);
        Assert.Equal(0, sessions.GuestCalls);

        fixture.View.Host = "other.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        await fixture.View.SaveCommand.ExecuteAsync(null);
        Assert.Equal("other.example", fixture.Active.Destination?.Host);
        Assert.False(access.IsVerificationOpen);
        Assert.Empty(access.VerificationCode);
        Assert.Equal(Guid.Empty, sessions.CancelledOperation);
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
    public async Task Access_WithoutDestination_BlocksCommandsUntilVerified()
    {
        using Fixture fixture = new();
        AccessStub access = new();
        AccessViewModel welcome = new(new AccessContext(access, new(new Navigator(), fixture.Ui), fixture.Session),
            new AccountStub(), fixture.View);

        await fixture.View.InitializeAsync();
        await welcome.GuestCommand.ExecuteAsync(null);
        Assert.False(welcome.CanAuthenticate);
        Assert.Equal(0, access.GuestCalls);
        Assert.Equal(0, fixture.Probe.Calls);
        Assert.Equal("8081", fixture.View.Port);

        welcome.Password = "previous-password";
        fixture.View.Host = "127.0.0.1";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        Assert.Null(fixture.Active.Destination);
        Assert.Null(fixture.Settings.Value.ServerHost);
        Assert.False(welcome.CanAuthenticate);
        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.True(welcome.CanAuthenticate);
        Assert.Empty(welcome.Password);
        await welcome.GuestCommand.ExecuteAsync(null);
        Assert.Equal(1, access.GuestCalls);
    }

    [Fact]
    public async Task Initialize_ExternalValuesOverrideSavedPreferences_OnlyProbesOnce()
    {
        using Fixture fixture = new("127.0.0.1", "20205", new UserSettings
        {
            Language = "en", ServerHost = "old.example", ServerPort = 8081
        });
        await fixture.View.InitializeAsync();
        await fixture.View.InitializeAsync();

        Assert.Equal(1, fixture.Probe.Calls);
        Assert.Equal("127.0.0.1:20205", fixture.Active.Destination?.ToString());
        Assert.True(fixture.View.HostExternallyManaged);
        Assert.True(fixture.View.PortExternallyManaged);
        Assert.Equal("old.example", fixture.Settings.Value.ServerHost);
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
    public async Task Connect_SaveErrorOrRejectedProbe_KeepsPreviousVerifiedDestination()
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
        Assert.NotEmpty(fixture.View.ErrorText);
        Assert.Equal(0, fixture.ChannelCleaner.Calls);

        fixture.Probe.Run = _ => ClientResult<bool>.TechnicalFailure(FailureKind.CertificateFailure);
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        Assert.False(fixture.View.IsCandidateVerified);
        Assert.False(fixture.View.SaveCommand.CanExecute(null));
        Assert.Equal("first.example", fixture.Settings.Value.ServerHost);
        Assert.Equal("first.example", fixture.Active.Destination?.Host);
        Assert.True(fixture.View.CanAuthenticate);
    }

    [Fact]
    public async Task Connect_UnexpectedProbeFailure_RecordsOnlySafeDiagnostic()
    {
        const string InternalDetail = "private probe detail";
        using Fixture fixture = new();
        using ProbeDiagnostics diagnostics = new();
        fixture.View.Host = "test.example";
        fixture.Probe.Run = _ => throw new ArgumentException(InternalDetail);

        await fixture.View.ConnectCommand.ExecuteAsync(null);

        Assert.NotEmpty(fixture.View.ErrorText);
        Assert.DoesNotContain(InternalDetail, fixture.View.ErrorText);
        Assert.False(fixture.View.IsCandidateVerified);
        var entry = Assert.Single(diagnostics.Failures);
        Assert.Equal("ProbeCandidateAsync", entry[0]);
        Assert.Equal(nameof(ArgumentException), entry[1]);
        Assert.DoesNotContain(InternalDetail, entry.OfType<string>());
    }

    [Fact]
    public async Task Connect_InputChangesDuringProbe_DiscardsResultAndBlocksConcurrentAuth()
    {
        using Fixture fixture = new();
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Probe.Run = _ =>
        {
            started.SetResult();
            Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
            return ClientResult<bool>.Success(true);
        };
        fixture.View.Host = "first.example";
        Task pending = fixture.View.ConnectCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            fixture.View.Host = "second.example";
            Assert.Null(fixture.Active.TryReserveAccess());
            Assert.False(fixture.View.ConnectCommand.CanExecute(null));
        }
        finally
        {
            release.Set();
        }

        await pending;

        Assert.Null(fixture.Active.Destination);
        Assert.Null(fixture.Settings.Value.ServerHost);
        Assert.Equal(1, fixture.Probe.Calls);
    }

    [Fact]
    public async Task ChooseLanguage_NewCulture_LocalizesMenuAndKeepsDestination()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "server.example" });
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            fixture.View.ChooseLanguageCommand.Execute("en");
            await fixture.View.SaveCommand.ExecuteAsync(null);
            Assert.Equal("Check connection", fixture.View.ConnectText);
            fixture.View.ChooseLanguageCommand.Execute("es");
            await fixture.View.SaveCommand.ExecuteAsync(null);
            Assert.Equal("Comprobar conexión", fixture.View.ConnectText);
            Assert.Equal("server.example", fixture.Settings.Value.ServerHost);
        }
        finally
        {
            UiLanguage.Apply(previous.TwoLetterISOLanguageName);
        }
    }

    [Fact]
    public async Task Check_ChangedDestinationThenCancel_DoesNotPersistOrActivate()
    {
        using Fixture fixture = new();
        fixture.View.Host = "first.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);
        Assert.True(fixture.View.IsCandidateVerified);
        fixture.View.Port = "8082";
        Assert.False(fixture.View.IsCandidateVerified);
        Assert.False(fixture.View.SaveCommand.CanExecute(null));

        fixture.View.DiscardEdits();

        Assert.Empty(fixture.View.Host);
        Assert.Equal("8081", fixture.View.Port);
        Assert.Null(fixture.Active.Destination);
        Assert.Null(fixture.Settings.Value.ServerHost);
    }

    [Fact]
    public async Task Save_LanguageOnlyWithoutServer_DoesNotProbe()
    {
        using Fixture fixture = new();
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            fixture.View.ChooseLanguageCommand.Execute("en");
            Assert.Equal("es", fixture.Settings.Value.Language);

            await fixture.View.SaveCommand.ExecuteAsync(null);

            Assert.Equal("en", fixture.Settings.Value.Language);
            Assert.Equal(0, fixture.Probe.Calls);
            Assert.Null(fixture.Active.Destination);
        }
        finally
        {
            UiLanguage.Apply(previous.TwoLetterISOLanguageName);
        }
    }

    [Fact]
    public async Task Initialize_SavedServerDoesNotRespond_AllowsTestingEditedDestination()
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
            Assert.True(fixture.View.ConnectCommand.CanExecute(null));
            edited = fixture.View.ConnectCommand.ExecuteAsync(null);
            Assert.True(obsolete.IsCancellationRequested);
            Assert.Equal(1, fixture.Probe.Calls);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(initial, edited);
        Assert.True(fixture.View.IsCandidateVerified);
        Assert.Null(fixture.Active.Destination);
        Assert.Equal("old.example", fixture.Settings.Value.ServerHost);
        await fixture.View.SaveCommand.ExecuteAsync(null);
        Assert.Equal("127.0.0.1:8081", fixture.Active.Destination?.ToString());
        Assert.Equal("127.0.0.1", fixture.Settings.Value.ServerHost);
        Assert.Equal(8081, fixture.Settings.Value.ServerPort);
        Assert.Equal(1, fixture.Settings.Writes);
    }

    [Fact]
    public async Task Initialize_CancelDuringProbe_LeavesSavedSettingsAndIgnoresLateSuccess()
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
            Assert.True(fixture.Probe.LastCancellation.IsCancellationRequested);
        }
        finally
        {
            release.Set();
        }

        await initial;
        Assert.Null(fixture.Active.Destination);
        Assert.Equal("old.example", fixture.Settings.Value.ServerHost);
        Assert.Equal(0, fixture.Settings.Writes);
    }

    [Fact]
    public async Task Dispose_PendingSavedDestination_RequestsCancellationAndDoesNotActivate()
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
        Assert.Null(fixture.Active.Destination);
        Assert.Equal(0, fixture.Settings.Writes);
    }

    [Fact]
    public async Task Initialize_ClosingFlyout_DoesNotCancelSavedDestination()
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
        Assert.Equal("saved.example", fixture.View.Host);
        Assert.Equal(0, fixture.Settings.Writes);
    }

    [Fact]
    public async Task Save_CancelDuringRecheck_DoesNotChangePreferencesOrDisconnect()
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
        Assert.Equal("first.example", fixture.Active.Destination?.Host);
        Assert.Equal("first.example", fixture.View.Host);
        Assert.Equal(0, fixture.Settings.Writes);
        Assert.Equal(0, fixture.ChannelCleaner.Calls);
    }

    [Fact]
    public async Task Save_CloseAfterCommit_KeepsPersistedAndActiveDestination()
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
        Assert.Equal("second.example", fixture.Settings.Value.ServerHost);
        Assert.Equal("second.example", fixture.Active.Destination?.Host);
        Assert.Equal(1, fixture.Settings.Writes);
        Assert.Equal(1, fixture.ChannelCleaner.Calls);
    }

    [Fact]
    public async Task Save_AuthenticationAlreadyReserved_DoesNotWriteOrDisconnect()
    {
        using Fixture fixture = new(saved: new UserSettings { ServerHost = "first.example" });
        await fixture.View.InitializeAsync();
        using TransportOperation? operation = fixture.Active.TryReserveAccess();
        Assert.NotNull(operation);
        fixture.View.Host = "second.example";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.True(fixture.View.IsCandidateVerified);
        Assert.Equal("first.example", fixture.Active.Destination?.Host);
        Assert.Equal(0, fixture.Settings.Writes);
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
    public async Task PrepareToCloseAsync_SavedDestinationPending_CancelsAndWaitsForProbe()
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
        Assert.False(access.Connection.IsConnectedStatus);
        Assert.False(access.Connection.IsOfflineStatus);

        Task closing = access.PrepareToCloseAsync();
        try
        {
            Assert.True(access.IsClosing);
            Assert.True(fixture.Probe.LastCancellation.IsCancellationRequested);
            Assert.False(closing.IsCompleted);
        }
        finally
        {
            release.Set();
        }

        await closing.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(access.Connection.IsOfflineStatus);
        Assert.Null(fixture.Active.Destination);
    }

    [Fact]
    public async Task PrepareToCloseAsync_GuestCompletesDuringShutdown_LogsOutWithoutNavigating()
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
            Assert.True(fixture.Session.TrySetSession(session, fixture.Session.Version));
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
            Assert.False(access.CanAuthenticate);
        }
        finally
        {
            release.Set();
        }

        await guest.WaitAsync(TimeSpan.FromSeconds(5));
        await closing.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(fixture.Session.Generation, coordinator.LoggedOutGeneration);
        Assert.NotNull(coordinator.LoggedOutGeneration);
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
        Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
        return ClientResult<bool>.Success(true);
    }

    private sealed class Fixture : IDisposable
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

    private sealed class SettingsStub : IUserSettingsStore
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
            if (eventArgs.EventId == 3105 && eventArgs.Payload is { Count: 3 } payload
                && Equals(payload[0], "ProbeCandidateAsync"))
            {
                Failures.Enqueue(payload.ToArray());
            }
        }
    }

    private sealed class ProbeStub : IServerAvailabilityProbe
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

    private sealed class Cleaner : ISessionTransportCleaner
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

    private sealed class AccessStub : ISessionCoordinator
    {
        public AccessChallenge? Challenge { get; init; }
        public AccessChallenge? Replacement { get; init; }
        public Guid ResentOperation { get; private set; }
        public Guid CancelledOperation { get; private set; }
        public Func<AccessConfirmation, ClientResult<SignInStep>>? Confirm { get; set; }
        public int GuestCalls { get; private set; }
        public ClientResult<SignInStep> BeginSignIn(LoginCredentials request)
        {
            return ClientResult<SignInStep>.Success(new SignInStep { Challenge = Challenge });
        }
        public ClientResult<SignInStep> ConfirmSignIn(AccessConfirmation confirmation)
        {
            return TestValue.Require(Confirm)(confirmation);
        }
        public ClientResult<AccessChallenge> ResendAccess(Guid operationId)
        {
            ResentOperation = operationId;
            return ClientResult<AccessChallenge>.Success(TestValue.Require(Replacement));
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

    private sealed class AccountStub : IAccountClient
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
