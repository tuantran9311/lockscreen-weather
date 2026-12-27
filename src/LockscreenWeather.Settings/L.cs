using LockscreenWeather.Core;

namespace LockscreenWeather.Settings;

/// <summary>Chuoi giao dien theo ngon ngu dang chon. Doi ngon ngu -> MainWindow dung lai cac trang.</summary>
internal static class L
{
    /// <summary>Ngon ngu + don vi cua Windows, cho muc nguoi dung chua chon.</summary>
    public static DisplaySettings System { get; } = DisplaySettings.FromWindows();

    public static UiLanguage Language { get; private set; } = System.Language;

    public static void Use(AppConfig? config) => Language = config?.Language ?? System.Language;

    public static string T(string key, params object[] args) => Strings.Get(Language, key, args);
}

/// <summary>config.json dung chung cua cac trang.</summary>
internal static class ConfigFile
{
    public static string Path { get; } = global::System.IO.Path.Combine(AppLog.Folder, "config.json");

    /// <summary>(null, null) = chua co file.</summary>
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
