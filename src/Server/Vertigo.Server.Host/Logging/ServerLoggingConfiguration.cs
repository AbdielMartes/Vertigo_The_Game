using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Core;
using Serilog.Debugging;
using Serilog.Events;
using Serilog.Formatting.Json;
using Vertigo.Server.Host.Storage;
using Vertigo.Server.Host.Transport;

namespace Vertigo.Server.Host.Logging;

internal static class ServerLoggingConfiguration
{
    private const UnixFileMode PrivateDirectoryMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
        | UnixFileMode.UserExecute;
    private static int _diagnosticCount;

    public static Logger CreateLogger(IConfiguration configuration, IHostEnvironment environment)
    {
        string? directory = GetBaseDirectory(configuration);
        LogEventLevel technicalLevel = GetLevel(configuration, LoggingSettings.TechnicalMinimumLevelKey,
            LogEventLevel.Information);
        LogEventLevel frameworkLevel = GetLevel(configuration, LoggingSettings.FrameworkMinimumLevelKey,
            environment.IsDevelopment() ? LogEventLevel.Information : LogEventLevel.Warning);
        bool consoleEnabled = configuration.GetValue(LoggingSettings.ConsoleEnabledKey, environment.IsDevelopment());
        LogEventLevel consoleLevel = LogEventLevel.Information;
        if (technicalLevel < consoleLevel)
        {
            consoleLevel = technicalLevel;
        }
        LogEventLevel rootLevel = consoleLevel < frameworkLevel ? consoleLevel : frameworkLevel;

        SelfLog.Enable(ReportInternalFailure);
        LoggerConfiguration loggerConfiguration = new LoggerConfiguration().MinimumLevel.Verbose();

        var (technicalAvailable, securityAvailable) =
            ConfigureFiles(loggerConfiguration, directory, technicalLevel);

        if (!technicalAvailable)
        {
            Console.Error.WriteLine("Technical log destination unavailable; using stderr for technical events.");
        }

        ConfigureTechnicalConsole(loggerConfiguration, consoleEnabled || !technicalAvailable,
            technicalAvailable ? consoleLevel : technicalLevel);

        if (!securityAvailable)
        {
            Console.Error.WriteLine("Security log destination unavailable; using stderr for security events.");
            loggerConfiguration.WriteTo.Logger(security => security
                .Filter.ByIncludingOnly(IsSecurityEvent)
                .WriteTo.Console(standardErrorFromLevel: LogEventLevel.Verbose));
        }

        return new LoggerConfiguration()
            .MinimumLevel.Is(rootLevel)
            .MinimumLevel.Override("Microsoft", frameworkLevel)
            .MinimumLevel.Override("System", frameworkLevel)
            .MinimumLevel.Override("CoreWCF", frameworkLevel)
            .Enrich.FromLogContext()
            .Filter.ByExcluding(IsOwnedDatabaseDiagnostic)
            .WriteTo.Sink(new SafeServerLogSink(loggerConfiguration.CreateLogger()))
            .CreateLogger();
    }

    private static (bool Technical, bool Security) ConfigureFiles(
        LoggerConfiguration loggerConfiguration, string? directory, LogEventLevel technicalLevel)
    {
        bool technicalAvailable = false;
        bool securityAvailable = false;
        if (directory is not null)
        {
            string technicalDirectory = Path.Combine(directory, "Technical");
            string securityDirectory = Path.Combine(directory, "Security");
            technicalAvailable = TryCreateDirectory(technicalDirectory)
                && TryConfigureTechnicalFile(loggerConfiguration, technicalDirectory, technicalLevel);
            securityAvailable = TryCreateDirectory(securityDirectory)
                && TryConfigureSecurityFile(loggerConfiguration, securityDirectory);
        }


        return (technicalAvailable, securityAvailable);
    }

    private static void ConfigureTechnicalConsole(
        LoggerConfiguration configuration, bool includeRoutineEvents, LogEventLevel minimumLevel)
    {
        configuration.WriteTo.Logger(technical => technical
            .Filter.ByExcluding(IsSecurityEvent)
            .Filter.ByIncludingOnly(logEvent => IsStartupFailure(logEvent)
                || (includeRoutineEvents && logEvent.Level >= minimumLevel))
            .WriteTo.Console(standardErrorFromLevel: LogEventLevel.Verbose));
    }

