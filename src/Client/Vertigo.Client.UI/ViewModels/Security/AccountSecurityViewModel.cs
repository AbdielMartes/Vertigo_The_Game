using System;
using System.Globalization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Verification;
using Vertigo.Contracts.Models;
using Vertigo.Registration;

namespace Vertigo.Client.UI.ViewModels.Security;

public sealed partial class AccountSecurityViewModel : ViewModelBase, IVerificationPanel
{

    private readonly IAccountClient _account;
    private readonly SecurityClientSession _session;
    private readonly UiServices _ui;
    private readonly VerificationCountdown _countdown;
    private Panel _panel;
    private AccountSecurityStage _stage;
    private AccountSecurityStatus? _status;
    private long? _generation;
    private ServerDestination? _destination;
    private int _revision;
    private bool _busy;
    private string _error = string.Empty;
    private string _currentPassword = string.Empty;
    private string _newPassword = string.Empty;
    private string _passwordConfirmation = string.Empty;
    private string _newEmail = string.Empty;
    private string _verificationCode = string.Empty;

    public IRelayCommand OpenPasswordCommand { get; }
    public IRelayCommand OpenEmailCommand { get; }
    public IRelayCommand OpenRevokeCommand { get; }
    public IAsyncRelayCommand ContinueCommand { get; }
    public IAsyncRelayCommand VerifyCodeCommand { get; }
    public IAsyncRelayCommand ResendCodeCommand { get; }
    public IAsyncRelayCommand CancelVerificationCommand { get; }
    public IAsyncRelayCommand RevokeCommand { get; }
    public IAsyncRelayCommand RefreshCommand { get; }

    public bool IsVisible => _generation.HasValue;
    public bool ShowSummary => _panel == Panel.Summary;
    public bool ShowPassword => _panel == Panel.Password;
    public bool ShowEmail => _panel == Panel.Email;
    public bool ShowChange => ShowPassword || ShowEmail;
    public bool ShowVerification => _panel == Panel.Verify;
    public bool ShowRevoke => _panel == Panel.Revoke;
    public bool CanStart => CanAct && _status is { IsEmailVerified: true };
    public bool CanAct => !_busy && _generation is long generation && _session.IsCurrent(generation);
    public bool CanRefresh => CanAct && ShowSummary;
    public bool CanOfferTrust => false;
    public bool HasDeviceTrustConsent
    {
        get
        {
            return false;
        }
        set
        {
        }
    }
    public bool CanVerifyCode => CanAct && _countdown.CanVerify(VerificationCode);
    public bool CanResendCode => CanAct && _countdown.CanResend;

    public string Error
    {
        get
        {
            return _error;
        }
        private set
        {
            SetProperty(ref _error, value);
        }
    }
    public string CurrentPassword
    {
        get
        {
            return _currentPassword;
        }
        set
        {
            SetProperty(ref _currentPassword, value);
        }
    }
    public string NewPassword
    {
        get
        {
            return _newPassword;
        }
        set
        {
            SetProperty(ref _newPassword, value);
        }
    }
    public string PasswordConfirmation
    {
        get
        {
            return _passwordConfirmation;
        }
        set
        {
            SetProperty(ref _passwordConfirmation, value);
        }
    }
    public string NewEmail
    {
        get
        {
            return _newEmail;
        }
        set
        {
            SetProperty(ref _newEmail, value);
        }
    }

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

