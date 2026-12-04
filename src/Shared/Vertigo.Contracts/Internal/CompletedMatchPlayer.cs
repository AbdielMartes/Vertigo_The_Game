namespace Vertigo.Contracts.Internal;

public sealed record CompletedMatchPlayer
{
    public required Guid PlayerId { get; init; }
    public required bool IsWinner { get; init; }
    public required int FloorsBuilt { get; init; }
    public required int HighestSkyscraper { get; init; }
}
