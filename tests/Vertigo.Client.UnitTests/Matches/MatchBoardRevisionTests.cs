using Vertigo.Client.UI.ViewModels.Lifecycle;
using Xunit;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchBoardRevisionTests
{
    [Fact]
    public void CanApply_NewerRevision_ReturnsTrue()
    {
        Guid matchId = Guid.NewGuid();

        bool result = MatchBoardRevision.CanApply((matchId, 2), (matchId, 1), recoveredInstance: false);

        Assert.True(result);
    }

    [Fact]
    public void CanApply_OlderRevision_ReturnsFalse()
    {
        Guid matchId = Guid.NewGuid();


        bool result = MatchBoardRevision.CanApply((matchId, 3), (matchId, 4), recoveredInstance: false);

        Assert.False(result);
    }

    [Fact]
    public void CanApply_DifferentMatch_ReturnsFalse()
    {

        bool result = MatchBoardRevision.CanApply((Guid.NewGuid(), 2), (Guid.NewGuid(), 1), recoveredInstance: false);

        Assert.False(result);
    }

    [Fact]
    public void CanApply_InitialRevision_AllowsNewMatch()
    {
        Guid next = Guid.NewGuid();


        bool result = MatchBoardRevision.CanApply((next, 1), (next, 0), recoveredInstance: false);

        Assert.True(result);
    }
}
