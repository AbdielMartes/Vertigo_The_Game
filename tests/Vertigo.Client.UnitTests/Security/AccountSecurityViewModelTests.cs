using System.Security.Cryptography;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Trust;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Security;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Security;

public sealed class AccountSecurityViewModelTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Open_GuestAndRegisteredAccounts_RejectsIsVisible()
    {
        Fixture guest = new(guest: true);
        await guest.OpenAsync();

        Assert.False(guest.View.IsVisible);
    }

    [Fact]
    public async Task Open_GuestAndRegisteredAccounts_RejectsCanStart()
    {
        Fixture guest = new(guest: true);
        await guest.OpenAsync();

        Assert.False(guest.View.CanStart);
    }

    [Fact]
    public async Task Open_GuestAndRegisteredAccounts_MatchesStatusReads()
    {
        Fixture guest = new(guest: true);
        await guest.OpenAsync();

        Assert.Equal(0, guest.Client.StatusReads);
    }

    [Fact]
    public async Task Open_GuestAndRegisteredAccounts_ConfirmsIsVisible()
    {
        Fixture guest = new(guest: true);
        await guest.OpenAsync();

        Fixture player = new();
        await player.OpenAsync();

        Assert.True(player.View.IsVisible);
    }

    [Fact]
    public async Task Open_GuestAndRegisteredAccounts_ConfirmsCanStart()
    {
        Fixture guest = new(guest: true);
        await guest.OpenAsync();

        Fixture player = new();
        await player.OpenAsync();

        Assert.True(player.View.CanStart);
    }

    [Fact]
    public async Task Open_GuestAndRegisteredAccounts_MatchesMaskedEmail()
    {
        Fixture guest = new(guest: true);
        await guest.OpenAsync();

        Fixture player = new();
        await player.OpenAsync();

        Assert.Equal("••••@example.test", player.View.MaskedEmail);
    }

    [Fact]
    public async Task Open_GuestAndRegisteredAccounts_RetainsEmailStatus()
    {
        Fixture guest = new(guest: true);
        await guest.OpenAsync();

        Fixture player = new();
        await player.OpenAsync();

        Assert.NotEmpty(player.View.EmailStatus);
    }

    [Fact]
    public async Task Open_GuestAndRegisteredAccounts_RetainsHeading()
    {
        Fixture guest = new(guest: true);
        await guest.OpenAsync();

        Fixture player = new();
        await player.OpenAsync();

        Assert.NotEmpty(player.View.Heading);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_RetainsError()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.NotEmpty(fixture.View.Error);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_MatchesBeginCalls()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.Equal(0, fixture.Client.BeginCalls);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_RetainsViewError()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.NotEmpty(fixture.View.Error);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_RetainsFixtureError()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.NewPassword = NewPassword();
        fixture.View.PasswordConfirmation = "different";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.NotEmpty(fixture.View.Error);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_MatchesClientBeginCalls()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.NewPassword = NewPassword();
        fixture.View.PasswordConfirmation = "different";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.Equal(0, fixture.Client.BeginCalls);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_ConfirmsShowVerification()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.NewPassword = NewPassword();
        fixture.View.PasswordConfirmation = "different";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        fixture.View.PasswordConfirmation = fixture.View.NewPassword;
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.True(fixture.View.ShowVerification);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_RejectsCanOfferTrust()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.NewPassword = NewPassword();
        fixture.View.PasswordConfirmation = "different";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        fixture.View.PasswordConfirmation = fixture.View.NewPassword;
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.False(fixture.View.CanOfferTrust);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_LeavesEmptyCurrentPassword()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.NewPassword = NewPassword();
        fixture.View.PasswordConfirmation = "different";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        fixture.View.PasswordConfirmation = fixture.View.NewPassword;
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.Empty(fixture.View.CurrentPassword);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_LeavesEmptyNewPassword()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.NewPassword = NewPassword();
        fixture.View.PasswordConfirmation = "different";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        fixture.View.PasswordConfirmation = fixture.View.NewPassword;
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.Empty(fixture.View.NewPassword);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_LeavesEmptyPasswordConfirmation()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.NewPassword = NewPassword();
        fixture.View.PasswordConfirmation = "different";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        fixture.View.PasswordConfirmation = fixture.View.NewPassword;
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.Empty(fixture.View.PasswordConfirmation);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_MatchesFixtureBeginCalls()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.NewPassword = NewPassword();
        fixture.View.PasswordConfirmation = "different";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        fixture.View.PasswordConfirmation = fixture.View.NewPassword;
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.Equal(1, fixture.Client.BeginCalls);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_RetainsVerificationAddress()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.NewPassword = NewPassword();
        fixture.View.PasswordConfirmation = "different";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        fixture.View.PasswordConfirmation = fixture.View.NewPassword;
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.NotEmpty(fixture.View.VerificationAddress);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_RetainsExpiryText()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.NewPassword = NewPassword();
        fixture.View.PasswordConfirmation = "different";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        fixture.View.PasswordConfirmation = fixture.View.NewPassword;
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.NotEmpty(fixture.View.ExpiryText);
    }

    [Fact]
    public async Task Password_InvalidFieldsThenChallenge_MatchesCancelled()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenPasswordCommand.Execute(null);
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewPassword = "short";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        fixture.View.NewPassword = NewPassword();
        fixture.View.PasswordConfirmation = "different";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        fixture.View.PasswordConfirmation = fixture.View.NewPassword;
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        await fixture.View.CancelVerificationCommand.ExecuteAsync(null);

        Assert.Equal(fixture.Client.Operation, fixture.Client.Cancelled);
    }

    [Fact]
    public async Task Email_TwoVerificationStages_MatchesBeginCalls()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenEmailCommand.Execute(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewEmail = "invalid";
        await fixture.View.ContinueCommand.ExecuteAsync(null);

        Assert.Equal(0, fixture.Client.BeginCalls);
    }

    [Fact]
    public async Task Email_TwoVerificationStages_RejectsCanVerifyCode()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenEmailCommand.Execute(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewEmail = "invalid";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        await fixture.BeginEmailAsync();

        fixture.View.VerificationCode = "１２３４５６";

        Assert.False(fixture.View.CanVerifyCode);
    }

    [Fact]
    public async Task Email_TwoVerificationStages_MatchesLastProof()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenEmailCommand.Execute(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewEmail = "invalid";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        await fixture.BeginEmailAsync();

        fixture.View.VerificationCode = "１２３４５６";
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Equal("012345", fixture.Client.LastProof?.Code);
    }

    [Fact]
    public async Task Email_TwoVerificationStages_ChangesVerificationTitle()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenEmailCommand.Execute(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewEmail = "invalid";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        await fixture.BeginEmailAsync();
        string firstTitle = fixture.View.VerificationTitle;

        fixture.View.VerificationCode = "１２３４５６";
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.NotEqual(firstTitle, fixture.View.VerificationTitle);
    }

    [Fact]
    public async Task Email_TwoVerificationStages_LeavesEmptyVerificationCode()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenEmailCommand.Execute(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewEmail = "invalid";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        await fixture.BeginEmailAsync();

        fixture.View.VerificationCode = "１２３４５６";
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Empty(fixture.View.VerificationCode);
    }

    [Fact]
    public async Task Email_TwoVerificationStages_ConfirmsShowVerification()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenEmailCommand.Execute(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewEmail = "invalid";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        await fixture.BeginEmailAsync();

        fixture.View.VerificationCode = "１２３４５６";
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.True(fixture.View.ShowVerification);
    }

    [Fact]
    public async Task Email_TwoVerificationStages_RejectsCanOfferTrust()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenEmailCommand.Execute(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewEmail = "invalid";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        await fixture.BeginEmailAsync();

        fixture.View.VerificationCode = "１２３４５６";
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.False(fixture.View.CanOfferTrust);
    }

    [Fact]
    public async Task Email_TwoVerificationStages_ConfirmsCanResendCode()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenEmailCommand.Execute(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewEmail = "invalid";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        await fixture.BeginEmailAsync();

        fixture.View.VerificationCode = "１２３４５６";
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.True(fixture.View.CanResendCode);
    }

    [Fact]
    public async Task Email_TwoVerificationStages_MatchesResends()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenEmailCommand.Execute(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewEmail = "invalid";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        await fixture.BeginEmailAsync();

        fixture.View.VerificationCode = "１２３４５６";
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);
        await fixture.View.ResendCodeCommand.ExecuteAsync(null);

        Assert.Equal(1, fixture.Client.Resends);
    }

    [Fact]
    public async Task Email_TwoVerificationStages_MatchesKey()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenEmailCommand.Execute(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewEmail = "invalid";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        await fixture.BeginEmailAsync();

        fixture.View.VerificationCode = "１２３４５６";
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);
        await fixture.View.ResendCodeCommand.ExecuteAsync(null);

        fixture.View.VerificationCode = "002345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Equal("Security.Changed", fixture.Guard.Key);
    }

    [Fact]
    public async Task Email_TwoVerificationStages_RejectsIsAuthenticated()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenEmailCommand.Execute(null);
        fixture.View.CurrentPassword = fixture.Password;
        fixture.View.NewEmail = "invalid";
        await fixture.View.ContinueCommand.ExecuteAsync(null);
        await fixture.BeginEmailAsync();

        fixture.View.VerificationCode = "１２３４５６";
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);
        await fixture.View.ResendCodeCommand.ExecuteAsync(null);

        fixture.View.VerificationCode = "002345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.False(fixture.Session.IsAuthenticated);
    }

    [Fact]
    public async Task Email_SecondDeliveryFails_ConfirmsShowVerification()
    {
        Fixture fixture = new();
        fixture.Client.HasSecondDeliveryFailure = true;
        await fixture.OpenAsync();
        await fixture.BeginEmailAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.True(fixture.View.ShowVerification);
    }

    [Fact]
    public async Task Email_SecondDeliveryFails_RetainsError()
    {
        Fixture fixture = new();
        fixture.Client.HasSecondDeliveryFailure = true;
        await fixture.OpenAsync();
        await fixture.BeginEmailAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.NotEmpty(fixture.View.Error);
    }

    [Fact]
    public async Task Email_SecondDeliveryFails_RejectsCanVerifyCode()
    {
        Fixture fixture = new();
        fixture.Client.HasSecondDeliveryFailure = true;
        await fixture.OpenAsync();
        await fixture.BeginEmailAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);
        fixture.View.VerificationCode = "123456";

        Assert.False(fixture.View.CanVerifyCode);
    }

    [Fact]
    public async Task Email_SecondDeliveryFails_ConfirmsCanResendCode()
    {
        Fixture fixture = new();
        fixture.Client.HasSecondDeliveryFailure = true;
        await fixture.OpenAsync();
        await fixture.BeginEmailAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);
        fixture.View.VerificationCode = "123456";

        Assert.True(fixture.View.CanResendCode);
    }

    [Fact]
    public async Task Email_SecondDeliveryFails_MatchesResends()
    {
        Fixture fixture = new();
        fixture.Client.HasSecondDeliveryFailure = true;
        await fixture.OpenAsync();
        await fixture.BeginEmailAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);
        fixture.View.VerificationCode = "123456";
        await fixture.View.ResendCodeCommand.ExecuteAsync(null);

        Assert.Equal(1, fixture.Client.Resends);
    }

    [Fact]
    public async Task Email_SecondDeliveryFails_ConfirmsCanVerifyCode()
    {
        Fixture fixture = new();
        fixture.Client.HasSecondDeliveryFailure = true;
        await fixture.OpenAsync();
        await fixture.BeginEmailAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);
        fixture.View.VerificationCode = "123456";
        await fixture.View.ResendCodeCommand.ExecuteAsync(null);
        fixture.View.VerificationCode = "010203";

        Assert.True(fixture.View.CanVerifyCode);
    }

    [Fact]
    public async Task Confirm_FinalResponseLost_MatchesKey()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.TechnicalFailure(
            FailureKind.ChannelClosed);
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Equal("Security.OutcomeUnknown", fixture.Guard.Key);
    }

    [Fact]
    public async Task Confirm_SuppressedDuringKnownSqlOutage_MatchesIsAuthenticated()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.TechnicalFailure(
            FailureKind.DependencyUnavailable, wasRequestSuppressed: true);
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";

        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.True(fixture.Session.IsAuthenticated);
    }

    [Fact]
    public async Task Confirm_SuppressedDuringKnownSqlOutage_MatchesShowVerification()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.TechnicalFailure(
            FailureKind.DependencyUnavailable, wasRequestSuppressed: true);
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";

        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.True(fixture.View.ShowVerification);
    }

    [Fact]
    public async Task Confirm_SuppressedDuringKnownSqlOutage_MatchesCanAct()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.TechnicalFailure(
            FailureKind.DependencyUnavailable, wasRequestSuppressed: true);
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";

        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.True(fixture.View.CanAct);
    }

    [Fact]
    public async Task Confirm_SuppressedDuringKnownSqlOutage_MatchesVerificationCode()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.TechnicalFailure(
            FailureKind.DependencyUnavailable, wasRequestSuppressed: true);
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";

        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, fixture.View.VerificationCode);
    }

    [Fact]
    public async Task Refresh_UnexpectedLocalFailure_MatchesCanRefresh()
    {
        Fixture fixture = new();
        fixture.Client.BeforeStatusRead = () => throw new InvalidOperationException();

        await fixture.OpenAsync();

        Assert.True(fixture.View.CanRefresh);
    }

    [Fact]
    public async Task Refresh_UnexpectedLocalFailure_MatchesError()
    {
        Fixture fixture = new();
        fixture.Client.BeforeStatusRead = () => throw new InvalidOperationException();

        await fixture.OpenAsync();

        Assert.True(fixture.View.Error.Length > 0);
    }

    [Fact]
    public async Task Confirm_FinalResponseLost_MatchesConfirmCalls()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.TechnicalFailure(
            FailureKind.ChannelClosed);
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Equal(1, fixture.Client.ConfirmCalls);
    }

    [Fact]
    public async Task Confirm_FinalResponseLost_RejectsIsAuthenticated()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.TechnicalFailure(
            FailureKind.ChannelClosed);
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.False(fixture.Session.IsAuthenticated);
    }

    [Fact]
    public async Task Confirm_IncorrectCode_LeavesUnsetKey()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.BusinessFailure(
            "AccessVerification.InvalidCode", "Access.Verification.InvalidCode");
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.Null(fixture.Guard.Key);
    }

    [Fact]
    public async Task Confirm_IncorrectCode_RetainsError()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.BusinessFailure(
            "AccessVerification.InvalidCode", "Access.Verification.InvalidCode");
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.NotEmpty(fixture.View.Error);
    }

    [Fact]
    public async Task Confirm_IncorrectCode_ConfirmsIsAuthenticated()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.BusinessFailure(
            "AccessVerification.InvalidCode", "Access.Verification.InvalidCode");
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.True(fixture.Session.IsAuthenticated);
    }

    [Fact]
    public async Task Confirm_IncorrectCode_ConfirmsShowVerification()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.BusinessFailure(
            "AccessVerification.InvalidCode", "Access.Verification.InvalidCode");
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);

        Assert.True(fixture.View.ShowVerification);
    }

    [Fact]
    public async Task Confirm_IncorrectCode_ConfirmsCanVerifyCode()
    {
        Fixture fixture = new();
        fixture.Client.ConfirmOverride = _ => ClientResult<AccountSecurityStep>.BusinessFailure(
            "AccessVerification.InvalidCode", "Access.Verification.InvalidCode");
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";
        await fixture.View.VerifyCodeCommand.ExecuteAsync(null);
        fixture.View.VerificationCode = "123456";

        Assert.True(fixture.View.CanVerifyCode);
    }

    [Fact]
    public async Task Cancel_InitialSendInProgress_ConfirmsShowSummary()
    {
        Fixture fixture = new();
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        fixture.Client.BeforeBegin = () =>
        {
            started.SetResult();
            if (!release.Wait(Timeout))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
        };
        await fixture.OpenAsync();
        Task begin = fixture.BeginEmailAsync();
        try
        {
            await started.Task.WaitAsync(Timeout);
            await fixture.View.CancelVerificationCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }
        await begin;

        Assert.True(fixture.View.ShowSummary);
    }

    [Fact]
    public async Task Cancel_InitialSendInProgress_RejectsShowVerification()
    {
        Fixture fixture = new();
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        fixture.Client.BeforeBegin = () =>
        {
            started.SetResult();
            if (!release.Wait(Timeout))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
        };
        await fixture.OpenAsync();
        Task begin = fixture.BeginEmailAsync();
        try
        {
            await started.Task.WaitAsync(Timeout);
            await fixture.View.CancelVerificationCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }
        await begin;

        Assert.False(fixture.View.ShowVerification);
    }

    [Fact]
    public async Task Cancel_InitialSendInProgress_MatchesCancelled()
    {
        Fixture fixture = new();
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        fixture.Client.BeforeBegin = () =>
        {
            started.SetResult();
            if (!release.Wait(Timeout))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
        };
        await fixture.OpenAsync();
        Task begin = fixture.BeginEmailAsync();
        try
        {
            await started.Task.WaitAsync(Timeout);
            await fixture.View.CancelVerificationCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }
        await begin;

        Assert.Equal(fixture.Client.Operation, fixture.Client.Cancelled);
    }

    [Fact]
    public async Task Confirm_LateCompletion_MatchesPlayerId()
    {
        Fixture fixture = new();
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        fixture.Client.ConfirmOverride = _ =>
        {
            started.SetResult();
            if (!release.Wait(Timeout))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
            return ClientResult<AccountSecurityStep>.Success(
                new AccountSecurityStep { Stage = AccountSecurityStage.Completed });
        };
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";
        Task pending = fixture.View.VerifyCodeCommand.ExecuteAsync(null);
        UserSession replacement = NewSession(guest: false);
        try
        {
            await started.Task.WaitAsync(Timeout);
            fixture.View.Close();
            fixture.Session.SetSession(replacement);
        }
        finally
        {
            release.Set();
        }
        await pending;

        Assert.Equal(replacement.PlayerId, fixture.Session.PlayerId);
    }

    [Fact]
    public async Task Confirm_LateCompletion_LeavesUnsetKey()
    {
        Fixture fixture = new();
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new(false);
        fixture.Client.ConfirmOverride = _ =>
        {
            started.SetResult();
            if (!release.Wait(Timeout))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
            return ClientResult<AccountSecurityStep>.Success(
                new AccountSecurityStep { Stage = AccountSecurityStage.Completed });
        };
        await fixture.OpenAsync();
        await fixture.BeginPasswordAsync();
        fixture.View.VerificationCode = "012345";
        Task pending = fixture.View.VerifyCodeCommand.ExecuteAsync(null);
        UserSession replacement = NewSession(guest: false);
        try
        {
            await started.Task.WaitAsync(Timeout);
            fixture.View.Close();
            fixture.Session.SetSession(replacement);
        }
        finally
        {
            release.Set();
        }
        await pending;

        Assert.Null(fixture.Guard.Key);
    }

    [Fact]
    public async Task RevokeTrust_Confirmed_ConfirmsShowRevoke()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenRevokeCommand.Execute(null);

        Assert.True(fixture.View.ShowRevoke);
    }

    [Fact]
    public async Task RevokeTrust_Confirmed_RetainsRevokeConfirmation()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenRevokeCommand.Execute(null);

        Assert.NotEmpty(fixture.View.RevokeConfirmation);
    }

    [Fact]
    public async Task RevokeTrust_Confirmed_MatchesRevokedTrust()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenRevokeCommand.Execute(null);
        await fixture.View.RevokeCommand.ExecuteAsync(null);

        Assert.Equal(1, fixture.Client.RevokedTrust);
    }

    [Fact]
    public async Task RevokeTrust_Confirmed_ConfirmsShowSummary()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenRevokeCommand.Execute(null);
        await fixture.View.RevokeCommand.ExecuteAsync(null);

        Assert.True(fixture.View.ShowSummary);
    }

    [Fact]
    public async Task RevokeTrust_Confirmed_ConfirmsIsAuthenticated()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenRevokeCommand.Execute(null);
        await fixture.View.RevokeCommand.ExecuteAsync(null);

        Assert.True(fixture.Session.IsAuthenticated);
    }

    [Fact]
    public async Task RevokeTrust_Confirmed_RetainsError()
    {
        Fixture fixture = new();
        await fixture.OpenAsync();
        fixture.View.OpenRevokeCommand.Execute(null);
        await fixture.View.RevokeCommand.ExecuteAsync(null);

        Assert.NotEmpty(fixture.View.Error);
    }

    [Fact]
    public async Task UnauthorizedStatus_CurrentAndReplacementSessions_RejectsIsAuthenticated()
    {
        Fixture fixture = new();
        fixture.Client.Status = ClientResult<AccountSecurityStatus>.BusinessFailure(
            ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized);
        await fixture.OpenAsync();

        Assert.False(fixture.Session.IsAuthenticated);
    }

    [Fact]
    public async Task UnauthorizedStatus_CurrentAndReplacementSessions_RejectsCanStart()
    {
        Fixture fixture = new();
        fixture.Client.Status = ClientResult<AccountSecurityStatus>.BusinessFailure(
            ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized);
        await fixture.OpenAsync();

        Assert.False(fixture.View.CanStart);
    }

    private static string NewPassword()
    {
        return "Ab2!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
    }

    private static UserSession NewSession(bool guest)
    {
        return new()
        {
            PlayerId = Guid.NewGuid(), Username = "Builder",
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            ExpiresAt = DateTime.UtcNow.AddHours(1), IsGuest = guest
        };
    }

    private sealed class Fixture
    {
        internal AccountSecurityViewModel View { get; }
        internal AccountStub Client { get; } = new();
        internal PlayerSession Session { get; } = new(TimeProvider.System);
        internal GuardStub Guard { get; }
        internal string Password { get; } = NewPassword();

        internal Fixture(bool guest = false)
        {
            Session.SetSession(NewSession(guest));
            Guard = new GuardStub(Session);
            TextLocalizer text = new();
            View = new AccountSecurityViewModel(Client, new SecurityClientSession(Session,
                new ActiveServerConnection(Session), new DeviceTrustStore(null)),
                new UiServices(new ClientErrorText(text), text, Guard));
        }

        internal async Task OpenAsync()
        {
            View.Open();
            if (View.RefreshCommand.ExecutionTask is Task load)
            {
                await load;
            }
        }

        internal Task BeginPasswordAsync()
        {
            View.OpenPasswordCommand.Execute(null);
            View.CurrentPassword = Password;
            View.NewPassword = NewPassword();
            View.PasswordConfirmation = View.NewPassword;
            return View.ContinueCommand.ExecuteAsync(null);
        }

        internal Task BeginEmailAsync()
        {
            View.OpenEmailCommand.Execute(null);
            View.CurrentPassword = Password;
            View.NewEmail = "new@example.test";
            return View.ContinueCommand.ExecuteAsync(null);
        }
    }

    private sealed class GuardStub : ISessionGuard
    {
        private readonly PlayerSession _session;
        internal string? Key { get; private set; }

        internal GuardStub(PlayerSession session)
        {
            _session = session;
        }
        public bool HasActiveSession()
        {
            return _session.IsAuthenticated;
        }
        public bool IsCurrent(long session)
        {
            return _session.IsCurrent(session);
        }
        public string? TakeInvalidationMessage()
        {
            return Key;
        }

        public void Invalidate(long? generation = null, string? messageKey = null)
        {
            if (generation is long value && _session.IsCurrent(value))
            {
                Key = messageKey;
                _session.Clear(value);
            }
        }
    }

    private sealed class AccountStub : IAccountClient
    {
        private AccountSecurityStage _stage;
        internal Guid Operation { get; } = Guid.NewGuid();
        internal Guid? Cancelled { get; private set; }
        internal int BeginCalls { get; private set; }
        internal int ConfirmCalls { get; private set; }
        internal int StatusReads { get; private set; }
        internal int RevokedTrust { get; private set; }
        internal int Resends { get; private set; }
        internal AccessConfirmation? LastProof { get; private set; }
        internal bool HasSecondDeliveryFailure { get; set; }
        internal Action? BeforeBegin { get; set; }
        internal Action? BeforeStatusRead { get; set; }
        internal Func<AccessConfirmation, ClientResult<AccountSecurityStep>>? ConfirmOverride { get; set; }
        internal ClientResult<AccountSecurityStatus> Status { get; set; } =
            ClientResult<AccountSecurityStatus>.Success(new AccountSecurityStatus
            {
                MaskedEmail = "••••@example.test", IsEmailVerified = true
            });

        public ClientResult<AccountSecurityStatus> GetAccountSecurity(string token)
        {
            StatusReads++;
            BeforeStatusRead?.Invoke();
            return Status;
        }

        public ClientResult<AccountSecurityStep> BeginPasswordChange(PasswordChange change, string token)
        {
            return Begin(AccountSecurityStage.Password);
        }

        public ClientResult<AccountSecurityStep> BeginEmailChange(EmailChange change, string token)
        {
            return Begin(AccountSecurityStage.CurrentEmail);
        }

        private ClientResult<AccountSecurityStep> Begin(AccountSecurityStage stage)
        {
            BeginCalls++;
            BeforeBegin?.Invoke();
            _stage = stage;
            return Step();
        }

        public ClientResult<AccountSecurityStep> ConfirmSecurityChange(AccessConfirmation proof, string token)
        {
            ConfirmCalls++;
            LastProof = proof;
            ClientResult<AccountSecurityStep> result;
            if (ConfirmOverride is not null)
            {
                result = ConfirmOverride(proof);
            }
            else if (_stage == AccountSecurityStage.CurrentEmail)
            {
                _stage = AccountSecurityStage.NewEmail;
                result = Step(HasSecondDeliveryFailure);
            }
            else
            {
                result = ClientResult<AccountSecurityStep>.Success(
                    new AccountSecurityStep { Stage = AccountSecurityStage.Completed });
            }

            return result;
        }

        public ClientResult<AccountSecurityStep> ResendSecurityChange(Guid operation, string token)
        {
            Assert.Equal(Operation, operation);
            Resends++;
            return Step();
        }

        public ClientResult<bool> CancelSecurityChange(Guid operation, string token)
        {
            Cancelled = operation;
            return ClientResult<bool>.Success(true);
        }

        public ClientResult<bool> RevokeDeviceTrust(string token)
        {
            RevokedTrust++;
            return ClientResult<bool>.Success(true);
        }

        private ClientResult<AccountSecurityStep> Step(bool failed = false)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            return ClientResult<AccountSecurityStep>.Success(new AccountSecurityStep
            {
                Stage = _stage, MessageKey = failed ? "Access.Verification.DeliveryFailed" : null,
                Challenge = new AccessChallenge
                {
                    OperationId = Operation, ChallengeId = failed ? Guid.Empty : Guid.NewGuid(),
                        MaskedEmail = "••••@example.test",
                    ServerTimeUtc = now, ExpiresAtUtc = now.AddMinutes(5), ResendAtUtc = now
                }
            });
        }

        public ClientResult<bool> RegisterAccount(AccountRegistration registration)
        {
            throw new NotSupportedException();
        }
        public ClientResult<bool> ChangePassword(PasswordChange change, string token)
        {
            throw new NotSupportedException();
        }
        public ClientResult<bool> UpdateProfile(ProfileUpdate profile, string token)
        {
            throw new NotSupportedException();
        }
        public ClientResult<AccessChallenge> BeginRegistration(AccountRegistration registration)
        {
            throw new NotSupportedException();
        }
        public ClientResult<bool> ConfirmRegistration(AccessConfirmation confirmation)
        {
            throw new NotSupportedException();
        }
    }
}
