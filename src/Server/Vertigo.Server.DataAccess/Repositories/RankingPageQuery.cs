namespace Vertigo.Server.DataAccess.Repositories;

public sealed record RankingPageQuery(int TakeCount)
{
    public string? AfterUsername { get; init; }

    public Guid AfterPlayerId { get; init; }

    public int AfterWins { get; init; }

    public int AfterFloors { get; init; }
}
