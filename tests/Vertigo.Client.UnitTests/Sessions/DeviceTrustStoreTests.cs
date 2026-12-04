using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Vertigo.Client.Networking.Sessions.Trust;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.UnitTests.Sessions;

public sealed class DeviceTrustStoreTests
{
    [Fact]
    public void Read_MultipleAccountsAndDestinations_IsolatesDeviceCredential()
    {
        Vault vault = new();
        DeviceTrustStore store = new(vault);
        ServerDestination first = Destination(8081);
        ServerDestination other = Destination(8082);
        string credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        Assert.True(store.IsAvailable);
        Assert.True(store.Save(first, "Builder", credential));
        Assert.True(credential == store.Read(first, "builder"));
        Assert.Null(store.Read(other, "Builder"));
        Assert.Null(store.Read(first, "Visitor"));
        Assert.Null(store.Read(first, "Builder"));

        Assert.True(store.Save(first, "Builder", credential));
        store.Forget(first);
        Assert.Empty(vault.Values);
    }

    [Fact]
    public void Save_StorageUnavailable_FailsWithoutPersistingCredential()
    {
        DeviceTrustStore noVault = new(null);
        DeviceTrustStore deniedVault = new(new Vault { IsAccessDenied = true });
        Assert.False(noVault.IsAvailable);
        Assert.False(deniedVault.IsAvailable);
        ServerDestination server = Destination(8081);
        string credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        Assert.Null(deniedVault.Read(server, "Builder"));
        Assert.False(deniedVault.Save(server, "Builder", credential));
        deniedVault.Forget(server);
    }

    private static ServerDestination Destination(int port)
    {
        Assert.True(ServerDestination.TryCreate("localhost", port, out ServerDestination? value));
        return Assert.IsType<ServerDestination>(value);
    }

    private sealed class Vault : IDeviceVault
    {
        internal Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);
        internal bool IsAccessDenied { get; init; }

        public bool IsAvailable()
        {
            return !IsAccessDenied;
        }

        public string? Read(string key)
        {
            CheckAccess();
            return Values.GetValueOrDefault(key);
        }

        public bool Save(string key, string value)
        {
            CheckAccess();
            Values[key] = value;
            return true;
        }

        public bool Remove(string key)
        {
            CheckAccess();
            return Values.Remove(key);
        }

        private void CheckAccess()
        {
            if (IsAccessDenied)
            {
                throw new ExternalException("Controlled vault failure.");
            }
        }
    }
}
