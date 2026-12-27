using System;

namespace ValheimInventory
{
    internal enum CraftRecipeView { List, Grid }

    // Pure geometry, independent of the recipe data and the game's scroll logic.
    internal readonly struct CraftRecipeLayout
    {
        internal readonly int Columns, Rows;
        internal readonly float Cell, Gap, Height;
        internal CraftRecipeLayout(int count,float width)
        {
            if(count<0 || width<=0 || float.IsNaN(width) || float.IsInfinity(width))
                throw new ArgumentOutOfRangeException();
            Gap=3;
            Columns=Math.Max(1,Math.Min(5,(int)Math.Floor((width+Gap)/(48+Gap))));
            Cell=(width-(Columns-1)*Gap)/Columns;
            Rows=(count+Columns-1)/Columns;
            Height=Rows==0?0:Rows*Cell+(Rows-1)*Gap;
        }
        internal float X(int index)=>(index%Columns)*(Cell+Gap);
        internal float Y(int index)=>(index/Columns)*(Cell+Gap);
    }
}
