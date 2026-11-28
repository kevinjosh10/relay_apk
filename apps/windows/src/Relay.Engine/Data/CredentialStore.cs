using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Relay.Engine.Data;

/// <summary>
/// Provider API keys in Windows Credential Manager (DPAPI-protected, per user). Keys are only
/// read at the moment a provider call needs them; they are never logged, stored in the
/// database, synced, or shown back to the user in full.
/// </summary>
public static partial class CredentialStore
{
    private const string Prefix = "Relay/provider/";
    private const int CRED_TYPE_GENERIC = 1;
    private const int CRED_PERSIST_LOCAL_MACHINE = 2;
    private const int ERROR_NOT_FOUND = 1168;

    public static void Save(string providerId, string secret)
    {
        ValidateId(providerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        byte[] blob = Encoding.Unicode.GetBytes(secret);
        IntPtr blobPtr = Marshal.AllocHGlobal(blob.Length);
        try
        {
            Marshal.Copy(blob, 0, blobPtr, blob.Length);
            var cred = new CREDENTIAL
            {
                Type = CRED_TYPE_GENERIC,
                TargetName = Prefix + providerId,
                CredentialBlobSize = blob.Length,
                CredentialBlob = blobPtr,
                Persist = CRED_PERSIST_LOCAL_MACHINE,
                UserName = "relay",
            };
            if (!CredWrite(ref cred, 0))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not save the key to Windows Credential Manager.");
            }
        }
        finally
        {
            Marshal.Copy(new byte[blob.Length], 0, blobPtr, blob.Length); // wipe the unmanaged copy
            Marshal.FreeHGlobal(blobPtr);
            Array.Clear(blob);
        }
    }

    public static string? Read(string providerId)
    {
        ValidateId(providerId);
        if (!CredRead(Prefix + providerId, CRED_TYPE_GENERIC, 0, out IntPtr ptr))
        {
            int err = Marshal.GetLastWin32Error();
            return err == ERROR_NOT_FOUND ? null : throw new Win32Exception(err);
        }
        try
        {
            CREDENTIAL cred = Marshal.PtrToStructure<CREDENTIAL>(ptr);
            return cred.CredentialBlobSize == 0 ? string.Empty : Marshal.PtrToStringUni(cred.CredentialBlob, cred.CredentialBlobSize / 2);
        }
        finally
        {
            CredFree(ptr);
        }
    }

    public static bool Exists(string providerId) => Read(providerId) is not null;

    public static bool Delete(string providerId)
    {
        ValidateId(providerId);
        if (CredDelete(Prefix + providerId, CRED_TYPE_GENERIC, 0))
        {
            return true;
        }
        int err = Marshal.GetLastWin32Error();
        return err == ERROR_NOT_FOUND ? false : throw new Win32Exception(err);
    }

    /// <summary>Shows only the last four characters, e.g. "••••3f9a".</summary>
    public static string Mask(string secret) => secret.Length <= 4 ? "••••" : "••••" + secret[^4..];

    private static void ValidateId(string providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId) || providerId.Length > 64 || !providerId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new ArgumentException("Provider id must be 1-64 letters, digits, '-' or '_'.", nameof(providerId));
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public int Flags;
        public int Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public int CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public int AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWrite(ref CREDENTIAL credential, int flags);

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, int type, int flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDelete(string target, int type, int flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);
}
