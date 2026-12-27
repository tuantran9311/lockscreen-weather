namespace LockscreenWeather.Core.Tests;

// assigns widget instance -> slot (place index) in the order the instances were created; stored in LocalState/assignments.json.
public class WidgetAssignmentsTests
{
    [Fact]
    public void Instances_get_slots_in_creation_order()
    {
        var a = new WidgetAssignments();

        Assert.Equal(0, a.Assign("w1"));
        Assert.Equal(1, a.Assign("w2"));
        Assert.Equal(2, a.Assign("w3"));
    }

    [Fact]
    public void Assigning_the_same_instance_again_keeps_its_slot()
    {
        var a = new WidgetAssignments();
        a.Assign("w1");
        a.Assign("w2");

        Assert.Equal(0, a.Assign("w1"));
        Assert.Equal(2, a.Count);
    }

    [Fact]
    public void Deleted_instance_frees_its_slot_for_the_next_new_instance()
    {
        var a = new WidgetAssignments();
        a.Assign("w1");
        a.Assign("w2");
        a.Assign("w3");

        a.Release("w2");

        Assert.Null(a.SlotOf("w2"));
        Assert.Equal(1, a.Assign("w4")); // lowest free slot
        Assert.Equal(3, a.Assign("w5"));
    }

    [Fact]
    public void A_fifth_instance_gets_no_slot()
    {
        var a = new WidgetAssignments();
        foreach (var id in new[] { "w1", "w2", "w3", "w4" }) a.Assign(id);

        Assert.Null(a.Assign("w5"));
        Assert.Null(a.SlotOf("w5"));
    }

    [Fact]
    public void Reconcile_drops_dead_instances_and_assigns_live_ones_that_have_no_slot()
    {
        var a = new WidgetAssignments();
        a.Assign("w1");
        a.Assign("w2");
        a.Assign("w3");

        bool changed = a.Reconcile(["w3", "w1", "w9"]);

        Assert.True(changed);
        Assert.Equal(0, a.SlotOf("w1"));
        Assert.Null(a.SlotOf("w2"));
        Assert.Equal(2, a.SlotOf("w3"));
        Assert.Equal(1, a.SlotOf("w9"));
        Assert.False(a.Reconcile(["w1", "w3", "w9"]));
    }

    [Fact]
    public void Map_round_trips_through_json()
    {
        var a = new WidgetAssignments();
        a.Assign("w1");
        a.Assign("w2");
        a.Release("w1");

        var back = WidgetAssignments.FromJson(a.ToJson());

        Assert.Null(back.SlotOf("w1"));
        Assert.Equal(1, back.SlotOf("w2"));
        Assert.Equal([("w2", 1)], back.Slots.Select(kv => (kv.Key, kv.Value)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ hong")]
    [InlineData("""{ "version": 1, "slots": { "w1": 7 } }""")]
    [InlineData("""{ "version": 1, "slots": { "w1": 0, "w2": 0 } }""")]
    public void Broken_or_invalid_file_starts_an_empty_map_instead_of_throwing(string json)
    {
        var a = WidgetAssignments.FromJson(json);

        Assert.Equal(0, a.Count);
    }
}
