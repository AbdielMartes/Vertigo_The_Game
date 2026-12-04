using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.DataAccess.Access;

namespace Vertigo.Server.Host.Email.Configuration;

internal sealed class EmailVerificationCleanupWorker(IServiceScopeFactory scopes, TimeProvider clock,
    ILogger<EmailVerificationCleanupWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(Interval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            Purge();
        }
    }

    private void Purge()
    {
        try
        {
            using IServiceScope scope = scopes.CreateScope();
            scope.ServiceProvider.GetRequiredService<EmailVerificationRepository>().PurgeExpired();
            scope.ServiceProvider.GetRequiredService<VerifiedAccessRepository>().PurgeExpired();
        }
        catch (Exception ex) when (ex is DbException or DbUpdateException or TimeoutException)
        {
            logger.LogWarning("Email verification cleanup failed ({ErrorType}).", ex.GetType().Name);
        }
    }
}
