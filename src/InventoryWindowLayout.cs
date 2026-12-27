using System;

namespace ValheimInventory
{
    // Geometry in native grid-parent units. The optional sidebar holds
    // equipment and four shortcuts per row. The main grid is always themed.
    internal sealed class InventoryWindowLayout
    {
        internal const int QuickColumns = 4;
        internal const int ToolbarCount = 4, MergeButtonIndex = 3;
        internal const int MinSortSize = 0, MaxSortSize = 100, DefaultSortSize = 50;
        internal readonly float GridWidth, GridHeight, EquipmentLeft, EquipmentStep,
            BodyHeight, ContentWidth, HeaderHeight, Padding, Width, Height,
            QuickTop, QuickSize, QuickStep, QuickRowStep, QuickHeight, SidebarLeft, SidebarWidth,
            ArmorWidth, WeightWidth;
        internal readonly int QuickRows, RegularCapacity;
        internal readonly bool ShowEquipment;
        internal readonly float SortX, SortY, SortWidth, SortHeight, SortSize, SortGap, SortButtonX, SortButtonY;
        internal readonly float SortGroupGap, SortToolbarLength, SortDividerOffset, SortDividerThickness, SortDividerLength;
        internal readonly float DetachedSortPadding, DetachedSortWidth, DetachedSortHeight, DetachedSortGap;
        internal InventoryWindowLayout(int columns, int rows, float dx, float dy, float cellWidth,
            float cellHeight, int quickCount, bool showEquipment = true, int sortSize = DefaultSortSize)
        {
            ShowEquipment = showEquipment;
            RegularCapacity = columns * rows - (showEquipment ? SlotLayout.EquipmentCount : 0);
            if (!showEquipment) quickCount = 0;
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
            SidebarWidth = showEquipment ? Math.Max(equipWidth,quickWidth) : 0;
            EquipmentLeft = SidebarLeft+(SidebarWidth-equipWidth)*.5f;
            float equipmentHeight = 2*EquipmentStep+cellHeight;
            // Relative to the full window top, including its compact title row.
            QuickTop = Padding+HeaderHeight+equipmentHeight+dy*.32f;
            QuickHeight = QuickRows > 0 ? (QuickRows-1)*QuickRowStep+QuickSize+dy*.35f : 0;
            BodyHeight = showEquipment ? Math.Max(GridHeight,equipmentHeight+(QuickRows>0 ? dy*.32f+QuickHeight : 0)) : GridHeight;
            ContentWidth = showEquipment ? SidebarLeft+SidebarWidth : GridWidth;
            Width = ContentWidth+2*Padding;
            Height = HeaderHeight+BodyHeight+2*Padding;

            // The maximum is identical to 0.1.24. At the minimum, three
            // buttons plus their two proportionally scaled gaps occupy exactly
            // one native cell width (on unusually wide cells, cap at the max).
            // Preserve the established three-button slider calibration when
            // adding the fourth action, rather than shrink existing buttons.
            float maxGap = dx*.10f;
            float maxSize = Math.Min(dx*.72f,cellHeight*.70f);
            float maxGroupWidth = 3*maxSize+2*maxGap;
            float minScale = Math.Min(1f,cellWidth/maxGroupWidth);
            float amount = Math.Max(MinSortSize,Math.Min(MaxSortSize,sortSize))/(float)MaxSortSize;
            float scale = minScale+(1f-minScale)*amount;
            SortSize = maxSize*scale;
            SortGap = maxGap*scale;
            // The first three buttons are sorting modes; the fourth changes
            // stack quantities. Introduce a proportionally wider group gap,
            // without altering the established button size or sorting pitch.
            SortGroupGap = SortGap*2.4f;
            SortDividerThickness = SortGap*.18f;
            SortDividerLength = SortSize*.70f;
            SortDividerOffset = SortButtonOffset(MergeButtonIndex-1)+SortSize+(SortGroupGap-SortDividerThickness)*.5f;
            SortToolbarLength = SortButtonOffset(ToolbarCount-1)+SortSize;
            DetachedSortPadding=Padding*scale;
            DetachedSortWidth=SortSize+2*DetachedSortPadding;
            DetachedSortHeight=SortToolbarLength+2*DetachedSortPadding;
            DetachedSortGap=maxGap;
            if (showEquipment)
            {
                // The last six native cells are represented in the sidebar;
                // use their vacant last-row footprint, not actual storage.
                int blankStart = Math.Max(0,columns-SlotLayout.EquipmentCount);
                SortX = Padding+blankStart*dx;
                SortY = Padding+HeaderHeight+(rows-1)*dy;
                SortWidth = GridWidth-blankStart*dx;
                SortHeight = cellHeight;
                SortButtonX = SortWidth-SortToolbarLength;
                SortButtonY = SortHeight-SortSize;
            }
            else
            {
                // A compact independent vertical toolbar aligned to the top
                // of the bag. It never occupies storage or chest space.
                SortX = Width+DetachedSortGap;
                SortY = 0;
                SortWidth = DetachedSortWidth;
                SortHeight = DetachedSortHeight;
                SortButtonX = SortButtonY = DetachedSortPadding;
            }
        }

        // Shared by inline and detached toolbar and its hover hints.
        internal float SortButtonOffset(int index)
            => index*(SortSize+SortGap)+(index>=MergeButtonIndex?SortGroupGap-SortGap:0f);

        internal static float WeightFraction(float current, float maximum)
            => maximum > 0f && !float.IsNaN(current) && !float.IsNaN(maximum)
                ? Math.Max(0f, Math.Min(1f, current / maximum)) : 0f;
        
        internal static bool Overweight(float current,float maximum)
            => maximum > 0 && current > maximum;
    }
}
