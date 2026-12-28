using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.ServiceModel;
using CoreWCF.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.CrossCutting.Security.Implementations;
using Vertigo.Server.CrossCutting.Security.Interfaces;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Enums;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Implementations;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.Game.Matches.DependencyInjection;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Host.Storage;
using Vertigo.Server.Host.Email.Configuration;
using Vertigo.Server.Host.Transport;
using Vertigo.Server.Matchmaking.Chat.Services;
using Vertigo.Server.Matchmaking.Invitations.Services;
using Vertigo.Server.Matchmaking.Lobbies.Match;
using Vertigo.Server.Matchmaking.Lobbies.Services;
using Vertigo.Server.Matchmaking.Tests.Transport;
using Vertigo.Server.PlayerManagement.Authentication.Dependencies;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Models;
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
        .Features.Get<IServerAddressesFeature>()?.Addresses
        ?? throw new InvalidOperationException("The test host did not expose its bound addresses.");
    public RecordingLogger Log => Services.GetRequiredService<RecordingLogger>();
    public IGuestSessionRegistry Guests => Services.GetRequiredService<IGuestSessionRegistry>();

    public ChannelFactory<T> CreateFactory<T>(string path) where T : class
    {
        ChannelFactory<T> factory = new(Transport.CreateBinding(), Transport.CreateEndpoint(path));
        Transport.ConfigureFactory(factory);
        return factory;
    }

    public DuplexChannelFactory<T> CreateDuplexFactory<T>(object callback) where T : class
    {
        InstanceContext context = new(callback);
        EndpointAddress endpoint = Transport.CreateEndpoint(ServiceEndpoints.LobbyServicePath);
        DuplexChannelFactory<T> factory = new(context, Transport.CreateBinding(), endpoint);
        Transport.ConfigureFactory(factory);
        return factory;
    }

    public static Task<LobbyHarness> StartWithCertificateAsync(string certificateCase,
        Action<IServiceCollection>? configure = null)
    {
        return StartAsync((null, null, false), (null, null, certificateCase, null), (null, null, configure));
    }

    internal static Task<LobbyHarness> StartConfiguredAsync(Action<IServiceCollection> configure,
        (TimeProvider? Clock, RecoveryDirectory? Recovery, DbCommandInterceptor? Interceptor) options = default,
        string? connection = null)
    {
        return StartAsync((null, options.Recovery, false), (options.Clock, null, TestCertificates.Valid, null),
            (connection, options.Interceptor, configure));
    }

    public static Task<LobbyHarness> StartAsync(SqliteConnection? retained = null,
        RecoveryDirectory? recovery = null, TimeProvider? clock = null)
    {
        return StartAsync((retained, recovery, false), (clock, null, TestCertificates.Valid, null));
    }

    internal static Task<LobbyHarness> StartSqlResultLabAsync(string connection, TimeProvider clock)
    {
        return StartAsync((null, null, false), (clock, null, TestCertificates.Valid, null), (connection, null, null));
    }

    internal static Task<LobbyHarness> StartWithIndependentConnectionsAsync(TimeProvider clock)
    {
        return StartAsync((null, null, true), (clock, null, TestCertificates.Valid, null));
    }

    public static Task<LobbyHarness> StartWithTechnicalLogAsync(Serilog.ILogger logger)
    {
        return StartAsync((null, null, false), (null, logger, TestCertificates.Valid, null));
    }

    public static Task<LobbyHarness> StartWithBindingAsync(Action<CoreWCF.NetTcpBinding> configureBinding)
    {
        return StartAsync((null, null, false), (null, null, TestCertificates.Valid, configureBinding));
    }

    internal static Task<LobbyHarness> StartDirectoryAsync(DbCommandInterceptor interceptor, string? connection = null)
    {
        string? sql = connection ?? Environment.GetEnvironmentVariable("VERTIGO_DIRECTORY_TEST_SQL");
        return StartAsync((null, null, false), (null, null, TestCertificates.Valid, null), (sql, interceptor, null));
    }

    internal static Task<LobbyHarness> StartVerifiedAccessAsync(string connection,
        (TimeProvider Clock, byte[]? HmacKey, Serilog.ILogger? Log) security, IEmailSender sender)
    {
        return StartVerifiedAccessAsync((connection, VerifySchema: false, Configure: null), security, sender);
    }

    internal static Task<LobbyHarness> StartVerifiedAccessAsync(
        (string Connection, bool VerifySchema, Action<IServiceCollection>? Configure) endpoint,
        (TimeProvider Clock, byte[]? HmacKey, Serilog.ILogger? Log) security, IEmailSender sender)
    {
        return StartAsync((null, null, false), (security.Clock, security.Log, TestCertificates.Valid, null),
            (endpoint.Connection, null, services =>
        {
            if (endpoint.VerifySchema)
            {
                ConfigureSchemaMonitor(services, endpoint.Connection, security.Clock);
            }

            endpoint.Configure?.Invoke(services);
            services.AddSingleton(sender);
            services.AddSingleton<EmailTemplates>();
            string key = Convert.ToBase64String(security.HmacKey ?? RandomNumberGenerator.GetBytes(32));
            services.AddEmailVerification(new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?>
            {
                ["Email:Verification:HmacKey"] = key
            }).Build());
        }));
    }

    private static void ConfigureSchemaMonitor(IServiceCollection services, string connection, TimeProvider clock)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:VertigoDb"] = connection }).Build();
        services.AddSingleton(provider => new DatabaseAvailability(configuration, clock,
            provider.GetRequiredService<ILogger<DatabaseAvailability>>()));
        services.AddSingleton<IDatabaseAvailability>(provider => provider.GetRequiredService<DatabaseAvailability>());
        services.AddHostedService(provider => provider.GetRequiredService<DatabaseAvailability>());
        services.AddDbContext<VertigoDatabaseContext>((provider, options) => options.AddInterceptors(
            new DatabaseAvailability.ConnectionGuard(provider.GetRequiredService<IDatabaseAvailability>())));
    }

    private static async Task<LobbyHarness> StartAsync(
        (SqliteConnection? Retained, RecoveryDirectory? Recovery, bool HasIndependentConnections) store,
        (TimeProvider? Clock, Serilog.ILogger? TechnicalLog, string CertificateCase,
            Action<CoreWCF.NetTcpBinding>? ConfigureBinding) options,
        (string? Sql, DbCommandInterceptor? Interceptor, Action<IServiceCollection>? Configure)? directory = null)
    {
        (SqliteConnection? retained, RecoveryDirectory? recovery, bool hasIndependentConnections) = store;
        int port = FindAvailablePort();
        SqliteConnection connection = retained ?? OpenSqliteConnection(hasIndependentConnections);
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
        RegisterServices(builder.Services, (connection, hasIndependentConnections), directory);
        directory?.Configure?.Invoke(builder.Services);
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
                if (directory?.Sql is null)
                {
                    scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>().Database.EnsureCreated();
                }
            }
            ILogger<ServiceDispatchErrors> dispatchLogger = host.Services
                .GetRequiredService<ILogger<ServiceDispatchErrors>>();
            ((IApplicationBuilder)host).UseServiceModel(ConfigureEndpoints);
            await host.StartAsync();
            return new LobbyHarness(host, retained is null ? connection : null, certificates);

            void ConfigureEndpoints(IServiceBuilder services)
            {
                ServerNetTcpTransport.ConfigureServices(services, dispatchLogger, certificates.ServerCertificate);
                if (options.ConfigureBinding is { } configure)
                {
                    services.ConfigureServiceHostBase<AuthenticationService>(service =>
                    {
                        CoreWCF.NetTcpBinding binding = (CoreWCF.NetTcpBinding)service.Description.Endpoints[0].Binding;
                        configure(binding);
                    });
                }
            }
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

    private static SqliteConnection OpenSqliteConnection(bool hasIndependentConnections)
    {
        string connectionString = hasIndependentConnections
            ? $"Data Source=lobby-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False" : "Data Source=:memory:";
        SqliteConnection connection = new(connectionString);
        connection.Open();
        return connection;
    }

    private static void RegisterServices(IServiceCollection services,
        (SqliteConnection Connection, bool HasIndependentConnections) sqlite,
        (string? Sql, DbCommandInterceptor? Interceptor, Action<IServiceCollection>? Configure)? directory)
    {
        (SqliteConnection connection, bool hasIndependentConnections) = sqlite;
        services.AddServiceModelServices();
        services.AddDbContext<VertigoDatabaseContext>(ConfigureDatabase);

        void ConfigureDatabase(DbContextOptionsBuilder options)
        {
            if (directory?.Sql is { } sql)
            {
                options.UseSqlServer(sql);
            }
            else if (hasIndependentConnections)
            {
                options.UseSqlite(connection.ConnectionString);
            }
            else
            {
                options.UseSqlite(connection);
            }

            if (directory?.Interceptor is { } interceptor)
            {
                options.AddInterceptors(interceptor);
            }
        }

        services.AddScoped<ISessionTokenRepository, SessionTokenRepository>();
        services.AddScoped<IPlayerRepository, PlayerRepository>();
        services.AddScoped<IFriendshipRepository, FriendshipRepository>();
        services.AddScoped<IBlockedPlayerRepository, BlockedPlayerRepository>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddTransient<AccountService>();
        services.AddTransient<PlayerProfileService>();
        services.AddTransient<RegisteredPlayerSessions>();
        services.AddTransient<PlayerCredentialsVerifier>();
        services.AddTransient<SessionService>();
        services.AddTransient<AuthenticationService>();
        services.AddSingleton<ITokenGenerator, TokenGenerator>();
        services.AddSingleton<IGuestSessionRegistry, GuestSessionRegistry>();
        services.AddScoped<SessionIdentityResolverDependencies>();
        services.AddScoped<ISessionIdentityResolver, SessionIdentityResolver>();
        services.AddSingleton<IFriendshipNotifier, FriendshipNotifier>();
        services.AddTransient(provider => new FriendshipQueries(provider.GetRequiredService<IPlayerRepository>(),
            provider.GetRequiredService<IFriendshipRepository>(),
            (provider.GetRequiredService<IBlockedPlayerRepository>(), provider.GetRequiredService<IFriendshipNotifier>(
                ))));
        services.AddTransient<FriendshipCommands>();
        services.AddTransient<FriendshipService>();
        services.AddTransient<BlockedPlayerService>();
        services.AddSingleton<FriendshipNotificationService>();
        services.AddTransient<LobbyInvitationFriendLookup>();
        services.AddTransient<LobbyInvitationOperations>();
        services.AddTransient<LobbyInvitationService>();
        services.AddMatchLifecycleServices();
        services.AddSingleton<Func<Guid, bool>>(provider =>
            provider.GetRequiredService<InMemoryMatchSessionStarter>().HasResultExpired);
        services.AddSingleton<LobbyMatchActivation>();
        services.AddSingleton<LobbyGameOperations>();
        services.AddSingleton<LobbyLifecycle>();
        services.AddSingleton<LobbyService>();
        services.AddSingleton<ILobbyDirectory>(provider => provider.GetRequiredService<LobbyService>());
        services.AddSingleton<ChatLanguageFilter>();
        services.AddScoped<ChatServiceDependencies>();
        services.AddTransient<ChatService>();
        services.AddScoped<IMatchStatisticsRepository, MatchStatisticsRepository>();
        services.AddScoped<CompletedMatchRecorder>();
        services.AddTransient<StatisticsService>();
    }

    public string SeedRegisteredSession(DateTime expiration, bool revoked)
    {
        return SeedRegisteredPlayer(expiration, revoked).Token;
    }

    internal AuthenticatedSession RegisterPlayer()
    {
        return SeedRegisteredPlayer(DateTime.UtcNow.AddHours(1), false);
    }

    private AuthenticatedSession SeedRegisteredPlayer(DateTime expiration, bool revoked)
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

        return new AuthenticatedSession
        {
            PlayerId = playerId, Username = player.Username, Token = token, ExpiresAt = expiration
        };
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

    internal Task StopAsync()
    {
        return _host.StopAsync();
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

    private sealed class Capture : Microsoft.Extensions.Logging.ILogger
    {
        private readonly ConcurrentQueue<(int Id, string Message)> _messages;

        public Capture(ConcurrentQueue<(int Id, string Message)> messages)
        {
            _messages = messages;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel >= LogLevel.Debug;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Warning)
            {
                _messages.Enqueue((eventId.Id, formatter(state, exception)));
            }
        }
    }
}
