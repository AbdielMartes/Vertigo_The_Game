using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.Host.Email.Configuration;

internal sealed class EmailVerificationCleanupWorker : BackgroundService
{

    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _clock;
    private readonly ILogger<EmailVerificationCleanupWorker> _logger;

    public EmailVerificationCleanupWorker(IServiceScopeFactory scopes, TimeProvider clock,
    ILogger<EmailVerificationCleanupWorker> logger)
    {
        _scopes = scopes;
        _clock = clock;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(Interval, _clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            Purge();
        }
    }

    private void Purge()
    {
        try
        {
            using IServiceScope scope = _scopes.CreateScope();
            scope.ServiceProvider.GetRequiredService<EmailVerificationRepository>().PurgeExpired();
            scope.ServiceProvider.GetRequiredService<VerifiedAccessRepository>().PurgeExpired();
        }
        catch (Exception ex) when (ex is DbException or DbUpdateException or TimeoutException)
        {
            _logger.LogWarning("Email verification cleanup failed ({ErrorType}).", ex.GetType().Name);
        }
    }
}