    public string Heading => Text("Security.Title");
    public string MaskedEmail => _status?.MaskedEmail ?? string.Empty;
    public string EmailStatus => _status is null ? string.Empty
        : Text(_status.IsEmailVerified ? "Security.Verified" : "Security.Unverified");
    public string PasswordAction => Text("Security.ChangePassword");
    public string EmailAction => Text("Security.ChangeEmail");
    public string RevokeAction => Text("Security.RevokeTrust");
    public string CurrentPasswordText => Text("Security.CurrentPassword");
    public string NewPasswordText => Text("Security.NewPassword");
    public string ConfirmationText => Text("Security.Confirmation");
    public string NewEmailText => Text("Security.NewEmail");
    public string ConsequenceText => Text("Security.ChangeConsequence");
    public string RevokeConfirmation => Text("Security.RevokeConfirmation");
    public string ContinueText => Text("Security.Continue");
    public string RefreshText => Text("Security.Refresh");
    public string TogglePasswordText => Text("Access.TogglePassword");
    public string VerificationTitle => Text(_stage switch
    {
        AccountSecurityStage.CurrentEmail => "Security.VerifyCurrent",
        AccountSecurityStage.NewEmail => "Security.VerifyNew",
        _ => "Security.VerifyPassword"
    });
    public string VerificationAddress => _countdown.Address;
    public string CodeText => Text("Access.Verification.Code");
    public string VerifyCodeText => Text("Access.Verification.Verify");
    public string ResendCodeText => Text("Access.Verification.Resend");
    public string CancelVerificationText => Text("Access.Verification.Cancel");
    public string TrustDeviceText => string.Empty;
    public string ExpiryText => _countdown.ExpiryText;
    public string ResendStatusText => _countdown.ResendText;

    public AccountSecurityViewModel(IAccountClient account, SecurityClientSession session, UiServices ui)
    {
        _account = account;
        _session = session;
        _ui = ui;
        _countdown = new VerificationCountdown(ui.Text, RefreshCountdown);
        OpenPasswordCommand = new RelayCommand(() => Select(Panel.Password));
        OpenEmailCommand = new RelayCommand(() => Select(Panel.Email));
        OpenRevokeCommand = new RelayCommand(() => Select(Panel.Revoke));
        ContinueCommand = new AsyncRelayCommand(ContinueAsync);
        VerifyCodeCommand = new AsyncRelayCommand(VerifyAsync);
        ResendCodeCommand = new AsyncRelayCommand(ResendAsync);
        CancelVerificationCommand = new AsyncRelayCommand(CancelAsync);
        RevokeCommand = new AsyncRelayCommand(RevokeAsync);
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
    }

    public void Open()
    {
        _generation = _session.Generation;
        _destination = _session.Destination;
        _status = null;
        OnPropertyChanged(nameof(IsVisible));
        Select(Panel.Summary);
        RefreshLanguage();
        if (IsVisible)
        {
            RefreshCommand.Execute(null);
        }
    }

    public void Close()
    {
        long? generation = _generation;
        Guid? operation = _countdown.Challenge?.OperationId;
        _revision++;
        _generation = null;
        _status = null;
        Select(Panel.Summary);
        if (generation is long current && operation is Guid id)
        {
            _ = _session.Run(current, token => _account.CancelSecurityChange(id, token));
        }
    }

    public void RefreshLanguage()
    {
        foreach (string property in new[]
        {
            nameof(Heading), nameof(MaskedEmail), nameof(EmailStatus), nameof(PasswordAction), nameof(EmailAction),
            nameof(RevokeAction), nameof(CurrentPasswordText), nameof(NewPasswordText), nameof(ConfirmationText),
            nameof(NewEmailText), nameof(ConsequenceText), nameof(RevokeConfirmation), nameof(ContinueText),
            nameof(RefreshText), nameof(TogglePasswordText), nameof(VerificationTitle), nameof(VerificationAddress),
            nameof(CodeText), nameof(VerifyCodeText), nameof(ResendCodeText), nameof(CancelVerificationText)
        })
        {
            OnPropertyChanged(property);
        }

        RefreshCountdown();
    }

    private async Task RefreshAsync()
    {
        if (_generation is long generation && CanRefresh)
        {
            int revision = _revision;
            SetBusy(true);
            ClientResult<AccountSecurityStatus> result = await _session.Run(generation, _account.GetAccountSecurity);
            if (IsCurrent(generation, revision))
            {
                SetBusy(false);
                _status = result.Value;
                HandleFailure(result, generation);
                RefreshLanguage();
                OnPropertyChanged(nameof(CanStart));
            }
        }
    }

