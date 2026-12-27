using System.Text.RegularExpressions;

namespace LockscreenWeather.Core;

/// <summary>
/// Loc noi dung truoc khi ghi log: nguoi dung hay dinh kem log khi bao loi, nen log khong duoc chua API key, toa do,
/// ten dia diem hay ten tai khoan Windows.
/// </summary>
public static partial class SafeLog
{
    /// <summary>Dich cua request: CHI ten may chu. Duong dan va query co the chua key hoac toa do.</summary>
    public static string Target(Uri? uri) => uri is { IsAbsoluteUri: true } ? uri.Host : "-";

    /// <summary>Bo phan trong dau nhay don (loi cau hinh trich dan id dia diem o do).</summary>
    public static string WithoutQuoted(string? text) => Quoted().Replace(text ?? "-", "'...'");

    /// <summary>Thu muc nguoi dung (co ten tai khoan) -> ~</summary>
    public static string WithoutUserFolder(string text, string? userFolder = null)
    {
        userFolder ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return userFolder.Length == 0 ? text : text.Replace(userFolder, "~", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex("'[^']*'")]
    private static partial Regex Quoted();
}
