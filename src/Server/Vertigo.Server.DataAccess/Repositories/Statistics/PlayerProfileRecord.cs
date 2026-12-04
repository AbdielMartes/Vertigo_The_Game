namespace Vertigo.Server.DataAccess.Repositories.Statistics;

public sealed record PlayerProfileRecord
{
    public required string Username { get; init; }
    public required int CreatedYear { get; init; }
    public int? AvatarId { get; init; }
    public string? CountryCode { get; init; }
    public required int MatchesPlayed { get; init; }
    public required int MatchesWon { get; init; }
}
