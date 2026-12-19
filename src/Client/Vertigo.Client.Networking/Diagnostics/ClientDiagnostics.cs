using System.Diagnostics;
using System.Diagnostics.Tracing;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.Networking.Diagnostics;

[EventSource(Name = "Vertigo-Client")]
public sealed class ClientDiagnostics : EventSource
{
    private const int MaximumTraceFrames = 8;
    public static ClientDiagnostics Log { get; } = new();

    private ClientDiagnostics()
    {
    }

    [NonEvent]
    internal FailureKind RecordFailure(string operation, Exception ex)
    {
        FailureKind failure = CommunicationFailureClassifier.Classify(ex);
        if (failure == FailureKind.Unexpected)
        {
            RecordUnexpectedFailure(operation, ex);
        }
        else
        {
            CommunicationFailed(operation, failure.ToString(), ex.GetBaseException().GetType().Name);
        }

        return failure;
    }

    [NonEvent]
    public void RecordUnexpectedFailure(string operation, Exception ex)
    {
        Exception cause = ex.GetBaseException();
        string stack = string.Join(" > ", new StackTrace(cause, fNeedFileInfo: false).GetFrames()
            .Take(MaximumTraceFrames)
            .Select(frame => frame.GetMethod())
            .Where(method => method is not null)
            .Select(method => $"{method?.DeclaringType?.FullName}.{method?.Name}"));
        UnexpectedFailure(operation, cause.GetType().Name, cause.HResult, stack);
    }

    [Event(3101, Level = EventLevel.Warning)]
    public void CommunicationFailed(string operation, string category, string causeType)
    {
        WriteEvent(3101, operation, category, causeType);
    }

    [Event(3102, Level = EventLevel.Warning)]
    public void CleanupFailed(string stage, string causeType)
    {
        WriteEvent(3102, stage, causeType);
    }

    [Event(3103, Level = EventLevel.Informational)]
    public void ChannelChanged(string contract, string state)
    {
        WriteEvent(3103, contract, state);
    }

    [Event(3104, Level = EventLevel.Warning)]
    public void SettingsStorageFailed(string operation, string causeType)
    {
        WriteEvent(3104, operation, causeType);
    }

    [Event(3105, Level = EventLevel.Error)]
    public void UnexpectedFailure(string operation, string causeType, int hResult, string stack = "")
    {
        WriteEvent(3105, operation, causeType, hResult, stack);
    }

    [Event(3106, Level = EventLevel.Verbose)]
    public void CallbackDiscarded(string contract)
    {
        WriteEvent(3106, contract);
    }
}
