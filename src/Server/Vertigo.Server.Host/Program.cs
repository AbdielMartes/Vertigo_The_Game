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
using Vertigo.Server.CrossCutting.Configuration;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.CrossCutting.Security.Implementations;
using Vertigo.Server.CrossCutting.Security.Interfaces;
using Vertigo.Server.DataAccess;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.DataAccess.Sql;
using Vertigo.Server.Game.Matches.DependencyInjection;
using Vertigo.Server.Game.Matches.Implementations;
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

switch (args.FirstOrDefault())
{
    case EmailProbe.Command:
        Environment.ExitCode = EmailProbe.Run(args);
        break;
    case "prepare-database":
        Environment.ExitCode = PrepareDatabase(args);
        break;
    default:
        await RunHostAsync(args);
        break;
}

static int PrepareDatabase(string[] args)
{
    const int Failure = 1;
    int result = Failure;
    try
    {
        if (args.Length != 1)
        {
            throw StartupConfigurationError.Create(
                "Usage: prepare-database. Supply configuration through the environment.");
        }

        IConfiguration configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();
        DatabaseSchemaManager.Prepare(configuration);
        Console.WriteLine("Vértigo database schema and runtime identity are ready.");
        result = 0;
    }
    catch (Exception ex)
    {
        string fallback = $"Database preparation failed ({ex.GetType().Name}).";
        Console.Error.WriteLine(DescribeStartupError(ex, fallback) + GetStartupErrorCode(ex));
    }

    return result;
}

static async Task RunHostAsync(string[] args)
{
    const int StartupFailure = 1;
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

        if (builder.Configuration.GetValue<bool>("DatabaseSchema:UpgradeOnly"))
        {
            throw StartupConfigurationError.Create("DatabaseSchema:UpgradeOnly has been replaced by prepare-database.");
        }

        startupStage = "validating NetTCP configuration";
        using X509Certificate2? certificate = LoadNetworkCertificate(builder.Configuration, logger);
        if (certificate is not null && TryConfigureListener(builder, logger) && TryRegisterPersistence(builder, logger))
        {
            startupStage = "initializing server dependencies";
            await using WebApplication app = BuildApplication(builder);
            startupStage = "opening recovery storage (MatchRecovery:Directory)";
            app.Services.GetRequiredService<RecoveryDirectory>();
            startupStage = "registering CoreWCF endpoints";
            ILogger<ServiceDispatchErrors> dispatchLogger = app.Services
                .GetRequiredService<ILogger<ServiceDispatchErrors>>();
            ((IApplicationBuilder)app).UseServiceModel(
                services => ServerNetTcpTransport.ConfigureServices(services, dispatchLogger, certificate));
            startupStage = "running the NetTCP host";
            await app.StartAsync();
            LogTransportLifecycle(logger, new EventId(2511, "TransportStarted"), "Started");
            await app.WaitForShutdownAsync();
            LogTransportLifecycle(logger, new EventId(2512, "TransportStopped"), "Stopped");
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
        string message = $"Server failed while {startupStage} ({ex.GetBaseException().GetType().Name}).";
        ReportFailure(logger, DescribeStartupError(ex, message) + GetStartupErrorCode(ex));
        Environment.ExitCode = StartupFailure;
    }
    finally
    {
        try
        {
            if (logger is not null)
            {
                await logger.DisposeAsync();
            }
        }
        catch (Exception)
        {
            await Console.Error.WriteLineAsync("Logging shutdown failed; some events may be missing.");
        }
    }
}

static void LogTransportLifecycle(Serilog.ILogger logger, EventId eventId, string state)
{
    logger.ForContext("SourceContext", "Vertigo.Server.Host").Information(
        "{@EventId} Transport {TransportState}. Process {ProcessId}.", eventId, state, Environment.ProcessId);
}

static WebApplication BuildApplication(WebApplicationBuilder builder)
{
    builder.Services.AddEmailServices(builder.Configuration, builder.Environment);
    if (!builder.Configuration.GetSection(EmailVerificationRegistration.SectionName).Exists())
    {
        throw StartupConfigurationError.Create("Verified account access requires Email:Verification and Email:Smtp.");
    }

    builder.Services.AddEmailVerification(builder.Configuration);
    RegisterServices(builder);
    builder.Host.UseDefaultServiceProvider(options =>
    {
        options.ValidateOnBuild = true;
        options.ValidateScopes = true;
    });
    return builder.Build();
}

