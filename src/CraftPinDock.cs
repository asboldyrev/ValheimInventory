using System;
using System.Collections.Generic;

namespace ValheimInventory
{
    // Geometry is in crafting logical units, with the origin at the top-left
    // of the root canvas. Every candidate reserves the largest page height,
    // keeping the dock still when a completed recipe disappears.
    internal static class CraftPinDock
    {
        internal const float Gap=7,PreferredWidth=324,MinWidth=240;
        internal const float Pad=7,Head=29,RowHeight=42,Foot=27,MaterialRowHeight=30,MaterialHead=17,NoteHeight=22,SetRowHeight=36,SetSaveHeight=30,SetDialogBody=66;
        internal struct Area
        {
            internal readonly float X,Y,Width,Height;
            internal Area(float x,float y,float width,float height){X=x;Y=y;Width=width;Height=height;}
            internal float Right=>X+Width;
            internal float Bottom=>Y+Height;
            internal bool Valid=>Width>0&&Height>0;
            internal bool Contains(Area a)=>a.X>=X-.01f&&a.Y>=Y-.01f&&a.Right<=Right+.01f&&a.Bottom<=Bottom+.01f;
            internal bool Overlaps(Area a,float gap=0)=>X<a.Right+gap-.01f&&Right>a.X-gap+.01f&&Y<a.Bottom+gap-.01f&&Bottom>a.Y-gap+.01f;
            internal Area Intersect(Area a)
            {
                float x=Math.Max(X,a.X),y=Math.Max(Y,a.Y);
                return new Area(x,y,Math.Max(0,Math.Min(Right,a.Right)-x),Math.Max(0,Math.Min(Bottom,a.Bottom)-y));
            }
            internal bool Nearly(Area a)=>Math.Abs(X-a.X)<.25f&&Math.Abs(Y-a.Y)<.25f&&Math.Abs(Width-a.Width)<.25f&&Math.Abs(Height-a.Height)<.25f;
        }
        internal struct Placement
        {
            internal readonly Area Bounds;
            internal readonly int Capacity;
            internal readonly bool InDescription;
            internal Placement(Area bounds,int capacity,bool inDescription){Bounds=bounds;Capacity=capacity;InDescription=inDescription;}
        }
        internal static int MaterialCapacity(int capacity,bool note)
            =>Math.Max(1,Math.Min(6,(int)Math.Floor((capacity*RowHeight-MaterialHead-(note?NoteHeight:0))/MaterialRowHeight)));
        internal static float ReservedHeight(int capacity)
        {
            float recipe=capacity*RowHeight;
            float materials=Math.Max(MaterialHead+MaterialCapacity(capacity,false)*MaterialRowHeight,
                MaterialHead+MaterialCapacity(capacity,true)*MaterialRowHeight+NoteHeight);
            float sets=Math.Max(SetDialogBody,capacity*SetRowHeight+SetSaveHeight);
            return 2*Pad+Head+Foot+Math.Max(sets,Math.Max(recipe,materials));
        }
        private static float Clamp(float value,float min,float max)=>Math.Max(min,Math.Min(max,value));
        internal static bool TryPlace(Area screen,Area station,IReadOnlyList<Area> occupied,Area description,
            IReadOnlyList<Area> descriptionObstacles,out Placement placement)
        {
            placement=default;
            if(!screen.Valid||!station.Valid)return false;
            // Keep the bottom input/help strip free as well as screen edges.
            var safe=new Area(screen.X+Gap,screen.Y+Gap,screen.Width-2*Gap,screen.Height-Gap-44);
            if(!safe.Valid)return false;
            if(TryRegion(safe,station,occupied,false,out placement))return true;
            // Last resort: a measured section of the selected recipe's
            // description, never its title, materials, list or craft button.
            var body=safe.Intersect(description);
            return body.Valid&&TryRegion(body,station,descriptionObstacles,true,out placement);
        }
        private static bool TryRegion(Area region,Area station,IReadOnlyList<Area> occupied,bool inDescription,out Placement placement)
        {
            placement=default;
            if(region.Width<MinWidth||region.Height<ReservedHeight(1))return false;
            // Prefer a complete page, then the original button and name width.
            // A narrow window pages its contents; UI cells are never scaled down.
            float full=Math.Min(PreferredWidth,region.Width);
            var widths=new List<float>();
            for(float w=full;w>MinWidth;w-=20)widths.Add(w);
            widths.Add(MinWidth);
            for(int count=5;count>=1;count--)
            {
                float height=ReservedHeight(count);
                if(height>region.Height)continue;
                foreach(float width in widths)
                {
                    if(width>region.Width)continue;
                    float right=region.Right-width,bottom=region.Bottom-height;
                    var xs=new List<float>{station.X-width-Gap,station.Right+Gap,station.X,region.X,right};
                    var ys=new List<float>{station.Y,station.Bottom+Gap,station.Y-height-Gap,region.Y,bottom};
                    foreach(var obstacle in occupied)
                    {
                        if(!obstacle.Valid)continue;
                        xs.Add(obstacle.X-width-Gap);xs.Add(obstacle.Right+Gap);
                        ys.Add(obstacle.Y-height-Gap);ys.Add(obstacle.Bottom+Gap);
                    }
                    float best=float.MaxValue;Area chosen=default;
                    foreach(float rawX in xs)
                    {
                        float x=Clamp(rawX,region.X,right);
                        foreach(float rawY in ys)
                        {
                            float y=Clamp(rawY,region.Y,bottom);
                            var candidate=new Area(x,y,width,height);
                            bool free=true;
                            foreach(var obstacle in occupied)
                                if(obstacle.Valid&&candidate.Overlaps(obstacle,Gap)){free=false;break;}
                            if(!free)continue;
                            // Prefer the station's left side and its top edge.
                            // The nearest legal position below a protruding
                            // repair button wins over covering another window.
                            float distanceX=Math.Abs(station.X-candidate.Right);
                            float distanceY=Math.Abs(station.Y-y);
                            float side=candidate.Right<=station.X?0:80;
                            float score=distanceX+distanceY*.35f+side;
                            if(inDescription)score=Math.Abs(region.Right-candidate.Right)+distanceY*.35f;
                            if(score<best){best=score;chosen=candidate;}
                        }
                    }
                    if(chosen.Valid){placement=new Placement(chosen,count,inDescription);return true;}
                }
            }
            return false;
        }
    }
}
