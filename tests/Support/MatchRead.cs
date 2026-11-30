using Vertigo.Contracts.Models;

namespace Vertigo.Testing;

public sealed class MatchRead
{
    public MatchRead(MatchObservation board, MatchPrivateHand? hand)
    {
        Board = board;
        Hand = hand;
    }

    public MatchObservation Board { get; }
    public MatchPrivateHand? Hand { get; }
    public MatchSyncCursor? Cursor { get; init; }
}