static bool TryRegisterPersistence(WebApplicationBuilder builder, Serilog.ILogger logger)
{
    bool registered = false;
    try
    {
        builder.Services.AddSingleton<DatabaseAvailability>();
        builder.Services.AddSingleton<IDatabaseAvailability>(services =>
            services.GetRequiredService<DatabaseAvailability>());
        builder.Services.AddHostedService(services => services.GetRequiredService<DatabaseAvailability>());
        builder.Services.AddSingleton<DatabaseAvailability.ConnectionGuard>();
        builder.Services.AddVertigoDataAccess(builder.Configuration, services =>
            services.GetRequiredService<DatabaseAvailability.ConnectionGuard>());
        registered = true;
    }
    catch (InvalidOperationException ex)
    {
        ReportFailure(logger, StartupConfigurationError.Describe(ex, "Unable to register database persistence.")
            + GetStartupErrorCode(ex));
    }

    return registered;
}

static X509Certificate2? LoadNetworkCertificate(IConfiguration configuration, Serilog.ILogger logger)
{
    X509Certificate2? certificate = null;
    try
    {
        certificate = ServerCertificateLoader.Load(configuration);
        ReportUpcomingExpiration(logger, certificate);
    }
    catch (InvalidOperationException ex)
    {
        ReportFailure(logger, StartupConfigurationError.Describe(ex, "Unable to load the NetTCP certificate.")
            + GetStartupErrorCode(ex));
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
        ReportFailure(logger, StartupConfigurationError.Describe(ex, "Unable to configure the NetTCP listener.")
            + GetStartupErrorCode(ex));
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
        logger.ForContext("SourceContext", "Vertigo.Server.Host")
            .ForContext("EventId", eventId, destructureObjects: true)
            .Fatal("{StartupFailure}", message);
    }
}

static string DescribeStartupError(Exception exception, string fallback)
{
    string message = fallback;
    if (exception is InvalidOperationException controlled)
    {
        message = StartupConfigurationError.Describe(controlled, fallback);
    }

    return message;
}

static string GetStartupErrorCode(Exception exception)
{
    return exception.GetBaseException() switch
    {
        SocketException socket => $" Socket error: {socket.SocketErrorCode}.",
        SqlException database => $" SQL {database.Number} ({ServiceDispatchErrors.GetSqlCategory(database, null)}).",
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
    builder.Services.AddTransient<PlayerCredentialsVerifier>();
    builder.Services.AddTransient<RegisteredPlayerSessions>();
    builder.Services.AddTransient<SessionService>();
    builder.Services.AddTransient<AuthenticationService>();
    builder.Services.AddTransient<AccountService>();
    builder.Services.AddTransient<PlayerProfileService>();
    builder.Services.AddTransient<BlockedPlayerService>();
    builder.Services.AddSingleton<IFriendshipNotifier, FriendshipNotifier>();
    builder.Services.AddTransient(provider => new FriendshipQueries(provider.GetRequiredService<IPlayerRepository>(),
        provider.GetRequiredService<IFriendshipRepository>(),
        (provider.GetRequiredService<IBlockedPlayerRepository>(), provider.GetRequiredService<IFriendshipNotifier>())));
    builder.Services.AddTransient<FriendshipCommands>();
    builder.Services.AddTransient<FriendshipService>();
    builder.Services.AddSingleton<FriendshipNotificationService>();
    builder.Services.AddMatchLifecycleServices();
    builder.Services.AddSingleton<Func<Guid, bool>>(services =>
        services.GetRequiredService<InMemoryMatchSessionStarter>().HasResultExpired);
    builder.Services.AddSingleton<LobbyMatchActivation>();
    builder.Services.AddSingleton<LobbyGameOperations>();
    builder.Services.AddSingleton<LobbyLifecycle>();
    builder.Services.AddSingleton<LobbyService>();
    builder.Services.AddHostedService<MatchTurnClockWorker>();
    builder.Services.AddScoped<CompletedMatchRecorder>();
    builder.Services.AddTransient<StatisticsService>();
    builder.Services.AddSingleton<MatchStatisticsDiagnostics>();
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
