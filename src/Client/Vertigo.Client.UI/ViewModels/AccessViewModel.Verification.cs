using System.Globalization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Trust;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.ViewModels.Verification;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class AccessViewModel
{
    private readonly DeviceTrustStore? _deviceTrust;
    private readonly VerificationCountdown _verification;
    private string _verificationUsername = string.Empty;
    private string _verificationCode = string.Empty;
    private bool _registrationVerification;
    private bool _hasDeviceTrustConsent;

    public IAsyncRelayCommand VerifyCodeCommand { get; }
    public IAsyncRelayCommand ResendCodeCommand { get; }
    public IAsyncRelayCommand CancelVerificationCommand { get; }
    private AccessChallenge? Challenge => _verification.Challenge;

    private static string Language => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    public bool IsVerificationOpen => Challenge is not null;
    public bool CanOfferTrust => IsVerificationOpen && !_registrationVerification && _deviceTrust?.IsAvailable == true;
    public bool CanVerifyCode => IsVerificationOpen && CanRunAccess && _verification.CanVerify(VerificationCode);
    public bool CanResendCode => CanRunAccess && _verification.CanResend;

    public string VerificationCode
    {
        get
        {
            return _verificationCode;
        }
        set
        {
            if (SetProperty(ref _verificationCode, value))
            {
                OnPropertyChanged(nameof(CanVerifyCode));
            }
        }
    }

    public bool HasDeviceTrustConsent
    {
        get
        {
            return _hasDeviceTrustConsent;
        }
        set
        {
            SetProperty(ref _hasDeviceTrustConsent, value);
        }
    }

    public string VerificationTitle => _text.Get(_registrationVerification
        ? "Access.Verification.RegisterTitle" : "Access.Verification.SignInTitle");
    public string VerificationAddress => _verification.Address;
    public string CodeText => _text.Get("Access.Verification.Code");
    public string VerifyCodeText => _text.Get("Access.Verification.Verify");
    public string ResendCodeText => _text.Get("Access.Verification.Resend");
    public string CancelVerificationText => _text.Get("Access.Verification.Cancel");
    public string TrustDeviceText => _text.Get("Access.Verification.Trust");
    public string ExpiryText => _verification.ExpiryText;
    public string ResendStatusText => _verification.ResendText;

    private void ShowChallenge(ClientResult<AccessChallenge> result, (string Username, bool Registration) attempt,
        bool resend = false)
    {
        if (result.IsSuccess && result.Value is AccessChallenge challenge)
        {
            SetChallenge(challenge, attempt.Username, attempt.Registration);
        }
        else
        {
            string fallback = GetChallengeFailureKey(resend, attempt.Registration);
            ErrorMessage = _errors.FromResult(result, fallback);
        }
    }

    private string GetChallengeFailureKey(bool resend, bool registration)
    {
        string key;
        if (resend && _verification.CanTryPreviousCode)
        {
            key = "Access.Verification.RetryPreviousCode";
        }
        else if (resend)
        {
            key = "Access.Verification.DeliveryFailed";
        }
        else
        {
            key = registration ? "Access.RegistrationFailed" : "Access.LoginFailed";
        }

        return key;
    }

    private void SetChallenge(AccessChallenge challenge, string username, bool registration)
    {
        _verification.Start(challenge);
        _verificationUsername = username;
        _registrationVerification = registration;
        VerificationCode = string.Empty;
        NotifyVerificationVisibility();
        NotifyVerificationLocalization();
    }

    private void CompleteSignIn(ClientResult<SignInStep> result, string username, ServerDestination? destination)
    {
        if (result.IsSuccess && result.Value is SignInStep step)
        {
            if (step.Session is UserSession session)
            {
                ClearVerification();
                if (step.DeviceCredential is { } credential && destination == Connection.VerifiedDestination
                    && destination is not null)
                {
                    _deviceTrust?.Save(destination, session.Username, credential);
                }
                _navigation.NavigateTo(NavigationPage.Home);
            }
            else if (step.Challenge is AccessChallenge challenge)
            {
                if (destination is not null)
                {
                    _deviceTrust?.Forget(destination);
                }
                SetChallenge(challenge, username, registration: false);
            }
        }
        else
        {
            ErrorMessage = _errors.FromResult(result, "Access.LoginFailed");
        }
    }

    private async Task VerifyCodeAsync()
    {
        if (!CanVerifyCode || Challenge is not AccessChallenge challenge)
        {
            return;
        }

        AccessConfirmation input = new()
        {
            OperationId = challenge.OperationId,
            ChallengeId = challenge.ChallengeId,
            Code = VerificationCode,
            HasDeviceTrustConsent = CanOfferTrust && HasDeviceTrustConsent
        };
        VerificationCode = string.Empty;
        string username = _verificationUsername;
        if (_registrationVerification)
        {
            await RunAccessAsync(() => _accounts.ConfirmRegistration(input), result =>
            {
                if (result.IsSuccess && result.Value)
                {
                    ClearVerification();
                }
                CompleteRegistration(result, username);
            }, "Access.RegistrationFailed");
        }
        else
        {
            ServerDestination? destination = Connection.VerifiedDestination;
            await RunAccessAsync(() => _sessions.ConfirmSignIn(input),
                result => CompleteSignIn(result, username, destination), "Access.LoginFailed");
        }
    }

    private async Task ResendCodeAsync()
    {
        if (CanResendCode && Challenge is AccessChallenge challenge)
        {
            VerificationCode = string.Empty;
            string username = _verificationUsername;
            bool registration = _registrationVerification;
            await RunAccessAsync(() => _sessions.ResendAccess(challenge.OperationId),
                result => ShowChallenge(result, (username, registration), resend: true),
                "Access.Verification.DeliveryFailed");
        }
    }

    private async Task CancelVerificationAsync()
    {
        if (Challenge is not AccessChallenge challenge)
        {
            return;
        }

        ServerDestination? destination = Connection.VerifiedDestination;
        _accessRevision++;
        _sessions.InvalidatePendingAccess();
        long? generation = _playerSession.Generation;
        ClearVerification();
        ClearAccessSecrets();
        ErrorMessage = string.Empty;
        IsBusy = false;
        if (generation is long current)
        {
            await Task.Run(() => _sessions.Logout(current));
            _playerSession.Clear(current);
        }

        using TransportOperation? reservation = Connection.TryReserveAccess();
        if (reservation is not null && destination == Connection.VerifiedDestination)
        {
            await Task.Run(() => _sessions.CancelAccess(challenge.OperationId));
        }
    }

    private void ClearVerification()
    {
        _verification.Stop();
        _verificationUsername = string.Empty;
        VerificationCode = string.Empty;
        HasDeviceTrustConsent = false;
        NotifyVerificationVisibility();
    }

    private void NotifyVerificationVisibility()
    {
        OnPropertyChanged(nameof(IsVerificationOpen));
        OnPropertyChanged(nameof(CanAuthenticate));
        OnPropertyChanged(nameof(ShowSignIn));
        OnPropertyChanged(nameof(ShowRegistrationForm));
        OnPropertyChanged(nameof(CanOfferTrust));
        NotifyVerificationState();
    }

    private void NotifyVerificationState()
    {
        OnPropertyChanged(nameof(CanVerifyCode));
        OnPropertyChanged(nameof(CanResendCode));
        OnPropertyChanged(nameof(ExpiryText));
        OnPropertyChanged(nameof(ResendStatusText));
    }

    private void NotifyVerificationLocalization()
    {
        OnPropertyChanged(nameof(VerificationTitle));
        OnPropertyChanged(nameof(VerificationAddress));
        OnPropertyChanged(nameof(CodeText));
        OnPropertyChanged(nameof(VerifyCodeText));
        OnPropertyChanged(nameof(ResendCodeText));
        OnPropertyChanged(nameof(CancelVerificationText));
        OnPropertyChanged(nameof(TrustDeviceText));
        NotifyVerificationState();
    }
}
