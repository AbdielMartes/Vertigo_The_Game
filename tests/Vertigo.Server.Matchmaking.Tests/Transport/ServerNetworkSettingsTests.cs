using System.Net;
using Microsoft.Extensions.Configuration;
using Vertigo.Server.Host.Transport;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class ServerNetworkSettingsTests
{
    [Fact]
    public void Read_WithoutOverrides_MatchesListenAddressLoopback()
    {
        ServerNetworkSettings settings = ServerNetworkSettings.Read(new ConfigurationBuilder().Build());
        Assert.Equal(IPAddress.Loopback, settings.ListenAddress);
    }

    [Fact]
    public void Read_WithoutOverrides_MatchesPort()
    {
        ServerNetworkSettings settings = ServerNetworkSettings.Read(new ConfigurationBuilder().Build());
        Assert.Equal(8081, settings.Port);
    }

    [Theory]
    [InlineData("127.0.0.2", "127.0.0.2")]
    [InlineData("0.0.0.0", "0.0.0.0")]
    [InlineData("::", "::")]
    [InlineData("192.168.1.10", "192.168.1.10")]
    [InlineData("::ffff:192.168.1.10", "192.168.1.10")]
    [InlineData("::1", "::1")]
    [InlineData("::ffff:127.0.0.1", "127.0.0.1")]
    public void Read_WithValidOverrides_MatchesListenAddress(string configuredAddress, string expectedAddress)
    {
        IConfiguration configuration = BuildConfiguration(configuredAddress, "18081");
        ServerNetworkSettings settings = ServerNetworkSettings.Read(configuration);

        Assert.Equal(IPAddress.Parse(expectedAddress), settings.ListenAddress);
    }

    [Theory]
    [InlineData("127.0.0.2", "127.0.0.2")]
    [InlineData("0.0.0.0", "0.0.0.0")]
    [InlineData("::", "::")]
    [InlineData("192.168.1.10", "192.168.1.10")]
    [InlineData("::ffff:192.168.1.10", "192.168.1.10")]
    [InlineData("::1", "::1")]
    [InlineData("::ffff:127.0.0.1", "127.0.0.1")]
    public void Read_WithValidOverrides_MatchesPort(string configuredAddress, string expectedAddress)
    {
        IConfiguration configuration = BuildConfiguration(configuredAddress, "18081");
        ServerNetworkSettings settings = ServerNetworkSettings.Read(configuration);
        _ = IPAddress.Parse(expectedAddress);

        Assert.Equal(18081, settings.Port);
    }

    [Theory]
    [InlineData("localhost", "8081")]
    [InlineData("", "8081")]
    [InlineData("::1%2", "8081")]
    [InlineData("127.0.0.1", "")]
    [InlineData("127.0.0.1", "+8081")]
    [InlineData("127.0.0.1", "0")]
    [InlineData("127.0.0.1", "65536")]
    [InlineData("127.0.0.1", "bad")]
    public void Read_InvalidConfiguration_RejectsStartup(string address, string port)
    {
        IConfiguration configuration = BuildConfiguration(address, port);
        Assert.Throws<InvalidOperationException>(() => ServerNetworkSettings.Read(configuration));
    }

    private static IConfiguration BuildConfiguration(string address, string port)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Network:ListenAddress"] = address,
            ["Network:Port"] = port
        }).Build();
    }
}
