using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Faults;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.Matchmaking.Tests.Persistence;

namespace Vertigo.Server.Matchmaking.Tests.Email.Integration;

public sealed partial class MailpitEmailTests
{
    [SqlServerFact]
    public async Task BeginRegistration_MatrixLiteral_RejectedBeforeDatabaseCommands()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        RegistrationCommandCount commands = new();
        await using LobbyHarness server = await LobbyHarness.StartVerifiedAccessAsync(
            (database.RuntimeConnection, false,
            services => services.AddDbContext<VertigoDatabaseContext>(options => options.AddInterceptors(commands))),
            (TimeProvider.System, null, null), CreateSender());
        AccountClient accounts = new(new ServiceCaller(server.Transport));
        var registration = NewRegistration();
        registration.Username = "x' OR '1'='1";
        using IServiceScope scope = server.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        _ = await store.Players.CountAsync();
        int before = commands.Count;
        if (before == 0)
        {
            throw new InvalidOperationException("The command recorder did not observe the control query.");
        }

        var response = accounts.BeginRegistration(registration);
        if (response.ErrorCode != ServiceErrorCodes.InvalidRegistrationData)
        {
            throw new InvalidOperationException("The literal did not reach the expected registration rejection.");
        }

        Assert.Equal(before, commands.Count);
    }

    private sealed class RegistrationCommandCount : DbCommandInterceptor
    {
        private int _count;
        internal int Count => Volatile.Read(ref _count);

        public override DbCommand CommandInitialized(CommandEndEventData eventData, DbCommand result)
        {
            Interlocked.Increment(ref _count);
            return result;
        }
    }
}
