using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Settings.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Models;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Contracts.Endpoints;

namespace Vertigo.Client.UI.ViewModels;

public sealed class AccessConnectionViewModel : ViewModelBase, IDisposable
{
    private const int InitialProbeIntervalSeconds = 5;
    private const int MaximumProbeIntervalSeconds = 30;

    private readonly PreLoginConnection _connection;
    private readonly UiServices _ui;
    private readonly string _host;
    private readonly string _port;
    private readonly bool _hasConfiguredHost;
    private bool _initialCheckStarted;
    private CancellationTokenSource? _initialProbe;
    private CancellationTokenSource? _supervision;
    private FailureKind _activeFailure;
    private FailureKind _publishedAvailability;
    private string? _activeErrorKey;

    public bool IsChecking => _initialProbe is not null;
    public bool IsConnectedStatus => !IsChecking && IsVerified && !HasAvailabilityError;
    public bool IsOfflineStatus => !IsChecking && !IsConnectedStatus;
    internal ServerDestination? VerifiedDestination => _connection.Destination;
    public bool IsVerified => VerifiedDestination is not null;
    public bool CanAuthenticate => IsVerified && !HasAvailabilityError;
    public bool IsSetupVisible => !IsVerified && (EffectiveFailure == FailureKind.None
        || EffectiveFailure == FailureKind.ConfigurationFailure);
    public bool HasAvailabilityError => EffectiveFailure != FailureKind.None;
    public bool IsReconnecting => CanRetry(EffectiveFailure);
    private FailureKind EffectiveFailure => IsVerified ? _connection.TransportFailure : _activeFailure;
    internal TimeProvider MonitorClock { get; init; } = TimeProvider.System;

    public string SettingsText => _ui.Text.Get("Settings.Title");
    public string SetupText => _ui.Text.Get("Connection.Setup");
    public string ReconnectingText => _ui.Text.Get("Connection.Reconnecting");
    public string AvailabilityErrorText => FormatFailure(EffectiveFailure);
    public string SetupErrorText => _activeErrorKey is { } key ? _ui.Text.Get(key) : string.Empty;

    internal void RefreshLocalization()
    {
        OnPropertyChanged(string.Empty);
    }

    public string ActiveText => _connection.Destination is { } address
        ? string.Format(CultureInfo.CurrentUICulture, _ui.Text.Get("Connection.Active"), address) : string.Empty;

    public string StatusText
    {
        get
        {
            string key = "Connection.Offline";
            if (IsReconnecting)
            {
                key = "Connection.Reconnecting";
            }
            else if (IsChecking)
            {
                key = "Connection.Checking";
            }
            else if (HasAvailabilityError || _activeErrorKey is not null)
            {
                key = "Connection.Failed";
            }
            else if (IsVerified)
            {
                key = "Connection.Connected";
            }

            return _ui.Text.Get(key);
        }
    }

    public AccessConnectionViewModel(IUserSettingsStore store, PreLoginConnection connection, UiServices ui)
    {
        _connection = connection;
        _ui = ui;
        UserSettings settings = store.Load();
        string? configuredHost = Environment.GetEnvironmentVariable(ServerDestination.EnvironmentHost)
            ?? settings.ServerHost;
        _hasConfiguredHost = configuredHost is not null;
        _host = configuredHost ?? string.Empty;
        _port = Environment.GetEnvironmentVariable(ServerDestination.EnvironmentPort)
            ?? (settings.ServerPort ?? ServiceEndpoints.TcpPort).ToString(CultureInfo.InvariantCulture);
    }

    public async Task InitializeAsync()
    {
        if (!_initialCheckStarted)
        {
            _initialCheckStarted = true;
            if (_hasConfiguredHost || !ServerDestination.TryParsePort(_port, out _))
            {
                await CheckSavedDestinationAsync();
            }
        }
    }

    public void Dispose()
    {
        if (_supervision is { } pendingSupervision)
        {
            _supervision = null;
            _connection.TransportOutageObserved -= HandleTransportOutage;
            _ = pendingSupervision.CancelAsync();
        }

        CancelInitialProbe();
    }

    internal TransportOperation? TryReserveAccess()
    {
        return CanAuthenticate ? _connection.TryReserveAccess() : null;
    }

    internal bool ShowCentralTransportStatus<T>(ClientResult<T> result)
    {
        bool handled = !result.IsSuccess && result.Failure == FailureKind.ServerUnreachable
            && EffectiveFailure == result.Failure;
        if (handled)
        {
            NotifyStatus();
        }

        return handled;
    }

    private void StartSupervision()
    {
        if (_supervision is null)
        {
            _connection.StartTransportSupervision();
            CancellationTokenSource pending = new();
            _supervision = pending;
            _connection.TransportOutageObserved += HandleTransportOutage;
            _ = SuperviseAsync(pending);
        }
    }

