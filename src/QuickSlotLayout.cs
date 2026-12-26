using System;

namespace ValheimInventory
{
    internal enum QuickSlotHudPosition { Top, Bottom }
    internal enum QuickSlotHudRows { One=1, Two=2 }

    // Geometry is expressed in the receiving HUD parent's local UI units.
    // Unity adapters measure actual native widget bounds before applying it.
    internal static class QuickSlotLayout
    {
        // Native HUDs may show the current count or current/maximum. Keep
        // single stackable items visible (1), and never invent a quantity
        // for an empty slot or a non-stackable tool.
        internal static string StackLabel(int current,int maximum,bool includeMaximum)
            => current<=0 || maximum<=1 ? "" : includeMaximum?current+"/"+maximum:current.ToString();

        // In the two-row HUD, keep the first row at most one cell longer
        // than the second (8 -> 4+4, 5 -> 3+2). A single slot stays one row.
        internal static int HudColumns(int count,QuickSlotHudRows rows)
            => count<=0 ? 0 : rows==QuickSlotHudRows.Two ? (count+1)/2 : count;
        internal static int RowCount(int count,int columns)
            => count<=0 || columns<=0 ? 0 : (count+columns-1)/columns;
        internal static float StripHeight(int rows,float size,float rowStep)
            => rows<=0 ? 0f : size+(rows-1)*rowStep;
        // The bottom row retains the old guardian-power alignment; extra
        // rows grow up rather than off the bottom edge of the screen.
        internal static float BottomTop(float center,float size,float rowStep,int rows)
            => CenteredTop(center,size)+Math.Max(0,rows-1)*rowStep;

        internal static float RowWidth(int count,float size,float step)
            => count <= 0 ? 0f : size+(count-1)*step;
        internal static float PanelWidth(int count,float size,float step,float padding)
            => Math.Max(218f,RowWidth(count,size,step)+2f*padding);
        internal static float Below(float nativeBottom,float gap) => nativeBottom-gap;
        internal static float Beside(float nativeRight,float gap) => nativeRight+gap;
        internal static float CenteredTop(float center,float size) => center+size*.5f;
        internal static float FitScale(float requestedWidth,float available)
            => requestedWidth <= 0f ? 1f : Math.Max(0f,Math.Min(1f,available/requestedWidth));
    }
}
