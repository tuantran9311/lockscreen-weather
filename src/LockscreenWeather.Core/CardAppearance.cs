namespace LockscreenWeather.Core;

/// <summary>
/// Color applied to the temperature number + condition line. Only colors PROVEN to have an effect on the lock screen
/// Light/Dark were dropped (Light cannot be told apart, Dark cannot be read).
/// </summary>
public enum CardColor { Default, Accent, Good, Warning, Attention }

/// <summary>
/// Text size. Default = the current card (number ExtraLarge, condition Default). Small = temperature number + every line of the right column
/// set to size Small. Medium cannot be told apart, Large was not measured -> not offered.
/// </summary>
public enum CardTextSize { Default, Small }

/// <summary>
/// Card appearance of 1 place. The default produces EXACTLY the card JSON from before the appearance knobs.
/// Bold: weight Bolder for the temperature number + condition line (default ON = the current card).
/// There is no font knob: the Widgets host ignores fontType/fontFamily (platform limit).
/// The data time line (Stale/Offline/Data error) is never overridden by any knob.
/// </summary>
public sealed record CardAppearance(
    CardColor Color = CardColor.Default,
    CardTextSize Size = CardTextSize.Default,
    bool Bold = true)
{
    public static CardAppearance Default { get; } = new();

    // ---- Mapping knob -> Adaptive Card value: ONE single place (WidgetCard only reads from here) ----
    // Every value is written out explicitly, without relying on enum names being the same as Adaptive Card color names.

    /// <summary>"color" value for the temperature run + condition line; null = the attribute is not written (default).</summary>
    internal string? AdaptiveColor => Color switch
    {
        CardColor.Default => null,
        CardColor.Accent => "Accent",
        CardColor.Good => "Good",
        CardColor.Warning => "Warning",
        CardColor.Attention => "Attention",
        _ => throw new ArgumentOutOfRangeException(nameof(Color), Color, "Unsupported color."),
    };

    /// <summary>"size" of the temperature NUMBER run (Default = ExtraLarge like the current card; Small = Small).</summary>
    internal string TemperatureSize => Size switch
    {
        CardTextSize.Default => "ExtraLarge",
        CardTextSize.Small => "Small",
        _ => throw new ArgumentOutOfRangeException(nameof(Size), Size, "Unsupported size."),
    };

    /// <summary>"size" of the condition line (Default like the current card; Small = Small).</summary>
    internal string ConditionSize => Size switch
    {
        CardTextSize.Default => "Default",
        CardTextSize.Small => "Small",
        _ => throw new ArgumentOutOfRangeException(nameof(Size), Size, "Unsupported size."),
    };

    /// <summary>Short description for the log (provider + management app), e.g. "Accent/Small/bold".</summary>
    public string Describe() => $"{Color}/{Size}/{(Bold ? "bold" : "regular")}";
}
