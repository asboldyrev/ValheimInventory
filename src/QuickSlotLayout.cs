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
        // Work in the actual food canvas's logical units. Prefer the
        // top-aligned strip at the right of the food column; if the player
        // meters or screen edge obstruct it, try directly above the column.
        // Preserve the user's one/two-row shape and never overlap food or
        // the actual visible player resource geometry.
        internal static bool TryFoodDock(DockBounds screen,DockBounds food,DockBounds meters,
            int columns,int rows,out FoodDock placement)
        {
            placement=default;
            if(!screen.Valid || !food.Valid || columns<1 || rows<1 || food.Width<24)return false;
            float baseSize=food.Width,gap=Math.Max(4f,baseSize*.075f);
            for(int i=20;i>=11;i--)
            {
                float size=baseSize*i/20f,step=size+gap;
                if(size<24)break;
                float width=RowWidth(columns,size,step),height=StripHeight(rows,size,step);
                if(TryCandidate(food.Right+gap,food.Top,width,height,size,step,"right",out placement))return true;
                // Keep the upper strip anchored to the food even when the
                // food is close to the right edge; clamp only horizontally.
                float left=Math.Max(screen.Left+gap,Math.Min(food.Left,screen.Right-gap-width));
                if(TryCandidate(left,food.Top+gap+height,width,height,size,step,"above",out placement))return true;
                if(TryCandidate(food.Left-gap-width,food.Top,width,height,size,step,"left",out placement))return true;
            }
            return false;

            bool TryCandidate(float x,float y,float width,float height,float size,float step,string side,out FoodDock dock)
            {
                dock=default;
                var area=new DockBounds(x,y-height,x+width,y);
                if(!screen.Contains(area,gap) || area.Overlaps(food,gap-.01f) || area.Overlaps(meters,gap-.01f))return false;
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

