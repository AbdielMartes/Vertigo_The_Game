using System;

namespace Vertigo.Client.UI.ViewModels.Lifecycle;

internal sealed class MatchBoardRetry
{

    private const int InitialDelaySeconds = 5;
    private const int MaximumDelaySeconds = 30;
    private const int MaximumAttempts = 5;
    private readonly TimeProvider _clock;

    private int _delaySeconds;
    private int _attempts;
    private long? _scheduledAt;

    public bool IsPending => _scheduledAt.HasValue;

    public bool IsDue => _scheduledAt is long started
        && _clock.GetElapsedTime(started) >= TimeSpan.FromSeconds(_delaySeconds);

    public MatchBoardRetry(TimeProvider clock)
    {
        _clock = clock;
    }

    public bool TrySchedule(bool reconnecting = false)
    {
        bool scheduled = reconnecting || _attempts < MaximumAttempts;
        if (scheduled)
        {
            _attempts = Math.Min(_attempts + 1, MaximumAttempts);
            _delaySeconds = _delaySeconds == 0 ? InitialDelaySeconds : Math.Min(MaximumDelaySeconds, _delaySeconds * 2);
            _scheduledAt = _clock.GetTimestamp();
        }

        return scheduled;
    }

    public void CancelPending()
    {
        _scheduledAt = null;
    }

    public void Reset()
    {
        CancelPending();
        _attempts = 0;
        _delaySeconds = 0;
    }
}
