using System.Collections;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LockscreenWeather.Core.Tests;

public class StringTableTests
{
    private static Dictionary<string, string> Table(string culture) =>
        Strings.Resources.GetResourceSet(CultureInfo.GetCultureInfo(culture), createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);

    private static readonly Dictionary<string, string> English = Table("");

    public static TheoryData<string> Translations() => [.. Languages.All.Select(l => l.Code).Where(c => c != "en")];

    [Theory, MemberData(nameof(Translations))]
    public void Every_language_has_every_key_with_the_same_parameters(string code)
    {
        var table = Table(code);
        Assert.Equal(English.Keys.Order(), table.Keys.Order());
        foreach (var (key, text) in table)
        {
            Assert.False(string.IsNullOrWhiteSpace(text), key);
            Assert.True(Parameters(English[key]).SequenceEqual(Parameters(text)), key);
            Assert.True(English[key].Split('|').Length == text.Split('|').Length, key);
        }
        static IEnumerable<string> Parameters(string s) => Regex.Matches(s, @"\{\d\}").Select(m => m.Value).Distinct().Order();
    }

    // If a satellite is missing, ResourceManager silently returns English: check the exact texts of each language.
    [Fact]
    public void Each_language_really_uses_its_own_table()
    {
        Assert.Equal(["Settings", "Cài đặt", "Paramètres", "Einstellungen", "Параметры", "設定", "설정", "设置", "設定"],
            Languages.All.Select(l => Strings.Get(l.Language, "Settings.Title")));
        Assert.Equal(["Unknown", "Không rõ", "Inconnu", "Unbekannt", "Неизвестно", "不明", "알 수 없음", "未知", "未知"],
            Languages.All.Select(l => WeatherCodes.Describe(42, l.Language)));
    }

    /// <summary>
    /// Measured on a real lock screen (temperature "-22°C", default text size): "Faible bruine vergla…" = 143 px still fits, anything longer is cut.
    /// Without Segoe UI (not Windows) it cannot be measured.
    /// </summary>
    [Fact]
    public void Condition_names_on_the_card_fit_one_line()
    {
        if (!OperatingSystem.IsWindows()) return;
        int[] codes = [.. English.Keys.Where(k => Regex.IsMatch(k, @"^Code\.\d+$")).Select(k => int.Parse(k[5..]))];
        Assert.NotEmpty(codes);
        var tooWide = Languages.All.SelectMany(l => codes.Select(c => (l.Code, Text: WeatherCodes.DescribeShort(c, l.Language))))
            .Select(x => (x.Code, x.Text, Width: TextWidth.SegoeBold14(x.Text))).Where(x => x.Width > 141);
        Assert.Empty(tooWide);
        Assert.InRange(TextWidth.SegoeBold14("Faible bruine verglaçante"), 160, 172); // a text that was really cut
    }

    [Fact]
    public void Lists_have_the_expected_length()
    {
        Assert.All(Languages.All, l => Assert.Equal((8, 7), (Strings.List(l.Language, "Card.Compass").Length, Strings.List(l.Language, "Screen.WeekDays").Length)));
    }

    [Fact]
    public void Every_unit_provider_and_choice_has_a_string()
    {
        var names = new[] { typeof(WindUnit), typeof(PressureUnit), typeof(DistanceUnit) }.SelectMany(Enum.GetNames).Select(n => "Unit." + n)
            .Concat(Enum.GetNames<CardColor>().Concat(Enum.GetNames<CardTextSize>()).Select(n => "Look." + n))
            .Concat(ProviderCatalog.Selectable.SelectMany(p => new[] { $"Provider.{p.Id}.About", $"Provider.{p.Id}.Limits" }))
            .Concat(ProviderCatalog.Selectable.Where(p => p.NeedsKey).Select(p => $"Provider.{p.Id}.Note"));
        Assert.All(names, n => Assert.Contains(n, English.Keys));
    }

    [Theory]
    [InlineData("vi-VN", UiLanguage.Vietnamese)]
    [InlineData("fr-CA", UiLanguage.French)]
    [InlineData("zh-CN", UiLanguage.ChineseSimplified)]
    [InlineData("zh-Hans-SG", UiLanguage.ChineseSimplified)]
    [InlineData("zh-TW", UiLanguage.ChineseTraditional)]
    [InlineData("zh-Hant-HK", UiLanguage.ChineseTraditional)]
    [InlineData("th-TH", UiLanguage.English)]
    public void Windows_language_is_matched(string tag, UiLanguage expected) => Assert.Equal(expected, Languages.Match([tag]));

