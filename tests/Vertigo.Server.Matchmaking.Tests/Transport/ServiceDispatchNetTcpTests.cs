using Vertigo.Testing;
using System.Net.Sockets;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.Xml;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.Host.Logging;
using Vertigo.Server.Matchmaking.Tests.Lobbies;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed partial class ServiceDispatchNetTcpTests
{
    [Fact]
    public async Task Dispatch_EmptyTransportAndSoapBody_ConfirmsIsFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using (TcpClient transport = new())
        {
            await transport.ConnectAsync(server.Address.Uri.Host, server.Address.Uri.Port);
        }

        using ChannelFactory<IEmptyStatistics> factory = server.CreateFactory<IEmptyStatistics>("/StatisticsService");
        IEmptyStatistics channel = factory.CreateChannel();
        using Message request = Message.CreateMessage(MessageVersion.Soap12WSAddressing10, RankingAction);
        try
        {
            using Message reply = channel.GetRanking(request);

            Assert.True(reply.IsFault);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Dispatch_EmptyTransportAndSoapBody_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using (TcpClient transport = new())
        {
            await transport.ConnectAsync(server.Address.Uri.Host, server.Address.Uri.Port);
        }

        using ChannelFactory<IEmptyStatistics> factory = server.CreateFactory<IEmptyStatistics>("/StatisticsService");
        IEmptyStatistics channel = factory.CreateChannel();
        using Message request = Message.CreateMessage(MessageVersion.Soap12WSAddressing10, RankingAction);
        try
        {
            using Message reply = channel.GetRanking(request);
            MessageFault fault = MessageFault.CreateFault(reply, 65536);
            ServiceFault detail = fault.GetDetail<ServiceFault>();

            Assert.Equal(ServiceErrorCodes.InvalidData, detail.ErrorCode);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Dispatch_EmptyTransportAndSoapBody_MatchesMessageKey()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using (TcpClient transport = new())
        {
            await transport.ConnectAsync(server.Address.Uri.Host, server.Address.Uri.Port);
        }

        using ChannelFactory<IEmptyStatistics> factory = server.CreateFactory<IEmptyStatistics>("/StatisticsService");
        IEmptyStatistics channel = factory.CreateChannel();
        using Message request = Message.CreateMessage(MessageVersion.Soap12WSAddressing10, RankingAction);
        try
        {
            using Message reply = channel.GetRanking(request);
            MessageFault fault = MessageFault.CreateFault(reply, 65536);
            ServiceFault detail = fault.GetDetail<ServiceFault>();

            Assert.Equal(ServiceMessageKeys.InvalidData, detail.MessageKey);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Dispatch_EmptyTransportAndSoapBody_RequestReportsOutcome()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using (TcpClient transport = new())
        {
            await transport.ConnectAsync(server.Address.Uri.Host, server.Address.Uri.Port);
        }

        using ChannelFactory<IEmptyStatistics> factory = server.CreateFactory<IEmptyStatistics>("/StatisticsService");
        IEmptyStatistics channel = factory.CreateChannel();
        using Message request = Message.CreateMessage(MessageVersion.Soap12WSAddressing10, RankingAction);
        try
        {
            using Message reply = channel.GetRanking(request);
            MessageFault fault = MessageFault.CreateFault(reply, 65536);
            _ = fault.GetDetail<ServiceFault>();
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }

        Assert.Contains("GetRanking", server.Log.Messages(2101).First(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dispatch_EmptyTransportAndSoapBody_HasOneMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using (TcpClient transport = new())
        {
            await transport.ConnectAsync(server.Address.Uri.Host, server.Address.Uri.Port);
        }

        using ChannelFactory<IEmptyStatistics> factory = server.CreateFactory<IEmptyStatistics>("/StatisticsService");
        IEmptyStatistics channel = factory.CreateChannel();
        using Message request = Message.CreateMessage(MessageVersion.Soap12WSAddressing10, RankingAction);
        try
        {
            using Message reply = channel.GetRanking(request);
            MessageFault fault = MessageFault.CreateFault(reply, 65536);
            _ = fault.GetDetail<ServiceFault>();
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }

        Assert.Single(server.Log.Messages(2101));
    }

    [Fact]
    public async Task Dispatch_EmptyTransportAndSoapBody_LeavesEmptyMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using (TcpClient transport = new())
        {
            await transport.ConnectAsync(server.Address.Uri.Host, server.Address.Uri.Port);
        }

        using ChannelFactory<IEmptyStatistics> factory = server.CreateFactory<IEmptyStatistics>("/StatisticsService");
        IEmptyStatistics channel = factory.CreateChannel();
        using Message request = Message.CreateMessage(MessageVersion.Soap12WSAddressing10, RankingAction);
        try
        {
            using Message reply = channel.GetRanking(request);
            MessageFault fault = MessageFault.CreateFault(reply, 65536);
            _ = fault.GetDetail<ServiceFault>();
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }

        Assert.Empty(server.Log.Messages(2003));
    }

    [Fact]
    public async Task Dispatch_EmptyTransportAndSoapBody_LeavesEmptyLogMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using (TcpClient transport = new())
        {
            await transport.ConnectAsync(server.Address.Uri.Host, server.Address.Uri.Port);
        }

        using ChannelFactory<IEmptyStatistics> factory = server.CreateFactory<IEmptyStatistics>("/StatisticsService");
        IEmptyStatistics channel = factory.CreateChannel();
        using Message request = Message.CreateMessage(MessageVersion.Soap12WSAddressing10, RankingAction);
        try
        {
            using Message reply = channel.GetRanking(request);
            MessageFault fault = MessageFault.CreateFault(reply, 65536);
            _ = fault.GetDetail<ServiceFault>();
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
        _ = server.Log.Messages(2003);

        Assert.Empty(server.Log.Messages(2102));
    }

    [Fact]
    public async Task Ranking_MalformedBody_ConfirmsIsFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChannelFactory<IEmptyStatistics> factory = server.CreateFactory<IEmptyStatistics>("/StatisticsService");
        IEmptyStatistics channel = factory.CreateChannel();
        try
        {
            using Message request = Message.CreateMessage(
                MessageVersion.Soap12WSAddressing10, RankingAction, new MalformedRankingBody());
            using Message reply = channel.GetRanking(request);

            Assert.True(reply.IsFault);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Ranking_MalformedBody_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChannelFactory<IEmptyStatistics> factory = server.CreateFactory<IEmptyStatistics>("/StatisticsService");
        IEmptyStatistics channel = factory.CreateChannel();
        try
        {
            using Message request = Message.CreateMessage(
                MessageVersion.Soap12WSAddressing10, RankingAction, new MalformedRankingBody());
            using Message reply = channel.GetRanking(request);
            MessageFault fault = MessageFault.CreateFault(reply, 4096);

            Assert.Equal(ServiceErrorCodes.InvalidData, fault.GetDetail<ServiceFault>().ErrorCode);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Ranking_MalformedBody_RejectsWithoutStoringOrLoggingBody()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChannelFactory<IEmptyStatistics> factory = server.CreateFactory<IEmptyStatistics>("/StatisticsService");
        IEmptyStatistics channel = factory.CreateChannel();
        try
        {
            using Message request = Message.CreateMessage(
                MessageVersion.Soap12WSAddressing10, RankingAction, new MalformedRankingBody());
            using Message reply = channel.GetRanking(request);
            MessageFault fault = MessageFault.CreateFault(reply, 4096);
            ServiceFault detail = fault.GetDetail<ServiceFault>();
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            string[] records = server.Log.Messages(2101).ToArray();
            const string marker = "invalid-test-token";

            Assert.Equal((ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData, 1, true, 0, 0),
                (detail.ErrorCode, detail.MessageKey, records.Length,
                    records.All(log => !log.Contains(marker, StringComparison.Ordinal))
                        && !fault.Reason.ToString().Contains(marker, StringComparison.Ordinal),
                    await database.MatchHistory.CountAsync(), await database.SessionTokens.CountAsync()));
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Ranking_MalformedBody_LeavesEmptyMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ChannelFactory<IEmptyStatistics> factory = server.CreateFactory<IEmptyStatistics>("/StatisticsService");
        IEmptyStatistics channel = factory.CreateChannel();
        try
        {
            using Message request = Message.CreateMessage(
                MessageVersion.Soap12WSAddressing10, RankingAction, new MalformedRankingBody());
            using Message reply = channel.GetRanking(request);
            MessageFault fault = MessageFault.CreateFault(reply, 4096);
            _ = fault.GetDetail<ServiceFault>().ErrorCode;
            _ = server.Log.Messages(2101);

            Assert.Empty(server.Log.Messages(2102));
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    private sealed class MalformedRankingBody : BodyWriter
    {
        public MalformedRankingBody() : base(isBuffered: true)
        {
        }

        protected override void OnWriteBodyContents(XmlDictionaryWriter writer)
        {
            const string ContractNamespace = "http://tempuri.org/";
            writer.WriteStartElement("GetRanking", ContractNamespace);
            writer.WriteStartElement("sessionToken", ContractNamespace);
            writer.WriteElementString("UnexpectedElement", ContractNamespace, "invalid-test-token");
            writer.WriteEndElement();
            writer.WriteEndElement();
        }
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_HasOneEntries()
    {
        DirectoryInfo logs = Directory.CreateTempSubdirectory();
        try
        {
            using IHost environment = new HostBuilder().Build();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = logs.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                environment.Services.GetRequiredService<IHostEnvironment>()))
            {
                _ = await ReadDatabaseFailureAsync(logger);
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext("EventId", 4242)
                    .Error("Unscoped database diagnostic.");
            }

            string[] entries = File.ReadAllLines(Directory.GetFiles(Path.Combine(logs.FullName, "Technical")).Single());
            string entry = Assert.Single(entries,
                line => line.Contains("ServicePersistenceFailed", StringComparison.Ordinal));
        }
        finally
        {
            logs.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_EntryReportsOutcome()
    {
        DirectoryInfo logs = Directory.CreateTempSubdirectory();
        try
        {
            using IHost environment = new HostBuilder().Build();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = logs.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                environment.Services.GetRequiredService<IHostEnvironment>()))
            {
                _ = await ReadDatabaseFailureAsync(logger);
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext("EventId", 4242)
                    .Error("Unscoped database diagnostic.");
            }

            string[] entries = File.ReadAllLines(Directory.GetFiles(Path.Combine(logs.FullName, "Technical")).Single());
            string entry = entries.First(line => line.Contains("ServicePersistenceFailed", StringComparison.Ordinal));

            Assert.Contains("GetRanking", entry, StringComparison.Ordinal);
        }
        finally
        {
            logs.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_EntryReportsOutcome3()
    {
        DirectoryInfo logs = Directory.CreateTempSubdirectory();
        try
        {
            using IHost environment = new HostBuilder().Build();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = logs.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                environment.Services.GetRequiredService<IHostEnvironment>()))
            {
                _ = await ReadDatabaseFailureAsync(logger);
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext("EventId", 4242)
                    .Error("Unscoped database diagnostic.");
            }

            string[] entries = File.ReadAllLines(Directory.GetFiles(Path.Combine(logs.FullName, "Technical")).Single());
            string entry = entries.First(line => line.Contains("ServicePersistenceFailed", StringComparison.Ordinal));

            Assert.Contains("SqliteException", entry, StringComparison.Ordinal);
        }
        finally
        {
            logs.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_EntryReportsOutcome4()
    {
        DirectoryInfo logs = Directory.CreateTempSubdirectory();
        try
        {
            using IHost environment = new HostBuilder().Build();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = logs.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                environment.Services.GetRequiredService<IHostEnvironment>()))
            {
                _ = await ReadDatabaseFailureAsync(logger);
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext("EventId", 4242)
                    .Error("Unscoped database diagnostic.");
            }

            string[] entries = File.ReadAllLines(Directory.GetFiles(Path.Combine(logs.FullName, "Technical")).Single());
            string entry = entries.First(line => line.Contains("ServicePersistenceFailed", StringComparison.Ordinal));

            Assert.Matches(@"CorrelationId[^a-f0-9]+[a-f0-9-]{36}", entry);
        }
        finally
        {
            logs.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_ExcludesEntries()
    {
        DirectoryInfo logs = Directory.CreateTempSubdirectory();
        try
        {
            using IHost environment = new HostBuilder().Build();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = logs.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                environment.Services.GetRequiredService<IHostEnvironment>()))
            {
                _ = await ReadDatabaseFailureAsync(logger);
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext("EventId", 4242)
                    .Error("Unscoped database diagnostic.");
            }

            string[] entries = File.ReadAllLines(Directory.GetFiles(Path.Combine(logs.FullName, "Technical")).Single());
            _ = entries.First(line => line.Contains("ServicePersistenceFailed", StringComparison.Ordinal));

            Assert.DoesNotContain(entries, line => line.Contains("no such table", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            logs.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_ExcludesEntriesEntries()
    {
        DirectoryInfo logs = Directory.CreateTempSubdirectory();
        try
        {
            using IHost environment = new HostBuilder().Build();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = logs.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                environment.Services.GetRequiredService<IHostEnvironment>()))
            {
                _ = await ReadDatabaseFailureAsync(logger);
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext("EventId", 4242)
                    .Error("Unscoped database diagnostic.");
            }

            string[] entries = File.ReadAllLines(Directory.GetFiles(Path.Combine(logs.FullName, "Technical")).Single());
            _ = entries.First(line => line.Contains("ServicePersistenceFailed", StringComparison.Ordinal));

            Assert.DoesNotContain(
                entries,
                line => line.Contains("Failed executing DbCommand", StringComparison.Ordinal));
        }
        finally
        {
            logs.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_EntryExcludesEntries()
    {
        DirectoryInfo logs = Directory.CreateTempSubdirectory();
        try
        {
            using IHost environment = new HostBuilder().Build();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = logs.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                environment.Services.GetRequiredService<IHostEnvironment>()))
            {
                _ = await ReadDatabaseFailureAsync(logger);
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext("EventId", 4242)
                    .Error("Unscoped database diagnostic.");
            }

            string[] entries = File.ReadAllLines(Directory.GetFiles(Path.Combine(logs.FullName, "Technical")).Single());
            _ = entries.First(line => line.Contains("ServicePersistenceFailed", StringComparison.Ordinal));

            Assert.DoesNotContain(entries, line => line.Contains("UnavailableStats", StringComparison.Ordinal));
        }
        finally
        {
            logs.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_EntryExcludesEntries8()
    {
        DirectoryInfo logs = Directory.CreateTempSubdirectory();
        try
        {
            using IHost environment = new HostBuilder().Build();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = logs.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                environment.Services.GetRequiredService<IHostEnvironment>()))
            {
                _ = await ReadDatabaseFailureAsync(logger);
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext("EventId", 4242)
                    .Error("Unscoped database diagnostic.");
            }

            string[] entries = File.ReadAllLines(Directory.GetFiles(Path.Combine(logs.FullName, "Technical")).Single());
            _ = entries.First(line => line.Contains("ServicePersistenceFailed", StringComparison.Ordinal));

            Assert.DoesNotContain(entries,
                line => line.Contains("Unscoped database diagnostic", StringComparison.Ordinal));
        }
        finally
        {
            logs.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_HasOneEntriesEntries()
    {
        DirectoryInfo logs = Directory.CreateTempSubdirectory();
        try
        {
            using IHost environment = new HostBuilder().Build();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = logs.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                environment.Services.GetRequiredService<IHostEnvironment>()))
            {
                _ = await ReadDatabaseFailureAsync(logger);
                logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
                    .ForContext("EventId", 4242)
                    .Error("Unscoped database diagnostic.");
            }

            string[] entries = File.ReadAllLines(Directory.GetFiles(Path.Combine(logs.FullName, "Technical")).Single());
            _ = entries.First(line => line.Contains("ServicePersistenceFailed", StringComparison.Ordinal));

            Assert.Single(entries, line => line.Contains("4242", StringComparison.Ordinal)
                && line.Contains("Framework diagnostic", StringComparison.Ordinal));
        }
        finally
        {
            logs.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_WritesOneTechnicalRecord()
    {
        var observed = await ReadDatabaseFailureLogAsync();

        Assert.Single(observed.Lines);
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_CorrelatesRankingOperation()
    {
        var observed = await ReadDatabaseFailureLogAsync();

        Assert.Contains(observed.Lines, line => line.Contains("GetRanking", StringComparison.Ordinal)
            && CorrelationIdPattern().IsMatch(line));
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_SanitizesTechnicalRecord()
    {
        var observed = await ReadDatabaseFailureLogAsync();
        string[] privateValues = [observed.Token, observed.Directory, "UnavailableStats"];

        Assert.DoesNotContain(observed.Lines, line => privateValues.Any(value =>
            line.Contains(value, StringComparison.Ordinal)));
    }

    [GeneratedRegex(@"CorrelationId[^a-f0-9]+[a-f0-9-]{36}")]
    private static partial Regex CorrelationIdPattern();

    private static async Task<(string[] Lines, string Token, string Directory)> ReadDatabaseFailureLogAsync()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using IHost environment = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = directory.FullName }).Build();
            string token;
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration, environment.Services
                .GetRequiredService<IHostEnvironment>()))
            {
                (_, _, token) = await ReadDatabaseFailureAsync(logger);
            }

            string[] lines = Directory.GetFiles(Path.Combine(directory.FullName, "Technical"), "*.log")
                .SelectMany(File.ReadLines).Where(line => line.Contains("2107", StringComparison.Ordinal)).ToArray();
            return (lines, token, directory.FullName);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_UsesPublicFaultType()
    {
        using var logger = new Serilog.LoggerConfiguration().CreateLogger();

        var observed = await ReadDatabaseFailureAsync(logger);

        Assert.IsType<FaultException<ServiceFault>>(observed.Fault);
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_UsesGenericCode()
    {
        using var logger = new Serilog.LoggerConfiguration().CreateLogger();

        var observed = await ReadDatabaseFailureAsync(logger);

        Assert.Equal(ServiceErrorCodes.UnexpectedError,
            (observed.Fault as FaultException<ServiceFault>)?.Detail.ErrorCode);
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_UsesGenericMessageKey()
    {
        using var logger = new Serilog.LoggerConfiguration().CreateLogger();

        var observed = await ReadDatabaseFailureAsync(logger);

        Assert.Equal(ServiceMessageKeys.Unexpected,
            (observed.Fault as FaultException<ServiceFault>)?.Detail.MessageKey);
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_RedactsDatabaseDetails()
    {
        using var logger = new Serilog.LoggerConfiguration().CreateLogger();

        var observed = await ReadDatabaseFailureAsync(logger);

        Assert.DoesNotContain(new[] { "no such table", "UnavailableStats" }, value =>
            TestValue.Require(observed.Fault).Message.Contains(value, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_RedactsSessionToken()
    {
        using var logger = new Serilog.LoggerConfiguration().CreateLogger();

        var observed = await ReadDatabaseFailureAsync(logger);

        Assert.DoesNotContain(observed.Token, TestValue.Require(observed.Fault).Message);
    }

    [Fact]
    public async Task Ranking_DatabaseFailure_RecoversOnSameChannel()
    {
        using var logger = new Serilog.LoggerConfiguration().CreateLogger();

        var observed = await ReadDatabaseFailureAsync(logger);

        Assert.Empty(observed.Recovered);
    }

    private static async Task<(Exception? Fault, List<RankingEntry> Recovered, string Token)>
        ReadDatabaseFailureAsync(Serilog.ILogger logger)
    {
        await using LobbyHarness server = await LobbyHarness.StartWithTechnicalLogAsync(logger);
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService channel = factory.CreateChannel();
        string token = server.Guests.Create().Token;
        using IServiceScope scope = server.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE PlayerStats RENAME TO UnavailableStats");
        try
        {
            Exception? fault = Record.Exception(() => channel.GetRanking(token));
            database.Database.ExecuteSqlRaw("ALTER TABLE UnavailableStats RENAME TO PlayerStats");
            return (fault, channel.GetRanking(token), token);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    private const string RankingAction = "http://tempuri.org/IStatisticsService/GetRanking";

    [ServiceContract]
    public interface IEmptyStatistics
    {
        [OperationContract(Action = RankingAction, ReplyAction = "*")]
        Message GetRanking(Message request);
    }
}