    private static bool IsStartupFailure(LogEvent logEvent)
    {
        return logEvent.Level == LogEventLevel.Fatal
            && logEvent.Properties.TryGetValue("EventId", out LogEventPropertyValue? value)
            && value is StructureValue eventId
            && eventId.Properties.Any(property =>
                property.Name == "Id" && property.Value is ScalarValue { Value: LoggingSettings.StartupFailedEventId });
    }

    private static bool TryConfigureTechnicalFile(
        LoggerConfiguration configuration, string directory, LogEventLevel minimumLevel)
    {
        bool success = true;
        string path = Path.Combine(directory, "technical-.jsonl");

        try
        {
            configuration.WriteTo.Logger(technical => technical
                .Filter.ByExcluding(IsSecurityEvent)
                .Filter.ByIncludingOnly(logEvent => logEvent.Level >= minimumLevel)
                .WriteTo.File(
                    new JsonFormatter(renderMessage: true), path,
                    rollingInterval: RollingInterval.Day,
                    fileSizeLimitBytes: LoggingSettings.MaximumFileSizeBytes,
                    rollOnFileSizeLimit: true,
                    retainedFileCountLimit: LoggingSettings.TechnicalRetainedFileCount));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            success = false;
        }

        return success;
    }

    private static bool TryConfigureSecurityFile(LoggerConfiguration configuration, string directory)
    {
        string path = Path.Combine(directory, "security-.jsonl");
        bool success = true;

        try
        {
            configuration.WriteTo.Logger(security => security
                .Filter.ByIncludingOnly(IsSecurityEvent)
                .WriteTo.File(
                    new JsonFormatter(renderMessage: true), path,
                    rollingInterval: RollingInterval.Day,
                    fileSizeLimitBytes: LoggingSettings.MaximumFileSizeBytes,
                    rollOnFileSizeLimit: true,
                    retainedFileCountLimit: LoggingSettings.SecurityRetainedFileCount));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            success = false;
        }

        return success;
    }

    private static bool TryCreateDirectory(string directory)
    {
        bool success = true;

        try
        {
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(directory);
            }
            else
            {
                Directory.CreateDirectory(directory, PrivateDirectoryMode);
                File.SetUnixFileMode(directory, PrivateDirectoryMode);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                   or NotSupportedException)
        {
            success = false;
        }

        return success;
    }

    private static string? GetBaseDirectory(IConfiguration configuration)
    {
        const string DefaultDirectory = "Logs";
        string? directory = null;
        try
        {
            directory = ServerDataPaths.Resolve(configuration[LoggingSettings.DirectoryKey], DefaultDirectory);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException
                                   or InvalidOperationException)
        {
            Console.Error.WriteLine("Invalid log directory configuration; using stderr.");
        }

        return directory;
    }

    private static LogEventLevel GetLevel(
        IConfiguration configuration, string key, LogEventLevel defaultLevel)
    {
        LogEventLevel level = defaultLevel;
        string? configured = configuration[key];

        if (Enum.TryParse(configured, true, out LogEventLevel parsed) && Enum.IsDefined(parsed))
        {
            level = parsed;
        }

        return level;
    }

    private static bool IsOwnedDatabaseDiagnostic(LogEvent logEvent)
    {
        return logEvent.Properties.ContainsKey(ServiceDispatchErrors.FailureOwnerScope)
            && logEvent.Properties.TryGetValue("SourceContext", out LogEventPropertyValue? source)
            && source is ScalarValue { Value: string category }
            && (category.StartsWith("Microsoft.EntityFrameworkCore.Database", StringComparison.Ordinal)
                || category.StartsWith("Microsoft.EntityFrameworkCore.Query", StringComparison.Ordinal)
                || category.StartsWith("Microsoft.EntityFrameworkCore.Update", StringComparison.Ordinal));
    }

    private static bool IsSecurityEvent(LogEvent logEvent)
    {
        bool isSecurity = false;

        if (logEvent.Properties.TryGetValue(LoggingSettings.EventCategoryProperty, out LogEventPropertyValue? value)
            && value is ScalarValue { Value: string category })
        {
            isSecurity = string.Equals(category, LoggingSettings.SecurityCategory, StringComparison.Ordinal);
        }

        return isSecurity;
    }

    private static void ReportInternalFailure(string message)
    {
        int count = Interlocked.Increment(ref _diagnosticCount);
        if (count <= LoggingSettings.InitialDiagnosticLimit
            || count % LoggingSettings.SubsequentDiagnosticInterval == 0)
        {
            Console.Error.WriteLine("Serilog reported a write or storage problem; some log events may be missing.");
        }
    }
}
