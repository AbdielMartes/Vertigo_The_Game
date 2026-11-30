using System;

namespace Vertigo.Client.UI.ViewModels.Lifecycle;

public static class MatchBoardRevision
{
    public static bool CanApply((Guid MatchId, long Revision) response, (Guid MatchId, long Revision) current,
        bool recoveredInstance)
    {
        return current.MatchId != Guid.Empty && response.MatchId == current.MatchId
            && (response.Revision >= current.Revision || recoveredInstance);
    }
}
