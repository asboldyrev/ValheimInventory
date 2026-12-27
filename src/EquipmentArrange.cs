using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace ValheimInventory
{
    internal sealed class EquipmentArrange
    {
        private static readonly string[] Types = { "Helmet", "Chest", "Legs", "Shoulder", "Utility", "Trinket" };
        internal static int EquipmentKind(ItemDrop.ItemData item) => item?.m_shared == null
            ? -1 : Array.IndexOf(Types, item.m_shared.m_itemType.ToString());
        private string lastStatus;
        private Player observedPlayer;
        private bool reportedScan;
        private NativeInventoryChanged notification;
        private bool notificationResolved;

        internal void Reset() { lastStatus = null; reportedScan = false; }

        private void Status(string status, Action<string> log)
        {
            if (status == lastStatus) return;
            lastStatus = status;
            log("Equipment arrangement: " + status);
        }

        internal void Tick(Player player, Action<string> log,IEnumerable<int> reservedLocks=null)
        {
            if (player == null) { observedPlayer = null; Reset(); return; }
            if (observedPlayer != player) { observedPlayer = player; Reset(); }
            if (player.IsDead()) { Status("waiting for live player", log); return; }
            if (player.IsTeleporting()) { Status("waiting for teleport", log); return; }
            var gui = InventoryGui.instance;
            if (gui == null) { Status("waiting for inventory GUI", log); return; }
            if (InventoryGui.IsVisible())
            {
                // A stale ItemData reference alone does not mean a drag is active.
                // Use the same native drag visual as InventoryGui. Avoid Unity legacy
                // Input.GetMouseButton: it is not needed in a LateUpdate main-thread pass.
                if (EquipmentPreview.Read(gui, "m_dragGo") is GameObject drag && drag != null)
                { Status("waiting for active drag", log); return; }
                if (EquipmentPreview.Read(gui, "m_craftTimer") is float timer && timer >= 0)
                { Status("waiting for crafting", log); return; }
            }
            var inv = player.GetInventory();
            if (inv == null) { Status("inventory unavailable", log); return; }
            int width = inv.GetWidth(), height = inv.GetHeight();
            if (width < 2 || height < 3 || width > 32 || height > 32)
            { Status($"unsupported grid {width}x{height}", log); return; }
            var items = inv.GetAllItems().ToArray();
            int[] cells = Enumerable.Repeat(-1, width * height).ToArray();
            int[] kinds = new int[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item == null || item.m_shared == null) { Status("invalid item data; no changes", log); return; }
                var p = item.m_gridPos;
                if (p.x < 0 || p.y < 0 || p.x >= width || p.y >= height)
                { Status($"item outside grid ({p.x},{p.y}); no changes", log); return; }
                int cell = p.y * width + p.x;
                if (cells[cell] != -1) { Status($"duplicate cell ({p.x},{p.y}); no changes", log); return; }
                cells[cell] = i;
                kinds[i] = (player.IsItemEquiped(item) || item.m_equipped)
                    ? EquipmentKind(item) : -1;
            }
            if (!reportedScan)
            {
                reportedScan = true;
                log($"Equipment scan: {width}x{height}, {items.Length} items, {kinds.Count(k => k >= 0)} supported worn items.");
                foreach (var item in items.Where(i => player.IsItemEquiped(i) || i.m_equipped))
                    log($"Worn item: {item.m_shared.m_name}, type={item.m_shared.m_itemType}, cell=({item.m_gridPos.x},{item.m_gridPos.y}), flag={item.m_equipped}, native={player.IsItemEquiped(item)}");
            }
            var planned = EquipmentOrder.Arrange(cells, kinds, width,reservedLocks);
            if (!notificationResolved)
            {
                notification = NativeInventoryChanged.Resolve(typeof(Inventory));
                notificationResolved = true;
                if (notification != null) log("Native inventory notification: " + notification.Signature);
            }
            if (notification == null) { Status("unsupported Changed signature/defaults; no changes", log); return; }
            if (cells.SequenceEqual(planned)) { Status("up to date", log); return; }
            // Validate the entire permutation before applying any changes.
            if (!planned.Where(i => i >= 0).OrderBy(i => i).SequenceEqual(Enumerable.Range(0, items.Length)))
            { Status("invalid permutation; no changes", log); return; }
            var original = items.Select(item => item.m_gridPos).ToArray();
            int moved = 0;
            try
            {
            for (int i = 0; i < planned.Length; i++)
            {
                if (planned[i] < 0) continue;
                var item = items[planned[i]];
                if (item.m_gridPos.x == i % width && item.m_gridPos.y == i / width) continue;
                item.m_gridPos = new Vector2i(i % width, i / width);
                moved++;
            }
                notification.Notify(inv);
            }
            catch
            {
                // A failed native notification must not leave the attempted permutation applied.
                for (int i = 0; i < items.Length; i++)
                    items[i].m_gridPos = original[i];
                throw;
            }
            log($"Equipment arrangement applied: {moved} items moved; {kinds.Count(k => k >= 0)} supported worn items.");
            Status("up to date", log);
        }
    }
}
