using System;

namespace ValheimInventory
{
    internal static class ReservationPolicy
    {
        internal static bool Migrate(bool oldPickup, bool oldChest) => oldPickup && oldChest;

        // Conservative new-craft preflight: count only completely empty cells,
        // never space that might appear later when ingredients are consumed.
        internal static int RequiredCraftCells(int amount, int multiplier, int maxStack)
        {
            if (amount < 1 || multiplier < 1 || maxStack < 1) return -1;
            long total = (long)amount * multiplier;
            long slots = (total + maxStack - 1L) / maxStack;
            return slots > int.MaxValue ? int.MaxValue : (int)slots;
        }

        // Reuse an ordinary origin, or the matching reserved origin of an
        // actually worn supported item. An unworn overflow item has no special claim.
        internal static int PreferredUpgradeCell(int width, int height, int x, int y, int wornKind)
        {
            if (x < 0 || x >= width || y < 0 || y >= height) return -1;
            int first = checked(width * height) - SlotLayout.EquipmentCount;
            int index = y * width + x;
            if (index < first) return index;
            return wornKind >= 0 && wornKind < SlotLayout.EquipmentCount && index == first + wornKind
                ? index : -1;
        }

        // Called only for a valid vanilla reserved-cell result, not for failed
        // slot searches or ordinary results. Return -1 to preserve vanilla if
        // neither the original eligible cell nor another ordinary cell is free.
        internal static int FindUpgradePlacement(bool[] occupied, int width, int height, bool topFirst, int preferred)
        {
            if (preferred >= 0 && preferred < occupied.Length && !occupied[preferred]) return preferred;
            return FindFree(occupied,width,height,topFirst);
        }

        // Native recovery may need every actual cell. Even inside nested
        // container/pickup scopes, never substitute a stricter capacity check.
        internal static bool ScopeActive(bool pickup, bool chest, bool craft, bool grave, bool placement)
            => grave ? placement : pickup || chest || (craft && placement);

        internal static int FindGravePlacement(bool[] occupied, int width, int height, bool topFirst, int nativeCell)
        {
            int capacity = checked(width * height);
            if (nativeCell < 0 || nativeCell >= capacity || nativeCell < capacity - SlotLayout.EquipmentCount)
                return nativeCell;
            int regular = FindFree(occupied,width,height,topFirst);
            return regular >= 0 ? regular : nativeCell;
        }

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

        // Independent automatic-placement mask. Occupied locked stacks are
        // still eligible for native stacking; only empty-cell searches/counts
        // use this mask. With no flags the native physical capacity is unchanged.
        internal static bool[] ReservedCells(int width,int height,bool equipment,System.Collections.Generic.IEnumerable<int> manualLocks)
        {
            int capacity=checked(width*height);
            if(width<1 || height<1 || (equipment && capacity<SlotLayout.EquipmentCount))
                throw new ArgumentException("Invalid grid");
            var reserved=new bool[capacity];
            if(equipment)
                for(int i=capacity-SlotLayout.EquipmentCount;i<capacity;i++) reserved[i]=true;
            if(manualLocks!=null)
                foreach(int i in manualLocks) if(i>=0 && i<capacity) reserved[i]=true;
            return reserved;
        }

        internal static int CountAvailable(bool[] occupied,bool[] reserved)
        {
            if(occupied.Length!=reserved.Length) throw new ArgumentException("Invalid grid");
            int count=0;
            for(int i=0;i<occupied.Length;i++) if(!occupied[i]&&!reserved[i]) count++;
            return count;
        }

        internal static int FindAvailable(bool[] occupied,bool[] reserved,int width,int height,bool topFirst)
        {
            if(occupied.Length!=checked(width*height) || reserved.Length!=occupied.Length)
                throw new ArgumentException("Invalid grid");
            for(int row=0;row<height;row++)
            {
                int y=topFirst?row:height-1-row;
                for(int x=0;x<width;x++)
                {
                    int i=y*width+x;
                    if(!occupied[i]&&!reserved[i]) return i;
                }
            }
            return -1;
        }

        internal static int RedirectPlacement(bool[] occupied,bool[] reserved,int width,int height,
            bool topFirst,int nativeCell,bool allowFallback,int preferred=-1)
        {
            if(nativeCell<0 || nativeCell>=occupied.Length || !reserved[nativeCell]) return nativeCell;
            if(preferred>=0 && preferred<occupied.Length && !occupied[preferred]) return preferred;
            int next=FindAvailable(occupied,reserved,width,height,topFirst);
            return next>=0?next:allowFallback?nativeCell:-1;
        }

        // Take All may first attempt a positional transfer to the source
        // coordinate. Refuse only reserved empty targets and let the native
        // batch operation retry normal placement. Existing compatible stacks
        // must continue to be governed by the game's own stacking rules.
        internal static bool BlockBatchPosition(bool batch,bool grave,bool explicitDrop,bool[] occupied,bool[] reserved,int cell)
            => batch && !grave && !explicitDrop && occupied!=null && reserved!=null &&
                occupied.Length==reserved.Length && cell>=0 && cell<occupied.Length &&
                reserved[cell] && !occupied[cell];

        internal static bool IsIncomingContainerTransfer(bool dragging, bool clickedContainer,
            bool clickedPlayer, bool draggedFromContainer)
            => dragging ? clickedPlayer && draggedFromContainer : clickedContainer;

        internal static bool Fits(int count, int maxStack, int emptyRegular, long existingStackSpace)
            => count > 0 && maxStack > 0 && emptyRegular >= 0 &&
               (long)emptyRegular * maxStack + Math.Max(0, existingStackSpace) >= count;
    }
}
