namespace Vertigo.Contracts.Internal;

public sealed record CompletedMatch(Guid MatchId, DateTime CompletedAt, int Rounds, int WinningHeight,
    Guid? SoleWinner, IReadOnlyList<CompletedMatchPlayer> Players);
