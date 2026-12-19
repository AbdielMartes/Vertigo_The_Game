using Avalonia.Media;

namespace Vertigo.Client.UI.ViewModels.Presentation;

public sealed record MatchRoundStandingRow
{
    public required string Username { get; init; }
    public IImage? Avatar { get; init; }
    public IBrush? TowerBrush { get; init; }
    public double TowerHeight { get; init; }
    public int FloorsBuilt { get; init; }
    public int TotalFloors { get; init; }
    public int BonusFloors { get; init; }
    public bool HasBonus => BonusFloors > 0;
    public bool IsLocal { get; init; }
    public bool IsRoundLeader { get; init; }
}
