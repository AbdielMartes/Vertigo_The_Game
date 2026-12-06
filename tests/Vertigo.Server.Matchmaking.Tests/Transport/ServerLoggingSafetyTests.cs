using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vertigo.Server.Host.Logging;
using Xunit.Abstractions;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class ServerLoggingSafetyTests
{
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
    public void CreateLogger_ProviderDiagnosticsContainSecrets_WritesOnlySafeMetadata()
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
            string[] events = File.ReadAllLines(file);
            Assert.Equal(2, events.Length);
            string logs = string.Join(Environment.NewLine, events);
            Assert.Contains(nameof(InvalidOperationException), logs, StringComparison.Ordinal);
            Assert.Contains(nameof(IOException), logs, StringComparison.Ordinal);
            Assert.Contains(correlation.ToString(), events[0], StringComparison.Ordinal);
            Assert.DoesNotContain(SampleSqlSecret, logs, StringComparison.Ordinal);
            Assert.DoesNotContain(SampleSmtpSecret, logs, StringComparison.Ordinal);
            _output.WriteLine(logs);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_TechnicalFileIsFull_RollsAndAppliesRetention()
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
            string rolled = Assert.Single(files, file => Path.GetFileNameWithoutExtension(file).Contains('_'));
            Assert.Contains("Test marker after rotation.", File.ReadAllText(rolled), StringComparison.Ordinal);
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
}
