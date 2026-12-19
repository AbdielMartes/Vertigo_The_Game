using System.Diagnostics;
using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;

namespace Vertigo.Server.Host.Logging;

internal sealed class SafeServerLogSink : ILogEventSink, IDisposable
{

    private const int MaximumTraceFrames = 8;
    private static readonly TimeSpan EscapeTimeout = TimeSpan.FromMilliseconds(250);
    private static readonly Regex ControlCharacterPattern = new(@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]",
        RegexOptions.CultureInvariant, EscapeTimeout);
    private static readonly Regex SensitivePropertyPattern = new(
        "password|secret|token|credential|verificationcode|hmac|privatekey|connectionstring|emailaddress|"
        + "privatehand|payload|requestbody|parameters|filepath",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, EscapeTimeout);
    private static readonly MessageTemplate FrameworkTemplate = new MessageTemplateParser()
        .Parse("Framework diagnostic from {SourceContext}. Cause: {ErrorType} ({HResult}). {Stack}");
    private readonly Logger _destination;

    public SafeServerLogSink(Logger destination)
    {
        _destination = destination;
    }

    public void Emit(LogEvent logEvent)
    {
        LogEvent safe = IsSanitizationRequired(logEvent) ? Sanitize(logEvent) : logEvent;
        IEnumerable<LogEventProperty> properties = safe.Properties.Select(entry =>
            new LogEventProperty(entry.Key, ProtectProperty(entry.Key, entry.Value)));
        LogEvent formatted = new(safe.Timestamp.ToUniversalTime(), safe.Level, null,
            safe.MessageTemplate, properties, safe.TraceId ?? default, safe.SpanId ?? default);
        formatted.AddOrUpdateProperty(new LogEventProperty("Severity", new ScalarValue(GetSeverity(safe.Level))));
        _destination.Write(formatted);
    }

    public void Dispose()
    {
        _destination.Dispose();
    }

    private static string EscapeControls(string input)
    {
        return ControlCharacterPattern.Replace(input, match => $@"\u{(int)match.Value[0]:X4}");
    }

    private static LogEventPropertyValue ProtectProperty(string name, LogEventPropertyValue value)
    {
        if (SensitivePropertyPattern.IsMatch(name))
        {
            return new ScalarValue("[redacted]");
        }

        return value switch
        {
            ScalarValue { Value: string text } => new ScalarValue(EscapeControls(text)),
            ScalarValue => value,
            StructureValue structure when name == "EventId" => new StructureValue(
                structure.Properties.Where(property => property.Name is "Id" or "Name")
                    .Select(property => new LogEventProperty(property.Name,
                        ProtectProperty(property.Name, property.Value)))),
            _ => new ScalarValue("[redacted]")
        };
    }

    private static string GetSeverity(LogEventLevel level)
    {
        return level switch
        {
            LogEventLevel.Verbose => "TRACE",
            LogEventLevel.Debug => "DEBUG",
            LogEventLevel.Information => "INFO",
            LogEventLevel.Warning => "WARN",
            LogEventLevel.Error => "ERROR",
            _ => "FATAL"
        };
    }

    internal static string DescribeTrace(Exception error)
    {
        IEnumerable<string> frames = new StackTrace(error, fNeedFileInfo: false).GetFrames()
            .Take(MaximumTraceFrames)
            .Select(frame => frame.GetMethod())
            .Where(method => method is not null)
            .Select(method => $"{method?.DeclaringType?.FullName}.{method?.Name}");
        return string.Join(" > ", frames);
    }

    private static bool IsSanitizationRequired(LogEvent logEvent)
    {
        return logEvent.Exception is not null
            || (logEvent.Properties.TryGetValue("SourceContext", out LogEventPropertyValue? source)
                && source is ScalarValue { Value: string category }
                && (category.StartsWith("Microsoft.", StringComparison.Ordinal)
                    || category.StartsWith("CoreWCF.", StringComparison.Ordinal)
                    || category.StartsWith("System.", StringComparison.Ordinal)));
    }

    private static LogEvent Sanitize(LogEvent original)
    {
        Exception? cause = original.Exception?.GetBaseException();
        List<LogEventProperty> properties =
        [
            new("SourceContext", FindProperty(original, "SourceContext")),
            new("EventId", FindProperty(original, "EventId")),
            new("ErrorType", new ScalarValue(cause?.GetType().FullName)),
            new("HResult", new ScalarValue(cause?.HResult)),
            new("Stack", new ScalarValue(cause is null ? string.Empty : DescribeTrace(cause)))
        ];

        if (original.Properties.TryGetValue(LoggingSettings.EventCategoryProperty, out LogEventPropertyValue? category))
        {
            properties.Add(new LogEventProperty(LoggingSettings.EventCategoryProperty, category));
        }

        if (FindProperty(original, LoggingSettings.CorrelationProperty) is ScalarValue { Value: Guid } correlation)
        {
            properties.Add(new LogEventProperty(LoggingSettings.CorrelationProperty, correlation));
        }

        if (FindProperty(original, "MatchId") is ScalarValue { Value: Guid } matchId)
        {
            properties.Add(new LogEventProperty("MatchId", matchId));
        }

        return new LogEvent(original.Timestamp, original.Level, null, FrameworkTemplate, properties,
            original.TraceId ?? default, original.SpanId ?? default);
    }

    private static LogEventPropertyValue FindProperty(LogEvent original, string name)
    {
        return original.Properties.TryGetValue(name, out LogEventPropertyValue? value) ? value : new ScalarValue(null);
    }
}
