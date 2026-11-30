using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Registration;

namespace Vertigo.Client.UI.ViewModels;

public sealed class AccessViewModel : ObservableObject, INavigationAware
{
    private readonly ISessionCoordinator _sessions;
    private readonly PlayerSession _playerSession;
    private int _accessRevision;
    private readonly IAccountClient _accounts;
    private readonly INavigator _navigation;
    private readonly IClientErrorText _errors;
    private readonly ITextLocalizer _text;
    private readonly ISessionGuard _guard;
    private string _username = string.Empty;
    private string _password = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isBusy;
    private bool _isRegistering;
    private string _registerUsername = string.Empty;
    private string _registerEmail = string.Empty;
    private string _registerPassword = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _registrationMessage = string.Empty;
    private string _registerUsernameError = string.Empty;
    private string _registerEmailError = string.Empty;
    private string _registerPasswordError = string.Empty;
    private string _confirmPasswordError = string.Empty;

    public AccessViewModel(AccessContext context, IAccountClient accounts, AccessConnectionViewModel connection)
    {
        _sessions = context.Sessions;
        _playerSession = context.PlayerSession;
        _accounts = accounts;
        Connection = connection;
        Connection.LanguageChanged += (_, _) => NotifyLocalizationChanged();
        Connection.DestinationChanged += (_, _) => ClearAccessSecrets();
        Connection.PropertyChanged += (_, _) => OnPropertyChanged(nameof(CanAuthenticate));
        _navigation = context.Ui.Navigation;
        _errors = context.Ui.Services.Errors;
        _text = context.Ui.Services.Text;
        _guard = context.Ui.Services.SessionGuard;
        LoginCommand = new AsyncRelayCommand(LoginAsync);
        GuestCommand = new AsyncRelayCommand(EnterAsGuestAsync);
        ShowRegistrationCommand = new RelayCommand(ShowRegistration);
        CancelRegistrationCommand = new RelayCommand(CancelRegistration);
        RegisterCommand = new AsyncRelayCommand(RegisterAsync);
    }

    public AccessConnectionViewModel Connection { get; }

    public bool CanAuthenticate => Connection.CanAuthenticate && !IsBusy;

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanAuthenticate));
            }
        }
    }

    public IAsyncRelayCommand LoginCommand { get; }
    public IAsyncRelayCommand GuestCommand { get; }

    public bool IsRegistering
    {
        get => _isRegistering;
        private set => SetProperty(ref _isRegistering, value);
    }

    public string RegisterUsername
    {
        get => _registerUsername;
        set => SetProperty(ref _registerUsername, value);
    }

    public string RegisterEmail
    {
        get => _registerEmail;
        set => SetProperty(ref _registerEmail, value);
    }

    public string RegisterPassword
    {
        get => _registerPassword;
        set => SetProperty(ref _registerPassword, value);
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set => SetProperty(ref _confirmPassword, value);
    }

    public string RegistrationMessage
    {
        get => _registrationMessage;
        private set => SetProperty(ref _registrationMessage, value);
    }

    public string RegisterUsernameError
    {
        get => _registerUsernameError;
        private set => SetProperty(ref _registerUsernameError, value);
    }

    public string RegisterEmailError
    {
        get => _registerEmailError;
        private set => SetProperty(ref _registerEmailError, value);
    }

    public string RegisterPasswordError
    {
        get => _registerPasswordError;
        private set => SetProperty(ref _registerPasswordError, value);
    }

    public string ConfirmPasswordError
    {
        get => _confirmPasswordError;
        private set => SetProperty(ref _confirmPasswordError, value);
    }

    public string UsernameHint => _text.Get("Access.UsernameHint");
    public string PasswordHint => _text.Get("Access.PasswordHint");

    public string TitleText => _text.Get("Access.Title");
    public string DescriptionText => _text.Get("Access.Description");
    public string UsernameLabel => _text.Get("Access.Username");
    public string PasswordLabel => _text.Get("Access.Password");
    public string LoginText => _text.Get("Access.Login");
    public string GuestText => _text.Get("Access.Guest");
    public string ProgressText => _text.Get("Access.Progress");
    public string ErrorHeadingText => _text.Get("Access.ErrorHeading");
    public string HelpText => _text.Get("Access.Help");
    public string RegisterText => _text.Get("Access.Register");
    public string RegisterHeadingText => _text.Get("Access.RegisterHeading");
    public string CreateAccountText => _text.Get("Access.CreateAccount");
    public string EmailLabel => _text.Get("Access.Email");
    public string ConfirmPasswordLabel => _text.Get("Access.ConfirmPassword");
    public string BackText => _text.Get("Access.Back");

    public IRelayCommand ShowRegistrationCommand { get; }
    public IRelayCommand CancelRegistrationCommand { get; }
    public IAsyncRelayCommand RegisterCommand { get; }

    private void NotifyLocalizationChanged()
    {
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
                Password = RegisterPassword
            };
            RegistrationMessage = string.Empty;
            await RunAccessAsync(() => _accounts.RegisterAccount(request),
                result => CompleteRegistration(result, request.Username), "Access.RegistrationFailed");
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
            ErrorMessage = _errors.FromResult(result, "Access.RegistrationFailed");
        }
    }

    private bool ValidateRegistration()
    {
        FieldValidationError username = RegistrationRules.ValidateUsername(RegisterUsername);
        FieldValidationError email = RegistrationRules.ValidateEmail(RegisterEmail);
        FieldValidationError password = RegistrationRules.ValidatePassword(RegisterPassword);
        FieldValidationError confirmation = RegistrationRules.ValidateConfirmation(RegisterPassword, ConfirmPassword);

        RegisterUsernameError = GetValidationText("Username", username);
        RegisterEmailError = GetValidationText("Email", email);
        RegisterPasswordError = GetValidationText("Password", password);
        ConfirmPasswordError = GetValidationText("ConfirmPassword", confirmation);

        bool isValid = username == FieldValidationError.None
            && email == FieldValidationError.None
            && password == FieldValidationError.None
            && confirmation == FieldValidationError.None;
        ErrorMessage = isValid ? string.Empty : _text.Get("Access.RegistrationInvalid");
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
        RegisterUsernameError = string.Empty;
        RegisterEmailError = string.Empty;
        RegisterPasswordError = string.Empty;
        ConfirmPasswordError = string.Empty;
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
                ErrorMessage = _text.Get("Access.MissingCredentials");
            }
            else
            {
                string username = Username.Trim();
                string password = Password;
                int revision = _accessRevision;
                await RunAccessAsync(() => _sessions.Login(username, password),
                    result => CompleteAccess(result, "Access.LoginFailed"), "Access.LoginFailed");
                if (revision == _accessRevision)
                {
                    Password = string.Empty;
                }
            }
        }
    }

    private Task EnterAsGuestAsync()
    {
        return RunAccessAsync(_sessions.CreateGuestSession,
            result => CompleteAccess(result, "Access.GuestFailed"), "Access.GuestFailed");
    }

    private async Task RunAccessAsync<T>(Func<ClientResult<T>> operation, Action<ClientResult<T>> apply,
        string fallbackKey)
    {
        if (CanAuthenticate)
        {
            using TransportOperation? reservation = Connection.TryReserveAccess();
            if (reservation is null)
            {
                ErrorMessage = _text.Get("Connection.ChangeBusy");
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
        return result.IsSuccess && result.Value is UserSession session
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
        _ = Connection.InitializeAsync();
    }

    public void OnNavigatedFrom()
    {
        _accessRevision++;
        IsBusy = false;
        Password = string.Empty;
        ClearRegistrationSecrets();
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
