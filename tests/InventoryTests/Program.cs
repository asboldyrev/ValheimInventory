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
