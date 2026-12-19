using System;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Verification;
using Vertigo.Contracts.Models;
using Vertigo.Registration;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class AccessViewModel : ViewModelBase, INavigationAware, IVerificationPanel
{
    private readonly ISessionCoordinator _sessions;
    private readonly PlayerSession _playerSession;
    private readonly IAccountClient _accounts;
    private readonly INavigator _navigation;
    private readonly IClientErrorText _errors;
    private readonly ITextLocalizer _text;
    private readonly ISessionGuard _guard;
    private int _accessRevision;
    private Task _connectionInitialization = Task.CompletedTask;
    private string _username = string.Empty;
    private string _password = string.Empty;
    private string _errorMessage = string.Empty;
    private string? _localErrorKey;
    private bool _isBusy;
    private bool _isClosing;
    private bool _isRegistering;
    private string _registerUsername = string.Empty;
    private string _registerEmail = string.Empty;
    private string _registerPassword = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _registrationMessage = string.Empty;
    private FieldValidationError _registerUsernameError;
    private FieldValidationError _registerEmailError;
    private FieldValidationError _registerPasswordError;
    private FieldValidationError _confirmPasswordError;

    public AccessConnectionViewModel Connection { get; }
    public SettingsViewModel? Settings { get; }

    public IAsyncRelayCommand LoginCommand { get; }
    public IAsyncRelayCommand GuestCommand { get; }

    public IRelayCommand ShowRegistrationCommand { get; }
    public IRelayCommand CancelRegistrationCommand { get; }
    public IAsyncRelayCommand RegisterCommand { get; }

    private bool CanRunAccess => Connection.CanAuthenticate && !IsBusy && !IsClosing;
    public bool CanAuthenticate => CanRunAccess && !IsVerificationOpen;
    public bool ShowSignIn => !IsRegistering && !IsVerificationOpen;
    public bool ShowRegistrationForm => IsRegistering && !IsVerificationOpen;

    public bool IsClosing
    {
        get
        {
            return _isClosing;
        }
        private set
        {
            if (SetProperty(ref _isClosing, value))
            {
                OnPropertyChanged(nameof(CanAuthenticate));
                OnPropertyChanged(nameof(ShowProgress));
                NotifyVerificationState();
                OnPropertyChanged(nameof(ProgressText));
            }
        }
    }

    public string Username
    {
        get
        {
            return _username;
        }
        set
        {
            SetProperty(ref _username, value);
        }
    }

    public string Password
    {
        get
        {
            return _password;
        }
        set
        {
            SetProperty(ref _password, value);
        }
    }

    public string ErrorMessage
    {
        get
        {
            return _errorMessage;
        }
        private set
        {
            _localErrorKey = null;
            SetProperty(ref _errorMessage, value);
        }
    }

    public bool IsBusy
    {
        get
        {
            return _isBusy;
        }
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanAuthenticate));
                OnPropertyChanged(nameof(ShowProgress));
                NotifyVerificationState();
            }
        }
    }

    public bool IsRegistering
    {
        get
        {
            return _isRegistering;
        }
        private set
        {
            if (SetProperty(ref _isRegistering, value))
            {
                OnPropertyChanged(nameof(ShowSignIn));
                OnPropertyChanged(nameof(ShowRegistrationForm));
            }
        }
    }

    public string RegisterUsername
    {
        get
        {
            return _registerUsername;
        }
        set
        {
            SetProperty(ref _registerUsername, value);
        }
    }

    public string RegisterEmail
    {
        get
        {
            return _registerEmail;
        }
        set
        {
            SetProperty(ref _registerEmail, value);
        }
    }

    public string RegisterPassword
    {
        get
        {
            return _registerPassword;
        }
        set
        {
            SetProperty(ref _registerPassword, value);
        }
    }

    public string ConfirmPassword
    {
        get
        {
            return _confirmPassword;
        }
        set
        {
            SetProperty(ref _confirmPassword, value);
        }
    }

    public string RegistrationMessage
    {
        get
        {
            return _registrationMessage;
        }
        private set
        {
            SetProperty(ref _registrationMessage, value);
        }
    }

    public string RegisterUsernameError => GetValidationText("Username", _registerUsernameError);
    public bool HasRegisterUsernameError => _registerUsernameError != FieldValidationError.None;

    public string RegisterEmailError => GetValidationText("Email", _registerEmailError);
    public bool HasRegisterEmailError => _registerEmailError != FieldValidationError.None;

    public string RegisterPasswordError => GetValidationText("Password", _registerPasswordError);
    public bool HasRegisterPasswordError => _registerPasswordError != FieldValidationError.None;

    public string ConfirmPasswordError => GetValidationText("ConfirmPassword", _confirmPasswordError);
    public bool HasConfirmPasswordError => _confirmPasswordError != FieldValidationError.None;

    public string BrandText => _text.Get("Access.Brand");
    public string GameSubtitleText => _text.Get("Access.GameSubtitle");
    public string SignInTitleText => _text.Get("Access.SignInTitle");
    public string ExitText => _text.Get("Access.Exit");
    public string TogglePasswordText => _text.Get("Access.TogglePassword");
    public string UsernameHint => _text.Get("Access.UsernameHint");
    public string PasswordHint => _text.Get("Access.PasswordHint");

    public string TitleText => _text.Get("Access.Title");
    public string DescriptionText => _text.Get("Access.Description");
    public string UsernameLabel => _text.Get("Access.Username");
    public string PasswordLabel => _text.Get("Access.Password");
    public string LoginText => _text.Get("Access.Login");
    public string GuestText => _text.Get("Access.Guest");
    public bool ShowProgress => IsBusy || IsClosing;
    public string ProgressText => _text.Get(IsClosing ? "Access.Closing" : "Access.Progress");
    public string ErrorHeadingText => _text.Get("Access.ErrorHeading");
    public string HelpText => _text.Get("Access.Help");
    public string RegisterText => _text.Get("Access.Register");
    public string RegisterHeadingText => _text.Get("Access.RegisterHeading");
    public string CreateAccountText => _text.Get("Access.CreateAccount");
    public string EmailLabel => _text.Get("Access.Email");
    public string ConfirmPasswordLabel => _text.Get("Access.ConfirmPassword");
    public string BackText => _text.Get("Access.Back");

    public AccessViewModel(AccessContext context, IAccountClient accounts, AccessConnectionViewModel connection,
        SettingsViewModel? settings = null)
    {
        _sessions = context.Sessions;
        _playerSession = context.PlayerSession;
        _accounts = accounts;
        Connection = connection;
        Settings = settings;
        if (settings is not null)
        {
            settings.LanguageChanged += RefreshAccessLanguage;
        }
        _deviceTrust = context.DeviceTrust;
        Connection.LanguageChanged += (_, _) => NotifyLocalizationChanged();
        Connection.DestinationChanged += (_, _) =>
        {
            _accessRevision++;
            _sessions.InvalidatePendingAccess();
            IsBusy = false;
            ErrorMessage = string.Empty;
            ClearVerification();
            ClearAccessSecrets();
        };
        Connection.PropertyChanged += (_, _) => OnPropertyChanged(nameof(CanAuthenticate));
        _navigation = context.Ui.Navigation;
        _errors = context.Ui.Services.Errors;
        _text = context.Ui.Services.Text;
        _verification = new VerificationCountdown(_text, NotifyVerificationState);
        _guard = context.Ui.Services.SessionGuard;
        LoginCommand = new AsyncRelayCommand(LoginAsync);
        GuestCommand = new AsyncRelayCommand(EnterAsGuestAsync);
        ShowRegistrationCommand = new RelayCommand(ShowRegistration);
        CancelRegistrationCommand = new RelayCommand(CancelRegistration);
        RegisterCommand = new AsyncRelayCommand(RegisterAsync);
        VerifyCodeCommand = new AsyncRelayCommand(VerifyCodeAsync);
        ResendCodeCommand = new AsyncRelayCommand(ResendCodeAsync);
        CancelVerificationCommand = new AsyncRelayCommand(CancelVerificationAsync);
    }

    public void OnNavigatedTo()
    {
        string? message = _guard.TakeInvalidationMessage();
        ErrorMessage = message is null ? string.Empty : _text.Get(message);
        Password = string.Empty;
        ClearRegistrationSecrets();
        ClearRegistrationErrors();
        RegistrationMessage = string.Empty;
        IsRegistering = false;
        NotifyLocalizationChanged();
        _connectionInitialization = Connection.InitializeAsync();
    }

    internal async Task PrepareToCloseAsync()
    {
        long sessionVersion = _playerSession.Version;
        IsClosing = true;
        _accessRevision++;
        ClearAccessSecrets();
        _sessions.InvalidatePendingAccess();
        ClearVerification();
        Connection.Dispose();
        Task?[] pending =
        [
            _connectionInitialization, Connection.ConnectCommand.ExecutionTask, Connection.SaveCommand.ExecutionTask,
            LoginCommand.ExecutionTask, GuestCommand.ExecutionTask, RegisterCommand.ExecutionTask,
            VerifyCodeCommand.ExecutionTask, ResendCodeCommand.ExecutionTask, CancelVerificationCommand.ExecutionTask
        ];
        await Task.WhenAll(pending.OfType<Task>());
        if (_playerSession.Generation is long generation && generation > sessionVersion)
        {
            await Task.Run(() => _sessions.Logout(generation));
        }
    }

    public void OnNavigatedFrom()
    {
        Settings?.SavePendingAudio();
        _accessRevision++;
        _sessions.InvalidatePendingAccess();
        ClearVerification();
        IsBusy = false;
        Password = string.Empty;
        ClearRegistrationSecrets();
    }

    private void RefreshAccessLanguage()
    {
        NotifyLocalizationChanged();
        Connection.RefreshLocalization();
    }

    private void NotifyLocalizationChanged()
    {
        OnPropertyChanged(nameof(BrandText));
        OnPropertyChanged(nameof(GameSubtitleText));
        OnPropertyChanged(nameof(SignInTitleText));
        OnPropertyChanged(nameof(ExitText));
        OnPropertyChanged(nameof(TogglePasswordText));
        OnPropertyChanged(nameof(TitleText));
        OnPropertyChanged(nameof(DescriptionText));
        OnPropertyChanged(nameof(UsernameLabel));
        OnPropertyChanged(nameof(PasswordLabel));
        OnPropertyChanged(nameof(LoginText));
        OnPropertyChanged(nameof(GuestText));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(ErrorHeadingText));
        OnPropertyChanged(nameof(HelpText));
        OnPropertyChanged(nameof(RegisterText));
        OnPropertyChanged(nameof(RegisterHeadingText));
        OnPropertyChanged(nameof(CreateAccountText));
        OnPropertyChanged(nameof(EmailLabel));
        OnPropertyChanged(nameof(ConfirmPasswordLabel));
        OnPropertyChanged(nameof(BackText));
        OnPropertyChanged(nameof(UsernameHint));
        OnPropertyChanged(nameof(PasswordHint));
        NotifyRegistrationErrors();
        NotifyVerificationLocalization();
        if (_localErrorKey is { } key)
        {
            SetLocalError(key);
        }
    }

    private void SetLocalError(string key)
    {
        ErrorMessage = _text.Get(key);
        _localErrorKey = key;
    }

    private void ShowRegistration()
    {
        if (CanAuthenticate)
        {
            ErrorMessage = string.Empty;
            Password = string.Empty;
            RegistrationMessage = string.Empty;
            ClearRegistrationErrors();
            IsRegistering = true;
        }
    }

    private void CancelRegistration()
    {
        if (!IsBusy)
        {
            ClearRegistrationSecrets();
            ClearRegistrationErrors();
            ErrorMessage = string.Empty;
            RegistrationMessage = string.Empty;
            IsRegistering = false;
        }
    }

    private async Task RegisterAsync()
    {
        if (CanAuthenticate && IsRegistering && ValidateRegistration())
        {
            AccountRegistration request = new()
            {
                Username = RegisterUsername.Trim(),
                Email = RegisterEmail.Trim(),
                Password = RegisterPassword,
                PasswordConfirmation = ConfirmPassword,
                Language = Language
            };
            RegistrationMessage = string.Empty;
            await RunAccessAsync(() => _accounts.BeginRegistration(request),
                result => ShowChallenge(result, (request.Username, true)), "Access.RegistrationFailed");
            ClearRegistrationSecrets();
        }
    }

    private void CompleteRegistration(ClientResult<bool> result, string username)
    {
        if (result.IsSuccess && result.Value)
        {
            Username = username;
            RegistrationMessage = _text.Get("Access.RegistrationSuccess");
            IsRegistering = false;
        }
        else
        {
            ErrorMessage = _errors.FromResult(result, "Access.Verification.RegistrationConfirmation");
        }
    }

    private bool ValidateRegistration()
    {
        FieldValidationError username = RegistrationRules.ValidateUsername(RegisterUsername);
        FieldValidationError email = RegistrationRules.ValidateEmail(RegisterEmail);
        FieldValidationError password = RegistrationRules.ValidatePassword(RegisterPassword);
        FieldValidationError confirmation = RegistrationRules.ValidateConfirmation(RegisterPassword, ConfirmPassword);

        _registerUsernameError = username;
        _registerEmailError = email;
        _registerPasswordError = password;
        _confirmPasswordError = confirmation;
        NotifyRegistrationErrors();

        bool isValid = username == FieldValidationError.None
            && email == FieldValidationError.None
            && password == FieldValidationError.None
            && confirmation == FieldValidationError.None;
        if (isValid)
        {
            ErrorMessage = string.Empty;
        }
        else
        {
            SetLocalError("Access.RegistrationInvalid");
        }

        return isValid;
    }

    private string GetValidationText(string field, FieldValidationError error)
    {
        string text = string.Empty;
        if (error != FieldValidationError.None)
        {
            text = _text.Get($"Access.Validation.{field}.{error}");
        }
        return text;
    }

    private void ClearRegistrationErrors()
    {
        _registerUsernameError = FieldValidationError.None;
        _registerEmailError = FieldValidationError.None;
        _registerPasswordError = FieldValidationError.None;
        _confirmPasswordError = FieldValidationError.None;
        NotifyRegistrationErrors();
    }

    private void NotifyRegistrationErrors()
    {
        OnPropertyChanged(nameof(RegisterUsernameError));
        OnPropertyChanged(nameof(RegisterEmailError));
        OnPropertyChanged(nameof(RegisterPasswordError));
        OnPropertyChanged(nameof(ConfirmPasswordError));
        OnPropertyChanged(nameof(HasRegisterUsernameError));
        OnPropertyChanged(nameof(HasRegisterEmailError));
        OnPropertyChanged(nameof(HasRegisterPasswordError));
        OnPropertyChanged(nameof(HasConfirmPasswordError));
    }

    private void ClearRegistrationSecrets()
    {
        RegisterPassword = string.Empty;
        ConfirmPassword = string.Empty;
    }

    private async Task LoginAsync()
    {
        if (CanAuthenticate)
        {
            if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
            {
                SetLocalError("Access.MissingCredentials");
            }
            else
            {
                string username = Username.Trim();
                string password = Password;
                ServerDestination? destination = Connection.VerifiedDestination;
                string language = Language;
                int revision = _accessRevision;
                await RunAccessAsync(() => _sessions.BeginSignIn(new LoginCredentials
                {
                    Username = username,
                    Password = password,
                    Language = language,
                    DeviceCredential = destination is null ? null : _deviceTrust?.Read(destination, username)
                }), result => CompleteSignIn(result, username, destination), "Access.LoginFailed");
                if (revision == _accessRevision)
                {
                    Password = string.Empty;
                }
            }
        }
    }

    private Task EnterAsGuestAsync()
    {
        return CanAuthenticate
            ? RunAccessAsync(_sessions.CreateGuestSession,
                result => CompleteAccess(result, "Access.GuestFailed"), "Access.GuestFailed")
            : Task.CompletedTask;
    }

    private async Task RunAccessAsync<T>(Func<ClientResult<T>> operation, Action<ClientResult<T>> apply,
        string fallbackKey)
    {
        if (CanRunAccess)
        {
            using TransportOperation? reservation = Connection.TryReserveAccess();
            if (reservation is null)
            {
                SetLocalError("Connection.ChangeBusy");
            }
            else
            {
                IsBusy = true;
                ErrorMessage = string.Empty;
                await ApplyAccessOperationAsync(operation, apply, (reservation, fallbackKey));
            }
        }
    }

    private async Task ApplyAccessOperationAsync<T>(Func<ClientResult<T>> operation, Action<ClientResult<T>> apply,
        (TransportOperation Reservation, string FallbackKey) feedback)
    {
        long version = _playerSession.Version;
        int revision = _accessRevision;
        try
        {
            ClientResult<T> result = await Task.Run(operation);
            if (revision == _accessRevision && IsAccessResultCurrent(result, version))
            {
                Connection.ObserveAccessResult(result, feedback.Reservation);
                apply(result);
            }
        }
        catch (Exception ex)
        {
            if (CommunicationFailureClassifier.Classify(ex) == FailureKind.Unexpected)
            {
                ClientDiagnostics.Log.RecordUnexpectedFailure(nameof(ApplyAccessOperationAsync), ex);
            }

            if (revision == _accessRevision && version == _playerSession.Version)
            {
                ErrorMessage = _errors.FromException(ex, feedback.FallbackKey);
            }
        }
        finally
        {
            if (revision == _accessRevision)
            {
                IsBusy = false;
            }
        }
    }

    private bool IsAccessResultCurrent<T>(ClientResult<T> result, long initialVersion)
    {
        UserSession? session = result.Value as UserSession ?? (result.Value as SignInStep)?.Session;
        return result.IsSuccess && session is not null
            ? _playerSession.FindGeneration(session.Token) == initialVersion + 1
            : _playerSession.Version == initialVersion;
    }

    private void ClearAccessSecrets()
    {
        Username = string.Empty;
        Password = string.Empty;
        RegisterUsername = string.Empty;
        RegisterEmail = string.Empty;
        RegistrationMessage = string.Empty;
        ClearRegistrationSecrets();
        ClearRegistrationErrors();
    }

    private void CompleteAccess(ClientResult<UserSession> result, string fallbackKey)
    {
        if (result.IsSuccess && result.Value is not null)
        {
            _navigation.NavigateTo(NavigationPage.Home);
        }
        else
        {
            ErrorMessage = _errors.FromResult(result, fallbackKey);
        }
    }
}
