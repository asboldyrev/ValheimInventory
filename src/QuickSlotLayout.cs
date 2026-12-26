using System;

namespace ValheimInventory
{
    internal enum QuickSlotHudPosition { Top, Bottom }

    // Geometry is expressed in the receiving HUD parent's local UI units.
    // Unity adapters measure actual native widget bounds before applying it.
    internal static class QuickSlotLayout
    {
        // Native HUDs may show the current count or current/maximum. Keep
        // single stackable items visible (1), and never invent a quantity
        // for an empty slot or a non-stackable tool.
        internal static string StackLabel(int current,int maximum,bool includeMaximum)
            => current<=0 || maximum<=1 ? "" : includeMaximum?current+"/"+maximum:current.ToString();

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