    [Fact]
    public void First_supported_windows_language_wins()
    {
        Assert.Equal(UiLanguage.Korean, Languages.Match(["th-TH", "ko-KR", "en-US"]));
        Assert.Equal(UiLanguage.English, Languages.Match([]));
    }

    [Fact]
    public void Windows_settings_can_be_read()
    {
        if (!OperatingSystem.IsWindows()) return;
        var windows = DisplaySettings.FromWindows();
        Assert.Contains(Languages.All, l => l.Language == windows.Language);
    }
}

/// <summary>The source code is copied to Source when the tests are built.</summary>
public class SourceTextTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Source");

    private static IEnumerable<(string Name, string Text)> Files(string pattern) =>
        Directory.GetFiles(Root, pattern, SearchOption.AllDirectories).Select(f => (Path.GetFileName(f), File.ReadAllText(f)));

    [Fact]
    public void Xaml_has_no_hard_coded_text()
    {
        Assert.NotEmpty(Files("*.xaml"));
        foreach (var (name, text) in Files("*.xaml"))
            Assert.False(Regex.IsMatch(text, @"\s(Text|Content|Header|PlaceholderText|OnContent|OffContent|Title|Message)=""[^{""]|<x:String>"), name);
    }

    [Fact]
    public void Code_has_no_hard_coded_vietnamese()
    {
        Assert.Contains(Files("*.cs"), f => f.Name == "SettingsPage.cs");
        foreach (var (name, text) in Files("*.cs"))
        {
            if (name == "Localization.cs") continue; // native names of the languages
            foreach (string line in text.Split('\n').Where(l => !l.TrimStart().StartsWith("//")))
                Assert.False(Regex.IsMatch(line.Split(" // ")[0], "\"[^\"]*[À-ỹĐđ][^\"]*\""), $"{name}: {line}");
        }
    }

    [Fact]
    public void Every_key_used_in_code_exists_and_every_string_is_used()
    {
        var keys = Strings.Resources.GetResourceSet(CultureInfo.InvariantCulture, true, false)!.Cast<DictionaryEntry>().Select(e => (string)e.Key).ToHashSet();
        string code = string.Concat(Files("*.cs").Select(f => f.Text));
        var used = Regex.Matches(code, @"""((?:Card|Screen|Weather|Edit|Look|Metric|Preview|Settings|Error|Config|Unit)\.[A-Z]\w*)""").Select(m => m.Groups[1].Value).ToHashSet();
        Assert.True(used.Count > 100);
        Assert.Empty(used.Except(keys));
        // Keys composed at run time.
        string[] dynamic = ["Code.", "CodeShort.", "Unit.", "Look.", "Metric.", "Provider.", "Config.", "Settings.Temperature", "Settings.Wind", "Settings.Pressure", "Settings.Distance"];
        Assert.Equal([], keys.Except(used).Where(k => !dynamic.Any(k.StartsWith)));
        Assert.All(keys.Where(k => k.StartsWith("Config.")), k => Assert.Contains($"\"{k[7..]}\"", code.Replace(k, k[7..])));
    }
}

