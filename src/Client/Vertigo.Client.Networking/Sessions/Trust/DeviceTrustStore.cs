using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.Networking.Sessions.Trust;

public sealed class DeviceTrustStore
{
    private readonly IDeviceVault? _vault;

    public DeviceTrustStore() : this(SelectVault())
    {
    }

    internal DeviceTrustStore(IDeviceVault? vault) => _vault = vault;

    public bool IsAvailable => Run(vault => vault.IsAvailable());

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

    public void Forget(ServerDestination server) => Run(vault => vault.Remove(ServerKey(server)));

    private static IDeviceVault? SelectVault() => OperatingSystem.IsMacOS() ? new MacDeviceVault()
        : OperatingSystem.IsWindows() ? new WindowsDeviceVault() : null;

    private static string ServerKey(ServerDestination server) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(server.ToString())));

    private T? Run<T>(Func<IDeviceVault, T> operation)
    {
        try
        {
            return _vault is null ? default : operation(_vault);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or ExternalException)
        {
            return default;
        }
    }
}
