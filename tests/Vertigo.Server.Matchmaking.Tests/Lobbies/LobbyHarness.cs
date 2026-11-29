using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.ServiceModel;
using CoreWCF.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.CrossCutting.Security.Implementations;
using Vertigo.Server.CrossCutting.Security.Interfaces;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Enums;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Implementations;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.DataAccess.Repositories.Statistics;
using Vertigo.Server.Game.Matches.DependencyInjection;
using Vertigo.Server.Host.Transport;
using Vertigo.Server.Matchmaking.Chat.Services;
using Vertigo.Server.Matchmaking.Tests.Transport;
using Vertigo.Server.Matchmaking.Invitations.Services;
using Vertigo.Server.Matchmaking.Lobbies.Match;
using Vertigo.Server.Matchmaking.Lobbies.Services;
using Vertigo.Server.PlayerManagement.Authentication.Dependencies;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Services;
using Vertigo.Server.PlayerManagement.Blocking.Services;
using Vertigo.Server.PlayerManagement.Friendships.Services;
using Vertigo.Server.PlayerManagement.Registration.Services;
using Vertigo.Server.PlayerManagement.Statistics;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

internal sealed class LobbyHarness : IAsyncDisposable
{
    private readonly WebApplication _host;
    private readonly DuplexChannelFactory<ILobbyService> _client;
    private readonly SqliteConnection? _connection;
    private readonly TestCertificates _certificates;

    private LobbyHarness(WebApplication host, SqliteConnection? connection, TestCertificates certificates)
    {
        _host = host;
        _connection = connection;
        _certificates = certificates;
        Uri listener = new(ListeningAddresses.Single());
        Transport = new ClientNetTcpTransport(listener.Host, listener.Port, certificates.RootPath);
        _client = CreateDuplexFactory<ILobbyService>(new LobbyCallbacks());
        Channel = _client.CreateChannel();
    }

    public EndpointAddress Address => Transport.CreateEndpoint(ServiceEndpoints.LobbyServicePath);
    public ClientNetTcpTransport Transport { get; }
    public string RootPath => _certificates.RootPath;
    public ILobbyService Channel { get; }
    public IServiceProvider Services => _host.Services;
    public ICollection<string> ListeningAddresses => Services.GetRequiredService<IServer>()
        .Features.Get<IServerAddressesFeature>()!.Addresses;
    public RecordingLogger Log => Services.GetRequiredService<RecordingLogger>();
    public IGuestSessionRegistry Guests => Services.GetRequiredService<IGuestSessionRegistry>();

    public ChannelFactory<T> CreateFactory<T>(string path) where T : class
    {
        ChannelFactory<T> factory = new(Transport.CreateBinding(), Transport.CreateEndpoint(path));
        Transport.ConfigureCredentials(factory.Credentials);
        return factory;
    }

    public DuplexChannelFactory<T> CreateDuplexFactory<T>(object callback) where T : class
    {
        InstanceContext context = new(callback);
        EndpointAddress endpoint = Transport.CreateEndpoint(ServiceEndpoints.LobbyServicePath);
        DuplexChannelFactory<T> factory = new(context, Transport.CreateBinding(), endpoint);
        Transport.ConfigureCredentials(factory.Credentials);
        return factory;
    }

    public static Task<LobbyHarness> StartWithCertificateAsync(string certificateCase)
    {
        return StartAsync(null, null, (null, null, certificateCase));
    }

    public static Task<LobbyHarness> StartAsync(SqliteConnection? retained = null,
        RecoveryDirectory? recovery = null, TimeProvider? clock = null)
    {
        return StartAsync(retained, recovery, (clock, null, TestCertificates.Valid));
    }

    public static Task<LobbyHarness> StartWithTechnicalLogAsync(Serilog.ILogger logger)
    {
        return StartAsync(null, null, (null, logger, TestCertificates.Valid));
    }

