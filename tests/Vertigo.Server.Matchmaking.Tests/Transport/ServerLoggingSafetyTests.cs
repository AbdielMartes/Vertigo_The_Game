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

[Collection(nameof(ServerLoggingSafetyCollection))]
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
    public void CreateLogger_BothPartitionsReachLimit_RollsAndRetainsSeparately()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            string technical = FillPartition(root, "Technical",
                LoggingSettings.TechnicalRetainedFileCount);
            string security = FillPartition(root, "Security", LoggingSettings.SecurityRetainedFileCount);
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();

            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.Warning("Technical-retention-marker");
                logger.ForContext(LoggingSettings.EventCategoryProperty, LoggingSettings.SecurityCategory)
                    .Warning("Security-retention-marker");
            }

            string[] technicalFiles = Directory.GetFiles(technical);
            string[] securityFiles = Directory.GetFiles(security);
            string technicalText = ReadSmallLogs(technicalFiles);
            string securityText = ReadSmallLogs(securityFiles);

            Assert.Equal((LoggingSettings.TechnicalRetainedFileCount, LoggingSettings.SecurityRetainedFileCount,
                true, false, true, false), (technicalFiles.Length, securityFiles.Length,
                technicalText.Contains("Technical-retention-marker", StringComparison.Ordinal),
                technicalText.Contains("Security-retention-marker", StringComparison.Ordinal),
                securityText.Contains("Security-retention-marker", StringComparison.Ordinal),
                securityText.Contains("Technical-retention-marker", StringComparison.Ordinal)));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static string FillPartition(DirectoryInfo root, string partition, int retention)
    {
        string prefix = partition.ToLowerInvariant();
        DateTime today = DateTime.Today;
        string folder = Directory.CreateDirectory(Path.Combine(root.FullName, partition)).FullName;
        string todayName = FormattableString.Invariant($"{prefix}-{today:yyyyMMdd}.log");
        using (FileStream full = File.Create(Path.Combine(folder, todayName)))
        {
            full.SetLength(LoggingSettings.MaximumFileSizeBytes);
        }

        for (int age = 1; age <= retention; age++)
        {
            string name = FormattableString.Invariant($"{prefix}-{today.AddDays(-age):yyyyMMdd}.log");
            File.WriteAllText(Path.Combine(folder, name), string.Empty);
        }

        return folder;
    }

    private static string ReadSmallLogs(IEnumerable<string> paths)
    {
        return string.Join(Environment.NewLine, paths.Where(path => new FileInfo(path).Length < 2048)
            .Select(File.ReadAllText));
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
    public void CreateLogger_ReadOnlyDestination_UsesSanitizedFallbackWithoutWriting()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        DirectoryInfo root = Directory.CreateTempSubdirectory();
        TextWriter original = Console.Error;
        using StringWriter output = new();
        try
        {
            File.SetUnixFileMode(root.FullName, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            using IHost host = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = root.FullName }).Build();
            Console.SetError(output);
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                host.Services.GetRequiredService<IHostEnvironment>()))
            {
                logger.ForContext("Password", "synthetic-fallback-secret").Warning("Technical-fallback-marker");
                logger.ForContext(LoggingSettings.EventCategoryProperty, LoggingSettings.SecurityCategory)
                    .Warning("Security-fallback-marker");
            }

            string observed = output.ToString();
            Assert.Equal((0, true, true, true), (root.GetFileSystemInfos().Length,
                observed.Contains("Technical-fallback-marker", StringComparison.Ordinal),
                observed.Contains("Security-fallback-marker", StringComparison.Ordinal),
                !observed.Contains("synthetic-fallback-secret", StringComparison.Ordinal)
                    && !observed.Contains(root.FullName, StringComparison.Ordinal)));
        }
        finally
        {
            Console.SetError(original);
            File.SetUnixFileMode(root.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite
                | UnixFileMode.UserExecute);
            root.Delete(recursive: true);
        }
    }
}

[CollectionDefinition(nameof(ServerLoggingSafetyCollection), DisableParallelization = true)]
public sealed class ServerLoggingSafetyCollection
{
}
