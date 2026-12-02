using Vertigo.Contracts.Models;

namespace Vertigo.Server.Game.Matches.Models;

public static class MatchPlacementRules
{
    public static bool IsValid(int currentTop, int candidate)
    {
        return MatchModuleRules.CanPlace(currentTop, candidate);
    }
}
