using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed partial class ReplyLossNetTcpTests
{
    [Fact]
    public async Task UpdateProfile_NoSelectedEndpoint_DoesNotDispatchTheRequest()
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register);
        var player = host.RegisterPlayer();
        ActiveServerConnection connection = new(new PlayerSession(TimeProvider.System));
        AccountClient client = new(new ServiceCaller(connection));
        probe.Arm(nameof(IAccountService.UpdateProfile));

        var result = client.UpdateProfile(new ProfileUpdate { Username = player.Username }, player.Token);
        if (result.Failure != FailureKind.ConfigurationFailure || result.HasUnconfirmedOutcome)
        {
            throw new InvalidOperationException("The caller did not identify suppression before sending.");
        }

        Assert.Equal(0, probe.Traffic.Requests);
    }

    [Fact]
    public async Task UpdateProfile_InvalidSession_ReturnsBusinessRejectionWithoutDiscards()
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartConfiguredAsync(probe.Register);
        AccountClient client = new(new ServiceCaller(host.Transport));
        probe.Arm(nameof(IAccountService.UpdateProfile));

        var result = client.UpdateProfile(new ProfileUpdate { Username = "Builder" }, "fixture-session");
        if (probe.Traffic != (1, 0))
        {
            throw new InvalidOperationException("The rejected call did not receive its original reply.");
        }

        Assert.Equal(ServiceErrorCodes.Unauthorized, result.ErrorCode);
    }

    [Fact]
    public async Task UpdateProfile_ReplyDiscardedAfterSave_ReadsCommittedProfile()
    {
        ReplyLossProbe probe = new();
        await using LobbyHarness host = await LobbyHarness.StartWithCertificateAsync(TestCertificates.Valid,
            probe.Register);
        var player = host.RegisterPlayer();
        AccountClient client = new(new ServiceCaller(host.Transport));
        ProfileUpdate request = new() { Username = player.Username, CountryCode = "MX" };
        probe.Arm(nameof(IAccountService.UpdateProfile));

        var result = client.UpdateProfile(request, player.Token);
        probe.RequireUnconfirmed(result.HasUnconfirmedOutcome);
        using IServiceScope scope = host.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        string? country = await database.Players.Where(p => p.PlayerId == player.PlayerId)
            .Select(p => p.CountryCode).SingleAsync();

        Assert.Equal(request.CountryCode, country);
    }

}
