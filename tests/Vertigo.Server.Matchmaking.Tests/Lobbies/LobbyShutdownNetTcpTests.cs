using System.Reflection;
using CoreWCF;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vertigo.Server.Matchmaking.Lobbies;
using Vertigo.Server.Matchmaking.Lobbies.Services;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class LobbyShutdownNetTcpTests
{
    [Fact]
    public async Task Shutdown_ChannelClosesDuringStopping_DoesNotStartHostReconnect()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        string code = server.Channel.CreateLobby(true, 2, host.Token);
        LobbyState lobby = ReadLobby(server, code);
        IContextChannel callback = (IContextChannel)lobby.GetCallbacksExcept(Guid.Empty).Single();
        var lifetime = server.Services.GetRequiredService<IHostApplicationLifetime>();
        using CancellationTokenRegistration closeOnStopping = lifetime.ApplicationStopping.Register(callback.Abort);

        await server.StopAsync();

        Assert.Single(lobby.GetCallbacksExcept(Guid.Empty));
    }

    private static LobbyState ReadLobby(LobbyHarness server, string code)
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        LobbyService service = server.Services.GetRequiredService<LobbyService>();
        var lobbies = TestValue.Require(typeof(LobbyService).GetField("_lobbies", Flags)?.GetValue(service)
            as Dictionary<string, LobbyState>);
        return lobbies[code];
    }
}
