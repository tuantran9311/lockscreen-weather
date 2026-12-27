using System.Runtime.InteropServices;

namespace LockscreenWeather.App;

/// <summary>
/// Cua so an de Windows bao provider dong. Khi nang cap/go goi (va khi dang xuat), Windows gui
/// WM_QUERYENDSESSION + WM_ENDSESSION toi cac cua so cap cao nhat cua tien trinh. Provider khong co cua so nao
/// (cua so an cua COM la message-only, khong nhan duoc) nen Windows doi ~34 giay, ghi AppHang roi buoc dung.
/// Phai la cua so cap cao nhat: KHONG doi sang HWND_MESSAGE.
/// </summary>
internal static class CloseRequestWindow
{
    /// <summary>Windows da yeu cau dong: Main thoat binh thuong.</summary>
    public static readonly ManualResetEvent Requested = new(false);

    private const uint WM_CLOSE = 0x0010, WM_QUERYENDSESSION = 0x0011, WM_ENDSESSION = 0x0016;
    private const uint WS_POPUP = 0x80000000;
    private const string ClassName = "LockscreenWeatherCloseRequest";

    private delegate nint WndProc(nint hwnd, uint message, nint wParam, nint lParam);
    private static readonly WndProc Proc = HandleMessage; // giu tham chieu: Windows goi lai con tro nay

    public static void Start() =>
        new Thread(Run) { IsBackground = true, Name = "close-request" }.Start();

    private static void Run()
    {
        var windowClass = new WNDCLASSW { lpfnWndProc = Proc, lpszClassName = ClassName };
        if (RegisterClassW(ref windowClass) == 0
            || CreateWindowExW(0, ClassName, "", WS_POPUP, 0, 0, 0, 0, 0, 0, 0, 0) == 0)
        {
            // Van chay duoc; chi mat kha nang dong nhanh khi nang cap.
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
                return 1; // dong y dong
            case WM_ENDSESSION:
                if (wParam != 0) Request("end session"); // 0 = viec dong da bi huy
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
