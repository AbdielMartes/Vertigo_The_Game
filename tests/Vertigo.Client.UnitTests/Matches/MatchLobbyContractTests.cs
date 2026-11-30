using System.Reflection;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Xunit;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchLobbyContractTests
{
    [Fact]
    public void GetCurrentLobby_ServiceAndClient_DeclareMatchingResult()
    {
        MethodInfo? serviceMethod = typeof(ILobbyService).GetMethod(nameof(ILobbyService.GetCurrentLobby));
        MethodInfo? clientMethod = typeof(ILobbyClient).GetMethod(nameof(ILobbyClient.GetCurrentLobby));

        Assert.NotNull(serviceMethod);
        Assert.NotNull(clientMethod);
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
