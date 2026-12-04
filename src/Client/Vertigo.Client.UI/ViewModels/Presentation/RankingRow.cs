using System;
using Avalonia.Media;

namespace Vertigo.Client.UI.ViewModels.Presentation;

public sealed record RankingRow(int Position, Guid PlayerId, string Username, int MatchesWon, int FloorsBuilt,
    IImage? Avatar)
{
    public bool IsFirst => Position == 1;
    public bool IsSecond => Position == 2;
    public bool IsThird => Position == 3;
}
