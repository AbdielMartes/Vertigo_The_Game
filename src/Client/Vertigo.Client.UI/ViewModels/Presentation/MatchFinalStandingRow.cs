using Avalonia.Media;

namespace Vertigo.Client.UI.ViewModels.Presentation;

public sealed record MatchFinalStandingRow
{
    public int? Position { get; init; }
    public required string Username { get; init; }
    public int TotalFloors { get; init; }
    public int? BuiltFloors { get; init; }
    public bool HasBuiltFloors => BuiltFloors.HasValue;
    public IImage? Avatar { get; init; }
    public IBrush? TowerBrush { get; init; }
    public double TowerHeight { get; init; }
    public bool IsWinner { get; init; }
    public bool IsLocal { get; init; }
}