public class LocalizedCardTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 17, 40, 0, TimeSpan.FromHours(7));
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);

    private static PlaceWeatherResult Result(Freshness freshness, RefreshFailure failure, int minutesAgo = 5) =>
        CardPreview.SampleResult("p", Now.AddMinutes(-minutesAgo), "Asia/Bangkok") with { Freshness = freshness, Failure = failure };

    private static string Label(UiLanguage language, Freshness freshness, RefreshFailure failure, int minutesAgo = 5) =>
        CardFormatter.Format(Result(freshness, failure, minutesAgo), new CardSettings("X", TemperatureUnit.Celsius, language, [Metric.UpdatedAt]), Now, Interval).FreshnessText!;

    // Label table: Updated | Stale | Offline | Data error | App error.
    [Theory]
    [InlineData(UiLanguage.English, "Updated 17:35", "Stale · 15:40", "Offline · data 17:35", "Data error · data 17:35", "App error · data 17:35")]
    [InlineData(UiLanguage.Vietnamese, "Cập nhật 17:35", "Cũ · 15:40", "Mất mạng · dữ liệu 17:35", "Lỗi dữ liệu · dữ liệu 17:35", "Lỗi app · dữ liệu 17:35")]
    [InlineData(UiLanguage.French, "Mis à jour 17:35", "Ancien · 15:40", "Hors ligne · 17:35", "Erreur données · 17:35", "Erreur appli · 17:35")]
    [InlineData(UiLanguage.German, "Stand 17:35", "Veraltet · 15:40", "Offline · Daten 17:35", "Datenfehler · 17:35", "App-Fehler · 17:35")]
    [InlineData(UiLanguage.Russian, "Обновлено 17:35", "Устарело · 15:40", "Нет сети · 17:35", "Ошибка данных · 17:35", "Ошибка прил. · 17:35")]
    [InlineData(UiLanguage.Japanese, "更新 17:35", "古いデータ · 15:40", "オフライン · 17:35 時点", "データエラー · 17:35 時点", "アプリエラー · 17:35 時点")]
    [InlineData(UiLanguage.Korean, "17:35 업데이트", "오래됨 · 15:40", "오프라인 · 17:35 데이터", "데이터 오류 · 17:35", "앱 오류 · 17:35")]
    [InlineData(UiLanguage.ChineseSimplified, "更新于 17:35", "已过期 · 15:40", "离线 · 17:35 的数据", "数据错误 · 17:35", "应用错误 · 17:35")]
    [InlineData(UiLanguage.ChineseTraditional, "更新於 17:35", "已過期 · 15:40", "離線 · 17:35 的資料", "資料錯誤 · 17:35", "應用程式錯誤 · 17:35")]
    public void Status_labels_follow_the_error_taxonomy(UiLanguage language, string fresh, string stale, string offline, string data, string app)
    {
        Assert.Equal(fresh, Label(language, Freshness.Fresh, RefreshFailure.None));
        Assert.Equal(stale, Label(language, Freshness.Stored, RefreshFailure.None, 120));
        Assert.Equal(offline, Label(language, Freshness.FromCache, RefreshFailure.Network));
        foreach (var f in new[] { RefreshFailure.ApiRejected, RefreshFailure.InvalidResponse, RefreshFailure.MissingKey })
            Assert.Equal(data, Label(language, Freshness.FromCache, f));
        Assert.Equal(app, Label(language, Freshness.FromCache, RefreshFailure.AppError));
    }

    public static TheoryData<UiLanguage> All() => [.. Languages.All.Select(l => l.Language)];

    // The right column of the card is narrow: no label may be wider than the longest Vietnamese label (Chinese characters/Kana/Hangul count as 2).
    [Theory, MemberData(nameof(All))]
    public void Status_labels_are_no_wider_than_the_longest_accepted_one(UiLanguage language)
    {
        static int Width(string s) => s.EnumerateRunes().Sum(r => r.Value >= 0x1100 ? 2 : 1);
        int limit = Width(Label(UiLanguage.Vietnamese, Freshness.FromCache, RefreshFailure.ApiRejected));
        foreach (var f in Enum.GetValues<RefreshFailure>())
            Assert.InRange(Width(Label(language, Freshness.FromCache, f)), 1, limit);
    }

    [Theory, MemberData(nameof(All))]
    public void Card_declares_its_language_except_for_the_two_golden_ones(UiLanguage language)
    {
        var card = CardFormatter.NoPlaceForSlot(language);
        string? lang = (string?)JsonNode.Parse(WidgetCard.ToAdaptiveCardJson(card, language: language))!["lang"];
        Assert.Equal(language is UiLanguage.Vietnamese or UiLanguage.English ? null : language.Info().Code, lang);
        Assert.Equal(WidgetCard.ToAdaptiveCardJson(card), WidgetCard.ToAdaptiveCardJson(card, language: UiLanguage.English));
    }

    [Theory, MemberData(nameof(All))]
    public void Every_card_and_screen_text_can_be_built(UiLanguage language)
    {
        var place = new PlaceConfig("p", "X", 1, 1, null, TestMetrics.All);
        var display = new DisplaySettings(language, UnitSettings.ForRegion("US"));
        foreach (var metric in TestMetrics.All)
            CardFormatter.Format(Result(Freshness.Fresh, RefreshFailure.None), new CardSettings("X", TemperatureUnit.Celsius, language, [metric]), Now, Interval);
        foreach (var failure in Enum.GetValues<RefreshFailure>())
        {
            var s = WeatherScreenModel.Build(Result(Freshness.FromCache, failure), place, display, Now, Interval);
            Assert.Equal(5, s.Chips.Count);
            Assert.All(new[] { WeatherScreenText.UpdatedLine(s, false), WeatherScreenText.SunLine(language, s.Sun!), WeatherScreenText.HoursHeader(language, 3), WeatherScreenText.DaysHeader(language, 3) },
                t => Assert.DoesNotContain("{", t));
        }
    }

    [Theory]
    [InlineData(UiLanguage.English, "Fri, Dec 25")]
    [InlineData(UiLanguage.Vietnamese, "T6 25/12")]
    [InlineData(UiLanguage.French, "Ven. 25/12")]
    [InlineData(UiLanguage.German, "Fr 25.12.")]
    [InlineData(UiLanguage.Russian, "Пт 25.12")]
    [InlineData(UiLanguage.Japanese, "12/25 (金)")]
    [InlineData(UiLanguage.Korean, "12/25 (금)")]
    [InlineData(UiLanguage.ChineseSimplified, "周五 12/25")]
    [InlineData(UiLanguage.ChineseTraditional, "週五 12/25")]
    public void Day_labels(UiLanguage language, string expected)
    {
        var s = WeatherScreenModel.Build(Result(Freshness.Fresh, RefreshFailure.None), new PlaceConfig("p", "X", 1, 1, null, []),
            new DisplaySettings(language, UnitSettings.Metric), Now, Interval);
        Assert.Equal(expected, s.Days[1].Label);
    }

    [Fact]
    public void Broken_server_data_is_explained_in_the_chosen_language()
    {
        var error = new PlaceWeatherResult("p", Freshness.NoData, null, null, "raw", RefreshFailure.InvalidResponse, ErrorText: new LocalText("Error.BadData"));
        string? Detail(UiLanguage l) => WeatherScreenModel.Build(error, new PlaceConfig("p", "X", 1, 1, null, []), new DisplaySettings(l, UnitSettings.Metric), Now, Interval).ErrorDetail;
        Assert.Equal("Máy chủ trả dữ liệu không đọc được.", Detail(UiLanguage.Vietnamese));
        Assert.Equal("サーバーから読み取れないデータが返されました。", Detail(UiLanguage.Japanese));
    }
}

