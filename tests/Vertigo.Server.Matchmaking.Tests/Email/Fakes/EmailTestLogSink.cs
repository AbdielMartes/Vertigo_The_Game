using Serilog.Core;
using Serilog.Events;

namespace Vertigo.Server.Matchmaking.Tests.Email.Fakes;

internal sealed class EmailTestLogSink : ILogEventSink
{
    internal List<LogEvent> Events { get; } = new();

    public void Emit(LogEvent logEvent)
    {
        Events.Add(logEvent);
    }
}
