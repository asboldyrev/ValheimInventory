using System;

namespace ValheimInventory
{
    internal static class ContainerWindowLayout
    {
        internal readonly struct Placement
        {
            internal readonly bool Beside;
            internal readonly float Scale;
            internal Placement(bool beside,float scale) { Beside=beside; Scale=scale; }
        }
        private static float Fit(float width,float height,float availableWidth,float availableHeight)
            => width>0 && height>0
                ? Math.Max(0,Math.Min(1,Math.Min(availableWidth/width,availableHeight/height))) : 0;
        internal static Placement Choose(float width,float height,float belowWidth,float belowHeight,
            float besideWidth,float besideHeight)
        {
            float below=Fit(width,height,belowWidth,belowHeight);
            float beside=Fit(width,height,besideWidth,besideHeight);
            // Preserve a comfortably sized panel beneath the bag. If that would
            // make the chest appreciably smaller, use the free strip beside it.
            bool right=below<.82f && beside>below;
            return new Placement(right,right?beside:below);
        }
    }
}