public class UnitTests
{
    [Theory]
    [InlineData(WindUnit.KilometersPerHour, UiLanguage.English, "36 km/h")]
    [InlineData(WindUnit.MetersPerSecond, UiLanguage.Russian, "10 м/с")]
    [InlineData(WindUnit.MilesPerHour, UiLanguage.English, "22 mph")]
    public void Wind(WindUnit unit, UiLanguage language, string expected) => Assert.Equal(expected, DisplayFormat.Wind(36, unit, language));

    [Theory]
    [InlineData(PressureUnit.Hectopascal, UiLanguage.English, "1013 hPa")]
    [InlineData(PressureUnit.InchOfMercury, UiLanguage.English, "29.92 inHg")]
    [InlineData(PressureUnit.InchOfMercury, UiLanguage.German, "29,92 inHg")]
    [InlineData(PressureUnit.MillimeterOfMercury, UiLanguage.Russian, "760 мм рт. ст.")]
    public void Pressure(PressureUnit unit, UiLanguage language, string expected) => Assert.Equal(expected, DisplayFormat.Pressure(1013.25, unit, language));

    [Theory]
    [InlineData(850, DistanceUnit.Kilometers, UiLanguage.English, "850 m")]
    [InlineData(850, DistanceUnit.Miles, UiLanguage.English, "0.5 mi")]
    [InlineData(4_200, DistanceUnit.Kilometers, UiLanguage.English, "4.2 km")]
    [InlineData(4_200, DistanceUnit.Kilometers, UiLanguage.French, "4,2 km")]
    [InlineData(24_140, DistanceUnit.Miles, UiLanguage.English, "15 mi")]
    public void Distance(double meters, DistanceUnit unit, UiLanguage language, string expected) => Assert.Equal(expected, DisplayFormat.Distance(meters, unit, language));

    [Fact]
    public void Region_defaults()
    {
        Assert.Equal(new UnitSettings(TemperatureUnit.Fahrenheit, WindUnit.MilesPerHour, PressureUnit.InchOfMercury, DistanceUnit.Miles), UnitSettings.ForRegion("us"));
        Assert.Equal((TemperatureUnit.Celsius, WindUnit.MilesPerHour), (UnitSettings.ForRegion("GB").Temperature, UnitSettings.ForRegion("GB").Wind));
        Assert.Equal(UnitSettings.Metric, UnitSettings.ForRegion("VN"));
        Assert.Equal(UnitSettings.Metric, UnitSettings.ForRegion(null));
    }
}

