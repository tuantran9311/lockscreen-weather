namespace LockscreenWeather.Core;

/// <summary>
/// Mau ap cho so nhiet do + dong trang thai. Chi cac mau DA CHUNG MINH co tac dung tren lock screen
/// Light/Dark da loai (Light khong phan biet duoc, Dark khong doc duoc).
/// </summary>
public enum CardColor { Default, Accent, Good, Warning, Attention }

/// <summary>
/// Co chu. Default = the hien tai (so ExtraLarge, trang thai Default). Small = so nhiet do + moi dong cot phai
/// dat size Small. Medium khong phan biet duoc, Large khong do -> khong co.
/// </summary>
public enum CardTextSize { Default, Small }

/// <summary>
/// Ngoai hinh the cua 1 dia diem. Mac dinh sinh DUNG JSON the truoc khi co ngoai hinh.
/// Bold: weight Bolder cho so nhiet do + dong trang thai (mac dinh BAT = the hien tai).
/// Khong co nui font: host Widgets bo qua fontType/fontFamily (P11, P12 - gioi han nen tang).
/// Dong moc du lieu (Cu/Mat mang/Loi du lieu) khong bao gio bi nui nao ghi de.
/// </summary>
public sealed record CardAppearance(
    CardColor Color = CardColor.Default,
    CardTextSize Size = CardTextSize.Default,
    bool Bold = true)
{
    public static CardAppearance Default { get; } = new();

    // ---- Anh xa nui -> gia tri Adaptive Card: MOT cho duy nhat (WidgetCard chi doc tu day) ----
    // Viet tuong minh tung gia tri, khong dua vao ten enum trung ten mau Adaptive Card.

    /// <summary>Gia tri "color" cho run nhiet do + dong trang thai; null = khong ghi thuoc tinh (mac dinh).</summary>
    internal string? AdaptiveColor => Color switch
    {
        CardColor.Default => null,
        CardColor.Accent => "Accent",
        CardColor.Good => "Good",
        CardColor.Warning => "Warning",
        CardColor.Attention => "Attention",
        _ => throw new ArgumentOutOfRangeException(nameof(Color), Color, "Unsupported color."),
    };

    /// <summary>"size" cua run SO nhiet do (Default = ExtraLarge nhu the hien tai; Small nhu P01).</summary>
    internal string TemperatureSize => Size switch
    {
        CardTextSize.Default => "ExtraLarge",
        CardTextSize.Small => "Small",
        _ => throw new ArgumentOutOfRangeException(nameof(Size), Size, "Unsupported size."),
    };

    /// <summary>"size" cua dong trang thai (Default nhu the hien tai; Small nhu P01).</summary>
    internal string ConditionSize => Size switch
    {
        CardTextSize.Default => "Default",
        CardTextSize.Small => "Small",
        _ => throw new ArgumentOutOfRangeException(nameof(Size), Size, "Unsupported size."),
    };

    /// <summary>Mo ta ngan cho log (provider + app quan ly), vd. "Accent/Small/bold".</summary>
    public string Describe() => $"{Color}/{Size}/{(Bold ? "bold" : "regular")}";
}
