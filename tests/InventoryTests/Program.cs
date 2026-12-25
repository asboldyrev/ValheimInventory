using System.Linq;
using System;
using ValheimInventory;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
foreach (int rows in new[] { 4, 5, 6, 9 })
{
    var layout = new SlotLayout(8, rows);
    Check(layout.Capacity == 8 * rows, "Capacity");
    Check(layout.RegularCapacity == 8 * rows - 6, "Regular capacity");
    int count = 0;
    for (int y = 0; y < rows; y++)
        for (int x = 0; x < 8; x++)
            if (layout.IsEquipmentCell(x, y)) count++;
    Check(count == 6, "Exactly six equipment cells");
    for (int i = 0; i < SlotLayout.EquipmentCount; i++)
    {
        layout.EquipmentCell(i, out int x, out int y);
        Check(x == i + 2 && y == rows - 1, "Equipment coordinates");
        Check(layout.IsEquipmentCell(x, y), "Equipment classification");
    }
    Check(!layout.Contains(-1, 0) && !layout.Contains(8, 0) && !layout.Contains(0, rows), "Bounds");
    Check(!layout.IsEquipmentCell(0, rows), "Out of bounds");
}
try { _ = new SlotLayout(0, 4); throw new Exception("Invalid dimensions accepted"); }
catch (ArgumentOutOfRangeException) { }
try { _ = new SlotLayout(1, 1); throw new Exception("Small layout accepted"); }
catch (ArgumentException) { }
Console.WriteLine("Inventory layout tests passed.");

foreach (int rows in new[] { 4, 6, 9 })
{
    int capacity = rows * 8, start = capacity - 6;
    var random = new Random(rows);
    for (int trial = 0; trial < 400; trial++)
    {
        int count = random.Next(6, capacity + 1);
        int[] kinds = Enumerable.Range(0, count).Select(i => i < 6 ? i : -1).ToArray();
        int[] input = Enumerable.Range(0, capacity).Select(i => i < count ? i : -1).OrderBy(_ => random.Next()).ToArray();
        var output = EquipmentOrder.Arrange(input, kinds, 8);
        Check(output.Where(i => i >= 0).OrderBy(i => i).SequenceEqual(Enumerable.Range(0, count)), "No items lost or duplicated");
        for (int i = 0; i < 6; i++) Check(output[start + i] == i, "Correct worn slot");
        Check(output.SequenceEqual(EquipmentOrder.Arrange(output, kinds, 8)), "Stable arrangement");
    }
    int[] full = Enumerable.Range(0, capacity).ToArray();
    int[] allOrdinary = Enumerable.Repeat(-1, capacity).ToArray();
    Check(full.SequenceEqual(EquipmentOrder.Arrange(full, allOrdinary, 8)), "Full overflow preserved");
    int[] partial = Enumerable.Repeat(-1, capacity).ToArray();
    partial[start] = 0;
    var moved = EquipmentOrder.Arrange(partial, new[] {-1}, 8);
    Check(moved[8] == 0 && moved[start] == -1, "Unequipped item moved out");
}
Console.WriteLine("Equipment order tests passed.");

var privateChanged = new PrivateChanged();
var notifier = NativeInventoryChanged.Resolve(typeof(PrivateChanged));
Check(notifier != null, "Private optional Changed resolved");
notifier.Notify(privateChanged);
Check(privateChanged.Calls == 1 && privateChanged.First && !privateChanged.Second, "Native defaults forwarded");
notifier.Notify(privateChanged);
Check(privateChanged.Calls == 2, "Repeated private invocation");
var legacy = new LegacyChanged();
NativeInventoryChanged.Resolve(typeof(LegacyChanged)).Notify(legacy);
Check(legacy.Calls == 1, "Legacy zero-argument invocation");
Check(NativeInventoryChanged.Resolve(typeof(UnknownChanged)) == null, "Unknown signature rejected");
Console.WriteLine("Native notification tests passed.");

Check(EquipmentDragRules.Decide(true,true,-1,0,0,false,true,0,true,false)==DragDecision.EquipDragged,"Replace helmet");
Check(EquipmentDragRules.Decide(true,true,-1,0,-1,false,false,-1,false,false)==DragDecision.Reject,"Reject material");
Check(EquipmentDragRules.Decide(true,true,-1,0,1,false,false,-1,false,false)==DragDecision.Reject,"Reject wrong equipment");
Check(EquipmentDragRules.Decide(true,true,0,-1,0,true,false,-1,false,false)==DragDecision.UnequipDragged,"Drag to unequip");
Check(EquipmentDragRules.Decide(true,true,0,-1,0,true,true,0,false,false)==DragDecision.EquipTarget,"Swap equip from paperdoll");
Check(EquipmentDragRules.Decide(true,true,0,-1,0,true,true,-1,false,false)==DragDecision.Reject,"Prevent swapping material into paperdoll");
Check(EquipmentDragRules.Decide(false,true,-1,0,0,false,false,-1,false,false)==DragDecision.Reject,"Container equip deferred");
Check(EquipmentDragRules.Decide(true,false,0,-1,0,true,false,-1,false,false)==DragDecision.Native,"Native transfer to empty chest");
Check(EquipmentDragRules.Decide(true,true,0,0,0,true,true,0,true,true)==DragDecision.Native,"Cancel same-cell drag");
Console.WriteLine("Equipment drag decision tests passed.");

sealed class PrivateChanged
{
    public int Calls;
    public bool First, Second;
    private void Changed(bool first = true, bool second = false)
    { Calls++; First = first; Second = second; }
}
sealed class LegacyChanged
{
    public int Calls;
    private void Changed() { Calls++; }
}
sealed class UnknownChanged
{
    private void Changed(bool first, bool second) { }
}
