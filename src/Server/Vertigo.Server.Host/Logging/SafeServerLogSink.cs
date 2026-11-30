using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;

namespace Vertigo.Server.Host.Logging;

internal sealed class SafeServerLogSink(Logger destination) : ILogEventSink, IDisposable
{
    private static readonly MessageTemplate FrameworkTemplate = new MessageTemplateParser()
        .Parse("Framework diagnostic from {SourceContext}. Cause: {ErrorType} ({HResult}).");

    public void Emit(LogEvent logEvent)
    {
        LogEvent safe = RequiresSanitizing(logEvent) ? Sanitize(logEvent) : logEvent;
        destination.Write(safe);
    }

    public void Dispose()
    {
        destination.Dispose();
    }

    private static bool RequiresSanitizing(LogEvent logEvent)
    {
        return logEvent.Exception is not null
            || (logEvent.Properties.TryGetValue("SourceContext", out LogEventPropertyValue? source)
                && source is ScalarValue { Value: string category }
                && (category.StartsWith("Microsoft.EntityFrameworkCore.", StringComparison.Ordinal)
                    || category.StartsWith("CoreWCF.", StringComparison.Ordinal)));
    }

    private static LogEvent Sanitize(LogEvent original)
    {
        Exception? cause = original.Exception?.GetBaseException();
        List<LogEventProperty> properties =
        [
            new("SourceContext", FindProperty(original, "SourceContext")),
            new("EventId", FindProperty(original, "EventId")),
            new("ErrorType", new ScalarValue(cause?.GetType().FullName)),
            new("HResult", new ScalarValue(cause?.HResult))
        ];
        if (original.Properties.TryGetValue(LoggingSettings.EventCategoryProperty, out LogEventPropertyValue? category))
        {
            properties.Add(new LogEventProperty(LoggingSettings.EventCategoryProperty, category));
        }

        return new LogEvent(original.Timestamp, original.Level, null, FrameworkTemplate, properties,
            original.TraceId ?? default, original.SpanId ?? default);
    }

    private static LogEventPropertyValue FindProperty(LogEvent original, string name)
    {
        return original.Properties.TryGetValue(name, out LogEventPropertyValue? value) ? value : new ScalarValue(null);
    }
}
