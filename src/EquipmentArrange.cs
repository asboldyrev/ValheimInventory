using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace ValheimInventory
{
    internal static class EquipmentArrange
    {
        private static readonly MethodInfo Changed = typeof(Inventory).GetMethod("Changed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
        private static readonly string[] Types = { "Helmet", "Chest", "Legs", "Shoulder", "Utility", "Trinket" };

        internal static void Tick(Player player)
        {
            if (player == null || player.IsDead() || player.IsTeleporting() || Changed == null) return;
            var gui = InventoryGui.instance;
            if (gui == null) return;
            if (InventoryGui.IsVisible())
            {
                if (EquipmentPreview.Read(gui, "m_dragItem") != null) return;
                if (EquipmentPreview.Read(gui, "m_craftTimer") is float timer && timer > 0) return;
                if (Input.GetMouseButton(0) || Input.GetMouseButton(1)) return;
            }
            var inv = player.GetInventory();
            if (inv == null) return;
            int width = inv.GetWidth(), height = inv.GetHeight();
            if (width < 2 || height < 3 || width > 32 || height > 32) return;
            var items = inv.GetAllItems().ToArray();
            int[] cells = Enumerable.Repeat(-1, width * height).ToArray();
            int[] kinds = new int[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item == null || item.m_shared == null) return;
                var p = item.m_gridPos;
                if (p.x < 0 || p.y < 0 || p.x >= width || p.y >= height) return;
                int cell = p.y * width + p.x;
                if (cells[cell] != -1) return;
                cells[cell] = i;
                kinds[i] = player.IsItemEquiped(item) ? Array.IndexOf(Types, item.m_shared.m_itemType.ToString()) : -1;
            }
            var planned = EquipmentOrder.Arrange(cells, kinds, width);
            if (cells.SequenceEqual(planned)) return;
            // Validate the entire permutation before applying any changes.
            if (!planned.Where(i => i >= 0).OrderBy(i => i).SequenceEqual(Enumerable.Range(0, items.Length))) return;
            for (int i = 0; i < planned.Length; i++)
                if (planned[i] >= 0)
                    items[planned[i]].m_gridPos = new Vector2i(i % width, i / width);
            Changed.Invoke(inv, null);
        }
    }
}
