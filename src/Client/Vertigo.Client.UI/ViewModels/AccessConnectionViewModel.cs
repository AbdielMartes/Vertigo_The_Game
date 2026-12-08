using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Settings.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Models;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Contracts.Endpoints;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class AccessConnectionViewModel : ViewModelBase, IDisposable
{
    private readonly IUserSettingsStore _store;
    private readonly PreLoginConnection _connection;
    private readonly UiServices _ui;
    private readonly string? _externalHost = Environment.GetEnvironmentVariable(ServerDestination.EnvironmentHost);
    private readonly string? _externalPort = Environment.GetEnvironmentVariable(ServerDestination.EnvironmentPort);
    private string _host;
    private string _port;
    private long _revision;
    private long _verifiedRevision = -1;
    private string _savedHost;
    private string _savedPort;
    private string _language;
    private string _savedLanguage;
    private bool _initialCheckStarted;
    private CancellationTokenSource? _initialProbe;
    private CancellationTokenSource? _draftProbe;
    private bool _checkCanceled;
    private bool _isChecking;
    private bool _isChangingConnection;
    private FailureKind _activeFailure;
    private string? _activeErrorKey;
    private string? _errorKey;
    private FailureKind _failure;

    public event EventHandler? LanguageChanged;
    public event EventHandler? DestinationChanged;
    public event EventHandler? ConnectionSaved;

    public IAsyncRelayCommand ConnectCommand { get; }
    public IAsyncRelayCommand SaveCommand { get; }
    public IRelayCommand CancelCheckCommand { get; }
    public IRelayCommand UseLocalCommand { get; }
    public IRelayCommand<string> ChooseLanguageCommand { get; }
    private bool HasSavedHost { get; }

    public string Host
    {
        get
        {
            return _host;
        }
        set
        {
            if (!HostExternallyManaged && SetProperty(ref _host, value))
            {
                InvalidateCandidate();
            }
        }
    }

    public string Port
    {
        get
        {
            return _port;
        }
        set
        {
            if (!PortExternallyManaged && SetProperty(ref _port, value))
            {
                InvalidateCandidate();
            }
        }
    }

    public bool IsChecking => _isChecking || _initialProbe is not null;
    public bool IsConnectedStatus => !IsChecking && !_checkCanceled && IsVerified;
    public bool IsOfflineStatus => !IsChecking && !IsConnectedStatus;
    public bool IsCandidateVerified => _verifiedRevision == _revision;
    private bool DestinationEdited => Host != _savedHost || Port != _savedPort;
    public bool IsSpanishSelected => _language == "es";
    public bool IsEnglishSelected => _language == "en";
    public string GeneralText => _ui.Text.Get("Connection.General");
    public string VerifiedText => _ui.Text.Get("Connection.Verified");
    public string SaveText => _ui.Text.Get("Connection.SaveSettings");
    public string CancelText => _ui.Text.Get("Connection.Cancel");
    internal ServerDestination? VerifiedDestination => _connection.Destination;
    public bool IsVerified => VerifiedDestination is not null;
    public bool CanAuthenticate => IsVerified && !_isChangingConnection;
    public bool ShowSetup => !IsVerified;
    public bool HostExternallyManaged => _externalHost is not null;
    public bool PortExternallyManaged => _externalPort is not null;
    public bool IsExternallyManaged => HostExternallyManaged || PortExternallyManaged;

    public string SettingsText => _ui.Text.Get("Settings.Title");
    public string LanguageText => _ui.Text.Get("Settings.Language");
    public string SpanishText => _ui.Text.Get("Connection.Spanish");
    public string EnglishText => _ui.Text.Get("Connection.English");
    public string ServerText => _ui.Text.Get("Connection.Server");
    public string HostText => _ui.Text.Get("Connection.Host");
    public string PortText => _ui.Text.Get("Connection.Port");
    public string TlsText => _ui.Text.Get("Connection.Tls");
    public string SetupText => _ui.Text.Get("Connection.Setup");
    public string OpenText => _ui.Text.Get("Connection.Open");
    public string ConnectText => _ui.Text.Get("Connection.Check");
    public string ExternalText => _ui.Text.Get("Connection.External");
    public string CheckingText => _ui.Text.Get("Connection.Checking");
    public string CancelCheckText => _ui.Text.Get("Connection.CancelCheck");
    public string UseLocalText => _ui.Text.Get("Connection.UseLocal");

    public string ActiveText => _connection.Destination is { } address
        ? string.Format(CultureInfo.CurrentUICulture, _ui.Text.Get("Connection.Active"), address) : string.Empty;

    public string StatusText
    {
        get
        {
            string key = "Connection.Offline";
            if (IsChecking)
            {
                key = "Connection.Checking";
            }
            else if (_checkCanceled)
            {
                key = "Connection.CheckCanceled";
            }
            else if (IsVerified)
            {
                key = "Connection.Connected";
            }
            else if (_activeFailure != FailureKind.None || _activeErrorKey is not null)
            {
                key = "Connection.Failed";
            }

            return _ui.Text.Get(key);
        }
    }

    public string ErrorText => _errorKey is { } key ? _ui.Text.Get(key) : ResolveConnectionError();

    public AccessConnectionViewModel(IUserSettingsStore store, PreLoginConnection connection, UiServices ui)
    {
        _store = store;
        _connection = connection;
        _ui = ui;
        UserSettings settings = store.Load();
        _host = _externalHost ?? settings.ServerHost ?? string.Empty;
        _port = _externalPort ?? (settings.ServerPort ?? ServiceEndpoints.TcpPort)
            .ToString(CultureInfo.InvariantCulture);
        HasSavedHost = settings.ServerHost is not null;
        _savedHost = Host;
        _savedPort = Port;
        _language = _savedLanguage = settings.Language;
        ConnectCommand = new AsyncRelayCommand(CheckCandidateAsync, () => !_isChecking);
        CancelCheckCommand = new RelayCommand(CancelCheck, () => IsChecking);
        UseLocalCommand = new RelayCommand(UseLocal, () => !HostExternallyManaged || !PortExternallyManaged);
        SaveCommand = new AsyncRelayCommand(SaveAsync, CanSave);
        ChooseLanguageCommand = new RelayCommand<string>(ChooseLanguage);
    }

    public async Task InitializeAsync()
    {
        if (!_initialCheckStarted)
        {
            _initialCheckStarted = true;
            if (HasSavedHost || HostExternallyManaged || !ServerDestination.TryParsePort(_savedPort, out _))
            {
                await CheckSavedDestinationAsync();
            }
        }
    }

    public void Dispose()
    {
        _revision++;
        CancelInitialProbe();
        if (_draftProbe is { } pending)
        {
            _ = pending.CancelAsync();
        }
    }

    internal TransportOperation? TryReserveAccess()
    {
        return CanAuthenticate ? _connection.TryReserveAccess() : null;
    }

    internal void ObserveAccessResult<T>(ClientResult<T> result, TransportOperation reservation)
    {
        if (!result.IsSuccess && CanInvalidate(result.Failure))
        {
            _connection.InvalidateVerification(reservation);
            _activeFailure = result.Failure;
            _activeErrorKey = null;
            RefreshErrors();
        }
    }

    public void DiscardEdits()
    {
        InvalidateCandidate();
        Host = _savedHost;
        Port = _savedPort;
        _language = _savedLanguage;
        NotifyLanguageSelection();
        SetError(null);
    }

    private string ResolveConnectionError()
    {
        string error = FormatFailure(_failure);
        if (_failure == FailureKind.None)
        {
            error = _activeErrorKey is { } key ? _ui.Text.Get(key) : FormatFailure(_activeFailure);
        }

        return error;
    }

    private async Task CheckSavedDestinationAsync()
    {
        if (!ServerDestination.TryParsePort(_savedPort, out int port))
        {
            _activeErrorKey = "Connection.BadPort";
        }
        else if (!ServerDestination.TryCreate(_savedHost, port, out ServerDestination? candidate) || candidate is null)
        {
            _activeErrorKey = "Connection.BadHost";
        }
        else
        {
            await ActivateSavedDestinationAsync(candidate);
        }

        RefreshErrors();
    }

    private async Task ActivateSavedDestinationAsync(ServerDestination candidate)
    {
        using CancellationTokenSource pending = new();
        _initialProbe = pending;
        NotifyStatus();
        try
        {
            ConnectionAttempt attempt = await _connection.ConnectAsync(new(candidate.Host, candidate.Port),
                (() => ReferenceEquals(_initialProbe, pending), static () => true), pending.Token);
            if (ReferenceEquals(_initialProbe, pending))
            {
                _activeFailure = attempt.Failure;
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
                RefreshErrors();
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

    private void CancelCheck()
    {
        _checkCanceled = true;
        CancelInitialProbe();
        InvalidateCandidate();
        SetError(null);
    }

    private void UseLocal()
    {
        CancelInitialProbe();
        Host = "127.0.0.1";
        Port = ServiceEndpoints.TcpPort.ToString(CultureInfo.InvariantCulture);
        SetError(null);
    }

    private string FormatFailure(FailureKind failure)
    {
        return failure == FailureKind.None ? string.Empty
            : _ui.Errors.FromResult(ClientResult<bool>.TechnicalFailure(failure), "Connection.Failed");
    }

    private static bool CanInvalidate(FailureKind failure)
    {
        return failure != FailureKind.DependencyUnavailable
            && (CommunicationFailureClassifier.CanReconnect(failure) || failure is FailureKind.CertificateFailure
                or FailureKind.ServerIdentityFailure or FailureKind.SecurityFailure or FailureKind.ProtocolFailure
                or FailureKind.ConfigurationFailure);
    }

    private bool CanSave()
    {
        return !_isChecking && (!DestinationEdited || IsCandidateVerified);
    }

    private void InvalidateCandidate()
    {
        _revision++;
        _verifiedRevision = -1;
        if (_draftProbe is { } pending)
        {
            _ = pending.CancelAsync();
        }
        OnPropertyChanged(nameof(IsCandidateVerified));
        SaveCommand.NotifyCanExecuteChanged();
    }

    private async Task CheckCandidateAsync()
    {
        if (!_isChecking)
        {
            CancelInitialProbe();
            _checkCanceled = false;
            InvalidateCandidate();
            NotifyStatus();
            if (TryGetCandidate() is { } candidate)
            {
                await ProbeCandidateAsync(candidate, _revision);
            }
        }
    }

    private async Task ProbeCandidateAsync(ServerDestination candidate, long revision)
    {
        using CancellationTokenSource pending = new();
        _draftProbe = pending;
        SetChecking(true);
        SetError(null);
        try
        {
            ClientResult<bool> result = await _connection.CheckAsync(
                new(candidate.Host, candidate.Port), pending.Token);
            if (revision == _revision)
            {
                if (result.IsSuccess && result.Value)
                {
                    _verifiedRevision = revision;
                }
                else
                {
                    SetError(null, result.IsSuccess ? FailureKind.ProtocolFailure : result.Failure);
                }
            }
        }
        catch (OperationCanceledException) when (pending.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            if (revision == _revision)
            {
                SetError(null, DescribeFailure(ex, nameof(ProbeCandidateAsync)));
            }
        }
        finally
        {
            _draftProbe = null;
            SetChecking(false);
        }
    }

    private ServerDestination? TryGetCandidate()
    {
        ServerDestination? candidate = null;
        if (!ServerDestination.TryParsePort(Port, out int port))
        {
            SetError("Connection.BadPort");
        }
        else if (!ServerDestination.TryCreate(Host, port, out candidate))
        {
            SetError("Connection.BadHost");
        }

        return candidate;
    }

    private async Task SaveAsync()
    {
        if (CanSave())
        {
            if (DestinationEdited || (IsCandidateVerified && !IsVerified))
            {
                if (TryGetCandidate() is { } candidate)
                {
                    await SaveDestinationAsync(candidate);
                }
            }
            else if (_store.TrySaveLanguage(_language))
            {
                _savedLanguage = _language;
                ApplySavedLanguage();
                ConnectionSaved?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                SetError("Settings.SaveFailed");
            }
        }
    }

    private async Task SaveDestinationAsync(ServerDestination candidate)
    {
        CancelInitialProbe();
        _checkCanceled = false;
        using CancellationTokenSource pending = new();
        _draftProbe = pending;
        long revision = _revision;
        ServerDestination? previous = _connection.Destination;
        SetChangingConnection(true);
        SetError(null);
        try
        {
            ConnectionAttempt attempt = await _connection.ConnectAsync(new(candidate.Host, candidate.Port),
                (() => revision == _revision, () => PersistDestination(candidate)), pending.Token);
            FinishDestinationSave(attempt, previous, revision);
        }
        catch (OperationCanceledException) when (pending.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            if (revision == _revision)
            {
                SetError(null, DescribeFailure(ex, nameof(SaveDestinationAsync)));
            }
        }
        finally
        {
            _draftProbe = null;
            SetChangingConnection(false);
        }
    }

    private bool PersistDestination(ServerDestination candidate)
    {
        bool saved = _store.TrySavePreferences(_language, HostExternallyManaged ? null : candidate.Host,
            PortExternallyManaged ? null : candidate.Port);
        if (saved)
        {
            _savedHost = Host;
            _savedPort = Port;
            _savedLanguage = _language;
        }

        return saved;
    }

    private void FinishDestinationSave(ConnectionAttempt attempt, ServerDestination? previous, long revision)
    {
        if (attempt.Outcome == ConnectionOutcome.Connected)
        {
            _activeFailure = FailureKind.None;
            _activeErrorKey = null;
            RefreshErrors();
            if (previous != _connection.Destination)
            {
                DestinationChanged?.Invoke(this, EventArgs.Empty);
            }

            ApplySavedLanguage();
            if (revision == _revision)
            {
                ConnectionSaved?.Invoke(this, EventArgs.Empty);
            }
        }
        else if (revision == _revision)
        {
            ShowSaveFailure(attempt);
        }
    }

    private void ShowSaveFailure(ConnectionAttempt attempt)
    {
        switch (attempt.Outcome)
        {
            case ConnectionOutcome.Busy:
                SetError("Connection.ChangeBusy");
                break;
            case ConnectionOutcome.SaveFailed:
                SetError("Settings.SaveFailed");
                break;
            case ConnectionOutcome.ProbeFailed:
                InvalidateCandidate();
                SetError(null, attempt.Failure);
                break;
        }
    }

    private void ApplySavedLanguage()
    {
        UiLanguage.Apply(_savedLanguage);
        OnPropertyChanged(string.Empty);
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ChooseLanguage(string? language)
    {
        if (!_isChecking && (language is "es" or "en"))
        {
            _language = language;
            NotifyLanguageSelection();
        }
    }

    private void NotifyLanguageSelection()
    {
        OnPropertyChanged(nameof(IsSpanishSelected));
        OnPropertyChanged(nameof(IsEnglishSelected));
    }

    private void SetChangingConnection(bool value)
    {
        _isChangingConnection = value;
        SetChecking(value);
    }

    private void SetChecking(bool value)
    {
        _isChecking = value;
        NotifyStatus();
        ConnectCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(IsCandidateVerified));
    }

    private void SetError(string? key, FailureKind failure = FailureKind.None)
    {
        _errorKey = key;
        _failure = failure;
        RefreshErrors();
    }

    private void RefreshErrors()
    {
        OnPropertyChanged(nameof(ErrorText));
        NotifyStatus();
    }

    private void NotifyStatus()
    {
        OnPropertyChanged(nameof(IsChecking));
        OnPropertyChanged(nameof(IsConnectedStatus));
        OnPropertyChanged(nameof(IsOfflineStatus));
        CancelCheckCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(IsVerified));
        OnPropertyChanged(nameof(CanAuthenticate));
        OnPropertyChanged(nameof(ShowSetup));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ActiveText));
    }
    private static FailureKind DescribeFailure(Exception ex, string operation)
    {
        FailureKind failure = CommunicationFailureClassifier.Classify(ex);
        if (failure == FailureKind.Unexpected)
        {
            Exception cause = ex.GetBaseException();
            ClientDiagnostics.Log.UnexpectedFailure(operation, cause.GetType().Name, cause.HResult);
        }

        return failure;
    }

}
