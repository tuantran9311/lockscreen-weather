using LockscreenWeather.Core;
using System.Runtime.InteropServices;

namespace LockscreenWeather.App;

// COM local server for the widget provider. The Widgets host starts the exe with the argument
// -RegisterProcessAsComServer (declared in AppxManifest.xml).
internal static class Program
{
    private const uint CLSCTX_LOCAL_SERVER = 0x4;
    private const uint REGCLS_MULTIPLEUSE = 1;

    [DllImport("ole32.dll")]
    private static extern int CoRegisterClassObject(
        [MarshalAs(UnmanagedType.LPStruct)] Guid rclsid,
        [MarshalAs(UnmanagedType.IUnknown)] object pUnk,
        uint dwClsContext,
        uint flags,
        out uint lpdwRegister);

    [DllImport("ole32.dll")]
    private static extern int CoRevokeClassObject(uint dwRegister);

    [MTAThread]
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write($"UNHANDLED ERROR: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) => { Log.Write($"TASK ERROR: {e.Exception}"); e.SetObserved(); };
        Log.Write($"start pid={Environment.ProcessId} args=[{string.Join(' ', args)}]");
        WinRT.ComWrappersSupport.InitializeComWrappers();

        if (!args.Contains("-RegisterProcessAsComServer"))
        {
            Log.Write("not a COM activation -> exit");
            return 0;
        }

        int hr = CoRegisterClassObject(
            typeof(WidgetProvider).GUID,
            new WidgetProviderFactory<WidgetProvider>(),
            CLSCTX_LOCAL_SERVER,
            REGCLS_MULTIPLEUSE,
            out uint cookie);
        Log.Write($"CoRegisterClassObject hr=0x{hr:X8}");
        if (hr < 0) return hr;

        CloseRequestWindow.Start();
        int reason = WaitHandle.WaitAny([WidgetProvider.NoWidgetsLeft, CloseRequestWindow.Requested]);
        Log.Write(reason == 0 ? "no widgets left -> exit" : "close requested -> exit");
        CoRevokeClassObject(cookie);
        return 0;
    }
}

[ComImport]
[Guid("00000001-0000-0000-C000-000000000046")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IClassFactory
{
    [PreserveSig] int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject);
    [PreserveSig] int LockServer(bool fLock);
}

[ComVisible(true)]
internal sealed class WidgetProviderFactory<T> : IClassFactory
    where T : Microsoft.Windows.Widgets.Providers.IWidgetProvider, new()
{
    private const int CLASS_E_NOAGGREGATION = unchecked((int)0x80040110);

    public int CreateInstance(IntPtr pUnkOuter, ref Guid riid, out IntPtr ppvObject)
    {
        ppvObject = IntPtr.Zero;
        if (pUnkOuter != IntPtr.Zero) return CLASS_E_NOAGGREGATION;

        IntPtr unk = WinRT.MarshalInspectable<Microsoft.Windows.Widgets.Providers.IWidgetProvider>.FromManaged(new T());
        try
        {
            return Marshal.QueryInterface(unk, in riid, out ppvObject);
        }
        finally
        {
            Marshal.Release(unk);
        }
    }

    public int LockServer(bool fLock) => 0;
}

/// <summary>Log in the package's LocalState (refresh-log.txt) - used to measure the real refresh interval in acceptance tests.</summary>
internal static class Log
{
    private static readonly object Gate = new();

    public static string Folder { get; } = ResolveFolder();

    /// <summary>"0.9.0.0" of the package; running outside a package -> "0".</summary>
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

    private static readonly string FilePath = Path.Combine(Folder, "refresh-log.txt");
    private const long MaxBytes = 1_000_000; // over 1 MB -> renamed to refresh-log.1.txt (1 old file is kept)

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                var info = new FileInfo(FilePath);
                if (info.Exists && info.Length > MaxBytes)
                    File.Move(FilePath, Path.Combine(Folder, "refresh-log.1.txt"), overwrite: true);
                File.AppendAllText(FilePath, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz} {SafeLog.WithoutUserFolder(message)}{Environment.NewLine}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A broken log must not crash the provider (not even in the ctor when COM activates it).
        }
    }
}
