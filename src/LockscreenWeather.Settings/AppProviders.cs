using LockscreenWeather.Core;

namespace LockscreenWeather.Settings;

/// <summary>Provider shared by the Weather page and the Settings page: every request is counted and logged (server name only).</summary>
internal static class AppProviders
{
    public static ProviderFactory Factory { get; } = ProviderFactory.Create(
        inner => new DetailCallCountingHandler(
            new DailyCallCounter(Path.Combine(AppLog.Folder, "app-calls.json"), TimeProvider.System), AppLog.Write, inner),
        AppLog.Folder, TimeProvider.System, AppLog.AppVersion);
}
