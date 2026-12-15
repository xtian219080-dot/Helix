using System.Runtime.InteropServices;
using Helix.Core.Migration;
using Helix.Core.Models;

namespace Helix.Desktop.Native;

/// <summary>
/// Windows Credential Manager integration compatible with Helix Strand v0.14.1
/// ("Helix.Strand.ChatCompletions" &amp; "Helix.Strand.AppPair.v13").
/// </summary>
internal static class CredentialVault
{
    public const string ApiTarget = "Helix.Strand.ChatCompletions";
    public const string LegacyPairTarget = "Helix.Strand.AppPair.v13";

    public static string? ReadApiKeyForEndpoint(string endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint)) return null;
        byte[]? blob = ReadRaw(ApiTarget);
        if (blob is null) return null;
        var parsed = LegacyV0141Migrator.ParseLegacyApiCredential(blob);
        if (parsed is null) return null;
        return parsed.Value.Address.Equals(endpoint.Trim(), StringComparison.OrdinalIgnoreCase)
            ? parsed.Value.Key
            : null;
    }

    public static (string Address, string Key)? ReadAnyStoredApiCredential()
    {
        byte[]? blob = ReadRaw(ApiTarget);
        return blob is null ? null : LegacyV0141Migrator.ParseLegacyApiCredential(blob);
    }

    public static bool WriteApiKey(string endpoint, string key)
    {
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(key))
            return DeleteApiKey();

        byte[] payload = LegacyV0141Migrator.EncodeLegacyApiCredential(endpoint.Trim(), key.Trim());
        IntPtr ptr = Marshal.AllocHGlobal(payload.Length);
        try
        {
            Marshal.Copy(payload, 0, ptr, payload.Length);
            var cred = new Win32Interop.CREDENTIAL
            {
                Type = 1, // CRED_TYPE_GENERIC
                TargetName = ApiTarget,
                CredentialBlobSize = (uint)payload.Length,
                CredentialBlob = ptr,
                Persist = 2, // CRED_PERSIST_LOCAL_MACHINE
                UserName = "Helix"
            };
            return Win32Interop.CredWriteW(ref cred, 0);
        }
        finally
        {
            Array.Clear(payload, 0, payload.Length);
            Marshal.FreeHGlobal(ptr);
        }
    }

    public static bool DeleteApiKey()
    {
        if (Win32Interop.CredDeleteW(ApiTarget, 1, 0)) return true;
        return Marshal.GetLastWin32Error() == 1168; // ERROR_NOT_FOUND
    }

    public static AppPairRule? ReadLegacyPairRule()
    {
        byte[]? blob = ReadRaw(LegacyPairTarget);
        return blob is null ? null : LegacyV0141Migrator.ParseLegacyPairCredential(blob);
    }

    private static byte[]? ReadRaw(string target)
    {
        if (!Win32Interop.CredReadW(target, 1, 0, out IntPtr ptr)) return null;
        try
        {
            var cred = Marshal.PtrToStructure<Win32Interop.CREDENTIAL>(ptr);
            if (cred.CredentialBlob == IntPtr.Zero || cred.CredentialBlobSize == 0) return null;
            byte[] buf = new byte[cred.CredentialBlobSize];
            Marshal.Copy(cred.CredentialBlob, buf, 0, buf.Length);
            return buf;
        }
        finally
        {
            Win32Interop.CredFree(ptr);
        }
    }
}
