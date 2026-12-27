using System.Text.RegularExpressions;

namespace LockscreenWeather.Core;

/// <summary>
/// Filters content before it is logged: users often attach logs to bug reports, so a log must not contain API keys, coordinates,
/// place names or the name of the Windows account.
/// </summary>
public static partial class SafeLog
{
    /// <summary>Target of a request: ONLY the server name. Path and query may contain a key or coordinates.</summary>
    public static string Target(Uri? uri) => uri is { IsAbsoluteUri: true } ? uri.Host : "-";

    /// <summary>Removes the part in single quotes (config errors quote the place id there).</summary>
    public static string WithoutQuoted(string? text) => Quoted().Replace(text ?? "-", "'...'");

    /// <summary>User folder (contains the account name) -> ~</summary>
    public static string WithoutUserFolder(string text, string? userFolder = null)
    {
        userFolder ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return userFolder.Length == 0 ? text : text.Replace(userFolder, "~", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex("'[^']*'")]
    private static partial Regex Quoted();
}
