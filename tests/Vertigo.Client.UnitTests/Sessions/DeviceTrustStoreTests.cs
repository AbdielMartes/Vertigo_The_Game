using Vertigo.Testing;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Vertigo.Client.Networking.Sessions.Trust;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.UnitTests.Sessions;

public sealed class DeviceTrustStoreTests
{
    [Fact]
    public void Read_MultipleAccountsAndDestinations_ConfirmsIsAvailable()
    {
        Vault vault = new();
        DeviceTrustStore store = new(vault);
        _ = Destination(8081);
        _ = Destination(8082);
        _ = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        Assert.True(store.IsAvailable);
    }

    [Fact]
    public void Read_MultipleAccountsAndDestinations_ConfirmsSave()
    {
        Vault vault = new();
        DeviceTrustStore store = new(vault);
        ServerDestination first = Destination(8081);
        _ = Destination(8082);
        string credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        Assert.True(store.Save(first, "Builder", credential));
    }

    [Fact]
    public void Read_MultipleAccountsAndDestinations_ConfirmsRead()
    {
        Vault vault = new();
        DeviceTrustStore store = new(vault);
        ServerDestination first = Destination(8081);
        _ = Destination(8082);
        string credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _ = store.Save(first, "Builder", credential);

        Assert.True(credential == store.Read(first, "builder"));
    }

    [Fact]
    public void Read_MultipleAccountsAndDestinations_LeavesUnsetRead()
    {
        Vault vault = new();
        DeviceTrustStore store = new(vault);
        ServerDestination first = Destination(8081);
        ServerDestination other = Destination(8082);
        string credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _ = store.Save(first, "Builder", credential);
        _ = credential == store.Read(first, "builder");

        Assert.Null(store.Read(other, "Builder"));
    }

    [Fact]
    public void Read_MultipleAccountsAndDestinations_LeavesUnsetStoreRead()
    {
        Vault vault = new();
        DeviceTrustStore store = new(vault);
        ServerDestination first = Destination(8081);
        ServerDestination other = Destination(8082);
        string credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _ = store.Save(first, "Builder", credential);
        _ = credential == store.Read(first, "builder");
        _ = store.Read(other, "Builder");

        Assert.Null(store.Read(first, "Visitor"));
    }

    [Fact]
    public void Read_MultipleAccountsAndDestinations_LeavesUnsetFirstRead()
    {
        Vault vault = new();
        DeviceTrustStore store = new(vault);
        ServerDestination first = Destination(8081);
        ServerDestination other = Destination(8082);
        string credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _ = store.Save(first, "Builder", credential);
        _ = credential == store.Read(first, "builder");
        _ = store.Read(other, "Builder");
        _ = store.Read(first, "Visitor");

        Assert.Null(store.Read(first, "Builder"));
    }

    [Fact]
    public void Read_MultipleAccountsAndDestinations_ConfirmsStoreSave()
    {
        Vault vault = new();
        DeviceTrustStore store = new(vault);
        ServerDestination first = Destination(8081);
        ServerDestination other = Destination(8082);
        string credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _ = store.Save(first, "Builder", credential);
        _ = credential == store.Read(first, "builder");
        _ = store.Read(other, "Builder");
        _ = store.Read(first, "Visitor");
        _ = store.Read(first, "Builder");

        Assert.True(store.Save(first, "Builder", credential));
    }

    [Fact]
    public void Read_MultipleAccountsAndDestinations_LeavesEmptyValues()
    {
        Vault vault = new();
        DeviceTrustStore store = new(vault);
        ServerDestination first = Destination(8081);
        ServerDestination other = Destination(8082);
        string credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _ = store.Save(first, "Builder", credential);
        _ = credential == store.Read(first, "builder");
        _ = store.Read(other, "Builder");
        _ = store.Read(first, "Visitor");
        _ = store.Read(first, "Builder");

        _ = store.Save(first, "Builder", credential);
        store.Forget(first);

        Assert.Empty(vault.Values);
    }

    [Fact]
    public void Save_StorageUnavailable_RejectsIsAvailable()
    {
        DeviceTrustStore noVault = new(null);

        Assert.False(noVault.IsAvailable);
    }

    [Fact]
    public void Save_StorageUnavailable_RejectsDeniedVaultIsAvailable()
    {
        DeviceTrustStore deniedVault = new(new Vault { IsAccessDenied = true });

        Assert.False(deniedVault.IsAvailable);
    }

    [Fact]
    public void Save_StorageUnavailable_LeavesUnsetRead()
    {
        DeviceTrustStore deniedVault = new(new Vault { IsAccessDenied = true });
        ServerDestination server = Destination(8081);
        _ = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        Assert.Null(deniedVault.Read(server, "Builder"));
    }

    [Fact]
    public void Save_StorageUnavailable_RejectsSave()
    {
        DeviceTrustStore deniedVault = new(new Vault { IsAccessDenied = true });
        ServerDestination server = Destination(8081);
        string credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        _ = deniedVault.Read(server, "Builder");

        Assert.False(deniedVault.Save(server, "Builder", credential));
    }

    private static ServerDestination Destination(int port)
    {
        if (!ServerDestination.TryCreate("localhost", port, out ServerDestination? value))
        {
            throw new InvalidOperationException("The fixture could not create a local destination.");
        }
        return TestValue.Require(value);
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
