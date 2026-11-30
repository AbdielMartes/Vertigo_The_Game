using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using CoreWCF.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Vertigo.Contracts.Internal;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.CrossCutting.Security.Implementations;
using Vertigo.Server.CrossCutting.Security.Interfaces;
using Vertigo.Server.DataAccess;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.Game.Matches.DependencyInjection;
using Vertigo.Server.Host.Email.Configuration;
using Vertigo.Server.Host.Email.Diagnostics;
using Vertigo.Server.Host.Logging;
using Vertigo.Server.Host.Matches;
using Vertigo.Server.Host.Storage;
using Vertigo.Server.Host.Transport;
using Vertigo.Server.Matchmaking.Chat.Services;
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

if (args.FirstOrDefault() == EmailProbe.Command)
{
    Environment.ExitCode = EmailProbe.Run(args);
}
else
{
    await RunHostAsync(args);
}

static async Task RunHostAsync(string[] args)
{
    const int StartupFailure = 1;
    const string UpgradeOnlyKey = "DatabaseSchema:UpgradeOnly";
    Serilog.Core.Logger? logger = null;
    string startupStage = "loading host configuration";
    try
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.Logging.ClearProviders();
        logger = ServerLoggingConfiguration.CreateLogger(builder.Configuration, builder.Environment);
        builder.Services.AddSerilog(logger, dispose: false);

        bool upgradeOnly = builder.Configuration.GetValue<bool>(UpgradeOnlyKey);
        startupStage = "validating NetTCP configuration";
        using X509Certificate2? certificate = LoadNetworkCertificate(builder.Configuration, logger, upgradeOnly);
        bool networkReady = upgradeOnly || (certificate is not null && TryConfigureListener(builder, logger));
        if (networkReady && TryRegisterPersistence(builder, logger))
        {
            startupStage = "initializing server dependencies";
            await using WebApplication app = BuildApplication(builder);
            if (upgradeOnly)
            {
                startupStage = "upgrading the database schema";
                UpgradeDatabaseSchema(app.Services);
            }
            else
            {
                startupStage = "opening recovery storage (MatchRecovery:Directory)";
                app.Services.GetRequiredService<RecoveryDirectory>();
                startupStage = "registering CoreWCF endpoints";
                ILogger<ServiceDispatchErrors> dispatchLogger = app.Services
                    .GetRequiredService<ILogger<ServiceDispatchErrors>>();
                ((IApplicationBuilder)app).UseServiceModel(
                    services => ServerNetTcpTransport.ConfigureServices(services, dispatchLogger, certificate!));
                startupStage = "running the NetTCP host";
                await app.StartAsync();
                await app.WaitForShutdownAsync();
            }
        }
        else
        {
            Environment.ExitCode = StartupFailure;
        }
    }
    catch (Exception ex) when (ex is AddressInUseException or IOException { InnerException: AddressInUseException })
    {
        ReportFailure(logger, "The NetTCP port is already in use. Check Network:Port." + GetStartupErrorCode(ex));
        Environment.ExitCode = StartupFailure;
    }
    catch (Exception ex)
    {
        string message = $"Server failed while {startupStage} ({ex.GetType().Name}).";
        ReportFailure(logger, message + GetStartupErrorCode(ex));
        Environment.ExitCode = StartupFailure;
    }
    finally
    {
        try
        {
            logger?.Dispose();
        }
        catch (Exception)
        {
            Console.Error.WriteLine("Logging shutdown failed; some events may be missing.");
        }
    }
}

static WebApplication BuildApplication(WebApplicationBuilder builder)
{
    builder.Services.AddEmailServices(builder.Configuration, builder.Environment);
    RegisterServices(builder);
    builder.Host.UseDefaultServiceProvider(options =>
    {
        options.ValidateOnBuild = true;
        options.ValidateScopes = true;
    });
    return builder.Build();
}

static void UpgradeDatabaseSchema(IServiceProvider services)
{
    using IServiceScope scope = services.CreateScope();
    VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
    database.UpgradeExistingSchema();
    Console.WriteLine("Vértigo database schema is up to date.");
}

static bool TryRegisterPersistence(WebApplicationBuilder builder, Serilog.ILogger logger)
{
    bool registered = false;
    try
    {
        builder.Services.AddVertigoDataAccess(builder.Configuration);
        registered = true;
    }
    catch (InvalidOperationException ex)
    {
        ReportFailure(logger, ex.Message);
    }

    return registered;
}

