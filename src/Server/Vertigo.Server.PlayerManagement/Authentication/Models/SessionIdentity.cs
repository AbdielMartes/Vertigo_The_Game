namespace Vertigo.Server.PlayerManagement.Authentication.Models;

public sealed record SessionIdentity(Guid PlayerId, string Username, bool IsGuest)
{
    public Guid? SessionId { get; init; }

    public int? AvatarId { get; init; }
}
