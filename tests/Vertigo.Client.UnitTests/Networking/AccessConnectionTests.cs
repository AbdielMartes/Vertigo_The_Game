using System.Globalization;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Models;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Networking;

[Collection(nameof(ClientNetTcpEnvironment))]
public sealed class AccessConnectionTests
{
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
    public async Task Initialize_InvalidExternalPort_HasNoSilentFallback()
    {
        using Fixture fixture = new(null, "invalid", new UserSettings { ServerHost = "127.0.0.1" });
        await fixture.View.InitializeAsync();

        Assert.Null(fixture.Active.Destination);
        Assert.Equal(0, fixture.Probe.Calls);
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
        fixture.Settings.AllowSave = false;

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
    public async Task Save_WithExternalField_PersistsOnlyTheEditableField(bool externalHost)
    {
        using Fixture fixture = new(externalHost ? "managed.example" : null, externalHost ? null : "7777",
            new UserSettings { ServerHost = "local.example", ServerPort = 8081 });
        await fixture.View.InitializeAsync();
        fixture.View.Host = "changed.example";
        fixture.View.Port = "9090";
        await fixture.View.ConnectCommand.ExecuteAsync(null);

        await fixture.View.SaveCommand.ExecuteAsync(null);

        Assert.Equal(externalHost ? "local.example" : "changed.example", fixture.Settings.Value.ServerHost);
        Assert.Equal(externalHost ? 9090 : 8081, fixture.Settings.Value.ServerPort);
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
        public bool AllowSave { get; set; } = true;
        public int Writes { get; private set; }

        public UserSettings Load() => Value;

        public bool TrySave(UserSettings settings)
        {
            if (AllowSave)
            {
                Value = settings;
                Writes++;
            }

            return AllowSave;
        }

        public bool TrySaveLanguage(string language) => TrySave(Value with { Language = language });

        public bool TrySavePreferences(string language, string? host, int? port)
        {
            return TrySave(Value with
            {
                Language = language,
                ServerHost = host ?? Value.ServerHost,
                ServerPort = port ?? Value.ServerPort
            });
        }

        public bool TrySaveDestination(string? host, int? port) =>
            TrySave(Value with { ServerHost = host ?? Value.ServerHost, ServerPort = port ?? Value.ServerPort });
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
        public bool HasActiveSession() => false;
        public bool IsCurrent(long session) => false;
        public string? TakeInvalidationMessage() => null;
        public void Invalidate(long? session = null, string? messageKey = null)
        {
        }
    }

    private sealed class AccessStub : ISessionCoordinator
    {
        public int GuestCalls { get; private set; }
        public Func<ClientResult<UserSession>>? Guest { get; set; }
        public long? LoggedOutGeneration { get; private set; }
        public ClientResult<UserSession> Login(string username, string password) => throw new NotSupportedException();
        public ClientResult<UserSession> ResumeSession(string token) => throw new NotSupportedException();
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
        public ClientResult<bool> RegisterAccount(AccountRegistration request) => throw new NotSupportedException();
        public ClientResult<bool> ChangePassword(PasswordChange change, string token) =>
            throw new NotSupportedException();
        public ClientResult<bool> UpdateProfile(ProfileUpdate profile, string token) =>
            throw new NotSupportedException();
    }
}
