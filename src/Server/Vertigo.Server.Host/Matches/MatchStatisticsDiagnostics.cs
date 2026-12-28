using Microsoft.Extensions.Logging;
using Vertigo.Contracts.Internal;
using Vertigo.Server.Host.Logging;
using Vertigo.Server.Host.Transport;

namespace Vertigo.Server.Host.Matches;

internal sealed class MatchStatisticsDiagnostics
{
    private const int WarningInterval = 12;
    private static readonly EventId FailedRecording = new(2301, "MatchStatisticsRecordingFailed");

    private readonly ILogger<MatchStatisticsWorker> _logger;
    private readonly TimeProvider _clock;
    private int _consecutiveFailures;

    public MatchStatisticsDiagnostics(ILogger<MatchStatisticsWorker> logger, TimeProvider clock)
    {
        _logger = logger;
        _clock = clock;
    }

    internal TimeProvider Clock => _clock;

    internal IDisposable? BeginRecording()
    {
        return _logger.BeginScope(
            new Dictionary<string, object> { [ServiceDispatchErrors.FailureOwnerScope] = true });
    }

    internal void Reset()
    {
        _consecutiveFailures = 0;
    }

    internal void ReportFailure(CompletedMatch match, Exception ex)
    {
        _consecutiveFailures++;
        if (_consecutiveFailures == 1 || _consecutiveFailures % WarningInterval == 0)
        {
            Exception cause = ex.GetBaseException();
            long pendingSeconds = (long)Math.Max(0, (_clock.GetUtcNow().UtcDateTime - match.CompletedAt).TotalSeconds);
            _logger.LogWarning(FailedRecording,
                "Could not record statistics for match {MatchId}. Pending for {PendingSeconds} seconds. "
                + "Cause: {ErrorType} ({HResult}). Attempt: {Attempt}. Stack: {Stack}",
                match.MatchId, pendingSeconds, cause.GetType().FullName, cause.HResult, _consecutiveFailures,
                SafeServerLogSink.DescribeTrace(cause));
        }
    }
}
