using CommunityToolkit.Mvvm.Input;

namespace Vertigo.Client.UI.ViewModels.Verification;

public interface IVerificationPanel
{
    string VerificationTitle { get; }
    string VerificationAddress { get; }
    string VerificationCode { get; set; }
    string CodeText { get; }
    string VerifyCodeText { get; }
    string ResendCodeText { get; }
    string CancelVerificationText { get; }
    string TrustDeviceText { get; }
    string ExpiryText { get; }
    string ResendStatusText { get; }
    bool CanOfferTrust { get; }
    bool HasDeviceTrustConsent { get; set; }
    bool CanVerifyCode { get; }
    bool CanResendCode { get; }
    IAsyncRelayCommand VerifyCodeCommand { get; }
    IAsyncRelayCommand ResendCodeCommand { get; }
    IAsyncRelayCommand CancelVerificationCommand { get; }
}
