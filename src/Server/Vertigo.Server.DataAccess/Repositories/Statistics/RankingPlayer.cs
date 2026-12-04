namespace Vertigo.Server.DataAccess.Repositories.Statistics;

public sealed record RankingPlayer
{
    public required Guid PlayerId { get; init; }
    public required string Username { get; init; }
    public int? AvatarId { get; init; }
    public required int MatchesWon { get; init; }
    public required int FloorsBuilt { get; init; }
}
