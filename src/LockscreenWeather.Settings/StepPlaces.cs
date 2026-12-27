using System.Collections.ObjectModel;
using LockscreenWeather.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static LockscreenWeather.Settings.L;
using static LockscreenWeather.Settings.UiKit;

namespace LockscreenWeather.Settings;

/// <summary>
/// Buoc 1 - DIA DIEM: them (tim geocoding), danh sach (keo tha / ▲ ▼ / Xoa), ten hien thi + don vi + ngon ngu
/// cua dia diem dang chon.
/// </summary>
internal sealed class StepPlaces : StackPanel
{
    private readonly EditorState _state;
    private readonly ObservableCollection<GeoItem> _results = new();
    private readonly HttpClient _http = new(new LoggingHandler(new HttpClientHandler())) { Timeout = TimeSpan.FromSeconds(20) };

    private readonly ListView _placeList = new() { SelectionMode = ListViewSelectionMode.Single, CanReorderItems = true, AllowDrop = true, MinHeight = 60 };
    private readonly StackPanel _editor = new() { Spacing = 8 };
    private readonly TextBox _search = new() { PlaceholderText = T("Edit.SearchHint"), MinWidth = 280 };
    private readonly ListView _resultList = new() { SelectionMode = ListViewSelectionMode.Single, MaxHeight = 220 };
    private readonly Button _searchButton = new() { Content = T("Edit.Search") };
    private readonly Button _addButton = new() { Content = T("Edit.Add"), IsEnabled = false };
    private readonly TextBlock _searchStatus = Text("", wrap: true);

    public StepPlaces(EditorState state)
    {
        _state = state;
        Spacing = 10;

        _placeList.ItemsSource = _state.Places;
        _resultList.ItemsSource = _results;
        // Nguon lua chon duy nhat = EditorState (theo ID). ListView chi: (1) bao khi NGUOI DUNG chon 1 dong (>= 0),
        // (2) duoc dong bo lai sau moi thay doi. Su kien -1 cua ListView (thay phan tu, xoa/keo tha dong dang chon)
        // khong bao gio xoa lua chon.
        _placeList.SelectionChanged += (_, _) =>
        {
            if (!_state.IsReplacing && _placeList.SelectedIndex >= 0) _state.SelectedIndex = _placeList.SelectedIndex;
        };
        _state.SelectionChanged += () =>
        {
            SyncList();
            RenderEditor();
        };
        _state.Changed += SyncList; // sua 1 dia diem: ListView bo chon dong vua thay -> chon lai
        // Them/xoa/doi thu tu/keo tha: dong bo sau khi ListView xu ly xong thao tac cua no; tieu de "o N" doi theo.
        _state.ListChanged += () => DispatcherQueue.TryEnqueue(() => { SyncList(); RenderEditor(); });
        _resultList.SelectionChanged += (_, _) => RefreshAddButton();
        _searchButton.Click += async (_, _) => await SearchAsync();
        _search.KeyDown += async (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter) await SearchAsync(); };
        _addButton.Click += (_, _) => AddSelectedResult();

        var up = new Button { Content = T("Edit.Up") };
        up.Click += (_, _) => MovePlace(-1);
        var down = new Button { Content = T("Edit.Down") };
        down.Click += (_, _) => MovePlace(+1);
        var remove = new Button { Content = T("Edit.Remove") };
        remove.Click += (_, _) => RemovePlace();

        Children.Add(Header(T("Edit.Step1")));
        Children.Add(Text(T("Edit.AddPlace"), subtle: true));
        Children.Add(Row(_search, _searchButton));
        Children.Add(_searchStatus);
        Children.Add(_resultList);
        Children.Add(_addButton);
        Children.Add(Text(T("Edit.ListNote", WeatherService.MaxPlaces), subtle: true, wrap: true));
        Children.Add(_placeList);
        Children.Add(Row(up, down, remove));
        Children.Add(_editor);

