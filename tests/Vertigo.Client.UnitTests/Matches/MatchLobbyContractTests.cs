using System.Reflection;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchLobbyContractTests
{
    [Fact]
    public void GetCurrentLobby_ServiceContract_DeclaresOperation()
    {
        MethodInfo? serviceMethod = typeof(ILobbyService).GetMethod(nameof(ILobbyService.GetCurrentLobby));

        Assert.NotNull(serviceMethod);
    }

    [Fact]
    public void GetCurrentLobby_ClientContract_DeclaresOperation()
    {
        MethodInfo? clientMethod = typeof(ILobbyClient).GetMethod(nameof(ILobbyClient.GetCurrentLobby));

        Assert.NotNull(clientMethod);
    }

    [Fact]
    public void GetCurrentLobby_ServiceAndClient_ReturnMatchingTypes()
    {
        MethodInfo serviceMethod = typeof(ILobbyService).GetMethod(nameof(ILobbyService.GetCurrentLobby))
            ?? throw new MissingMethodException(nameof(ILobbyService.GetCurrentLobby));
        MethodInfo clientMethod = typeof(ILobbyClient).GetMethod(nameof(ILobbyClient.GetCurrentLobby))
            ?? throw new MissingMethodException(nameof(ILobbyClient.GetCurrentLobby));

        Assert.Equal(serviceMethod.ReturnType, clientMethod.ReturnType);
    }

    [Fact]
    public void GetMatchUpdate_Contract_HasOneGroupedRequest()
    {
        MethodInfo? method = typeof(ILobbyService).GetMethod(nameof(ILobbyService.GetMatchUpdate));

        Assert.NotNull(method);
        Assert.Equal(typeof(MatchSyncRequest), Assert.Single(method.GetParameters()).ParameterType);
    }
}
