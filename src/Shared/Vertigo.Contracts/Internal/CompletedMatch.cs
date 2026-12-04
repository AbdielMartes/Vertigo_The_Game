namespace Vertigo.Contracts.Internal;

public sealed record CompletedMatch
{
    public required Guid MatchId { get; init; }
    public required DateTime CompletedAt { get; init; }
    public required int Rounds { get; init; }
    public required int WinningHeight { get; init; }
    public Guid? SoleWinner { get; init; }
    public required IReadOnlyList<CompletedMatchPlayer> Players { get; init; }
}
