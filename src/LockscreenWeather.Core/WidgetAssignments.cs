using System.Text.Json;
using System.Text.Json.Nodes;

namespace LockscreenWeather.Core;

/// <summary>
/// Map widget instance -> slot (place index 0..3), in the ORDER THE INSTANCES WERE CREATED:
/// a new instance gets the lowest free slot; a deleted instance frees its slot. Slot >= number of places -> the "no place yet" card.
/// Assigned by index (not by place id): reordering the places in the app changes which place each slot shows.
/// Stored in LocalState/assignments.json. Pure class, no I/O.
/// </summary>
public sealed class WidgetAssignments
{
    public const int MaxSlots = WeatherService.MaxPlaces;

    private readonly Dictionary<string, int> _slots = new();

    public int Count => _slots.Count;

    /// <summary>In slot order.</summary>
    public IReadOnlyList<KeyValuePair<string, int>> Slots => _slots.OrderBy(kv => kv.Value).ToList();

    public int? SlotOf(string widgetId) => _slots.TryGetValue(widgetId, out int s) ? s : null;

    /// <summary>Assigns the lowest free slot; an instance that already has a slot keeps it; no slot left -> null.</summary>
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

    /// <summary>Syncs with the list of live instances (reported by the host): drops dead ids, assigns live ids without a slot. True if anything changed.</summary>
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

    /// <summary>File broken / wrong (slot outside 0..3, duplicate slot) -> empty map; the provider reconciles it again from the host.</summary>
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
