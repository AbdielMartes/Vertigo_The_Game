using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Vertigo.Client.Networking.Sessions.Trust;

internal sealed partial class WindowsDeviceVault : IDeviceVault
{
    private const string Library = "advapi32.dll";
    private const string Prefix = "Vertigo/DeviceTrust/";
    private const int Generic = 1;
    private const int CredentialTypeCount = 7;
    private const int LocalMachine = 2;
    private const int NotFound = 1168;

    public bool IsAvailable()
    {
        Span<int> persistence = stackalloc int[CredentialTypeCount];
        return CredGetSessionTypes(persistence.Length, ref MemoryMarshal.GetReference(persistence))
            && persistence[Generic] >= LocalMachine;
    }

    public string? Read(string key)
    {
        if (!CredRead(Prefix + key, Generic, 0, out IntPtr pointer))
        {
            return null;
        }

        try
        {
            Credential value = Marshal.PtrToStructure<Credential>(pointer);
            return value.BlobSize is > 0 and <= 256 ? Marshal.PtrToStringUTF8(value.Blob, value.BlobSize) : null;
        }
        finally
        {
            CredFree(pointer);
        }
    }

    public bool Save(string key, string value)
    {
        byte[] encoded = Encoding.UTF8.GetBytes(value);
        GCHandle pin = GCHandle.Alloc(encoded, GCHandleType.Pinned);
        IntPtr target = Marshal.StringToCoTaskMemUni(Prefix + key);
        try
        {
            Credential credential = new()
            {
                Type = Generic,
                Target = target,
                BlobSize = encoded.Length,
                Blob = pin.AddrOfPinnedObject(),
                Persist = LocalMachine
            };
            return CredWrite(ref credential, 0);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(encoded);
            pin.Free();
            Marshal.FreeCoTaskMem(target);
        }
    }

    public bool Remove(string key)
    {
        return CredDelete(Prefix + key, Generic, 0) || Marshal.GetLastPInvokeError() == NotFound;
    }

    [LibraryImport(Library)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredGetSessionTypes(int count, ref int maximumPersist);

    [LibraryImport(Library, EntryPoint = "CredReadW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredRead(string target, int type, int flags, out IntPtr credential);

    [LibraryImport(Library, EntryPoint = "CredWriteW", StringMarshalling = StringMarshalling.Utf16,
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredWrite(ref Credential credential, int flags);

    [LibraryImport(Library, EntryPoint = "CredDeleteW", StringMarshalling = StringMarshalling.Utf16,
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredDelete(string target, int type, int flags);

    [LibraryImport(Library)]
    private static partial void CredFree(IntPtr credential);

    [StructLayout(LayoutKind.Sequential)]
    private struct Credential
    {
        public int Flags;
        public int Type;
        public IntPtr Target;
        public IntPtr Comment;
        public long LastWritten;
        public int BlobSize;
        public IntPtr Blob;
        public int Persist;
        public int AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr Username;
    }
}
