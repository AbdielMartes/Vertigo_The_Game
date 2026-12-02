using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Server.CrossCutting.Configuration;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Repositories.Implementations;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.DataAccess.Repositories.Statistics;

namespace Vertigo.Server.DataAccess;

public static class DependencyInjection
{
    private const string ConnectionStringKey = "ConnectionStrings:VertigoDb";

    public static IServiceCollection AddVertigoDataAccess(
        this IServiceCollection services, IConfiguration configuration)
    {
        string? connectionString = configuration[ConnectionStringKey];
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw StartupConfigurationError.Create($"Missing configuration key '{ConnectionStringKey}'.");
        }

        services.AddDbContext<VertigoDatabaseContext>(options => options.UseSqlServer(connectionString,
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "dbo")));
        services.AddScoped<IPlayerRepository, PlayerRepository>();
        services.AddScoped<IFriendshipRepository, FriendshipRepository>();
        services.AddScoped<IBlockedPlayerRepository, BlockedPlayerRepository>();
        services.AddScoped<ISessionTokenRepository, SessionTokenRepository>();
        services.AddScoped<MatchStatisticsRepository>();

        return services;
    }
}
