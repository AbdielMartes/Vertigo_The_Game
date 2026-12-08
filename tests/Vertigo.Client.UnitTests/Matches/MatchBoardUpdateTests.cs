using System.Diagnostics.Tracing;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Contracts.Models;
using Vertigo.Contracts.Synchronization;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchBoardUpdateTests
{
    [Theory]
    [InlineData(7)]
    [InlineData(8)]
    public void Validate_ExpandedBoardDelta_LeavesHandUnset(int count)
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate update = CreateBoardDelta(known, count);

        MatchUpdateRules.Validate(update, (known.MatchId, known.PlayerId), known);

        Assert.Null(update.Hand);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(8)]
    public void Validate_ExpandedBoardDelta_MatchesRemainingDeckModules(int count)
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate update = CreateBoardDelta(known, count);

        MatchUpdateRules.Validate(update, (known.MatchId, known.PlayerId), known);

        Assert.Equal(0, update.RemainingDeckModules);
    }

    [Fact]
    public void Validate_NinthOrRepeatedPosition_ThrowsInvalidDataException()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate ninth = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles + 1);
        MatchSyncUpdate legacy = CreateBoardDelta(known, MatchBoardLimits.LegacyMaximumPiles + 1);
        legacy.PileLimit = MatchBoardLimits.LegacyMaximumPiles;
        MatchSyncUpdate repeated = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles);
        TestValue.Require(repeated.Piles)[^1].Position = 1;

        var identity = (known.MatchId, known.PlayerId);
        InvalidDataException badCount = Assert.Throws<InvalidDataException>(() =>
            MatchUpdateRules.Validate(ninth, identity, known));
    }

    [Fact]
    public void Validate_NinthOrRepeatedPosition_RejectsValidate()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate ninth = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles + 1);
        MatchSyncUpdate legacy = CreateBoardDelta(known, MatchBoardLimits.LegacyMaximumPiles + 1);
        legacy.PileLimit = MatchBoardLimits.LegacyMaximumPiles;
        MatchSyncUpdate repeated = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles);
        TestValue.Require(repeated.Piles)[^1].Position = 1;

        var identity = (known.MatchId, known.PlayerId);
        _ = (InvalidDataException)(Record.Exception(() =>
            MatchUpdateRules.Validate(ninth, identity, known)))!;
        InvalidDataException badPosition = Assert.Throws<InvalidDataException>(() =>
            MatchUpdateRules.Validate(repeated, identity, known));
    }

    [Fact]
    public void Validate_NinthOrRepeatedPosition_MatchesMessage()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate ninth = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles + 1);
        MatchSyncUpdate legacy = CreateBoardDelta(known, MatchBoardLimits.LegacyMaximumPiles + 1);
        legacy.PileLimit = MatchBoardLimits.LegacyMaximumPiles;
        MatchSyncUpdate repeated = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles);
        TestValue.Require(repeated.Piles)[^1].Position = 1;

        var identity = (known.MatchId, known.PlayerId);
        InvalidDataException badCount = (InvalidDataException)(Record.Exception(() =>
            MatchUpdateRules.Validate(ninth, identity, known)))!;
        _ = (InvalidDataException)(Record.Exception(() =>
            MatchUpdateRules.Validate(repeated, identity, known)))!;

        Assert.Equal("The match update contains invalid or contradictory groups.", badCount.Message);
    }

    [Fact]
    public void Validate_NinthOrRepeatedPosition_MatchesBadPositionMessage()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate ninth = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles + 1);
        MatchSyncUpdate legacy = CreateBoardDelta(known, MatchBoardLimits.LegacyMaximumPiles + 1);
        legacy.PileLimit = MatchBoardLimits.LegacyMaximumPiles;
        MatchSyncUpdate repeated = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles);
        TestValue.Require(repeated.Piles)[^1].Position = 1;

        var identity = (known.MatchId, known.PlayerId);
        InvalidDataException badCount = (InvalidDataException)(Record.Exception(() =>
            MatchUpdateRules.Validate(ninth, identity, known)))!;
        InvalidDataException badPosition = (InvalidDataException)(Record.Exception(() =>
            MatchUpdateRules.Validate(repeated, identity, known)))!;

        Assert.Equal(badCount.Message, badPosition.Message);
    }

    [Fact]
    public void Validate_NinthOrRepeatedPosition_RejectsMatchUpdateRulesValidate()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate ninth = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles + 1);
        MatchSyncUpdate legacy = CreateBoardDelta(known, MatchBoardLimits.LegacyMaximumPiles + 1);
        legacy.PileLimit = MatchBoardLimits.LegacyMaximumPiles;
        MatchSyncUpdate repeated = CreateBoardDelta(known, MatchBoardLimits.MaximumPiles);
        TestValue.Require(repeated.Piles)[^1].Position = 1;

        var identity = (known.MatchId, known.PlayerId);
        _ = (InvalidDataException)(Record.Exception(() =>
            MatchUpdateRules.Validate(ninth, identity, known)))!;
        _ = (InvalidDataException)(Record.Exception(() =>
            MatchUpdateRules.Validate(repeated, identity, known)))!;

        Assert.Throws<InvalidDataException>(() => MatchUpdateRules.Validate(legacy, identity, known));
    }

    [Fact]
    public void Validate_RecycleHistoryWithCardValues_RejectsPublicUpdate()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate update = CreateBoardDelta(known, 1);
        TestValue.Require(update.Cursor).RecentMoves++;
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
        TestValue.Require(update.Cursor).Rounds++;
        update.Rounds =
        [
            new MatchRoundSummary
            {
                RoundNumber = 1,
                IsClosedWithoutMoves = true,
                GlobalClosureRevision = update.Revision + 1
            }
        ];

        Assert.Throws<InvalidDataException>(() =>
            MatchUpdateRules.Validate(update, (known.MatchId, known.PlayerId), known));
    }

    [Fact]
    public void ApplyMatchUpdate_ContradictoryBoard_ThrowsInvalidDataException()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate update = CreateBoardDelta(known, 1);
        update.Turn = new MatchTurn { CurrentTurnPlayerId = known.PlayerId, DeadlineUtc = DateTimeOffset.UtcNow };
        MatchViewModel model = new(new TextLocalizer());
        model.Activate(known.MatchId, "BOARD");
        using LocalBoardEvents events = new();

        Assert.Throws<InvalidDataException>(() => model.ApplyMatchUpdate(update, null, known));
    }

    [Fact]
    public void ApplyMatchUpdate_ContradictoryBoard_HasOneFailures()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate update = CreateBoardDelta(known, 1);
        update.Turn = new MatchTurn { CurrentTurnPlayerId = known.PlayerId, DeadlineUtc = DateTimeOffset.UtcNow };
        MatchViewModel model = new(new TextLocalizer());
        model.Activate(known.MatchId, "BOARD");
        using LocalBoardEvents events = new();

        Record.Exception(() => model.ApplyMatchUpdate(update, null, known));

        IReadOnlyList<object?> entry = Assert.Single(events.Failures);
    }

    [Fact]
    public void ApplyMatchUpdate_ContradictoryBoard_MatchesEntry()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate update = CreateBoardDelta(known, 1);
        update.Turn = new MatchTurn { CurrentTurnPlayerId = known.PlayerId, DeadlineUtc = DateTimeOffset.UtcNow };
        MatchViewModel model = new(new TextLocalizer());
        model.Activate(known.MatchId, "BOARD");
        using LocalBoardEvents events = new();

        Record.Exception(() => model.ApplyMatchUpdate(update, null, known));

        IReadOnlyList<object?> entry = events.Failures.First();

        Assert.Equal("ApplyMatchUpdate", entry[0]);
    }

    [Fact]
    public void ApplyMatchUpdate_ContradictoryBoard_MatchesEntryInvalidDataException()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate update = CreateBoardDelta(known, 1);
        update.Turn = new MatchTurn { CurrentTurnPlayerId = known.PlayerId, DeadlineUtc = DateTimeOffset.UtcNow };
        MatchViewModel model = new(new TextLocalizer());
        model.Activate(known.MatchId, "BOARD");
        using LocalBoardEvents events = new();

        Record.Exception(() => model.ApplyMatchUpdate(update, null, known));

        IReadOnlyList<object?> entry = events.Failures.First();

        Assert.Equal(nameof(InvalidDataException), entry[1]);
    }

    [Fact]
    public void ApplyMatchUpdate_ContradictoryBoard_ReturnsEntry()
    {
        MatchSyncCursor known = CreateCursor();
        MatchSyncUpdate update = CreateBoardDelta(known, 1);
        update.Turn = new MatchTurn { CurrentTurnPlayerId = known.PlayerId, DeadlineUtc = DateTimeOffset.UtcNow };
        MatchViewModel model = new(new TextLocalizer());
        model.Activate(known.MatchId, "BOARD");
        using LocalBoardEvents events = new();

        Record.Exception(() => model.ApplyMatchUpdate(update, null, known));

        IReadOnlyList<object?> entry = events.Failures.First();
        _ = nameof(InvalidDataException);

        Assert.IsType<int>(entry[2]);
    }

    private sealed class LocalBoardEvents : EventListener
    {
        private readonly int _threadId = Environment.CurrentManagedThreadId;
        internal List<IReadOnlyList<object?>> Failures { get; } = new();

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (eventSource.Name == "Vertigo-Client")
            {
                EnableEvents(eventSource, EventLevel.Error);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventArgs)
        {
            if (Environment.CurrentManagedThreadId == _threadId && eventArgs.EventId == 3105
                && eventArgs.Payload is { Count: 3 } payload && Equals(payload[0], "ApplyMatchUpdate"))
            {
                Failures.Add(payload);
            }
        }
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
