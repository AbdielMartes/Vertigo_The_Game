using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.DataAccess.Access;

public sealed class PendingAccess
{
    public Guid OperationId { get; init; }
    public EmailVerificationPurpose Purpose { get; init; }
    public Guid? PlayerId { get; init; }
    public string Username { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? PasswordHash { get; init; }
    public string? PasswordSalt { get; init; }
    public byte[]? SecurityBinding { get; init; }
    public string Language { get; init; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; init; }
}