    private Task ContinueAsync()
    {
        if (!CanAct || !ShowChange || _generation is not long generation)
        {
            return Task.CompletedTask;
        }

        if (ValidateInput() is string key)
        {
            Error = Text(key);
            return Task.CompletedTask;
        }

        Func<string, ClientResult<AccountSecurityStep>> request = BuildRequest();
        ClearPasswords();
        NewEmail = string.Empty;
        return RunStepAsync(generation, request, finalConfirmation: false);
    }

    private string? ValidateInput()
    {
        string? key = null;
        if (RegistrationRules.ValidatePassword(CurrentPassword) == FieldValidationError.Required)
        {
            key = "Security.MissingCurrent";
        }
        else if (ShowEmail)
        {
            if (RegistrationRules.ValidateEmail(NewEmail) != FieldValidationError.None)
            {
                key = "Security.InvalidEmail";
            }
        }
        else if (RegistrationRules.ValidatePassword(NewPassword) != FieldValidationError.None)
        {
            key = "Security.InvalidPassword";
        }
        else if (RegistrationRules.ValidateConfirmation(NewPassword, PasswordConfirmation) != FieldValidationError.None)
        {
            key = "Security.ConfirmationMismatch";
        }

        return key;
    }

    private Func<string, ClientResult<AccountSecurityStep>> BuildRequest()
    {
        string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        Func<string, ClientResult<AccountSecurityStep>> request;
        if (ShowPassword)
        {
            PasswordChange change = new()
            {
                CurrentPassword = CurrentPassword, NewPassword = NewPassword,
                NewPasswordConfirmation = PasswordConfirmation, Language = language
            };
            request = token => _account.BeginPasswordChange(change, token);
        }
        else
        {
            EmailChange change = new() { CurrentPassword = CurrentPassword, NewEmail = NewEmail, Language = language };
            request = token => _account.BeginEmailChange(change, token);
        }

        return request;
    }

    private Task VerifyAsync()
    {
        if (!CanVerifyCode || _countdown.Challenge is not { } challenge || _generation is not long generation)
        {
            return Task.CompletedTask;
        }

        AccessConfirmation proof = new()
        {
            OperationId = challenge.OperationId, ChallengeId = challenge.ChallengeId, Code = VerificationCode
        };
        VerificationCode = string.Empty;
        return RunStepAsync(generation, token => _account.ConfirmSecurityChange(proof, token),
            _stage is AccountSecurityStage.Password or AccountSecurityStage.NewEmail);
    }

    private Task ResendAsync()
    {
        if (!CanResendCode || _countdown.Challenge is not { } challenge || _generation is not long generation)
        {
            return Task.CompletedTask;
        }

        VerificationCode = string.Empty;
        return RunStepAsync(generation, token => _account.ResendSecurityChange(challenge.OperationId, token), false);
    }

    private async Task RunStepAsync(long generation, Func<string, ClientResult<AccountSecurityStep>> request,
        bool finalConfirmation)
    {
        int revision = _revision;
        ServerDestination? destination = _destination;
        Error = string.Empty;
        SetBusy(true);
        ClientResult<AccountSecurityStep> result = await _session.Run(generation, request);
        if (RetireIfNeeded(result, (generation, destination), finalConfirmation))
        {
            return;
        }

        if (!IsCurrent(generation, revision))
        {
            if (result.Value?.Challenge is { } abandoned && _session.IsCurrent(generation))
            {
                await _session.Run(generation, token => _account.CancelSecurityChange(abandoned.OperationId, token));
            }
            return;
        }

        SetBusy(false);
        HandleFailure(result, generation);
        if (result.Value is { Challenge: { } challenge } step)
        {
            _panel = Panel.Verify;
            _stage = step.Stage;
            _countdown.Start(challenge);
            Error = step.MessageKey is { } key ? Text(key) : string.Empty;
            RefreshPanels();
            RefreshLanguage();
        }
    }

