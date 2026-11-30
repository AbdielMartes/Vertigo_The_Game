using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.UnitTests.Networking;

public sealed class ServerDestinationTests
{
    [Theory]
    [InlineData("192.168.0.10", "192.168.0.10")]
    [InlineData("::1", "::1")]
    [InlineData("[2001:db8::123]", "2001:db8::123")]
    [InlineData("VERTIGO.LAN", "vertigo.lan")]
    [InlineData("josé.example", "xn--jos-dma.example")]
    public void TryCreate_ValidAddress_NormalizesHost(string input, string expected)
    {
        bool valid = ServerDestination.TryCreate(input, 8081, out ServerDestination? address);

        Assert.True(valid);
        Assert.Equal(expected, address?.Host);
        Assert.Equal(8081, address?.Port);
    }

    [Theory]
    [InlineData("")]
    [InlineData("224.0.0.1")]
    [InlineData("ff02::1")]
    [InlineData("255.255.255.255")]
    [InlineData("::")]
    [InlineData("0.0.0.0")]
    [InlineData("999.1.2.3")]
    [InlineData("127.1")]
    [InlineData("1.2.3.004")]
    [InlineData("net.tcp://host")]
    [InlineData("host/path")]
    [InlineData("host?key=value")]
    [InlineData("host#fragment")]
    [InlineData("player@host")]
    [InlineData("host\n")]
    [InlineData("x-.lan")]
    [InlineData("host..lan")]
    public void TryCreate_InvalidHost_DoesNotCreateDestination(string input)
    {
        Assert.False(ServerDestination.TryCreate(input, 8081, out ServerDestination? destination));
        Assert.Null(destination);
    }

    [Fact]
    public void TryCreate_HostExceedsMaximum_RejectsInput()
    {
        Assert.False(ServerDestination.TryCreate(new string('a', 254), 8081, out _));
    }
}