    private static async Task<LobbyHarness> StartAsync(SqliteConnection? retained, RecoveryDirectory? recovery,
        (TimeProvider? Clock, Serilog.ILogger? TechnicalLog, string CertificateCase) options)
    {
        int port = FindAvailablePort();
        SqliteConnection connection = retained ?? new("Data Source=:memory:");
        if (retained is null)
        {
            connection.Open();
        }
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton<RecordingLogger>();
        builder.Services.AddSingleton<ILoggerProvider>(services => services.GetRequiredService<RecordingLogger>());
        if (options.TechnicalLog is { } logger)
        {
            builder.Services.AddSerilog(logger, dispose: false);
        }
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Network:ListenAddress"] = "127.0.0.1",
            ["Network:Port"] = port.ToString(CultureInfo.InvariantCulture),
            ["Kestrel:Endpoints:Http:Url"] = "http://127.0.0.1:0",
            ["urls"] = "http://127.0.0.1:0",
            ["preferHostingUrls"] = "true"
        });
        ServerNetworkSettings network = ServerNetworkSettings.Read(builder.Configuration);
        ServerNetTcpTransport.ConfigureListener(builder.WebHost, network);
        RegisterServices(builder.Services, connection);
        builder.Services.AddSingleton<TimeProvider>(options.Clock ?? TimeProvider.System);
        if (recovery is not null)
        {
            builder.Services.AddSingleton(recovery);
        }
        WebApplication host = builder.Build();
        TestCertificates? certificates = null;
        try
        {
            certificates = new TestCertificates(options.CertificateCase);
            using (IServiceScope scope = host.Services.CreateScope())
            {
                scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>().Database.EnsureCreated();
            }
            ILogger<ServiceDispatchErrors> dispatchLogger = host.Services
                .GetRequiredService<ILogger<ServiceDispatchErrors>>();
            ((IApplicationBuilder)host).UseServiceModel(
                services => ServerNetTcpTransport.ConfigureServices(services, dispatchLogger, certificates.ServerCertificate));
            await host.StartAsync();
            return new LobbyHarness(host, retained is null ? connection : null, certificates);
        }
        catch
        {
            await host.DisposeAsync();
            certificates?.Dispose();
            if (retained is null)
            {
                await connection.DisposeAsync();
            }
            throw;
        }
    }

    private static void RegisterServices(IServiceCollection services, SqliteConnection connection)
    {
        services.AddServiceModelServices();
        services.AddDbContext<VertigoDatabaseContext>(options => options.UseSqlite(connection));
        services.AddScoped<ISessionTokenRepository, SessionTokenRepository>();
        services.AddScoped<IPlayerRepository, PlayerRepository>();
        services.AddScoped<IFriendshipRepository, FriendshipRepository>();
        services.AddScoped<IBlockedPlayerRepository, BlockedPlayerRepository>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddTransient<AccountPasswordStore>();
        services.AddTransient<AccountPasswordService>();
        services.AddTransient<AccountService>();
        services.AddTransient<RegisteredPlayerSessions>();
        services.AddTransient<PlayerCredentialsVerifier>();
        services.AddTransient<SessionService>();
        services.AddTransient<AuthenticationService>();
        services.AddSingleton<ITokenGenerator, TokenGenerator>();
        services.AddSingleton<IGuestSessionRegistry, GuestSessionRegistry>();
        services.AddScoped<SessionIdentityResolverDependencies>();
        services.AddScoped<ISessionIdentityResolver, SessionIdentityResolver>();
        services.AddSingleton<IFriendshipNotifier, FriendshipNotifier>();
        services.AddTransient<FriendshipQueries>();
        services.AddTransient<FriendshipCommands>();
        services.AddTransient<FriendshipService>();
        services.AddTransient<BlockedPlayerService>();
        services.AddSingleton<FriendshipNotificationService>();
        services.AddTransient<LobbyInvitationFriendLookup>();
        services.AddTransient<LobbyInvitationOperations>();
        services.AddTransient<LobbyInvitationService>();
        services.AddMatchLifecycleServices();
        services.AddSingleton<LobbyMatchActivation>();
        services.AddSingleton<LobbyGameOperations>();
        services.AddSingleton<LobbyLifecycle>();
        services.AddSingleton<LobbyService>();
        services.AddSingleton<ILobbyDirectory>(provider => provider.GetRequiredService<LobbyService>());
        services.AddSingleton<ChatLanguageFilter>();
        services.AddScoped<ChatServiceDependencies>();
        services.AddTransient<ChatService>();
        services.AddScoped<MatchStatisticsRepository>();
        services.AddScoped<CompletedMatchRecorder>();
        services.AddTransient<StatisticsService>();
    }

    public string SeedRegisteredSession(DateTime expiration, bool revoked)
    {
        using IServiceScope scope = Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        ITokenGenerator generator = scope.ServiceProvider.GetRequiredService<ITokenGenerator>();
        string token = generator.GenerateSessionToken();
        Guid playerId = Guid.NewGuid();
        Player player = new()
        {
            PlayerId = playerId,
            Username = playerId.ToString("N")[..16],
            Email = $"{playerId:N}@example.test",
            PasswordHash = "test-hash",
            PasswordSalt = "test-salt",
            CreatedAt = DateTime.UtcNow
        };
        database.Players.Add(player);
        database.SessionTokens.Add(new SessionToken
        {
            TokenId = Guid.NewGuid(),
            PlayerId = playerId,
            TokenValue = generator.HashSessionToken(token),
            ExpiresAt = expiration,
            IsRevoked = revoked,
            CreatedAt = DateTime.UtcNow
        });
        database.SaveChanges();

        return token;
    }

    public void SeedFriendship(Guid requesterId, Guid addresseeId)
    {
        using IServiceScope scope = Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Friendships.Add(new Friendship
        {
            FriendshipId = Guid.NewGuid(),
            PlayerRequesterId = requesterId,
            PlayerAddresseeId = addresseeId,
            Status = FriendshipStatus.Accepted,
            CreatedAt = DateTime.UtcNow
        });
        database.SaveChanges();
    }

    public async ValueTask DisposeAsync()
    {
        ((IClientChannel)Channel).Abort();
        _client.Abort();
        await _host.StopAsync();
        await _host.DisposeAsync();
        _certificates.Dispose();
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }

    private static int FindAvailablePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class LobbyCallbacks : ILobbyCallback
    {
        public void Notify(LobbyNotification notification)
        {
        }
    }
}

internal sealed class RecordingLogger : ILoggerProvider
{
    private readonly ConcurrentQueue<(int Id, string Message)> _entries = new();

    public IEnumerable<string> Messages(int id)
    {
        return _entries.Where(entry => entry.Id == id).Select(entry => entry.Message);
    }

    public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName)
    {
        return new Capture(_entries);
    }

    public void Dispose()
    {
    }

    private sealed class Capture(ConcurrentQueue<(int Id, string Message)> entries)
        : Microsoft.Extensions.Logging.ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel >= LogLevel.Warning;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                entries.Enqueue((eventId.Id, formatter(state, exception)));
            }
        }
    }
}
