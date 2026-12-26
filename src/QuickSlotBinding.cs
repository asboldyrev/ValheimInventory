using System;
using System.Globalization;

namespace ValheimInventory
{
    // Stores a coordinate, never an item identity, stack, prefab or reference.
    internal static class QuickSlotBinding
    {
        internal const int Maximum = 8;
        internal static int Count(int count) => Math.Max(0, Math.Min(Maximum, count));
        internal static bool IsOrdinary(int width, int height, int x, int y)
            => width >= 2 && height >= 3 && width <= 32 && height <= 32 &&
               x >= 0 && x < width && y >= 0 && y < height &&
               y * width + x < width * height - SlotLayout.EquipmentCount;

        internal static string Encode(int x, int y)
            => x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture);

        internal static bool TryResolve(string value, int width, int height, out int x, out int y)
        {
            x = y = -1;
            if (string.IsNullOrEmpty(value)) return false;
            var parts = value.Split(',');
            return parts.Length == 2 &&
                   int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) &&
                   int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y) &&
                   IsOrdinary(width, height, x, y);
        }
    }
}
