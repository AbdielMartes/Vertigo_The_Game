using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.UnitTests.Networking;

public sealed class ServerDestinationTests
{
    private const int Port = 8081;

    public static TheoryData<string, string> ValidHosts => new()
    {
        { "192.168.0.10", "192.168.0.10" },
        { "::1", "::1" },
        { "[2001:db8::123]", "2001:db8::123" },
        { "VERTIGO.LAN", "vertigo.lan" },
        { "josé.example", "xn--jos-dma.example" }
    };

    public static TheoryData<string> ValidInputs
    {
        get
        {
            var inputs = new TheoryData<string>();
            foreach (object[] row in ValidHosts)
            {
                inputs.Add((string)row[0]);
            }

            return inputs;
        }
    }

    public static TheoryData<string> InvalidHosts => new()
    {
        "", "224.0.0.1", "ff02::1", "255.255.255.255", "::", "0.0.0.0", "999.1.2.3", "127.1", "1.2.3.004",
        "net.tcp://host", "host/path", "host?key=value", "host#fragment", "player@host", "host\n",
        "x-.lan", "host..lan"
    };

    [Theory]
    [MemberData(nameof(ValidHosts))]
    public void TryCreate_ValidAddress_NormalizesHost(string input, string expected)
    {
        ServerDestination.TryCreate(input, Port, out ServerDestination? address);

        Assert.Equal(expected, address?.Host);
    }

    [Theory]
    [MemberData(nameof(ValidInputs))]
    public void TryCreate_ValidAddress_RetainsRequestedPort(string input)
    {
        ServerDestination.TryCreate(input, Port, out ServerDestination? address);

        Assert.Equal(Port, address?.Port);
    }

    [Theory]
    [MemberData(nameof(ValidInputs))]
    public void TryCreate_ValidAddress_ReturnsTrue(string input)
    {
        bool accepted = ServerDestination.TryCreate(input, Port, out _);

        Assert.True(accepted);
    }

    [Theory]
    [MemberData(nameof(InvalidHosts))]
    public void TryCreate_InvalidHost_ReturnsFalse(string input)
    {
        bool accepted = ServerDestination.TryCreate(input, Port, out _);

        Assert.False(accepted);
    }

    [Theory]
    [MemberData(nameof(InvalidHosts))]
    public void TryCreate_InvalidHost_LeavesDestinationUnset(string input)
    {
        ServerDestination.TryCreate(input, Port, out ServerDestination? destination);

        Assert.Null(destination);
    }

    [Fact]
    public void TryCreate_HostExceedsMaximum_RejectsInput()
    {
        bool accepted = ServerDestination.TryCreate(new string('a', 254), Port, out _);

        Assert.False(accepted);
    }
}
