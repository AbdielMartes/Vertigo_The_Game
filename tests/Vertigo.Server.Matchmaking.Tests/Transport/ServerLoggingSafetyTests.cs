using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Host.Logging;
using Xunit.Abstractions;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class ServerLoggingSafetyTests
{
    [Fact]
    public void Recover_InvalidJournal_ReportsOneSanitizedTechnicalRecordWithMatchId()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            using IHost host = new HostBuilder().Build();
            IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using RecoveryDirectory journal = new(Path.Combine(root.FullName, "journal"));
            Guid id = Guid.NewGuid();
            string match = Directory.CreateDirectory(Path.Combine(journal.Root, "matches-v1", id.ToString("N")))
                .FullName;
            File.WriteAllText(Path.Combine(match, "start.json"), "{\"FAKE_PRIVATE_JOURNAL\":");

            using (var logger = ServerLoggingConfiguration.CreateLogger(config,
                host.Services.GetRequiredService<IHostEnvironment>()))
            using (ILoggerFactory factory = LoggerFactory.Create(logging => logging.AddSerilog(logger)))
            {
                _ = new InMemoryMatchSessionStarter(TimeProvider.System, journal,
                    factory.CreateLogger<InMemoryMatchSessionStarter>());
            }

            string path = Directory.GetFiles(Path.Combine(root.FullName, "Technical"), "*.log").Single();
            string record = File.ReadAllText(path);
            string matchRecord = $@"\A(?!.*FAKE_PRIVATE_JOURNAL)[^\r\n]*2216[^\r\n]*Json[^\r\n]*{id:D}[^\r\n]*\r?\n\z";

            Assert.Matches(matchRecord, record);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("FAKE_NESTED_CREDENTIAL_721")]
    [InlineData("FAKE_TOP_LEVEL_PASSWORD_841")]
    [InlineData("/Users/fake-person/library/vertigo")]
    public void CreateLogger_UntrustedDiagnosticValues_ExcludesUnsafeText(string unsafeText)
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();

            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.Warning("Structured {@Context} and {Password}", new { Token = "FAKE_NESTED_CREDENTIAL_721" },
                    "FAKE_TOP_LEVEL_PASSWORD_841");
                logger.ForContext("SourceContext", "Microsoft.AspNetCore.Hosting.Diagnostics")
                    .Warning("Framework directory {Directory}", "/Users/fake-person/library/vertigo");
            }

            string path = Directory.GetFiles(Path.Combine(root.FullName, "Technical")).Single();
            string log = File.ReadAllText(path);
            Assert.DoesNotContain(unsafeText, log, StringComparison.Ordinal);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private readonly ITestOutputHelper _output;

    public ServerLoggingSafetyTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void CreateLogger_ControlCharactersInMessage_WriteOneUtcRecord()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.Warning("Test message {Text}", "line one\r\nforged event\u001b");
            }

            string file = Directory.GetFiles(Path.Combine(root.FullName, "Technical"), "*.log").Single();
            string contents = File.ReadAllText(file);

            Assert.Matches(@"\A[^\r\n]+ UTC \[WARN\][^\r\n]+line one\\u000D\\u000Aforged event\\u001B[^\r\n]*\r?\n\z",
                contents);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("Technical")]
    [InlineData("Security")]
    public void CreateLogger_ExistingUnixDestination_RestrictsAccessToOwner(string category)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using IHost host = new HostBuilder().Build();
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            string path = Directory.CreateDirectory(Path.Combine(root.FullName, category)).FullName;
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();

            using var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>());

            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                File.GetUnixFileMode(path));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_ProviderDiagnosticsContainSecrets_HasOneGetFiles()
    {
        const string SampleSqlSecret = "FAKE_CONNECTION_PASSWORD_413";
        const string SampleSmtpSecret = "FAKE_SMTP_PASSWORD_278";
        Guid correlation = Guid.NewGuid();
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext(LoggingSettings.CorrelationProperty, correlation)
                    .Error(new InvalidOperationException(SampleSqlSecret), "Command {commandText}", SampleSqlSecret);
                logger.ForContext("SourceContext", "CoreWCF.TestTransport")
                    .Warning(new IOException(SampleSmtpSecret), "Transport {Secret}", SampleSmtpSecret);
            }

            string file = Assert.Single(Directory.GetFiles(Path.Combine(root.FullName, "Technical")));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_ProviderDiagnosticsContainSecrets_MatchesEvents()
    {
        const string SampleSqlSecret = "FAKE_CONNECTION_PASSWORD_413";
        const string SampleSmtpSecret = "FAKE_SMTP_PASSWORD_278";
        Guid correlation = Guid.NewGuid();
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext(LoggingSettings.CorrelationProperty, correlation)
                    .Error(new InvalidOperationException(SampleSqlSecret), "Command {commandText}", SampleSqlSecret);
                logger.ForContext("SourceContext", "CoreWCF.TestTransport")
                    .Warning(new IOException(SampleSmtpSecret), "Transport {Secret}", SampleSmtpSecret);
            }

            string file = Directory.GetFiles(Path.Combine(root.FullName, "Technical")).First();
            string[] events = File.ReadAllLines(file);

            Assert.Equal(2, events.Length);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_ProviderDiagnosticsContainSecrets_IncludesNameof()
    {
        const string SampleSqlSecret = "FAKE_CONNECTION_PASSWORD_413";
        const string SampleSmtpSecret = "FAKE_SMTP_PASSWORD_278";
        Guid correlation = Guid.NewGuid();
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext(LoggingSettings.CorrelationProperty, correlation)
                    .Error(new InvalidOperationException(SampleSqlSecret), "Command {commandText}", SampleSqlSecret);
                logger.ForContext("SourceContext", "CoreWCF.TestTransport")
                    .Warning(new IOException(SampleSmtpSecret), "Transport {Secret}", SampleSmtpSecret);
            }

            string file = Directory.GetFiles(Path.Combine(root.FullName, "Technical")).First();
            string[] events = File.ReadAllLines(file);
            string logs = string.Join(Environment.NewLine, events);

            Assert.Contains(nameof(InvalidOperationException), logs, StringComparison.Ordinal);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_ProviderDiagnosticsContainSecrets_IncludesIOExceptionNameof()
    {
        const string SampleSqlSecret = "FAKE_CONNECTION_PASSWORD_413";
        const string SampleSmtpSecret = "FAKE_SMTP_PASSWORD_278";
        Guid correlation = Guid.NewGuid();
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext(LoggingSettings.CorrelationProperty, correlation)
                    .Error(new InvalidOperationException(SampleSqlSecret), "Command {commandText}", SampleSqlSecret);
                logger.ForContext("SourceContext", "CoreWCF.TestTransport")
                    .Warning(new IOException(SampleSmtpSecret), "Transport {Secret}", SampleSmtpSecret);
            }

            string file = Directory.GetFiles(Path.Combine(root.FullName, "Technical")).First();
            string[] events = File.ReadAllLines(file);
            string logs = string.Join(Environment.NewLine, events);
            _ = nameof(InvalidOperationException);

            Assert.Contains(nameof(IOException), logs, StringComparison.Ordinal);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_ProviderDiagnosticsContainSecrets_IncludesCorrelation()
    {
        const string SampleSqlSecret = "FAKE_CONNECTION_PASSWORD_413";
        const string SampleSmtpSecret = "FAKE_SMTP_PASSWORD_278";
        Guid correlation = Guid.NewGuid();
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext(LoggingSettings.CorrelationProperty, correlation)
                    .Error(new InvalidOperationException(SampleSqlSecret), "Command {commandText}", SampleSqlSecret);
                logger.ForContext("SourceContext", "CoreWCF.TestTransport")
                    .Warning(new IOException(SampleSmtpSecret), "Transport {Secret}", SampleSmtpSecret);
            }

            string file = Directory.GetFiles(Path.Combine(root.FullName, "Technical")).First();
            string[] events = File.ReadAllLines(file);
            _ = string.Join(Environment.NewLine, events);
            _ = nameof(InvalidOperationException);
            _ = nameof(IOException);

            Assert.Contains(correlation.ToString(), events[0], StringComparison.Ordinal);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_ProviderDiagnosticsContainSecrets_ExcludesSampleSqlSecret()
    {
        const string SampleSqlSecret = "FAKE_CONNECTION_PASSWORD_413";
        const string SampleSmtpSecret = "FAKE_SMTP_PASSWORD_278";
        Guid correlation = Guid.NewGuid();
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext(LoggingSettings.CorrelationProperty, correlation)
                    .Error(new InvalidOperationException(SampleSqlSecret), "Command {commandText}", SampleSqlSecret);
                logger.ForContext("SourceContext", "CoreWCF.TestTransport")
                    .Warning(new IOException(SampleSmtpSecret), "Transport {Secret}", SampleSmtpSecret);
            }

            string file = Directory.GetFiles(Path.Combine(root.FullName, "Technical")).First();
            string[] events = File.ReadAllLines(file);
            string logs = string.Join(Environment.NewLine, events);
            _ = nameof(InvalidOperationException);
            _ = nameof(IOException);

            Assert.DoesNotContain(SampleSqlSecret, logs, StringComparison.Ordinal);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_ProviderDiagnosticsContainSecrets_ExcludesSampleSmtpSecret()
    {
        const string SampleSqlSecret = "FAKE_CONNECTION_PASSWORD_413";
        const string SampleSmtpSecret = "FAKE_SMTP_PASSWORD_278";
        Guid correlation = Guid.NewGuid();
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext(LoggingSettings.CorrelationProperty, correlation)
                    .Error(new InvalidOperationException(SampleSqlSecret), "Command {commandText}", SampleSqlSecret);
                logger.ForContext("SourceContext", "CoreWCF.TestTransport")
                    .Warning(new IOException(SampleSmtpSecret), "Transport {Secret}", SampleSmtpSecret);
            }

            string file = Directory.GetFiles(Path.Combine(root.FullName, "Technical")).First();
            string[] events = File.ReadAllLines(file);
            string logs = string.Join(Environment.NewLine, events);
            _ = nameof(InvalidOperationException);
            _ = nameof(IOException);

            Assert.DoesNotContain(SampleSmtpSecret, logs, StringComparison.Ordinal);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_TechnicalFileIsFull_MatchesFiles()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            string directory = Directory.CreateDirectory(Path.Combine(root.FullName, "Technical")).FullName;
            string today = GetLogPath(directory, DateTime.Today);
            using (FileStream full = File.Create(today))
            {
                full.SetLength(LoggingSettings.MaximumFileSizeBytes);
            }

            for (int age = 1; age <= LoggingSettings.TechnicalRetainedFileCount; age++)
            {
                File.WriteAllText(GetLogPath(directory, DateTime.Today.AddDays(-age)), string.Empty);
            }

            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.Warning("Test marker after rotation.");
            }

            string[] files = Directory.GetFiles(directory);

            Assert.Equal(LoggingSettings.TechnicalRetainedFileCount, files.Length);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_TechnicalFileIsFull_HasOneFiles()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            string directory = Directory.CreateDirectory(Path.Combine(root.FullName, "Technical")).FullName;
            string today = GetLogPath(directory, DateTime.Today);
            using (FileStream full = File.Create(today))
            {
                full.SetLength(LoggingSettings.MaximumFileSizeBytes);
            }

            for (int age = 1; age <= LoggingSettings.TechnicalRetainedFileCount; age++)
            {
                File.WriteAllText(GetLogPath(directory, DateTime.Today.AddDays(-age)), string.Empty);
            }

            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.Warning("Test marker after rotation.");
            }

            string[] files = Directory.GetFiles(directory);
            string rolled = Assert.Single(files, file => Path.GetFileNameWithoutExtension(file).Contains('_'));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_TechnicalFileIsFull_RolledReportsOutcome()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            string directory = Directory.CreateDirectory(Path.Combine(root.FullName, "Technical")).FullName;
            string today = GetLogPath(directory, DateTime.Today);
            using (FileStream full = File.Create(today))
            {
                full.SetLength(LoggingSettings.MaximumFileSizeBytes);
            }

            for (int age = 1; age <= LoggingSettings.TechnicalRetainedFileCount; age++)
            {
                File.WriteAllText(GetLogPath(directory, DateTime.Today.AddDays(-age)), string.Empty);
            }

            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.Warning("Test marker after rotation.");
            }

            string[] files = Directory.GetFiles(directory);
            string rolled = files.First(file => Path.GetFileNameWithoutExtension(file).Contains('_'));

            Assert.Contains("Test marker after rotation.", File.ReadAllText(rolled), StringComparison.Ordinal);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_TechnicalFileIsFull_MatchesFileInfo()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            string directory = Directory.CreateDirectory(Path.Combine(root.FullName, "Technical")).FullName;
            string today = GetLogPath(directory, DateTime.Today);
            using (FileStream full = File.Create(today))
            {
                full.SetLength(LoggingSettings.MaximumFileSizeBytes);
            }

            for (int age = 1; age <= LoggingSettings.TechnicalRetainedFileCount; age++)
            {
                File.WriteAllText(GetLogPath(directory, DateTime.Today.AddDays(-age)), string.Empty);
            }

            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.Warning("Test marker after rotation.");
            }

            string[] files = Directory.GetFiles(directory);
            string rolled = files.First(file => Path.GetFileNameWithoutExtension(file).Contains('_'));
            _ = File.ReadAllText(rolled);

            Assert.Equal(LoggingSettings.MaximumFileSizeBytes, new FileInfo(today).Length);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static string GetLogPath(string directory, DateTime date)
    {
        return Path.Combine(directory, FormattableString.Invariant($"technical-{date:yyyyMMdd}.log"));
    }

    [Fact]
    public void CreateLogger_DestinationIsAFile_ContinuesWithFallback()
    {
        string file = Path.GetTempFileName();
        try
        {
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = file }).Build();
            using var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>());

            logger.Warning("Test technical fallback.");
            logger.ForContext(LoggingSettings.EventCategoryProperty, LoggingSettings.SecurityCategory)
                .Information("Test security fallback.");

            Assert.Empty(File.ReadAllText(file));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void CreateLogger_ReadOnlyDestination_DoesNotWriteToTheDeniedDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            File.SetUnixFileMode(root.FullName, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            using var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>());

            logger.Warning("Technical event for the read-only logging test.");

            Assert.Empty(root.EnumerateFileSystemInfos());
        }
        finally
        {
            File.SetUnixFileMode(root.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite
                | UnixFileMode.UserExecute);
            root.Delete(recursive: true);
        }
    }
}
