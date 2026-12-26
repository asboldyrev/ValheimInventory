using System;

namespace ValheimInventory
{
    // Geometry in native grid-parent units, measured from the first ordinary cell.
    internal sealed class InventoryWindowLayout
    {
        internal readonly float GridWidth, GridHeight, EquipmentLeft, EquipmentStep,
            BodyHeight, ContentWidth, HeaderHeight, Padding, Width, Height,
            QuickTop, QuickSize, QuickStep, ArmorWidth, WeightWidth;
        internal InventoryWindowLayout(int columns, int rows, float dx, float dy, float cellWidth,
            float cellHeight, bool collapsed, int quickCount)
        {
            Padding = dx * .14f;
            HeaderHeight = dy * 1.08f;
            ArmorWidth=Math.Min(dx*1.90f,((columns-1)*dx+cellWidth)*.37f);
            WeightWidth=Math.Min(dx*2.90f,((columns-1)*dx+cellWidth)-ArmorWidth-dx*.12f);
            GridWidth = (columns - 1) * dx + cellWidth;
            GridHeight = (rows - 1) * dy + cellHeight;
            EquipmentLeft = GridWidth + dx * .42f;
            EquipmentStep = dy * 1.20f;
            float equipmentHeight = 2 * EquipmentStep + cellHeight + dy * .20f;
            ContentWidth = collapsed ? GridWidth : EquipmentLeft + dx + cellWidth;
            BodyHeight = collapsed ? GridHeight : Math.Max(GridHeight, equipmentHeight);
            QuickSize = Math.Min(cellWidth,cellHeight);
            QuickStep = dx;
            float quickWidth = quickCount > 0 ? (quickCount - 1) * QuickStep + QuickSize : 0f;
            ContentWidth = Math.Max(ContentWidth, quickWidth);
            QuickTop = HeaderHeight + BodyHeight + Padding + dy * .28f;
            Width = ContentWidth + 2 * Padding;
            Height = quickCount > 0 ? QuickTop + QuickSize + dy * .50f + Padding
                : HeaderHeight + BodyHeight + 2 * Padding;
        }

        internal static bool MayCollapse(bool requested, bool dragging, bool gamepad, bool overflow)
            => requested && !dragging && !gamepad && !overflow;

        internal static float WeightFraction(float current, float maximum)
            => maximum > 0f && !float.IsNaN(current) && !float.IsNaN(maximum)
                ? Math.Max(0f, Math.Min(1f, current / maximum)) : 0f;
    }
}
