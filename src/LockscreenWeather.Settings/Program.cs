using LockscreenWeather.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.XamlTypeInfo;

namespace LockscreenWeather.Settings;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App();
        });
    }
}

/// <summary>
/// App WinUI 3 khong App.xaml: cap metadata cua bo control WinUI qua XamlControlsXamlMetaDataProvider.
/// co trang .xaml (Ngoai hinh, Thoi tiet) -> hoi TRUOC provider do XAML compiler sinh (kieu tu viet),
/// lay bang reflection vi pass 1 cua XAML compiler chua co XamlTypeInfo.g.cs (tham chieu truc
/// tiep -> CS0234; thieu provider nay -> XamlParseException khi XAML dung kieu tu viet).
/// </summary>
internal sealed class App : Application, IXamlMetadataProvider
{
    private const string GeneratedProvider = "LockscreenWeather.Settings.LockscreenWeather_Settings_XamlTypeInfo.XamlMetaDataProvider";
    private readonly XamlControlsXamlMetaDataProvider _provider = new();
    private readonly IXamlMetadataProvider? _local = Type.GetType(GeneratedProvider) is { } t
        ? (IXamlMetadataProvider?)Activator.CreateInstance(t) : null;
    private Window? _window;

    public App()
    {
        UnhandledException += (_, e) => AppLog.Write($"UNHANDLED ERROR: {e.Exception}");
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Resources.MergedDictionaries.Add(new Microsoft.UI.Xaml.Controls.XamlControlsResources());
        AppLog.Write($"start; xaml-provider={(_local is null ? "MISSING" : "yes")}");
        _window = new MainWindow();
        _window.Activate();
    }

    public IXamlType GetXamlType(Type type) => _local?.GetXamlType(type) ?? _provider.GetXamlType(type);
    public IXamlType GetXamlType(string fullName) => _local?.GetXamlType(fullName) ?? _provider.GetXamlType(fullName);
    public XmlnsDefinition[] GetXmlnsDefinitions() => _provider.GetXmlnsDefinitions();
}

/// <summary>Log cua app quan ly: LocalState/settings-log.txt (tach khoi refresh-log.txt cua provider - 2 tien trinh).</summary>
internal static class AppLog
{
    private static readonly object Gate = new();

    public static string Folder { get; } = ResolveFolder();

    /// <summary>"0.9.0.0" cua goi; chay ngoai goi -> "0".</summary>
    public static string AppVersion { get; } = ResolveVersion();

    private static string ResolveVersion()
    {
        try
        {
            var v = Windows.ApplicationModel.Package.Current.Id.Version;
            return $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}";
        }
        catch
        {
            return "0";
        }
    }

    private static string ResolveFolder()
    {
        try
        {
            return Windows.Storage.ApplicationData.Current.LocalFolder.Path;
        }
        catch
        {
            string tmp = Path.Combine(Path.GetTempPath(), "LockscreenWeather.Desktop");
            Directory.CreateDirectory(tmp);
            return tmp;
        }
    }

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
                File.AppendAllText(Path.Combine(Folder, "settings-log.txt"),
                    $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} {SafeLog.WithoutUserFolder(message)}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
