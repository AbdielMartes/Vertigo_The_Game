namespace Vertigo.Server.DataAccess.Access;

public sealed class TrustedDevice
{
    public Guid PlayerId { get; init; }
    public required string CredentialKey { get; init; }
    public required byte[] SecurityBinding { get; init; }
    public DateTimeOffset ExpiresAtUtc { get; init; }
}
