using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Vertigo.Client.Networking.Sessions.Trust;

internal sealed partial class MacDeviceVault : IDeviceVault
{
    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string Service = "com.vertigo.device-trust";
    private const int MissingItem = -25300;
    private const uint UnlockedReadWrite = 7;

    private readonly IntPtr _keychain;

    internal MacDeviceVault(IntPtr keychain = default)
    {
        _keychain = keychain;
    }

    public bool IsAvailable()
    {
        return GetStatus(_keychain, out uint status) == 0 && (status & UnlockedReadWrite) == UnlockedReadWrite;
    }

    public string? Read(string key)
    {
        int result = Find(_keychain, Service.Length, Service, key.Length, key, out uint size,
            out IntPtr data, out IntPtr item);
        try
        {
            return result == 0 && size <= 256 ? Marshal.PtrToStringUTF8(data, (int)size) : null;
        }
        finally
        {
            if (data != IntPtr.Zero)
            {
                _ = FreeContent(IntPtr.Zero, data);
            }
            Release(item);
        }
    }

    public bool Save(string key, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        int result = FindItem(_keychain, Service.Length, Service, key.Length, key, IntPtr.Zero, IntPtr.Zero,
            out IntPtr item);
        try
        {
            return result == 0 ? Modify(item, IntPtr.Zero, bytes.Length, bytes) == 0
                : result == MissingItem && Add(_keychain, Service.Length, Service, key.Length, key,
                    bytes.Length, bytes, IntPtr.Zero) == 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
            Release(item);
        }
    }

    public bool Remove(string key)
    {
        int result = FindItem(_keychain, Service.Length, Service, key.Length, key, IntPtr.Zero, IntPtr.Zero,
            out IntPtr item);
        try
        {
            return result == MissingItem || (result == 0 && Delete(item) == 0);
        }
        finally
        {
            Release(item);
        }
    }

    [LibraryImport(Security, EntryPoint = "SecKeychainGetStatus")]
    private static partial int GetStatus(IntPtr keychain, out uint status);

    [LibraryImport(Security, EntryPoint = "SecKeychainFindGenericPassword", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int Find(IntPtr keychain, int serviceLength, string service,
        int keyLength, string key, out uint length, out IntPtr data, out IntPtr item);

    [LibraryImport(Security, EntryPoint = "SecKeychainFindGenericPassword", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int FindItem(IntPtr keychain, int serviceLength, string service,
        int keyLength, string key, IntPtr length, IntPtr data, out IntPtr item);

    [LibraryImport(Security, EntryPoint = "SecKeychainAddGenericPassword", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int Add(IntPtr keychain, int serviceLength, string service,
        int keyLength, string key, int length, [In] byte[] bytes, IntPtr item);

    [LibraryImport(Security, EntryPoint = "SecKeychainItemModifyAttributesAndData")]
    private static partial int Modify(IntPtr item, IntPtr attributes, int length, [In] byte[] bytes);

    [LibraryImport(Security, EntryPoint = "SecKeychainItemDelete")]
    private static partial int Delete(IntPtr item);

    [LibraryImport(Security, EntryPoint = "SecKeychainItemFreeContent")]
    private static partial int FreeContent(IntPtr attributes, IntPtr data);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRelease(IntPtr item);

    private static void Release(IntPtr item)
    {
        if (item != IntPtr.Zero)
        {
            CFRelease(item);
        }
    }
}
