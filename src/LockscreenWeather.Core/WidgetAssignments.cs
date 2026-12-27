using System.Text.Json;
using System.Text.Json.Nodes;

namespace LockscreenWeather.Core;

/// <summary>
/// Ban do instance widget -> o (chi so dia diem 0..3), theo THU TU TAO INSTANCE:
/// instance moi nhan o trong nho nhat; instance bi xoa giai phong o. O >= so dia diem -> the "chua co dia diem".
/// Gan theo chi so (khong theo id dia diem): doi thu tu dia diem trong app doi dia diem ma moi o hien.
/// Luu o LocalState/assignments.json. Lop thuan, khong I/O.
/// </summary>
public sealed class WidgetAssignments
{
    public const int MaxSlots = WeatherService.MaxPlaces;

    private readonly Dictionary<string, int> _slots = new();

    public int Count => _slots.Count;

    /// <summary>Theo thu tu o.</summary>
    public IReadOnlyList<KeyValuePair<string, int>> Slots => _slots.OrderBy(kv => kv.Value).ToList();

    public int? SlotOf(string widgetId) => _slots.TryGetValue(widgetId, out int s) ? s : null;

    /// <summary>Gan o trong nho nhat; instance da co o giu nguyen; het o -> null.</summary>
    public int? Assign(string widgetId)
    {
        if (_slots.TryGetValue(widgetId, out int existing)) return existing;
        for (int slot = 0; slot < MaxSlots; slot++)
        {
            if (_slots.ContainsValue(slot)) continue;
            _slots[widgetId] = slot;
            return slot;
        }
        return null;
    }

    public bool Release(string widgetId) => _slots.Remove(widgetId);

    /// <summary>Dong bo voi danh sach instance dang song (host bao lai): bo id chet, gan id song chua co o. True neu co thay doi.</summary>
    public bool Reconcile(IEnumerable<string> liveIds)
    {
        var live = liveIds.ToList();
        bool changed = false;
        foreach (var dead in _slots.Keys.Where(id => !live.Contains(id)).ToList())
            changed |= _slots.Remove(dead);
        foreach (var id in live.Where(id => !_slots.ContainsKey(id)))
            changed |= Assign(id) is not null;
        return changed;
    }

    public string ToJson() => new JsonObject
    {
        ["version"] = 1,
        ["slots"] = new JsonObject(Slots.Select(kv => KeyValuePair.Create<string, JsonNode?>(kv.Key, kv.Value))),
    }.ToJsonString(new JsonSerializerOptions { WriteIndented = true });

    /// <summary>File hong / sai (o ngoai 0..3, trung o) -> ban do rong; provider se reconcile lai tu host.</summary>
    public static WidgetAssignments FromJson(string json)
    {
        var result = new WidgetAssignments();
        try
        {
            if (JsonNode.Parse(json)?["slots"] is not JsonObject slots) return result;
            foreach (var (id, node) in slots)
            {
                int slot = node!.GetValue<int>();
                if (slot is < 0 or >= MaxSlots || result._slots.ContainsValue(slot)) return new WidgetAssignments();
                result._slots[id] = slot;
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return new WidgetAssignments();
        }
        return result;
    }
}
