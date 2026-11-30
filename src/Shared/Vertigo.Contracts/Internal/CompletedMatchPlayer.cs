namespace Vertigo.Contracts.Internal;

public sealed record CompletedMatchPlayer(Guid PlayerId, bool Won, int FloorsBuilt, int HighestSkyscraper);
