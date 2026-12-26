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
    }
}
