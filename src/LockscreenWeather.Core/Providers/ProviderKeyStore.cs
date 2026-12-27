using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text.Json;

namespace LockscreenWeather.Core;

/// <summary>
/// Key cua nguoi dung: LocalState/provider-keys.dat, ma hoa DPAPI theo tai khoan Windows. Tach khoi config.json nen
/// chep config cho nguoi khac khong keo theo key. App quan ly ghi, provider widget chi doc. KHONG BAO GIO ghi key vao log.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ProviderKeyStore(string path)
{
    public const string FileName = "provider-keys.dat";
    public const int MaxKeyLength = 200;

    public string? Get(string providerId) => Load().GetValueOrDefault(providerId);

    /// <summary>Key da cat khoang trang neu hop le; null neu khong (rong, qua dai, co ky tu ngoai ASCII in duoc).</summary>
    public static string? Normalize(string? key)
    {
        key = key?.Trim();
        return string.IsNullOrEmpty(key) || key.Length > MaxKeyLength || key.Any(c => c is <= ' ' or > '~') ? null : key;
    }

    /// <summary>null = xoa key. Loi ghi -> nem IOException / UnauthorizedAccessException / CryptographicException.</summary>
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

    // Thieu file / file hong / chep tu may khac (khong giai ma duoc) -> coi nhu chua nhap key.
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
