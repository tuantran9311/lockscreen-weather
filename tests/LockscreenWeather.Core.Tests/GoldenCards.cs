namespace LockscreenWeather.Core.Tests;

/// <summary>
/// fixed set of cards for comparing the JSON byte by byte.
/// Fixtures/card-golden-*.json were generated from WidgetCard AS IT WAS BEFORE CardAppearance was added,
/// by a temporary tool (not in this repository) that compiled this same file. Do NOT generate them again from newer code:
/// their purpose is to prove that the default appearance produces exactly the old JSON.
/// </summary>
internal static class GoldenCards
{
    public static readonly IReadOnlyList<(string Name, SmallCard Card)> All =
    [
        ("fresh-c-condition-2details", new SmallCard("Tokyo", "5°C", "Gần như quang", 1, ["Cao 11° · Thấp 1°", "Mưa 2%"], "Cập nhật 22:46", CardState.Fresh, 0, true)),
        ("fresh-f-condition-1detail", new SmallCard("Bangkok", "-3°F", "Mưa rào", 81, ["Rain 40%"], "Updated 07:05", CardState.Fresh, 1, false)),
        ("fresh-no-condition", new SmallCard("Osaka", "12°C", null, 3, ["H 14° · L 8°"], "Updated 09:00", CardState.Fresh, 0, true)),
        ("fresh-no-details-night", new SmallCard("Tokyo", "0°C", "Quang", 0, [], "Cập nhật 23:59", CardState.Fresh, 0, false)),
        ("stale", new SmallCard("Tokyo", "5°C", "U ám", 3, ["Cao 9° · Thấp 2°", "Mưa 10%"], "Cũ · 19:46", CardState.Stale, 0, true)),
        ("offline", new SmallCard("Tokyo", "5°C", "U ám", 3, ["Cao 9° · Thấp 2°"], "Mất mạng · dữ liệu 19:46", CardState.Offline, 0, true)),
        ("data-error", new SmallCard("Tokyo", "5°C", "Sương mù", 45, ["Mưa 0%"], "Lỗi dữ liệu · dữ liệu 19:46", CardState.DataError, 0, null)),
        ("temperature-unparsed", new SmallCard("Tokyo", "—", "Dông", 95, [], "Cập nhật 12:00", CardState.Fresh, 0, true)),
        ("no-temperature", new SmallCard("Tokyo", null, "Tuyết", 73, ["Cao 1° · Thấp -4°"], "Cập nhật 12:00", CardState.Fresh, 0, true)),
        ("no-data-named", new SmallCard("Tokyo", null, null, null, [], "Chưa có dữ liệu — mở app để thiết lập", CardState.NoData, 0, null)),
        ("no-place-slot", CardFormatter.NoPlaceForSlot(UiLanguage.Vietnamese)),
        ("no-place-slot-en", CardFormatter.NoPlaceForSlot(UiLanguage.English)),
    ];

    public static string FileName(string name) => $"card-golden-{name}.json";

    /// <summary>Config v2 without appearance: AppConfig.Serialize() writes exactly Fixtures/config-golden-v3.json.</summary>
    public const string ConfigV2 = """
    { "schemaVersion": 2, "refreshMinutes": 45, "places": [
        { "id": "tokyo", "displayName": "Tokyo", "latitude": 35.6895, "longitude": 139.6917, "timeZone": "Asia/Tokyo" },
        { "id": "p1a2b3c4", "displayName": "Bangkok", "latitude": 13.754, "longitude": 100.5014, "timeZone": null,
          "unit": "Fahrenheit", "language": "English", "metrics": ["Temperature", "Humidity", "HighLow", "UpdatedAt"] } ] }
    """;

    public const string ConfigFileName = "config-golden-v3.json";
}
