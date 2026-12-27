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
        internal ScrollGeometry ScrollArea(float viewportHeight,float nativeListHeight,float nativeContentHeight,float listScale)
        {
            if(viewportHeight<=0 || listScale<=0 || float.IsNaN(viewportHeight) || float.IsInfinity(viewportHeight) ||
                float.IsNaN(listScale) || float.IsInfinity(listScale))throw new ArgumentOutOfRangeException();
            // The four units are the two-unit margins above/below the cards.
            // Preserve the difference between the native list and its outer
            // scroll content, after converting the list height to content units.
            float padding=nativeContentHeight-nativeListHeight*listScale;
            float needed=Height+4;
            float natural=padding+needed*listScale;
            bool fits=natural<=viewportHeight;
            float listHeight=Math.Max(needed,(viewportHeight-padding)/listScale);
            float contentHeight=Math.Max(viewportHeight,padding+listHeight*listScale);
            return new ScrollGeometry(listHeight,contentHeight,fits);
        }
        internal readonly struct ScrollGeometry
        {
            internal readonly float ListHeight, ContentHeight;
            internal readonly bool Fits;
            internal ScrollGeometry(float listHeight,float contentHeight,bool fits)
            {ListHeight=listHeight;ContentHeight=contentHeight;Fits=fits;}
        }
        internal float X(int index)=>(index%Columns)*(Cell+Gap);
        internal float Y(int index)=>(index/Columns)*(Cell+Gap);
    }
}
