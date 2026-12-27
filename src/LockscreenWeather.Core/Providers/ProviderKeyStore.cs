using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text.Json;

namespace LockscreenWeather.Core;

/// <summary>
/// Keys of the user: LocalState/provider-keys.dat, encrypted with DPAPI for the Windows account. Separate from config.json, so
/// copying the config to someone else does not take the keys along. The management app writes, the widget provider only reads. NEVER write a key to the log.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ProviderKeyStore(string path)
{
    public const string FileName = "provider-keys.dat";
    public const int MaxKeyLength = 200;

    public string? Get(string providerId) => Load().GetValueOrDefault(providerId);

    /// <summary>The key without surrounding spaces if valid; null if not (empty, too long, has characters outside printable ASCII).</summary>
    public static string? Normalize(string? key)
    {
        key = key?.Trim();
        return string.IsNullOrEmpty(key) || key.Length > MaxKeyLength || key.Any(c => c is <= ' ' or > '~') ? null : key;
    }

    /// <summary>null = delete the key. Write error -> throws IOException / UnauthorizedAccessException / CryptographicException.</summary>
    public void Set(string providerId, string? key)
    {
        var keys = Load();
        if (key is null) keys.Remove(providerId);
        else keys[providerId] = Normalize(key) ?? throw new ArgumentException("Invalid key.", nameof(key));

        byte[] plain = JsonSerializer.SerializeToUtf8Bytes(keys);
        byte[] sealedBytes = Dpapi.Protect(plain);
        CryptographicOperations.ZeroMemory(plain);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        File.WriteAllBytes(tmp, sealedBytes);
        File.Move(tmp, path, overwrite: true);
    }

    // File missing / broken / copied from another PC (cannot be decrypted) -> treated as no key entered.
    private Dictionary<string, string> Load()
    {
        try
        {
            byte[] plain = Dpapi.Unprotect(File.ReadAllBytes(path));
            var keys = JsonSerializer.Deserialize<Dictionary<string, string>>(plain) ?? [];
            CryptographicOperations.ZeroMemory(plain);
            return keys;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
        {
            return [];
        }
    }
}
