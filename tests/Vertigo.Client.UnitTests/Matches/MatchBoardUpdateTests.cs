using Vertigo.Contracts.Models;
using Vertigo.Contracts.Synchronization;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchBoardUpdateTests
{
    [Theory]
    [InlineData(7)]
    [InlineData(8)]
    public void Validate_ExpandedBoardDelta_AcceptsPublicPileAndDeckGroups(int count)
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate update = CreateBoardDelta(known, count);

        MatchUpdateRules.Validate(update, (known.MatchId, known.PlayerId), known);

        Assert.Null(update.Hand);
        Assert.Equal(0, update.RemainingDeckModules);
    }

    [Fact]
    public void Validate_NinthOrRepeatedPosition_RejectsTheDelta()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate ninth = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles + 1);
        MatchSyncUpdate legacy = CreateBoardDelta(known, MatchBoardLimits.LegacyMaximumPiles + 1);
        legacy.PileLimit = MatchBoardLimits.LegacyMaximumPiles;
        MatchSyncUpdate repeated = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles);
        repeated.Piles![^1].Position = 1;

        var identity = (known.MatchId, known.PlayerId);
        InvalidDataException badCount = Assert.Throws<InvalidDataException>(() =>
            MatchUpdateRules.Validate(ninth, identity, known));
        InvalidDataException badPosition = Assert.Throws<InvalidDataException>(() =>
            MatchUpdateRules.Validate(repeated, identity, known));

        Assert.Equal("The match update contains invalid or contradictory groups.", badCount.Message);
        Assert.Equal(badCount.Message, badPosition.Message);
        Assert.Throws<InvalidDataException>(() => MatchUpdateRules.Validate(legacy, identity, known));
    }

    [Fact]
    public void Validate_RecycleHistoryWithCardValues_RejectsPublicUpdate()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate update = CreateBoardDelta(known, 1);
        update.Cursor!.RecentMoves++;
        update.RecentMoves =
        [
            new MatchBoardMove
            {
                Revision = update.Revision,
                PlayerId = known.PlayerId,
                ActionKind = MatchBoardActionKind.Recycled,
                CardNumbers = [78, 6]
            }
        ];

        Assert.Throws<InvalidDataException>(() =>
            MatchUpdateRules.Validate(update, (known.MatchId, known.PlayerId), known));
    }

    [Fact]
    public void Validate_FutureGlobalClosureRevision_RejectsPublicUpdate()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate update = CreateBoardDelta(known, 1);
        update.Cursor!.Rounds++;
        update.Rounds =
        [
            new MatchRoundSummary
            {
                RoundNumber = 1,
                ClosedWithoutMoves = true,
                GlobalClosureRevision = update.Revision + 1
            }
        ];

        Assert.Throws<InvalidDataException>(() =>
            MatchUpdateRules.Validate(update, (known.MatchId, known.PlayerId), known));
    }

    private static MatchSyncUpdate CreateBoardDelta(MatchSyncCursor known, int count)
    {
        MatchSyncCursor current = CreateCursor();
        current.MatchId = known.MatchId;
        current.PlayerId = known.PlayerId;
        current.Instance = known.Instance;
        current.Revision++;
        current.Piles++;
        return new MatchSyncUpdate
        {
            Cursor = current,
            BaseRevision = known.Revision,
            ServerTimeUtc = DateTimeOffset.UnixEpoch,
            Piles = Enumerable.Range(1, count).Select(position => new MatchBoardPile { Position = position }).ToList(),
            RemainingDeckModules = 0,
            PileLimit = MatchBoardLimits.MaximumPiles
        };
    }

    private static MatchSyncCursor CreateCursor()
    {
        return new MatchSyncCursor
        {
            MatchId = Guid.NewGuid(),
            PlayerId = Guid.NewGuid(),
            Instance = Guid.NewGuid(),
            Revision = 1,
            Piles = 1,
            Players = 1,
            RecentMoves = 1,
            Rounds = 1,
            Turn = 1,
            Presence = 1,
            Voting = 1,
            Hand = 1
        };
    }
}
