using System.Collections.Generic;
using System.Linq;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.Utilities.Validation;

internal static class MatchTurnRules
{
    public static bool HasLegalPlacement(IEnumerable<int?> tops, IReadOnlyList<int> hand)
    {
        return tops.Any(top => hand.Any(module => CanPlace(top, module)));
    }

    public static bool CanPlace(int? top, int? module)
    {
        return MatchModuleRules.CanPlace(top, module);
    }
}
