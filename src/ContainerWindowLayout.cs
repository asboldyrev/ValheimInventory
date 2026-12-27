using System;

namespace ValheimInventory
{
    // Geometry derived exclusively from the fixed container background/viewport,
    // never from the positions or number of currently scrolled content cells.
    internal static class ContainerWindowLayout
    {
        internal readonly struct Dock
        {
            internal readonly float Left, Top, Width, Height, ViewportReduction;
            internal Dock(float left,float top,float width,float height,float reduction)
            { Left=left; Top=top; Width=width; Height=height; ViewportReduction=reduction; }
        }
        internal static Dock Below(float bagLeft,float bagBottom,float bagWidth,
            float nativeHeight,float canvasBottom,float bottomMargin,float minimumHeight)
        {
            float available=Math.Max(0,bagBottom-canvasBottom-bottomMargin);
            float natural=Math.Max(0,nativeHeight);
            float height=Math.Min(natural,available);
            if(height<minimumHeight) height=0;
            return new Dock(bagLeft,bagBottom,bagWidth,height,Math.Max(0,natural-height));
        }
        // All widths here are in one coordinate system (root canvas units).
        internal readonly struct Header
        {
            internal readonly float TitleWidth, CountX, CountWidth, WeightX, WeightWidth,
                TakeX, TakeWidth, StackX, StackWidth, ActionOffset, Height;
            internal bool TwoRows => ActionOffset>0;
            internal Header(float titleWidth,float countX,float countWidth,float weightX,float weightWidth,
                float takeX,float takeWidth,float stackX,float stackWidth,float actionOffset,float height)
            { TitleWidth=titleWidth; CountX=countX; CountWidth=countWidth; WeightX=weightX; WeightWidth=weightWidth;
              TakeX=takeX; TakeWidth=takeWidth; StackX=stackX; StackWidth=stackWidth; ActionOffset=actionOffset; Height=height; }
        }

        internal static Header ArrangeHeader(float inner,float px,float py,float preferredTitle,float preferredCount,bool take,bool stack)
        {
            float gap=px*.12f, row=py*.43f;
            float count=Math.Min(px*1.10f,Math.Max(px*.60f,preferredCount));
            float weight=Math.Min(px*1.70f,inner*.28f);
            float takeWidth=take?px*1.70f:0, stackWidth=stack?px*2.30f:0;
            float actionGap=take&&stack?gap:0;
            float actionWidth=takeWidth+stackWidth+actionGap;
            if(actionWidth>inner && actionWidth>0)
            {
                float scale=Math.Max(0,inner-actionGap)/(takeWidth+stackWidth);
                takeWidth*=scale; stackWidth*=scale; actionWidth=takeWidth+stackWidth+actionGap;
            }
            bool wrap=actionWidth>0 && preferredTitle+count+weight+2*gap+gap+actionWidth>inner;
            float weightX=inner-weight-(wrap||actionWidth==0?0:actionWidth+gap);
            float titleWidth=Math.Max(0,Math.Min(preferredTitle,weightX-count-2*gap));
            float stackX=inner-stackWidth;
            float takeX=inner-actionWidth;
            float offset=wrap?row+py*.10f:0;
            return new Header(titleWidth,titleWidth+gap,count,weightX,weight,takeX,takeWidth,stackX,stackWidth,offset,row+offset);
        }

        // Keep the native body budget even when actions wrap. Four rows
        // should fit entirely when the available canvas permits it; larger
        // containers still keep their native vertical scroll.
        internal static float NaturalHeight(float nativeHeight,Header header,float verticalPadding,float pitch,
            float cellHeight,int rows,float nativeContentHeight)
        {
            int visible=Math.Max(1,Math.Min(4,rows));
            float body=(visible-1)*pitch+cellHeight+pitch*.12f;
            // Small/normal containers also need any native content padding;
            // never use the scrolled content's position to derive this height.
            if(rows>0 && rows<=4 && nativeContentHeight>0 && !float.IsInfinity(nativeContentHeight))
                body=Math.Max(body,Math.Min(nativeContentHeight+pitch*.04f,body+pitch));
            return Math.Max(nativeHeight+header.ActionOffset,header.Height+2*verticalPadding+pitch*.12f+body);
        }

        internal static float MainWidth(InventoryWindowLayout layout) => layout.GridWidth+2*layout.Padding;

        // The detached controls have exactly the player toolbar's slider
        // geometry, scaled to canvas coordinates. They never resize the dock.
        internal readonly struct Toolbar
        {
            internal readonly float Left,Top,Width,Height;
            internal Toolbar(float left,float top,float width,float height)
            { Left=left; Top=top; Width=width; Height=height; }
            internal bool Fits(float canvasRight,float canvasBottom)
                => Width>0&&Height>0&&Left+Width<=canvasRight&&Top-Height>=canvasBottom;
        }
        internal static Toolbar ArrangeToolbar(Dock dock,InventoryWindowLayout layout,float sx,float sy)
            => new Toolbar(dock.Left+dock.Width+layout.DetachedSortGap*sx,dock.Top,
                layout.DetachedSortWidth*sx,layout.DetachedSortHeight*sy);

        // Leave the scroll track inside the right padding, outside the actual
        // eight-column grid and beyond the viewport's right clipping edge.
        internal readonly struct GridArea
        {
            internal readonly float Left, Width, TrackLeft, TrackWidth, GridLeft, GridWidth;
            internal GridArea(float left,float width,float trackLeft,float trackWidth,float gridLeft,float gridWidth)
            { Left=left; Width=width; TrackLeft=trackLeft; TrackWidth=trackWidth; GridLeft=gridLeft; GridWidth=gridWidth; }
        }
        internal static GridArea ArrangeGrid(float left,float width,float padding)
        {
            float gridWidth=width-2*padding;
            return new GridArea(left+padding*.5f,gridWidth+padding*.75f,
                left+width-padding*.70f,padding*.60f,left+padding,gridWidth);
        }
    }
}
