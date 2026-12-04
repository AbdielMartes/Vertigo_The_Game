namespace Vertigo.Server.DataAccess.Verification;

public sealed class EmailVerificationPolicy
{
    public const int DigestLength = 32;
    public const int DigestTextLength = DigestLength * 2;
    public const int DefaultValidityMinutes = 5;
    public const int DefaultAttempts = 5;
    public const int DefaultResendSeconds = 60;
    public const int DefaultHourlySendLimit = 5;
    public const int DefaultSourceHourlyLimit = 20;

    public static TimeSpan RateWindow { get; } = TimeSpan.FromHours(1);
    public static TimeSpan Retention { get; } = TimeSpan.FromDays(1);

    public int ValidityMinutes { get; init; } = DefaultValidityMinutes;
    public int MaximumAttempts { get; init; } = DefaultAttempts;
    public int ResendSeconds { get; init; } = DefaultResendSeconds;
    public int HourlySendLimit { get; init; } = DefaultHourlySendLimit;
    public int SourceHourlyLimit { get; init; } = DefaultSourceHourlyLimit;

    public bool IsValid => ValidityMinutes is >= 1 and <= 10
        && MaximumAttempts is >= 1 and <= 5
        && ResendSeconds is >= 30 and <= 300
        && HourlySendLimit is >= 1 and <= 10
        && SourceHourlyLimit is >= 1 and <= 60;
}