        SyncList();
    }

    private void SyncList()
    {
        int want = _state.SelectedIndex;
        if (want >= 0 && _placeList.SelectedIndex != want) _placeList.SelectedIndex = want;
    }

    // ---- Danh sach ----

    private void MovePlace(int delta)
    {
        int i = _state.SelectedIndex;
        int j = i + delta;
        if (i < 0 || j < 0 || j >= _state.Places.Count) return;
        _state.Places.Move(i, j); // lua chon theo ID: van la dia diem vua di chuyen
    }

    private void RemovePlace()
    {
        int i = _state.SelectedIndex;
        if (i < 0) return;
        _state.Places.RemoveAt(i);
        _state.SelectedIndex = _state.Places.Count > 0 ? Math.Min(i, _state.Places.Count - 1) : -1;
    }

    // ---- Dia diem dang chon: ten, don vi, ngon ngu ----

    private void RenderEditor()
    {
        _editor.Children.Clear();
        int index = _state.SelectedIndex;
        if (_state.Selected is not { } place) return;

        _editor.Children.Add(Header(T("Edit.Selected", index + 1, place.DisplayName), size: 16));

        var name = new TextBox { Header = T("Edit.Name", AppConfig.MaxDisplayNameLength), Text = place.DisplayName, MaxLength = AppConfig.MaxDisplayNameLength, Width = 280, HorizontalAlignment = HorizontalAlignment.Left };
        name.LostFocus += (_, _) =>
        {
            string text = name.Text.Trim();
            if (index < _state.Places.Count && text.Length > 0 && text != _state.Places[index].Config.DisplayName)
            {
                _state.Update(index, _state.Places[index].Config with { DisplayName = text });
                RenderEditor();
            }
        };
        _editor.Children.Add(name);

        // Muc 0 = theo app; con lai theo thu tu enum / Languages.All.
        var app = _state.Globals.DisplayFor(null, L.System);
        string[] units = [T("Unit.C"), T("Unit.F")];
        var unit = Combo(T("Settings.Temperature"), [T("Edit.FollowApp", units[(int)app.Units.Temperature]), .. units], place.Unit is { } u ? (int)u + 1 : 0);
        unit.SelectionChanged += (_, _) => _state.Update(index, _state.Places[index].Config with { Unit = unit.SelectedIndex <= 0 ? null : (TemperatureUnit)(unit.SelectedIndex - 1) });
        var lang = Combo(T("Edit.CardLanguage"), [T("Edit.FollowApp", app.Language.Info().NativeName), .. Languages.All.Select(l => l.NativeName)],
            place.Language is { } chosen ? Languages.All.ToList().FindIndex(l => l.Language == chosen) + 1 : 0);
        lang.SelectionChanged += (_, _) => _state.Update(index, _state.Places[index].Config with { Language = lang.SelectedIndex <= 0 ? null : Languages.All[lang.SelectedIndex - 1].Language });
        _editor.Children.Add(Row(unit, lang));
    }

    // ---- Tim dia diem ----

    private async Task SearchAsync()
    {
        string query = _search.Text.Trim();
        if (query.Length < 2) { _searchStatus.Text = T("Edit.MinChars"); return; }
        _searchButton.IsEnabled = false;
        _searchStatus.Text = T("Edit.Searching");
        _results.Clear();
        try
        {
            var found = await new GeocodingClient(_http).SearchAsync(query, L.Language.Info().GeocodingCode, 8);
            foreach (var g in found) _results.Add(new GeoItem(g));
            _searchStatus.Text = found.Count == 0 ? T("Edit.NotFound") : T("Edit.Found", found.Count);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OpenMeteoApiException or System.Text.Json.JsonException)
        {
            _searchStatus.Text = T("Edit.SearchFailed", ex.Message);
        }
        finally
        {
            _searchButton.IsEnabled = true;
        }
    }

    /// <summary>Them mo khi chua chon ket qua hoac da du 4 dia diem.</summary>
    public void RefreshAddButton() =>
        _addButton.IsEnabled = _resultList.SelectedItem is GeoItem && _state.Places.Count < WeatherService.MaxPlaces;

    private void AddSelectedResult()
    {
        if (_resultList.SelectedItem is not GeoItem g || _state.Places.Count >= WeatherService.MaxPlaces) return;
        string name = g.Place.Name.Length > AppConfig.MaxDisplayNameLength ? g.Place.Name[..AppConfig.MaxDisplayNameLength] : g.Place.Name;
        string id = "p" + Guid.NewGuid().ToString("N")[..8];
        _state.Places.Add(new PlaceItem(new PlaceConfig(id, name, g.Place.Latitude, g.Place.Longitude, g.Place.TimeZoneId, AppConfig.DefaultMetrics, Appearance: _state.Globals.DefaultAppearance)));
        _state.SelectedIndex = _state.Places.Count - 1;
        _searchStatus.Text = T("Edit.Added", name);
    }

    private sealed record GeoItem(GeoPlace Place)
    {
        public override string ToString() =>
            string.Join(", ", new[] { Place.Name, Place.Admin1, Place.Country }.Where(s => !string.IsNullOrEmpty(s))) +
            $"   ({Place.Latitude:0.###}, {Place.Longitude:0.###})";
    }

    /// <summary>Moi request that tu app (geocoding) duoc ghi vao settings-log.txt de dem quota.</summary>
    private sealed class LoggingHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            try
            {
                var response = await base.SendAsync(request, cancellationToken);
                AppLog.Write($"request HTTP {(int)response.StatusCode} {SafeLog.Target(request.RequestUri)}");
                return response;
            }
            catch (Exception ex)
            {
                AppLog.Write($"request ERROR {ex.GetType().Name} {SafeLog.Target(request.RequestUri)}");
                throw;
            }
        }
    }
}
