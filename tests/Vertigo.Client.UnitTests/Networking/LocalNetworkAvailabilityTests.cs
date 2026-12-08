using System.Net.NetworkInformation;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.UnitTests.Networking;

public sealed class LocalNetworkAvailabilityTests
{
    [Theory]
    [InlineData("192.168.1.10")]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    public void IsLocalNetworkUnavailable_ObservedInterfaceState_ConfirmsTryCreate(
        string host)
    {
        Assert.True(ServerDestination.TryCreate(host, 8081, out ServerDestination? destination));
    }

    [Theory]
    [InlineData("192.168.1.10", false, true)]
    [InlineData("192.168.1.10", true, false)]
    [InlineData("localhost", false, false)]
    [InlineData("127.0.0.1", false, false)]
    [InlineData("::1", false, false)]
    public void IsLocalNetworkUnavailable_ObservedInterfaceState_MatchesResult(
        string host, bool available, bool unavailable)
    {
        _ = ServerDestination.TryCreate(host, 8081, out ServerDestination? destination);

        bool result = ActiveServerConnection.IsLocalNetworkUnavailable(destination, () => available);

        Assert.Equal(unavailable, result);
    }

    [Fact]
    public void IsLocalNetworkUnavailable_ObservationFails_ConfirmsTryCreate()
    {
        Assert.True(ServerDestination.TryCreate("192.168.1.10", 8081, out ServerDestination? destination));
    }

    [Fact]
    public void IsLocalNetworkUnavailable_ObservationFails_RejectsUnavailable()
    {
        _ = ServerDestination.TryCreate("192.168.1.10", 8081, out ServerDestination? destination);

        bool unavailable = ActiveServerConnection.IsLocalNetworkUnavailable(
            destination, () => throw new NetworkInformationException());

        Assert.False(unavailable);
    }
}
