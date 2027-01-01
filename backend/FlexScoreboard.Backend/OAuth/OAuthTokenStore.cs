using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace FlexScoreboard.Backend.OAuth;

public interface ITokenProtector
{
    string Name { get; }

    byte[] Protect(byte[] plaintext);

    byte[] Unprotect(byte[] ciphertext);
}

public sealed class TokenProtectionException : Exception
{
    public TokenProtectionException(string message) : base(message)
    {
    }
}

/// <summary>
/// Windows DPAPI (CryptProtectData / CryptUnprotectData, current-user scope, no UI). The encrypted
/// blob can only be read by the same Windows user on the same machine.
/// </summary>
public sealed class DpapiTokenProtector : ITokenProtector
{
    private const int CryptProtectUiForbidden = 0x1;

    public string Name => "dpapi";

    public byte[] Protect(byte[] plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        return Transform(plaintext, protect: true);
    }

    public byte[] Unprotect(byte[] ciphertext)
    {
        ArgumentNullException.ThrowIfNull(ciphertext);
        return Transform(ciphertext, protect: false);
    }

    private static byte[] Transform(byte[] input, bool protect)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("DPAPI is only available on Windows.");
        }

        var inputPtr = Marshal.AllocHGlobal(Math.Max(input.Length, 1));
        var output = default(DataBlob);
        try
        {
            if (input.Length > 0)
            {
                Marshal.Copy(input, 0, inputPtr, input.Length);
            }

            var inBlob = new DataBlob { cbData = input.Length, pbData = inputPtr };
            var ok = protect
                ? CryptProtectData(ref inBlob, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out output)
                : CryptUnprotectData(ref inBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out output);
            if (!ok)
            {
                var error = Marshal.GetLastWin32Error();
                throw new TokenProtectionException($"DPAPI {(protect ? "protect" : "unprotect")} failed (Win32 {error})");
            }

            var result = new byte[output.cbData];
            if (output.cbData > 0)
            {
                Marshal.Copy(output.pbData, result, 0, output.cbData);
            }

            return result;
        }
        finally
        {
            if (inputPtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(inputPtr);
            }

            if (output.pbData != IntPtr.Zero)
            {
                LocalFree(output.pbData);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn,
        string? szDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn,
        IntPtr ppszDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DataBlob pDataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr hMem);
}

/// <summary>Only used on non-Windows hosts where DPAPI is unavailable.</summary>
public sealed class PlaintextTokenProtector : ITokenProtector
{
    public string Name => "plaintext";

    public byte[] Protect(byte[] plaintext) => plaintext.ToArray();

    public byte[] Unprotect(byte[] ciphertext) => ciphertext.ToArray();
}

/// <summary>
/// Persists the OAuth token state as JSON encrypted through <see cref="ITokenProtector"/>.
/// Reads are fail-closed: a missing, corrupt, undecryptable or incomplete file is "not logged in".
/// </summary>
public sealed class OAuthTokenStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly string _tokenFile;
    private readonly ITokenProtector _protector;
    private readonly string? _fallbackTokenFile;
    private string _path;

    public OAuthTokenStore(OAuthConfig config, ITokenProtector protector)
    {
        _tokenFile = config.TokenFile;
        _protector = protector;
        // Some restricted launch contexts can read C:\secrets and the workspace but
        // cannot create files under LocalAppData. In a normal user session the primary
        // DPAPI token file is used; the fallback keeps local development sessions usable.
        _path = _tokenFile;
        if (string.Equals(_tokenFile, OAuthConfig.DefaultTokenFile, StringComparison.OrdinalIgnoreCase))
        {
            _fallbackTokenFile = Path.Combine(Environment.CurrentDirectory, "oauth-tokens.bin");
        }
    }

    public string TokenFile => _tokenFile;

    public string ProtectorName => _protector.Name;

    public OAuthTokenState? Load() => LoadAccounts().FirstOrDefault();

    // The first entry is active. Switching and token rotation replace one encrypted file atomically.
    internal OAuthTokenState[] LoadAccounts()
    {
        if (!File.Exists(_tokenFile) && _fallbackTokenFile is not null && File.Exists(_fallbackTokenFile))
        {
            _path = _fallbackTokenFile;
        }
        return LoadFrom(_path) ?? [];
    }

    private OAuthTokenState[]? LoadFrom(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var ciphertext = File.ReadAllBytes(path);
            if (ciphertext.Length == 0)
            {
                return null;
            }

            var plaintext = _protector.Unprotect(ciphertext);
            try
            {
                // Older DPAPI files contain a single object. Upgrade on the next successful write.
                using var document = JsonDocument.Parse(plaintext);
                OAuthTokenState[]? states;
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    var legacy = document.RootElement.Deserialize<OAuthTokenState>(JsonOptions)!;
                    legacy.AccountId = string.IsNullOrWhiteSpace(legacy.User?.Id) ? "legacy" : legacy.User.Id;
                    states = [legacy];
                }
                else
                {
                    states = document.RootElement.Deserialize<OAuthTokenState[]>(JsonOptions);
                }
                var ids = new HashSet<string>(StringComparer.Ordinal);
                if (states is null || states.Any(s => s is null || string.IsNullOrWhiteSpace(s.AccessToken)
                    || string.IsNullOrWhiteSpace(s.AccountId) || !ids.Add(s.AccountId))) return null;
                return states;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plaintext);
            }
        }
        catch (Exception)
        {
            // Missing/corrupt/undecryptable file: treat as not logged in. Never log content.
            return null;
        }
    }

    public void Save(OAuthTokenState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        SaveAccounts([state]);
    }

    internal void SaveAccounts(OAuthTokenState[] states)
    {
        if (states.Length == 0)
        {
            Clear();
            return;
        }
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(states, JsonOptions);
        try
        {
            var ciphertext = _protector.Protect(plaintext);
            try
            {
                WriteAt(_path, ciphertext);
            }
            catch (UnauthorizedAccessException) when (_fallbackTokenFile is not null && _path != _fallbackTokenFile && !File.Exists(_tokenFile))
            {
                WriteAt(_fallbackTokenFile, ciphertext);
                _path = _fallbackTokenFile;
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private static void WriteAt(string path, byte[] ciphertext)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempFile = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllBytes(tempFile, ciphertext);
            File.Move(tempFile, path, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }
            catch (Exception)
            {
            }

            throw;
        }
    }

    public void Clear()
    {
        if (_fallbackTokenFile is not null && _fallbackTokenFile != _path && File.Exists(_fallbackTokenFile))
        {
            File.Delete(_fallbackTokenFile);
        }
        File.Delete(_path);
    }
}