static X509Certificate2? LoadNetworkCertificate(IConfiguration configuration, Serilog.ILogger logger, bool upgradeOnly)
{
    X509Certificate2? certificate = null;
    if (!upgradeOnly)
    {
        try
        {
            certificate = ServerCertificateLoader.Load(configuration);
            ReportUpcomingExpiration(logger, certificate);
        }
        catch (InvalidOperationException ex)
        {
            ReportFailure(logger, ex.Message);
        }
    }

    return certificate;
}

static void ReportUpcomingExpiration(Serilog.ILogger logger, X509Certificate2 certificate)
{
    const int CertificateWarningDays = 30;
    DateTime expiresUtc = certificate.NotAfter.ToUniversalTime();
    DateTime warningThreshold = DateTime.UtcNow.AddDays(CertificateWarningDays);
    if (expiresUtc <= warningThreshold)
    {
        EventId eventId = new(2502, "ServerCertificateExpiring");
        logger.Warning("{@EventId} NetTCP certificate expires at {CertificateExpiresUtc}.", eventId, expiresUtc);
    }
}

static bool TryConfigureListener(WebApplicationBuilder builder, Serilog.ILogger logger)
{
    bool configured = false;
    try
    {
        ServerNetworkSettings network = ServerNetworkSettings.Read(builder.Configuration);
        ServerNetTcpTransport.ConfigureListener(builder.WebHost, network);
        builder.Services.AddServiceModelServices();
        configured = true;
    }
    catch (InvalidOperationException ex)
    {
        ReportFailure(logger, ex.Message);
    }

    return configured;
}

static void ReportFailure(Serilog.ILogger? logger, string message)
{
    if (logger is null)
    {
        Console.Error.WriteLine(message);
    }
    else
    {
        EventId eventId = new(LoggingSettings.StartupFailedEventId, "ServerStartupFailed");
        logger.Fatal("{@EventId} {StartupFailure}", eventId, message);
    }
}

static string GetStartupErrorCode(Exception exception)
{
    return exception.GetBaseException() switch
    {
        SocketException socket => $" Socket error: {socket.SocketErrorCode}.",
        SqlException database => $" SQL error: {database.Number}.",
        _ => string.Empty
    };
}

static void RegisterServices(WebApplicationBuilder builder)
{
    builder.Services.AddSingleton(_ => new RecoveryDirectory(
        ServerDataPaths.Resolve(builder.Configuration["MatchRecovery:Directory"], "Recovery")));
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
    builder.Services.AddSingleton<ITokenGenerator, TokenGenerator>();

    builder.Services.AddSingleton<IGuestSessionRegistry, GuestSessionRegistry>();
    builder.Services.AddScoped<SessionIdentityResolverDependencies>();
    builder.Services.AddScoped<ISessionIdentityResolver, SessionIdentityResolver>();
    builder.Services.AddTransient<AccountPasswordStore>();
    builder.Services.AddTransient<AccountPasswordService>();
    builder.Services.AddTransient<PlayerCredentialsVerifier>();
    builder.Services.AddTransient<RegisteredPlayerSessions>();
    builder.Services.AddTransient<SessionService>();
    builder.Services.AddTransient<AuthenticationService>();
    builder.Services.AddTransient<AccountService>();
    builder.Services.AddTransient<BlockedPlayerService>();
    builder.Services.AddSingleton<IFriendshipNotifier, FriendshipNotifier>();
    builder.Services.AddTransient<FriendshipQueries>();
    builder.Services.AddTransient<FriendshipCommands>();
    builder.Services.AddTransient<FriendshipService>();
    builder.Services.AddSingleton<FriendshipNotificationService>();
    builder.Services.AddMatchLifecycleServices();
    builder.Services.AddSingleton<LobbyMatchActivation>();
    builder.Services.AddSingleton<LobbyGameOperations>();
    builder.Services.AddSingleton<LobbyLifecycle>();
    builder.Services.AddSingleton<LobbyService>();
    builder.Services.AddHostedService<MatchTurnClockWorker>();
    builder.Services.AddScoped<CompletedMatchRecorder>();
    builder.Services.AddTransient<StatisticsService>();
    builder.Services.AddHostedService<MatchStatisticsWorker>();
    builder.Services.AddSingleton<ILobbyDirectory>(services => services.GetRequiredService<LobbyService>());
    builder.Services.AddTransient<LobbyInvitationFriendLookup>();
    builder.Services.AddTransient<LobbyInvitationOperations>();
    builder.Services.AddTransient<LobbyInvitationService>();
    IEnumerable<string> blockedChatTerms = builder.Configuration.GetSection("ChatModeration:BlockedTerms")
        .GetChildren().Select(entry => entry.Value).OfType<string>();
    builder.Services.AddSingleton(new ChatLanguageFilter(blockedChatTerms));
    builder.Services.AddScoped<ChatServiceDependencies>();
    builder.Services.AddTransient<ChatService>();
}
