using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Server.CrossCutting.Configuration;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Repositories.Implementations;
using Vertigo.Server.DataAccess.Repositories.Interfaces;

namespace Vertigo.Server.DataAccess;

public static class DependencyInjection
{
    private const string ConnectionStringKey = "ConnectionStrings:VertigoDb";

    public static IServiceCollection AddVertigoDataAccess(
        this IServiceCollection services, IConfiguration configuration,
        Func<IServiceProvider, IInterceptor>? connectionGuard = null)
    {
        string? connectionString = configuration[ConnectionStringKey];
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw StartupConfigurationError.Create($"Missing configuration key '{ConnectionStringKey}'.");
        }

        ValidateConnectionString(connectionString);
        services.AddDbContext<VertigoDatabaseContext>((provider, options) =>
        {
            options.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "dbo"));
            if (connectionGuard is not null)
            {
                options.AddInterceptors(connectionGuard(provider));
            }
        });
        services.AddScoped<IPlayerRepository, PlayerRepository>();
        services.AddScoped<IFriendshipRepository, FriendshipRepository>();
        services.AddScoped<IBlockedPlayerRepository, BlockedPlayerRepository>();
        services.AddScoped<ISessionTokenRepository, SessionTokenRepository>();
        services.AddScoped<IMatchStatisticsRepository, MatchStatisticsRepository>();

        return services;
    }
    private static void ValidateConnectionString(string value)
    {
        try
        {
            _ = new SqlConnectionStringBuilder(value);
        }
        catch (ArgumentException)
        {
            throw StartupConfigurationError.Create("ConnectionStrings:VertigoDb has an invalid SQL format.");
        }
    }
}
