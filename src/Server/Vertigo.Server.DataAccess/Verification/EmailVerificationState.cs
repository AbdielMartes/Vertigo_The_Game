namespace Vertigo.Server.DataAccess.Verification;

public enum EmailVerificationState : byte
{
    Pending,
    Active,
    Consumed,
    Revoked
}
