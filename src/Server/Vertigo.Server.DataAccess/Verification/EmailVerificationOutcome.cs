namespace Vertigo.Server.DataAccess.Verification;

public enum EmailVerificationOutcome
{
    Sent,
    Verified,
    InvalidCode,
    Expired,
    NotFound,
    Consumed,
    Revoked,
    Pending,
    AttemptsExhausted,
    TooSoon,
    SendLimit,
    DeliveryFailed,
    StorageUnavailable,
    InvalidContext,
    Cancelled
}
