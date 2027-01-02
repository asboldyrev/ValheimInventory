using System;
using System.Collections.Generic;

namespace ValheimInventory
{
    // All coordinates are top-left logical units in the tracker canvas.
    // No unsafe description fallback: this passive HUD may simply hide.
    internal static class RecipeTrackerLayout
    {
        internal enum Context { Gameplay,Inventory,Station,Building }
        internal const float Gap=7,Pad=6,Header=24,Row=25,Note=18,Width=260,MinWidth=215;
        internal const int MaxRows=9;
        internal struct Placement
        {
            internal readonly CraftPinDock.Area Bounds;
            internal readonly int Rows;
            internal Placement(CraftPinDock.Area bounds,int rows){Bounds=bounds;Rows=rows;}
        }
        internal static float Height(int rows,int total,int omitted)
            =>2*Pad+Header+rows*Row+(total>rows?Note:0)+(omitted>0?Note:0);
        private static float Clamp(float x,float min,float max)=>Math.Max(min,Math.Min(max,x));
        internal static bool TryPlace(CraftPinDock.Area screen,IReadOnlyList<CraftPinDock.Area> occupied,
            CraftPinDock.Area anchor,Context context,int total,int omitted,out Placement placement)
        {
            placement=default;total=Math.Max(1,total);
            // Notifications and the native bottom control hints have no stable
            // rect across all versions. Keep clearance even when not rendered.
            var safe=new CraftPinDock.Area(screen.X+Gap,screen.Y+34,screen.Width-2*Gap,screen.Height-34-46);
            if(!safe.Valid||safe.Width<MinWidth)return false;
            foreach(var obstacle in occupied)
                if(obstacle.Valid&&obstacle.Contains(safe))return false;
            float full=Math.Min(Width,safe.Width);
            var widths=full>MinWidth+.1f?new[]{full,MinWidth}:new[]{MinWidth};
            bool alignToMap=context==Context.Gameplay&&anchor.Valid;
            // Prefer a right-aligned panel beneath the map (and any legend),
            // even if fewer rows fit. Only then try another free dock.
            for(int pass=0;pass<(alignToMap?2:1);pass++)
            for(int rows=Math.Min(MaxRows,total);rows>=1;rows--)
            {
                float height=Height(rows,total,omitted);
                if(height>safe.Height)continue;
                foreach(float width in widths)
                {
                    float right=safe.Right-width,bottom=safe.Bottom-height;
                    float targetX=right,targetY=safe.Y+safe.Height*.18f;
                    if(anchor.Valid)
                    {
                        if(context==Context.Station){targetX=anchor.X-width-Gap;targetY=anchor.Y;}
                        else if(context==Context.Inventory||context==Context.Building)
                        {targetX=anchor.Right+Gap;targetY=anchor.Y;}
                        else {targetX=anchor.Right-width;targetY=anchor.Bottom+Gap;}
                    }
                    targetX=Clamp(targetX,safe.X,right);targetY=Clamp(targetY,safe.Y,bottom);
                    var xs=new HashSet<float>{safe.X,right,targetX};
                    var ys=new HashSet<float>{safe.Y,bottom,targetY};
                    foreach(var obstacle in occupied)
                    {
                        if(!obstacle.Valid)continue;
                        xs.Add(Clamp(obstacle.X-width-Gap,safe.X,right));
                        xs.Add(Clamp(obstacle.Right+Gap,safe.X,right));
                        ys.Add(Clamp(obstacle.Y-height-Gap,safe.Y,bottom));
                        ys.Add(Clamp(obstacle.Bottom+Gap,safe.Y,bottom));
                    }
                    float best=float.MaxValue;CraftPinDock.Area chosen=default;
                    foreach(float x in xs)
                        foreach(float y in ys)
                        {
                            if(alignToMap&&pass==0&&(Math.Abs(x+width-anchor.Right)>.01f||y<anchor.Bottom+Gap-.01f))continue;
                            var candidate=new CraftPinDock.Area(x,y,width,height);
                            bool free=true;
                            foreach(var obstacle in occupied)
                                if(obstacle.Valid&&candidate.Overlaps(obstacle,Gap)){free=false;break;}
                            if(!free)continue;
                            float score=Math.Abs(x-targetX)+Math.Abs(y-targetY)*.65f;
                            // Deterministic preference on equal distances.
                            if(score<best-.001f||(Math.Abs(score-best)<.001f&&
                                (y<chosen.Y-.001f||Math.Abs(y-chosen.Y)<.001f&&x<chosen.X)))
                            {best=score;chosen=candidate;}
                        }
                    if(chosen.Valid){placement=new Placement(chosen,rows);return true;}
                }
            }
            return false;
        }
    }
}
