using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ValheimInventory
{
    // Use the native inventory right-click handler for equip/unequip requests:
    // it already implements the game's own animated action queue and restrictions.
    internal sealed class EquipmentDrag : IDisposable
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string PatchId = InventoryPlugin.Guid + ".equipmentdrag";
        private static readonly string[] Types = { "Helmet", "Chest", "Legs", "Shoulder", "Utility", "Trinket" };
        private static EquipmentDrag current;
        private readonly InventoryPlugin plugin;
        private readonly Action<string> warn, log;
        private Harmony harmony;
        private MethodInfo setup, use;
        private bool reportedError;
        internal EquipmentDrag(InventoryPlugin plugin, Action<string> warn, Action<string> log)
        { this.plugin = plugin; this.warn = warn; this.log = log; }

        private static MethodInfo[] Methods(Type type, string name)
        {
            return type.GetMethods(Flags).Where(m => m.Name == name && !m.IsStatic).ToArray();
        }
        private static bool OptionalTail(ParameterInfo[] p, int start)
        {
            return DragCallbackSignature.OptionalTail(p, start);
        }
        private static MethodInfo Resolve(Type type, string name, Func<ParameterInfo[], bool> fits)
        {
            var methods = Methods(type, name).Where(m => fits(m.GetParameters())).OrderBy(m => m.GetParameters().Length).ToArray();
            if (methods.Length == 0) return null;
            if (methods.Length > 1 && methods[0].GetParameters().Length == methods[1].GetParameters().Length) return null;
            return methods[0];
        }
        private static object Invoke(MethodInfo method, object target, params object[] leading)
        {
            var parameters = method.GetParameters();
            var args = new object[parameters.Length];
            Array.Copy(leading, args, leading.Length);
            for (int i = leading.Length; i < args.Length; i++) args[i] = parameters[i].DefaultValue;
            return method.Invoke(target, args);
        }
        private static bool GridPosition(ParameterInfo[] p)
        { return DragCallbackSignature.PositionIndex(p, typeof(InventoryGrid), typeof(ItemDrop.ItemData), typeof(Vector2i)) >= 0; }

        internal void Install()
        {
            try
            {
                foreach (string name in new[] {"OnSelectedItem","OnReleasedItem","SetupDragItem","OnRightClickItem"})
                    log("Equipment drag API: " + name + " = " +
                        string.Join(" | ", Methods(typeof(InventoryGui), name).Select(m => m.ToString())));
                var selected = Methods(typeof(InventoryGui), "OnSelectedItem").Where(m => m.ReturnType == typeof(void) && GridPosition(m.GetParameters())).ToArray();
                var released = Methods(typeof(InventoryGui), "OnReleasedItem").Where(m => m.ReturnType == typeof(void) && GridPosition(m.GetParameters())).ToArray();
                setup = Resolve(typeof(InventoryGui), "SetupDragItem", p => p.Length >= 3 &&
                    ((p[0].ParameterType == typeof(ItemDrop.ItemData) && p[1].ParameterType == typeof(Inventory)) ||
                     (p[0].ParameterType == typeof(Inventory) && p[1].ParameterType == typeof(ItemDrop.ItemData))) &&
                    p[2].ParameterType == typeof(int) && OptionalTail(p,3));
                use = Resolve(typeof(InventoryGui), "OnRightClickItem", p =>
                    DragCallbackSignature.RightClickArity(p, typeof(InventoryGrid), typeof(ItemDrop.ItemData), typeof(Vector2i)) >= 0);
                if (selected.Length != 1 || setup == null || use == null)
                {
                    warn($"Equipment drag unavailable: selected={selected.Length}, setup={setup != null}, rightClick={use != null}");
                    return;
                }
                harmony = new Harmony(PatchId);
                current = this;
                var prefix = new HarmonyMethod(typeof(EquipmentDrag).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic));
                harmony.Patch(selected[0], prefix: prefix);
                if (released.Length == 1) harmony.Patch(released[0], prefix: prefix);
                log($"Equipment drag: installed selected callback; release callback={(released.Length == 1)}; native action={use}");
            }
            catch (Exception e) { warn("Equipment drag installation failed: " + e); Dispose(); }
        }

        private static bool Prefix(InventoryGui __instance, object[] __args, MethodBase __originalMethod)
        {
            var owner = current;
            if (owner == null || !owner.plugin.DragEnabled) return true;
            try
            {
                int index = DragCallbackSignature.PositionIndex(__originalMethod.GetParameters(),
                    typeof(InventoryGrid), typeof(ItemDrop.ItemData), typeof(Vector2i));
                if (index < 0 || __args == null || __args.Length <= index ||
                    !(__args[0] is InventoryGrid grid) || !(__args[index] is Vector2i pos))
                    return true;
                return owner.Handle(__instance, grid, pos, __originalMethod.Name);
            }
            catch (Exception e)
            {
                if (!owner.reportedError) { owner.reportedError = true; owner.warn("Equipment drag rejected after error: " + e); }
                return false;
            }
        }

        private static int Kind(ItemDrop.ItemData item) => item?.m_shared == null ? -1 : Array.IndexOf(Types, item.m_shared.m_itemType.ToString());
        private static int Slot(SlotLayout layout, Vector2i pos) => layout.IsEquipmentCell(pos.x, pos.y)
            ? pos.y * layout.Width + pos.x - layout.RegularCapacity : -1;
        private bool Handle(InventoryGui gui, InventoryGrid grid, Vector2i pos, string callback)
        {
            var player = Player.m_localPlayer;
            if (player == null || player.IsDead() || player.IsTeleporting() || grid == null) return true;
            if (!(EquipmentPreview.Read(gui, "m_dragGo") is UnityEngine.Object visual) || visual == null) return true;
            var item = EquipmentPreview.Read(gui, "m_dragItem") as ItemDrop.ItemData;
            var source = EquipmentPreview.Read(gui, "m_dragInventory") as Inventory;
            var target = EquipmentPreview.Read(grid, "m_inventory") as Inventory;
            var inv = player.GetInventory();
            if (item == null || source == null || target == null || inv == null)
            { warn($"Equipment drag: missing context item={item != null}, source={source != null}, target={target != null}"); return true; }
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
            if (same) return true;
            log($"Equipment drag: {callback}, {item.m_shared.m_name}, source={src}, target={dst}, worn={worn}, decision={decision}");
            if (decision == DragDecision.Native) return true;
            if (decision == DragDecision.Reject) return false;
            var actionItem = decision == DragDecision.EquipTarget ? occupant : item;
            if (actionItem == null || !inv.GetAllItems().Contains(actionItem))
            { warn("Equipment drag: action item not in player inventory"); return false; }
            var playerGrid = EquipmentPreview.Read(gui, "m_playerGrid") as InventoryGrid;
            if (playerGrid == null || !ReferenceEquals(EquipmentPreview.Read(playerGrid,"m_inventory"),inv))
            { warn("Equipment drag: native player grid unavailable"); return false; }
            // Cancel the cursor drag and pass the exact same item object to the
            // handler used by ordinary RMB. Do not inspect or modify private action queues.
            Invoke(setup, gui, null, null, 1);
            use.Invoke(gui, DragCallbackSignature.RightClickArguments(use, typeof(Vector2i),
                playerGrid, actionItem, actionItem.m_gridPos));
            log("Equipment drag: native right-click requested for " + actionItem.m_shared.m_name);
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
