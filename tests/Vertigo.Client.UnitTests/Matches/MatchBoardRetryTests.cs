using Vertigo.Client.UI.ViewModels.Lifecycle;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchBoardRetryTests
{
    private static readonly int[] OrdinaryDelays = [5, 10, 20, 30, 30];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void TrySchedule_BeforeBudgetExhaustion_AcceptsAttempt(int attempt)
    {
        var (retry, _) = PrepareAttempt(attempt, reconnecting: false);

        bool scheduled = retry.TrySchedule();

        Assert.True(scheduled);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    [InlineData(3, 30)]
    [InlineData(4, 30)]
    public void TrySchedule_BeforeDeadline_RemainsPending(int attempt, int seconds)
    {
        var (retry, clock) = PrepareAttempt(attempt, reconnecting: false);

        retry.TrySchedule();
        clock.Advance(seconds - 1);

        Assert.True(retry.IsPending);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    [InlineData(3, 30)]
    [InlineData(4, 30)]
    public void TrySchedule_BeforeDeadline_IsNotDue(int attempt, int seconds)
    {
        var (retry, clock) = PrepareAttempt(attempt, reconnecting: false);

        retry.TrySchedule();
        clock.Advance(seconds - 1);

        Assert.False(retry.IsDue);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    [InlineData(3, 30)]
    [InlineData(4, 30)]
    public void TrySchedule_AtDeadline_IsDue(int attempt, int seconds)
    {
        var (retry, clock) = PrepareAttempt(attempt, reconnecting: false);

        retry.TrySchedule();
        clock.Advance(seconds);

        Assert.True(retry.IsDue);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    [InlineData(3, 30)]
    [InlineData(4, 30)]
    public void CancelPending_AfterDeadline_ClearsPendingAttempt(int attempt, int seconds)
    {
        var (retry, clock) = PrepareAttempt(attempt, reconnecting: false);
        retry.TrySchedule();
        clock.Advance(seconds);

        retry.CancelPending();

        Assert.False(retry.IsPending);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    [InlineData(3, 30)]
    [InlineData(4, 30)]
    public void CancelPending_AfterDeadline_ClearsDeadline(int attempt, int seconds)
    {
        var (retry, clock) = PrepareAttempt(attempt, reconnecting: false);
        retry.TrySchedule();
        clock.Advance(seconds);

        retry.CancelPending();

        Assert.False(retry.IsDue);
    }

    [Fact]
    public void TrySchedule_AfterBudgetExhausted_RejectsNextAttempt()
    {
        var (retry, _) = PrepareAttempt(OrdinaryDelays.Length, reconnecting: false);

        bool scheduled = retry.TrySchedule();

        Assert.False(scheduled);
    }

    [Fact]
    public void TrySchedule_AfterBudgetExhausted_StaysIdle()
    {
        var (retry, _) = PrepareAttempt(OrdinaryDelays.Length, reconnecting: false);

        _ = retry.TrySchedule();

        Assert.False(retry.IsPending);
    }

    [Fact]
    public void Reset_AfterBudgetExhausted_AllowsNextAttempt()
    {
        var (retry, _) = PrepareAttempt(OrdinaryDelays.Length, reconnecting: false);

        retry.Reset();
        bool scheduled = retry.TrySchedule();

        Assert.True(scheduled);
    }

    [Fact]
    public void Reset_AfterBudgetExhausted_RestoresInitialDelay()
    {
        var (retry, clock) = PrepareAttempt(OrdinaryDelays.Length, reconnecting: false);

        retry.Reset();
        retry.TrySchedule();
        clock.Advance(OrdinaryDelays[0]);

        Assert.True(retry.IsDue);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void TrySchedule_DuringProlongedRecovery_AcceptsAttempt(int attempt)
    {
        var (retry, _) = PrepareAttempt(attempt, reconnecting: true);

        bool scheduled = retry.TrySchedule(reconnecting: true);

        Assert.True(scheduled);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void TrySchedule_DuringProlongedRecovery_IsDueAtMaximumDelay(int attempt)
    {
        var (retry, clock) = PrepareAttempt(attempt, reconnecting: true);

        retry.TrySchedule(reconnecting: true);
        clock.Advance(30);

        Assert.True(retry.IsDue);
    }

    [Fact]
    public void TrySchedule_DuringProlongedRecovery_IsNotDueBeforeMaximumDelay()
    {
        var (retry, clock) = PrepareAttempt(7, reconnecting: true);

        retry.TrySchedule(reconnecting: true);
        clock.Advance(29);

        Assert.False(retry.IsDue);
    }

    [Fact]
    public void Reset_AfterProlongedRecovery_ClearsPendingAttempt()
    {
        var (retry, clock) = PrepareAttempt(7, reconnecting: true);
        retry.TrySchedule(reconnecting: true);
        clock.Advance(30);

        retry.Reset();

        Assert.False(retry.IsPending);
    }

    [Fact]
    public void Reset_AfterProlongedRecovery_ClearsDeadline()
    {
        var (retry, clock) = PrepareAttempt(7, reconnecting: true);
        retry.TrySchedule(reconnecting: true);
        clock.Advance(30);

        retry.Reset();

        Assert.False(retry.IsDue);
    }

    private static (MatchBoardRetry Retry, TestClock Clock) PrepareAttempt(int attempt, bool reconnecting)
    {
        TestClock clock = new();
        MatchBoardRetry retry = new(clock);
        for (int index = 0; index < attempt; index++)
        {
            retry.TrySchedule(reconnecting);
            clock.Advance(reconnecting ? 30 : OrdinaryDelays[index]);
            retry.CancelPending();
        }

        return (retry, clock);
    }

    private sealed class TestClock : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => 1;

        public override long GetTimestamp()
        {
            return _timestamp;
        }

        public void Advance(int seconds)
        {
            _timestamp += seconds;
        }
    }
}
