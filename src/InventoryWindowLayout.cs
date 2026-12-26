using System;

namespace ValheimInventory
{
    // Geometry in native grid-parent units. Equipment is always visible;
    // four shortcuts per row, beneath the native equipment cells.
    internal sealed class InventoryWindowLayout
    {
        internal const int QuickColumns = 4;
        internal readonly float GridWidth, GridHeight, EquipmentLeft, EquipmentStep,
            BodyHeight, ContentWidth, HeaderHeight, Padding, Width, Height,
            QuickTop, QuickSize, QuickStep, QuickRowStep, QuickHeight, SidebarLeft, SidebarWidth,
            ArmorWidth, WeightWidth;
        internal readonly int QuickRows;
        internal InventoryWindowLayout(int columns, int rows, float dx, float dy, float cellWidth,
            float cellHeight, int quickCount)
        {
            Padding = dx * .14f;
            HeaderHeight = dy * .57f;
            GridWidth = (columns - 1) * dx + cellWidth;
            GridHeight = (rows - 1) * dy + cellHeight;
            ArmorWidth=Math.Min(dx*1.72f,GridWidth*.24f);
            WeightWidth=Math.Min(dx*2.65f,GridWidth*.35f);
            SidebarLeft = GridWidth + dx * .42f;
            EquipmentStep = dy;
            QuickSize = Math.Min(cellWidth,cellHeight);
            QuickStep = dx; QuickRowStep = dy;
            QuickRows = quickCount <= 0 ? 0 : (quickCount + QuickColumns - 1) / QuickColumns;
            float equipWidth = dx + cellWidth;
            float quickWidth = quickCount > 0 ? (Math.Min(QuickColumns,quickCount)-1)*dx+QuickSize : 0f;
            SidebarWidth = Math.Max(equipWidth,quickWidth);
            EquipmentLeft = SidebarLeft+(SidebarWidth-equipWidth)*.5f;
            float equipmentHeight = 2*EquipmentStep+cellHeight;
            // Relative to the full window top, including its compact title row.
            QuickTop = Padding+HeaderHeight+equipmentHeight+dy*.32f;
            QuickHeight = QuickRows > 0 ? (QuickRows-1)*QuickRowStep+QuickSize+dy*.35f : 0;
            BodyHeight = Math.Max(GridHeight,equipmentHeight+(QuickRows>0 ? dy*.32f+QuickHeight : 0));
            ContentWidth = SidebarLeft+SidebarWidth;
            Width = ContentWidth+2*Padding;
            Height = HeaderHeight+BodyHeight+2*Padding;
        }

        internal static float WeightFraction(float current, float maximum)
            => maximum > 0f && !float.IsNaN(current) && !float.IsNaN(maximum)
                ? Math.Max(0f, Math.Min(1f, current / maximum)) : 0f;
        
        internal static bool Overweight(float current,float maximum)
            => maximum > 0 && current > maximum;
    }
}
