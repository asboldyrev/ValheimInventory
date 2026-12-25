using System;

namespace ValheimInventory
{
    internal sealed class SlotLayout
    {
        public const int EquipmentCount = 6;
        public int Width { get; }
        public int Rows { get; }
        public int Capacity { get; }
        public int RegularCapacity => Capacity - EquipmentCount;

        public SlotLayout(int width, int rows)
        {
            if (width <= 0 || rows <= 0)
                throw new ArgumentOutOfRangeException(nameof(rows));
            Width = width;
            Rows = rows;
            Capacity = checked(width * rows);
            if (Capacity < EquipmentCount)
                throw new ArgumentException("Not enough cells for the equipment layout.");
        }

        public bool IsEquipmentCell(int x, int y)
        {
            return Contains(x, y) && y * Width + x >= RegularCapacity;
        }

        public bool Contains(int x, int y) =>
            x >= 0 && x < Width && y >= 0 && y < Rows;

        public void EquipmentCell(int index, out int x, out int y)
        {
            if (index < 0 || index >= EquipmentCount)
                throw new ArgumentOutOfRangeException(nameof(index));
            int position = RegularCapacity + index;
            x = position % Width;
            y = position / Width;
        }
    }
}
