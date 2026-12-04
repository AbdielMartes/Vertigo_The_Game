namespace Vertigo.Server.DataAccess.Verification;

public enum EmailVerificationPurpose : byte
{
    Registration,
    SignIn,
    PasswordChange,
    CurrentEmail,
    NewEmail
}
