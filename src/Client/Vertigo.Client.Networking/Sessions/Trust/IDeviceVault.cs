namespace Vertigo.Client.Networking.Sessions.Trust;

internal interface IDeviceVault
{
    bool IsAvailable();
    string? Read(string serverKey);
    bool Save(string serverKey, string value);
    bool Remove(string serverKey);
}
