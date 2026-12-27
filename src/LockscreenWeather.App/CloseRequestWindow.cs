using System.Runtime.InteropServices;

namespace LockscreenWeather.App;

/// <summary>
/// Hidden window through which Windows tells the provider to close. When the package is updated or removed (and at sign-out), Windows sends
/// WM_QUERYENDSESSION + WM_ENDSESSION to the top-level windows of the process. The provider had no such window
/// (the hidden COM window is message-only and does not receive them), so Windows waited ~34 seconds, logged AppHang and killed it.
/// It must be a top-level window: do NOT change it to HWND_MESSAGE.
/// </summary>
internal static class CloseRequestWindow
{
    /// <summary>Windows asked to close: Main exits normally.</summary>
    public static readonly ManualResetEvent Requested = new(false);

    private const uint WM_CLOSE = 0x0010, WM_QUERYENDSESSION = 0x0011, WM_ENDSESSION = 0x0016;
    private const uint WS_POPUP = 0x80000000;
    private const string ClassName = "LockscreenWeatherCloseRequest";

    private delegate nint WndProc(nint hwnd, uint message, nint wParam, nint lParam);
    private static readonly WndProc Proc = HandleMessage; // keep a reference: Windows calls back through this pointer

    public static void Start() =>
        new Thread(Run) { IsBackground = true, Name = "close-request" }.Start();

    private static void Run()
    {
        var windowClass = new WNDCLASSW { lpfnWndProc = Proc, lpszClassName = ClassName };
        if (RegisterClassW(ref windowClass) == 0
            || CreateWindowExW(0, ClassName, "", WS_POPUP, 0, 0, 0, 0, 0, 0, 0, 0) == 0)
        {
            // Still works; only the quick close during an update is lost.
            Log.Write($"close-request window failed: error {Marshal.GetLastPInvokeError()}");
            return;
        }
        while (GetMessageW(out var message, 0, 0, 0) > 0) DispatchMessageW(ref message);
    }

    private static nint HandleMessage(nint hwnd, uint message, nint wParam, nint lParam)
    {
        switch (message)
        {
            case WM_QUERYENDSESSION:
                return 1; // agree to close
            case WM_ENDSESSION:
                if (wParam != 0) Request("end session"); // 0 = the shutdown was cancelled
                return 0;
            case WM_CLOSE:
                Request("close");
                return 0;
            default:
                return DefWindowProcW(hwnd, message, wParam, lParam);
        }
    }

    private static void Request(string why)
    {
        Log.Write($"Windows asked to close ({why})");
        Requested.Set();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSW
    {
        public uint style;
        public WndProc lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public nint hInstance, hIcon, hCursor, hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public nint hwnd;
        public uint message;
        public nint wParam, lParam;
        public uint time;
        public int x, y;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassW(ref WNDCLASSW windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowExW(uint exStyle, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

    [DllImport("user32.dll")]
    private static extern int GetMessageW(out MSG message, nint hwnd, uint min, uint max);

    [DllImport("user32.dll")]
    private static extern nint DispatchMessageW(ref MSG message);

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint hwnd, uint message, nint wParam, nint lParam);
}
