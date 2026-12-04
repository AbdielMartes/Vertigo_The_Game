using System;
using Avalonia.Media;

namespace Vertigo.Client.UI.ViewModels.Presentation;

public sealed record RankingRow
{
    public required int Position { get; init; }
    public required Guid PlayerId { get; init; }
    public required string Username { get; init; }
    public required int MatchesWon { get; init; }
    public required int FloorsBuilt { get; init; }
    public IImage? Avatar { get; init; }

    public bool IsFirst => Position == 1;
    public bool IsSecond => Position == 2;
    public bool IsThird => Position == 3;
}
