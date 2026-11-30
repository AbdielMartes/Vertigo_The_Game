namespace Vertigo.Server.DataAccess.Repositories;

public sealed record PlayerNamePageQuery(int TakeCount)
{
    public string? AfterUsername { get; init; }

    public Guid AfterPlayerId { get; init; }

    public IReadOnlyList<Guid>? CandidateIds { get; init; }
}
