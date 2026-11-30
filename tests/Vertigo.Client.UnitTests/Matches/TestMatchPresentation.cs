using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Matches;

internal static class TestMatchPresentation
{
    public static bool ApplyBoard(this MatchViewModel model, MatchObservation board)
    {
        return model.ApplyMatchUpdate(MatchReads.Present(board), null, null);
    }

    public static bool ApplyBoardAndHand(this MatchViewModel model, MatchObservation board, MatchPrivateHand? hand)
    {
        return ApplyBoardAndHand(model, board, (hand, null));
    }

    public static bool ApplyBoardAndHand(this MatchViewModel model, MatchObservation board, long receivedAt,
        MatchPrivateHand? hand)
    {
        return ApplyBoardAndHand(model, board, (hand, receivedAt));
    }

    private static bool ApplyBoardAndHand(this MatchViewModel model, MatchObservation board,
        (MatchPrivateHand? Hand, long? ReceivedAt) response)
    {
        MatchPrivateHand? hand = response.Hand;
        if (hand?.Revision is long revision && revision != board.Revision)
        {
            hand = null;
        }

        return model.ApplyMatchUpdate(MatchReads.Present(board, hand), response.ReceivedAt, null);
    }

    public static void ApplyBoard(this MatchResultsViewModel model, MatchObservation board, Guid? playerId = null)
    {
        model.ApplyGroups(MatchReads.Present(board), playerId);
    }

    public static void ApplyBoard(this MatchExpulsionVoting model, MatchObservation board, Guid? playerId)
    {
        model.Reset();
        model.ApplyGroups(MatchReads.Present(board), playerId);
    }
}
