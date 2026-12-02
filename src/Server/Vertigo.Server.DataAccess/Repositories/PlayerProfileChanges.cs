namespace Vertigo.Server.DataAccess.Repositories;

public sealed record PlayerProfileChanges(string Username, string? CountryCode, int? AvatarId);
