using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ValheimInventory
{
    // Intercept the native click/drop callback, without moving or copying item data.
    // The game's normal minor-action queue performs equipment changes and the existing
    // arrangement pass moves worn items after the animation finishes.
    internal sealed class EquipmentDrag : IDisposable
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string PatchId = InventoryPlugin.Guid + ".equipmentdrag";
        private static readonly string[] Types = { "Helmet", "Chest", "Legs", "Shoulder", "Utility", "Trinket" };
        private static EquipmentDrag current;
        private readonly InventoryPlugin plugin;
        private readonly Action<string> warn, log;
        private Harmony harmony;
        private MethodInfo setup, equip, unequip;
        private bool reportedError;
        internal EquipmentDrag(InventoryPlugin plugin, Action<string> warn, Action<string> log)
        { this.plugin = plugin; this.warn = warn; this.log = log; }

        private static MethodInfo Find(Type type, string name, Type[] args)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var m = t.GetMethod(name, Flags | BindingFlags.DeclaredOnly, null, args, null);
                if (m != null) return m;
            }
            return null;
        }
        internal void Install()
        {
            try
            {
                var candidates = typeof(InventoryGui).GetMethods(Flags)
                    .Where(m => m.Name == "OnSelectedItem")
                    .Where(m => { var p = m.GetParameters(); return p.Length >= 2 &&
                        p[0].ParameterType == typeof(InventoryGrid) && p[1].ParameterType == typeof(Vector2i); }).ToArray();
                setup = Find(typeof(InventoryGui), "SetupDragItem", new[] {typeof(ItemDrop.ItemData), typeof(Inventory), typeof(int)});
                equip = Find(typeof(Player), "QueueEquipAction", new[] {typeof(ItemDrop.ItemData)});
                unequip = Find(typeof(Player), "QueueUnequipAction", new[] {typeof(ItemDrop.ItemData)});
                if (candidates.Length != 1 || setup == null || equip == null || unequip == null)
                {
                    warn($"Equipment drag unavailable: selected={candidates.Length}, setup={setup != null}, equip={equip != null}, unequip={unequip != null}");
                    return;
                }
                harmony = new Harmony(PatchId);
                current = this;
                harmony.Patch(candidates[0], prefix: new HarmonyMethod(typeof(EquipmentDrag).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic)));
                log("Equipment drag: native callback and action queue resolved.");
            }
            catch (Exception e) { warn("Equipment drag installation failed: " + e); Dispose(); }
        }

        private static bool Prefix(InventoryGui __instance, InventoryGrid __0, Vector2i __1)
        {
            var owner = current;
            if (owner == null || !owner.plugin.DragEnabled) return true;
            try { return owner.Handle(__instance, __0, __1); }
            catch (Exception e)
            {
                if (!owner.reportedError) { owner.reportedError = true; owner.warn("Equipment drag rejected after error: " + e); }
                return false;
            }
        }

        private static int Kind(ItemDrop.ItemData item) => item?.m_shared == null ? -1 : Array.IndexOf(Types, item.m_shared.m_itemType.ToString());
        private static int Slot(SlotLayout layout, Vector2i pos) => layout.IsEquipmentCell(pos.x, pos.y)
            ? pos.y * layout.Width + pos.x - layout.RegularCapacity : -1;
        private bool Handle(InventoryGui gui, InventoryGrid grid, Vector2i pos)
        {
            var player = Player.m_localPlayer;
            if (player == null || player.IsDead() || player.IsTeleporting() || grid == null) return true;
            if (!(EquipmentPreview.Read(gui, "m_dragGo") is GameObject visual) || visual == null) return true;
            var item = EquipmentPreview.Read(gui, "m_dragItem") as ItemDrop.ItemData;
            var source = EquipmentPreview.Read(gui, "m_dragInventory") as Inventory;
            var target = EquipmentPreview.Read(grid, "m_inventory") as Inventory;
            var inv = player.GetInventory();
            if (item == null || source == null || target == null || inv == null) return true;
            bool fromPlayer = ReferenceEquals(source, inv), toPlayer = ReferenceEquals(target, inv);
            if (!fromPlayer && !toPlayer) return true;
            var layout = new SlotLayout(inv.GetWidth(), inv.GetHeight());
            int src = fromPlayer ? Slot(layout, item.m_gridPos) : -1;
            int dst = toPlayer ? Slot(layout, pos) : -1;
            if (src < 0 && dst < 0) return true;
            var occupant = target.GetItemAt(pos.x, pos.y);
            bool worn = fromPlayer && player.IsItemEquiped(item);
            bool same = ReferenceEquals(source, target) && item.m_gridPos.x == pos.x && item.m_gridPos.y == pos.y;
            var decision = EquipmentDragRules.Decide(fromPlayer, toPlayer, src, dst, Kind(item), worn,
                occupant != null, Kind(occupant), toPlayer && occupant != null && player.IsItemEquiped(occupant), same);
            if (decision == DragDecision.Native) return true;
            if (decision == DragDecision.Reject) return false;
            var actionItem = decision == DragDecision.EquipTarget ? occupant : item;
            if (actionItem == null || !inv.GetAllItems().Contains(actionItem)) return false;
            // Do not toggle/cancel an already queued native equip action.
            var queue = EquipmentPreview.Read(player, "m_actionQueue") as IEnumerable;
            if (queue == null) return false;
            foreach (var action in queue)
                if (ReferenceEquals(EquipmentPreview.Read(action, "m_item"), actionItem))
                {
                    setup.Invoke(gui, new object[] { null, null, 1 });
                    return false;
                } // unknown queue API: do not risk toggling an action
            var method = decision == DragDecision.UnequipDragged ? unequip : equip;
            setup.Invoke(gui, new object[] { null, null, 1 });
            method.Invoke(player, new object[] { actionItem });
            log("Equipment drag: " + decision + " " + actionItem.m_shared.m_name);
            return false;
        }
        public void Dispose()
        {
            if (current == this) current = null;
            harmony?.UnpatchSelf();
            harmony = null;
        }
    }
}