    private void HandleTransportOutage(object? sender, EventArgs args)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_supervision is not null)
            {
                PublishAvailabilityChange();
            }
        });
    }

    private async Task SuperviseAsync(CancellationTokenSource pending)
    {
        using (pending)
        {
            int seconds = InitialProbeIntervalSeconds;
            try
            {
                while (!pending.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(seconds), MonitorClock, pending.Token);
                    bool wasUnavailable = HasAvailabilityError;
                    await CheckAvailabilityAsync(pending.Token);
                    seconds = wasUnavailable && HasAvailabilityError
                        ? Math.Min(seconds * 2, MaximumProbeIntervalSeconds) : InitialProbeIntervalSeconds;
                }
            }
            catch (Exception ex)
            {
                if (ex is not OperationCanceledException || !pending.IsCancellationRequested)
                {
                    ClientDiagnostics.Log.RecordUnexpectedFailure(nameof(SuperviseAsync), ex);
                }
            }
            finally
            {
                if (ReferenceEquals(_supervision, pending))
                {
                    _supervision = null;
                    _connection.TransportOutageObserved -= HandleTransportOutage;
                }
            }
        }
    }

    private async Task CheckAvailabilityAsync(CancellationToken cancellation)
    {
        if (IsVerified && !IsChecking)
        {
            await _connection.CheckActiveTransportAsync(cancellation);
        }
        else if (IsReconnecting && !IsChecking)
        {
            await CheckSavedDestinationAsync();
        }

        cancellation.ThrowIfCancellationRequested();
        PublishAvailabilityChange();
    }

    private void PublishAvailabilityChange()
    {
        if (_publishedAvailability != EffectiveFailure)
        {
            NotifyStatus();
        }
    }

    private async Task CheckSavedDestinationAsync()
    {
        if (!ServerDestination.TryParsePort(_port, out int port))
        {
            _activeErrorKey = "Connection.BadPort";
        }
        else if (!ServerDestination.TryCreate(_host, port, out ServerDestination? candidate) || candidate is null)
        {
            _activeErrorKey = "Connection.BadHost";
        }
        else
        {
            StartSupervision();
            await ActivateSavedDestinationAsync(candidate);
        }

        NotifyStatus();
    }

    private async Task ActivateSavedDestinationAsync(ServerDestination candidate)
    {
        using CancellationTokenSource pending = new();
        _initialProbe = pending;
        NotifyStatus();
        try
        {
            FailureKind failure = await _connection.ConnectAsync(new(candidate.Host, candidate.Port),
                () => ReferenceEquals(_initialProbe, pending), pending.Token);
            if (ReferenceEquals(_initialProbe, pending))
            {
                _activeFailure = failure;
            }
        }
        catch (OperationCanceledException) when (pending.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(_initialProbe, pending))
            {
                _activeFailure = DescribeFailure(ex, nameof(ActivateSavedDestinationAsync));
            }
        }
        finally
        {
            if (ReferenceEquals(_initialProbe, pending))
            {
                _initialProbe = null;
                NotifyStatus();
            }
        }
    }

    private void CancelInitialProbe()
    {
        if (_initialProbe is { } pending)
        {
            _initialProbe = null;
            _ = pending.CancelAsync();
        }
    }

    private string FormatFailure(FailureKind failure)
    {
        return failure == FailureKind.None ? string.Empty
            : _ui.Errors.FromResult(ClientResult<bool>.TechnicalFailure(failure), "Connection.Failed");
    }

    private static bool CanRetry(FailureKind failure)
    {
        return failure != FailureKind.DependencyUnavailable && CommunicationFailureClassifier.CanReconnect(failure);
    }

    private void NotifyStatus()
    {
        _publishedAvailability = EffectiveFailure;
        OnPropertyChanged(nameof(IsChecking));
        OnPropertyChanged(nameof(IsConnectedStatus));
        OnPropertyChanged(nameof(IsOfflineStatus));
        OnPropertyChanged(nameof(IsVerified));
        OnPropertyChanged(nameof(CanAuthenticate));
        OnPropertyChanged(nameof(IsSetupVisible));
        OnPropertyChanged(nameof(SetupErrorText));
        OnPropertyChanged(nameof(HasAvailabilityError));
        OnPropertyChanged(nameof(IsReconnecting));
        OnPropertyChanged(nameof(AvailabilityErrorText));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ActiveText));
    }

    private static FailureKind DescribeFailure(Exception ex, string operation)
    {
        FailureKind failure = CommunicationFailureClassifier.Classify(ex);
        if (failure == FailureKind.Unexpected)
        {
            ClientDiagnostics.Log.RecordUnexpectedFailure(operation, ex);
        }

        return failure;
    }
}