public class ConfigV3Tests
{
    private static readonly DisplaySettings American = new(UiLanguage.English, UnitSettings.ForRegion("US"));

    private static AppConfig Parse(string json)
    {
        var (config, error) = AppConfig.TryParse(json);
        Assert.Null(error);
        return config!;
    }

    private const string Place = """{ "id": "a", "displayName": "A", "latitude": 1, "longitude": 1 }""";

    /// <summary>config-golden-v2.json: file written by the schema 2 version itself.</summary>
    [Fact]
    public void File_written_by_schema_2_becomes_the_v3_golden() =>
        Assert.Equal(Fixtures.Read(GoldenCards.ConfigFileName), Parse(Fixtures.Read("config-golden-v2.json")).Serialize());

    [Fact]
    public void New_file_follows_windows()
    {
        var c = Parse($$"""{ "schemaVersion": 3, "places": [{{Place}}] }""");
        Assert.Equal(American, c.DisplayFor(c.Places[0], American));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("\"schemaVersion\": 2,", "")]
    [InlineData("\"schemaVersion\": 2,", ", \"unit\": \"Celsius\"")]
    public void Old_files_keep_their_cards_whatever_windows_uses(string schema, string extra)
    {
        var c = Parse($$"""{ {{schema}} "places": [{{Place.Replace(" }", extra + " }")}}] }""");
        Assert.Equal(new DisplaySettings(UiLanguage.Vietnamese, UnitSettings.Metric), c.DisplayFor(c.Places[0], American));
        var again = Parse(c.Serialize());
        Assert.Equal(new DisplaySettings(UiLanguage.Vietnamese, UnitSettings.Metric), again.DisplayFor(again.Places[0], American));
    }

    [Fact]
    public void Place_choice_beats_app_choice_beats_windows()
    {
        var c = Parse($$"""
        { "schemaVersion": 3, "uiLanguage": "ja", "units": { "wind": "MetersPerSecond" },
          "places": [{{Place}}, { "id": "b", "displayName": "B", "latitude": 1, "longitude": 1, "language": "zh-Hant", "unit": "Fahrenheit" }] }
        """);
        Assert.Equal(new DisplaySettings(UiLanguage.Japanese, new UnitSettings(Wind: WindUnit.MetersPerSecond)), c.DisplayFor(c.Places[0], American));
        Assert.Equal(new DisplaySettings(UiLanguage.ChineseTraditional, new UnitSettings(TemperatureUnit.Fahrenheit, WindUnit.MetersPerSecond)), c.DisplayFor(c.Places[1], American));
        var card = c.CardSettingsFor(c.Places[1], American);
        Assert.Equal((UiLanguage.ChineseTraditional, TemperatureUnit.Fahrenheit, WindUnit.MetersPerSecond), (card.Language, card.Unit, card.Wind));
    }

    [Fact]
    public void Every_app_setting_round_trips()
    {
        foreach (var l in Languages.All)
        {
            var c = new AppConfig(AppConfig.CurrentSchemaVersion, [], TimeSpan.FromMinutes(45), ProviderCatalog.WeatherApi, l.Language,
                American.Units, AppTheme.Dark, new CardAppearance(CardColor.Good, CardTextSize.Small, false));
            var back = Parse(c.Serialize());
            Assert.Contains($"\"uiLanguage\": \"{l.Code}\"", c.Serialize());
            Assert.Equal(c with { Places = back.Places }, back);
        }
    }

    [Theory]
    [InlineData("\"uiLanguage\": \"tlh\"")]
    [InlineData("\"theme\": \"Pink\"")]
    [InlineData("\"units\": { \"wind\": \"Knots\" }")]
    [InlineData("\"places\": [{ \"id\": \"a\", \"displayName\": \"A\", \"latitude\": 1, \"longitude\": 1, \"language\": \"tlh\" }]")]
    public void Unknown_values_are_reported(string field)
    {
        var (config, error) = AppConfig.TryParse($$"""{ "schemaVersion": 3, {{field}} }""");
        Assert.Null(config);
        Assert.All(Languages.All, l => Assert.False(string.IsNullOrWhiteSpace(error!.In(l.Language))));
    }
}
