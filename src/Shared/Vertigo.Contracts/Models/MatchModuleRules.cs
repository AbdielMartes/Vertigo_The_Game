namespace Vertigo.Contracts.Models;

public static class MatchModuleRules
{
    private const int MaximumRise = 10;

    public static bool CanPlace(int? top, int? module)
    {
        return top is >= MatchBoardLimits.OpeningModule and <= MatchBoardLimits.MaximumModule
            && module is >= MatchBoardLimits.OpeningModule and <= MatchBoardLimits.MaximumModule
            && module.Value - top.Value is >= 1 and <= MaximumRise;
    }

    public static bool IsValidInversion(int? top, int candidate)
    {
        return top is >= MatchBoardLimits.OpeningModule and <= MatchBoardLimits.MaximumModule
            && candidate is >= MatchBoardLimits.OpeningModule and <= MatchBoardLimits.MaximumModule
            && top.Value - candidate is >= 1 and <= MatchBoardLimits.MaximumInversionDrop;
    }
}
