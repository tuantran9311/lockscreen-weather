using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace LockscreenWeather.Settings;

/// <summary>Tien ich dung UI bang code.</summary>
internal static class UiKit
{
    public static TextBlock Text(string text, bool subtle = false, bool wrap = false) => new()
    {
        Text = text,
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
        Opacity = subtle ? 0.75 : 1,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static TextBlock Header(string text, double size = 20) =>
        new() { Text = text, FontSize = size, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) };

    public static StackPanel Row(params UIElement[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var item in items) row.Children.Add(item);
        return row;
    }

    public static ComboBox Combo(string header, string[] items, int selected)
    {
        var combo = new ComboBox { Header = header, MinWidth = 140 };
        foreach (var item in items) combo.Items.Add(item);
        combo.SelectedIndex = selected;
        return combo;
    }

    /// <summary>Mau canh bao (cam do) / dat (xanh) cua app quan ly - khong lien quan mau the.</summary>
    public static Brush WarnBrush { get; } = new SolidColorBrush(Microsoft.UI.Colors.OrangeRed);
    public static Brush OkBrush { get; } = new SolidColorBrush(Microsoft.UI.Colors.SeaGreen);

    public static Windows.UI.Color ToColor(uint argb) =>
        Windows.UI.Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

    public static void SetWarn(TextBlock block, bool warn)
    {
        if (warn) block.Foreground = WarnBrush;
        else block.ClearValue(TextBlock.ForegroundProperty);
    }

    // ---- Anh PNG (icon Fluent Emoji 3D trong Core) -> BitmapImage. tach tu CardPreview.cs de 2 trang dung chung.
    // Giai ma 1 lan / PNG (bo icon co dinh, it): doi num / ve lai lien tuc khong nap lai PNG.
    private static readonly Dictionary<string, BitmapImage> Bitmaps = new();

    /// <summary>BitmapImage cho byte PNG (khoa = sha256); nap bat dong bo, loi chi ghi log.</summary>
    public static BitmapImage Bitmap(byte[] png) =>
        Cached(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(png)), () => png);

    /// <summary>BitmapImage cho icon thoi tiet theo ten (WeatherIcons.ImageFor).</summary>
    public static BitmapImage Icon(string name) =>
        Cached("icon:" + name, () => LockscreenWeather.Core.WeatherIcons.PngBytes(name));

    private static BitmapImage Cached(string key, Func<byte[]> png)
    {
        if (!Bitmaps.TryGetValue(key, out var bitmap))
        {
            byte[] bytes = png(); // lay byte TRUOC khi cache: ten icon la -> nem, khong de lai bitmap rong trong cache
            bitmap = new BitmapImage();
            Bitmaps[key] = bitmap;
            _ = LoadAsync(bitmap, bytes);
        }
        return bitmap;
    }

    private static async Task LoadAsync(BitmapImage bitmap, byte[] png)
    {
        try
        {
            using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            using (var writer = new Windows.Storage.Streams.DataWriter(stream.GetOutputStreamAt(0)))
            {
                writer.WriteBytes(png);
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }
            stream.Seek(0);
            await bitmap.SetSourceAsync(stream);
        }
        catch (Exception ex)
        {
            AppLog.Write($"PNG image failed {ex.GetType().Name} {ex.Message}");
        }
    }
}