    private bool RetireIfNeeded(ClientResult<AccountSecurityStep> result,
        (long Generation, ServerDestination? Destination) session, bool finalConfirmation)
    {
        bool completed = result.Value?.Stage == AccountSecurityStage.Completed;
        if (!_session.IsCurrentOrEnded(session.Generation) || (!completed && !(finalConfirmation && IsUncertain(
            result))))
        {
            return false;
        }

        _session.ForgetTrust(session.Destination);
        _ui.SessionGuard.Invalidate(session.Generation, completed ? "Security.Changed" : "Security.OutcomeUnknown");
        return true;
    }

    private static bool IsUncertain(ClientResult<AccountSecurityStep> result)
    {
        return !result.IsSuccess && result.Failure is not (FailureKind.Business or FailureKind.ConfigurationFailure);
    }

    private async Task CancelAsync()
    {
        if (_generation is not long generation)
        {
            return;
        }

        Guid? operation = _countdown.Challenge?.OperationId;
        _revision++;
        Select(Panel.Summary);
        if (operation is Guid id)
        {
            int revision = _revision;
            ClientResult<bool> result = await _session.Run(generation, token => _account.CancelSecurityChange(id,
                token));
            if (IsCurrent(generation, revision))
            {
                HandleFailure(result, generation);
            }
        }
    }

    private async Task RevokeAsync()
    {
        if (!CanAct || !ShowRevoke || _generation is not long generation)
        {
            return;
        }

        int revision = _revision;
        SetBusy(true);
        ClientResult<bool> result = await _session.Run(generation, _account.RevokeDeviceTrust);
        if (IsCurrent(generation, revision))
        {
            SetBusy(false);
            if (result.IsSuccess && result.Value)
            {
                _session.ForgetTrust(_destination);
                Select(Panel.Summary);
                Error = Text("Security.TrustRevoked");
            }
            else
            {
                HandleFailure(result, generation);
            }
        }
    }

    private void HandleFailure<T>(ClientResult<T> result, long generation)
    {
        if (_ui.Errors.IsUnauthorized(result))
        {
            _ui.SessionGuard.Invalidate(generation);
        }
        else if (!result.IsSuccess)
        {
            Error = _ui.Errors.FromResult(result, "Security.Failed");
        }
    }

    private bool IsCurrent(long generation, int revision)
    {
        return _generation == generation && _revision == revision && _session.IsCurrent(generation);
    }

    private void Select(Panel panel)
    {
        ClearPasswords();
        NewEmail = string.Empty;
        VerificationCode = string.Empty;
        _countdown.Stop();
        _panel = panel;
        Error = string.Empty;
        SetBusy(false);
        RefreshPanels();
    }

    private void ClearPasswords()
    {
        CurrentPassword = string.Empty;
        NewPassword = string.Empty;
        PasswordConfirmation = string.Empty;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        OnPropertyChanged(nameof(CanAct));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanRefresh));
        RefreshCountdown();
    }

    private void RefreshPanels()
    {
        OnPropertyChanged(nameof(ShowSummary));
        OnPropertyChanged(nameof(ShowChange));
        OnPropertyChanged(nameof(ShowPassword));
        OnPropertyChanged(nameof(ShowEmail));
        OnPropertyChanged(nameof(ShowVerification));
        OnPropertyChanged(nameof(ShowRevoke));
        OnPropertyChanged(nameof(CanRefresh));
    }

    private void RefreshCountdown()
    {
        OnPropertyChanged(nameof(CanVerifyCode));
        OnPropertyChanged(nameof(CanResendCode));
        OnPropertyChanged(nameof(ExpiryText));
        OnPropertyChanged(nameof(ResendStatusText));
    }

    private string Text(string key)
    {
        return _ui.Text.Get(key);
    }
    private enum Panel
    {
        Summary, Password, Email, Verify, Revoke
    }
}
