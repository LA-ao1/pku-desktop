using System.Runtime.InteropServices;
using System.Text;

namespace PKUDesktop.Services;

public sealed record IaaaCredentials(string Username, string Password);

/// <summary>
/// Direct P/Invoke wrapper over Windows Credential Manager (advapi32.dll).
/// Stores credentials encrypted via OS Credential Vault and automatically reads
/// legacy entries saved by the Python keyring version so users never re-enter them.
/// </summary>
public sealed class CredentialStore
{
    private const uint CredTypeGeneric = 1;
    private const uint CredPersistLocalMachine = 2;

    private const string LegacyService = "PKUDesktop.IAAA";
    private const string LegacyUserTarget = "iaaa_username@PKUDesktop.IAAA";
    private const string LegacyPassTarget = "iaaa_password@PKUDesktop.IAAA";

    private readonly string _targetName;
    private readonly bool _allowLegacyFallback;

    public CredentialStore(string targetName = "PKUDesktop.IAAA.Credential", bool allowLegacyFallback = true)
    {
        _targetName = targetName;
        _allowLegacyFallback = allowLegacyFallback;
    }

    public void Save(string username, string password)
    {
        var cleanUser = username.Trim();
        if (string.IsNullOrEmpty(cleanUser) || string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("学号/账号和密码不能为空。");
        }

        WriteGeneric(_targetName, cleanUser, password);
    }

    public IaaaCredentials? Load()
    {
        var primary = ReadGeneric(_targetName);
        if (primary is not null && !string.IsNullOrEmpty(primary.Value.UserName) && !string.IsNullOrEmpty(primary.Value.Secret))
        {
            return new IaaaCredentials(primary.Value.UserName, primary.Value.Secret);
        }

        if (!_allowLegacyFallback)
        {
            return null;
        }

        // Seamless fallback for credentials previously stored by Python keyring
        var legacyUser = ReadGeneric(LegacyUserTarget)?.Secret;
        var legacyPass = ReadGeneric(LegacyPassTarget)?.Secret;

        var legacyServiceEntry = ReadGeneric(LegacyService);
        if (legacyServiceEntry is not null)
        {
            if (string.Equals(legacyServiceEntry.Value.UserName, "iaaa_username", StringComparison.Ordinal))
            {
                legacyUser ??= legacyServiceEntry.Value.Secret;
            }
            else if (string.Equals(legacyServiceEntry.Value.UserName, "iaaa_password", StringComparison.Ordinal))
            {
                legacyPass ??= legacyServiceEntry.Value.Secret;
            }
        }

        if (!string.IsNullOrWhiteSpace(legacyUser) && !string.IsNullOrEmpty(legacyPass))
        {
            return new IaaaCredentials(legacyUser.Trim(), legacyPass);
        }

        return null;
    }

    public bool HasCredentials() => Load() is not null;

    public void Clear()
    {
        DeleteGeneric(_targetName);
        if (_allowLegacyFallback)
        {
            DeleteGeneric(LegacyUserTarget);
            DeleteGeneric(LegacyPassTarget);
            DeleteGeneric(LegacyService);
        }
    }

    private static void WriteGeneric(string target, string userName, string secret)
    {
        var blobBytes = Encoding.Unicode.GetBytes(secret);
        var blobPtr = Marshal.AllocCoTaskMem(blobBytes.Length);
        try
        {
            Marshal.Copy(blobBytes, 0, blobPtr, blobBytes.Length);
            var credential = new NativeCredential
            {
                Flags = 0,
                Type = CredTypeGeneric,
                TargetName = target,
                Comment = "PKU Desktop IAAA Credential",
                CredentialBlobSize = (uint)blobBytes.Length,
                CredentialBlob = blobPtr,
                Persist = CredPersistLocalMachine,
                AttributeCount = 0,
                Attributes = IntPtr.Zero,
                TargetAlias = null,
                UserName = userName,
            };

            if (!CredWriteW(ref credential, 0))
            {
                var err = Marshal.GetLastWin32Error();
                throw new InvalidOperationException($"写入 Windows 凭据管理器失败 (Win32 Error {err})。");
            }
        }
        finally
        {
            Array.Clear(blobBytes, 0, blobBytes.Length);
            Marshal.Copy(blobBytes, 0, blobPtr, blobBytes.Length);
            Marshal.FreeCoTaskMem(blobPtr);
        }
    }

    private static (string UserName, string Secret)? ReadGeneric(string target)
    {
        if (!CredReadW(target, CredTypeGeneric, 0, out var credPtr))
        {
            return null;
        }

        try
        {
            var cred = Marshal.PtrToStructure<NativeCredential>(credPtr);
            if (cred.CredentialBlob == IntPtr.Zero || cred.CredentialBlobSize == 0)
            {
                return null;
            }

            var bytes = new byte[cred.CredentialBlobSize];
            try
            {
                Marshal.Copy(cred.CredentialBlob, bytes, 0, bytes.Length);
                var secret = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
                return (cred.UserName ?? string.Empty, secret);
            }
            finally
            {
                Array.Clear(bytes, 0, bytes.Length);
            }
        }
        finally
        {
            CredFree(credPtr);
        }
    }

    private static void DeleteGeneric(string target)
    {
        CredDeleteW(target, CredTypeGeneric, 0);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativeCredential
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredReadW(string target, uint type, uint reservedFlag, out IntPtr credentialPtr);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWriteW([In] ref NativeCredential userCredential, [In] uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDeleteW(string target, uint type, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredFree", SetLastError = true)]
    private static extern void CredFree(IntPtr buffer);
}
