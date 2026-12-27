using LockscreenWeather.Core;

namespace LockscreenWeather.Settings;

/// <summary>Nha cung cap dung chung cho trang Thoi tiet va trang Cai dat: moi request deu duoc dem va ghi log (chi ten may chu).</summary>
internal static class AppProviders
{
    public static ProviderFactory Factory { get; } = ProviderFactory.Create(
        inner => new DetailCallCountingHandler(
            new DailyCallCounter(Path.Combine(AppLog.Folder, "app-calls.json"), TimeProvider.System), AppLog.Write, inner),
        AppLog.Folder, TimeProvider.System, AppLog.AppVersion);
}
