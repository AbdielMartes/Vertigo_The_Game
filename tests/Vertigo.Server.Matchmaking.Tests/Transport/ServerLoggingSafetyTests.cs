using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Vertigo.Server.Host.Logging;
using Xunit.Abstractions;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class ServerLoggingSafetyTests(ITestOutputHelper output)
{
    [Fact]
    public void CreateLogger_ProviderDiagnosticsContainSecrets_WritesOnlySafeMetadata()
    {
        const string sampleSqlSecret = "FAKE_CONNECTION_PASSWORD_413";
        const string sampleSmtpSecret = "FAKE_SMTP_PASSWORD_278";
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
                    .Error(new InvalidOperationException(sampleSqlSecret), "Command {commandText}", sampleSqlSecret);
                logger.ForContext("SourceContext", "CoreWCF.TestTransport")
                    .Warning(new IOException(sampleSmtpSecret), "Transport {Secret}", sampleSmtpSecret);
            }

            string file = Assert.Single(Directory.GetFiles(Path.Combine(root.FullName, "Technical")));
            string[] events = File.ReadAllLines(file);
            Assert.Equal(2, events.Length);
            string logs = string.Join(Environment.NewLine, events);
            Assert.Contains(nameof(InvalidOperationException), logs, StringComparison.Ordinal);
            Assert.Contains(nameof(IOException), logs, StringComparison.Ordinal);
            Assert.DoesNotContain(sampleSqlSecret, logs, StringComparison.Ordinal);
            Assert.DoesNotContain(sampleSmtpSecret, logs, StringComparison.Ordinal);
            output.WriteLine(logs);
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
        return Path.Combine(directory, FormattableString.Invariant($"technical-{date:yyyyMMdd}.jsonl"));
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
