using System;

namespace ValheimInventory
{
    internal static class EquipmentOrder
    {
        // cells store item indices or -1. kinds store equipped type index or -1.
        // Never creates, destroys or duplicates an item, even in a full inventory.
        internal static int[] Arrange(int[] cells, int[] kinds, int width)
        {
            var result = (int[])cells.Clone();
            int first = cells.Length - SlotLayout.EquipmentCount;
            if (first < width) return result;
            for (int kind = 0; kind < SlotLayout.EquipmentCount; kind++)
            {
                int target = first + kind;
                int source = Array.FindIndex(result, id => id >= 0 && kinds[id] == kind);
                if (source < 0 || source == target || (result[target] >= 0 && kinds[result[target]] == kind)) continue;
                int displaced = result[target];
                result[target] = result[source];
                result[source] = -1;
                if (displaced < 0) continue;
                // Prefer regular free cells outside the hotbar.
                int free = FindFree(result, width, first);
                if (free < 0) free = FindFree(result, 0, first);
                if (free < 0) free = source;
                result[free] = displaced;
            }
            // Evacuate non-matching items, without dropping overflow if full.
            for (int i = first; i < result.Length; i++)
            {
                int item = result[i];
                if (item < 0 || kinds[item] == i - first) continue;
                int free = FindFree(result, width, first);
                if (free < 0) free = FindFree(result, 0, first);
                if (free < 0) break;
                result[free] = item;
                result[i] = -1;
            }
            return result;
        }
        private static int FindFree(int[] cells, int start, int end)
        {
            for (int i = start; i < end; i++) if (cells[i] < 0) return i;
            return -1;
        }
    }
}
