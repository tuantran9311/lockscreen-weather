using LockscreenWeather.Core;

namespace LockscreenWeather.Settings;

/// <summary>UI texts in the selected language. Language changed -> MainWindow builds the pages again.</summary>
internal static class L
{
    /// <summary>Language + units of Windows, for settings the user has not chosen.</summary>
    public static DisplaySettings System { get; } = DisplaySettings.FromWindows();

    public static UiLanguage Language { get; private set; } = System.Language;

    public static void Use(AppConfig? config) => Language = config?.Language ?? System.Language;

    public static string T(string key, params object[] args) => Strings.Get(Language, key, args);
}

/// <summary>config.json, shared by the pages.</summary>
internal static class ConfigFile
{
    public static string Path { get; } = global::System.IO.Path.Combine(AppLog.Folder, "config.json");

    /// <summary>(null, null) = there is no file yet.</summary>
    public static (AppConfig? Config, LocalText? Error) Read()
    {
        try
        {
            return File.Exists(Path) ? AppConfig.TryParse(File.ReadAllText(Path)) : (null, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (null, new LocalText("Config.Unreadable", ex.Message));
        }
    }
}
