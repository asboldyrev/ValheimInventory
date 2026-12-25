using System;

namespace ValheimInventory
{
    internal static class ReservationPolicy
    {
        internal static bool Migrate(bool oldPickup, bool oldChest) => oldPickup && oldChest;

        internal static int CountFree(bool[] occupied, int width, int height)
        {
            int end = checked(width * height) - SlotLayout.EquipmentCount;
            if (end < 0 || occupied.Length != width * height) throw new ArgumentException("Invalid grid");
            int count = 0;
            for (int i = 0; i < end; i++) if (!occupied[i]) count++;
            return count;
        }

        internal static int FindFree(bool[] occupied, int width, int height, bool topFirst)
        {
            int end = checked(width * height) - SlotLayout.EquipmentCount;
            if (end < 0 || occupied.Length != width * height) throw new ArgumentException("Invalid grid");
            for (int row = 0; row < height; row++)
            {
                int y = topFirst ? row : height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    if (i < end && !occupied[i]) return i;
                }
            }
            return -1;
        }

        internal static bool IsIncomingContainerTransfer(bool dragging, bool clickedContainer,
            bool clickedPlayer, bool draggedFromContainer)
            => dragging ? clickedPlayer && draggedFromContainer : clickedContainer;

        internal static bool Fits(int count, int maxStack, int emptyRegular, long existingStackSpace)
            => count > 0 && maxStack > 0 && emptyRegular >= 0 &&
               (long)emptyRegular * maxStack + Math.Max(0, existingStackSpace) >= count;
    }
}
