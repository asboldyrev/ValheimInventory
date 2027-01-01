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
        internal static string StackLabel(int current,int maximum,bool includeMaximum,bool spaced=false)
            => current<=0 || maximum<=1 ? "" : includeMaximum?current+(spaced?" / ":"/")+maximum:current.ToString();

        // The native hotbar omits the durability indicator for fully
        // repaired items. Broken items still have a visible empty track.
        internal static bool ShowDurability(bool durable,float fraction)
            => durable && !float.IsNaN(fraction) && fraction<1f;

        internal struct DockBounds
        {
            internal readonly float Left,Bottom,Right,Top;
            internal DockBounds(float left,float bottom,float right,float top)
            {Left=left;Bottom=bottom;Right=right;Top=top;}
            internal float Width=>Right-Left;
            internal float Height=>Top-Bottom;
            internal bool Valid=>Width>0 && Height>0;
            internal bool Contains(DockBounds other,float gap)
                =>other.Left>=Left+gap && other.Right<=Right-gap &&
                    other.Bottom>=Bottom+gap && other.Top<=Top-gap;
            internal bool Overlaps(DockBounds other,float gap)
                =>other.Valid && Left<other.Right+gap && Right>other.Left-gap &&
                    Bottom<other.Top+gap && Top>other.Bottom-gap;
        }
        internal struct FoodDock
        {
            internal readonly float X,Y,Size,Step;
            internal readonly string Side;
            internal FoodDock(float x,float y,float size,float step,string side)
            {X=x;Y=y;Size=size;Step=step;Side=side;}
        }
        // Work in the food canvas's actual logical units, but use the
        // original native hotbar's dimensions (converted by the adapter).
        // The sizes never depend on the food setting and never shrink to
        // fit: keep the bottom row level with food and grow upwards.
        internal static bool TryFoodDock(DockBounds screen,DockBounds food,DockBounds meters,
            int columns,int rows,float size,float step,float gap,out FoodDock placement)
        {
            placement=default;
            if(!screen.Valid || !food.Valid || columns<1 || rows<1 || !(size>0) || !(step>=size) || !(gap>0) ||
                float.IsInfinity(size) || float.IsInfinity(step) || float.IsInfinity(gap))return false;
            float width=RowWidth(columns,size,step),height=StripHeight(rows,size,step);
            float bottomAlignedTop=food.Bottom+height;
            if(TryCandidate(food.Right+gap,bottomAlignedTop,"right",out placement))return true;
            if(TryCandidate(food.Left-gap-width,bottomAlignedTop,"left",out placement))return true;
            // Keep the full-size strip anchored to the food even when the
            // meters obstruct both sides; do not make the icons unreadable.
            float left=Math.Max(screen.Left,Math.Min(food.Left,screen.Right-width));
            return TryCandidate(left,food.Top+gap+height,"above",out placement);

            bool TryCandidate(float x,float y,string side,out FoodDock dock)
            {
                dock=default;
                var area=new DockBounds(x,y-height,x+width,y);
                if(!screen.Contains(area,-.01f) || area.Overlaps(food,gap-.01f) || area.Overlaps(meters,gap-.01f))return false;
                dock=new FoodDock(x,y,size,step,side);return true;
            }
        }

        internal struct HudTint
        {
            internal readonly float R,G,B,A;
            internal HudTint(float r,float g,float b,float a) { R=r; G=g; B=b; A=a; }
        }
        // Reject highlights and opaque white input graphics, even when
        // the native prefab exposes them as the first available Image.
        internal static bool IsNeutralHudTint(float r,float g,float b,float a)
        {
            float hi=Math.Max(r,Math.Max(g,b)), lo=Math.Min(r,Math.Min(g,b));
            return a>.08f && hi<=.48f && hi-lo<=.18f;
        }
        internal static HudTint HudTileTint(float r,float g,float b,float a,bool equipped)
        {
            if(equipped) return new HudTint(.25f,.53f,.72f,.62f);
            if(!IsNeutralHudTint(r,g,b,a)) return new HudTint(.15f,.12f,.10f,.48f);
            return new HudTint(r,g,b,Math.Max(.28f,Math.Min(.65f,a)));
        }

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

