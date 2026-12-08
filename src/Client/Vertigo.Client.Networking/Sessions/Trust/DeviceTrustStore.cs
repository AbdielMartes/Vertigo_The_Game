using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.Networking.Sessions.Trust;

public sealed class DeviceTrustStore
{
    private readonly IDeviceVault? _vault;

    public bool IsAvailable => Run(vault => vault.IsAvailable());

    public DeviceTrustStore() : this(SelectVault())
    {
    }

    internal DeviceTrustStore(IDeviceVault? vault)
    {
        _vault = vault;
    }

    public string? Read(ServerDestination server, string username)
    {
        string key = ServerKey(server);
        return Run(vault =>
        {
            string? value = vault.Read(key);
            string[]? fields = value?.Split('\n', 2);
            if (fields is { Length: 2 } && string.Equals(fields[0], username, StringComparison.OrdinalIgnoreCase))
            {
                return fields[1];
            }

            if (value is not null)
            {
                vault.Remove(key);
            }

            return null;
        });
    }

    public bool Save(ServerDestination server, string username, string credential)
    {
        string key = ServerKey(server);
        return Run(vault => vault.Save(key, username + "\n" + credential));
    }

    public void Forget(ServerDestination server)
    {
        Run(vault => vault.Remove(ServerKey(server)));
    }

    private static IDeviceVault? SelectVault()
    {
        IDeviceVault? vault = null;
        if (OperatingSystem.IsMacOS())
        {
            vault = new MacDeviceVault();
        }
        else if (OperatingSystem.IsWindows())
        {
            vault = new WindowsDeviceVault();
        }

        return vault;
    }

    private static string ServerKey(ServerDestination server)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(server.ToString())));
    }

    private T? Run<T>(Func<IDeviceVault, T> operation)
    {
        T? result = default;
        try
        {
            if (_vault is not null)
            {
                result = operation(_vault);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or ExternalException)
        {
            return default;
        }

        return result;
    }
}
