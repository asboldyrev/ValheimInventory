using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ValheimInventory
{
    // Restrict only synchronous ground-pickup operations. Never change m_width,
    // m_height, or the inventory's item list, and never intercept load/craft/graves.
    internal sealed class PickupReservation : IDisposable
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string PatchId = InventoryPlugin.Guid + ".pickupreservation";
        private static PickupReservation current;
        [ThreadStatic] private static int depth;
        private readonly InventoryPlugin plugin;
        private readonly Action<string> warn, log;
        private Harmony harmony;
        private bool loggedBlocked;
        private static FieldInfo worldLevel;
        internal PickupReservation(InventoryPlugin plugin, Action<string> warn, Action<string> log)
        { this.plugin = plugin; this.warn = warn; this.log = log; }

        private static MethodInfo Exact(Type type, string name, Type result, params Type[] args)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var m = t.GetMethod(name, Flags | BindingFlags.DeclaredOnly, null, args, null);
                if (m != null && m.ReturnType == result && !m.IsStatic) return m;
            }
            return null;
        }
        private void Patch(MethodBase method, string prefix = null, string postfix = null, string finalizer = null)
        {
            HarmonyMethod P(string name) => name == null ? null : new HarmonyMethod(
                typeof(PickupReservation).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(method, prefix: P(prefix), postfix: P(postfix), finalizer: P(finalizer));
        }

        internal void Install()
        {
            try
            {
                var auto = typeof(Player).GetMethods(Flags).Where(m => m.Name == "AutoPickup" && !m.IsStatic).ToArray();
                var manual = typeof(Humanoid).GetMethods(Flags).Where(m => m.Name == "Pickup" && !m.IsStatic &&
                    m.GetParameters().Any(p => p.ParameterType == typeof(UnityEngine.GameObject) || p.ParameterType == typeof(ItemDrop))).ToArray();
                var find = Exact(typeof(Inventory), "FindEmptySlot", typeof(Vector2i), typeof(bool));
                var empty = Exact(typeof(Inventory), "GetEmptySlots", typeof(int));
                var have = Exact(typeof(Inventory), "HaveEmptySlot", typeof(bool));
                var can = Exact(typeof(Inventory), "CanAddItem", typeof(bool), typeof(ItemDrop.ItemData), typeof(int));
                var add = Exact(typeof(Inventory), "AddItem", typeof(bool), typeof(ItemDrop.ItemData));
                worldLevel = typeof(ItemDrop.ItemData).GetField("m_worldLevel", Flags);
                if (auto.Length != 1 || find == null || empty == null || can == null || add == null)
                {
                    warn($"Pickup reservation unavailable: auto={auto.Length}, find={find != null}, empty={empty != null}, can={can != null}, add={add != null}");
                    return;
                }
                harmony = new Harmony(PatchId);
                current = this;
                Patch(find, postfix: nameof(FindPostfix));
                Patch(empty, postfix: nameof(EmptyPostfix));
                if (have != null) Patch(have, postfix: nameof(HavePostfix));
                Patch(can, postfix: nameof(CanPostfix));
                Patch(add, prefix: nameof(AddPrefix));
                Patch(auto[0], prefix: nameof(EnterPickup), finalizer: nameof(ExitPickup));
                foreach (var m in manual) Patch(m, prefix: nameof(EnterPickup), finalizer: nameof(ExitPickup));
                log($"Pickup reservation installed: automatic={auto[0]}, manual={manual.Length}, find={find}, can={can}, add={add}, worldLevel={worldLevel != null}");
            }
            catch (Exception e) { warn("Pickup reservation installation failed: " + e); Dispose(); }
        }

        private static void EnterPickup(Humanoid __instance, out bool __state)
        {
            var owner = current;
            __state = owner != null && owner.plugin.ReservationEnabled && ReferenceEquals(__instance, Player.m_localPlayer);
            if (__state) depth++;
        }

        private static void ExitPickup(bool __state)
        { if (__state && depth > 0) depth--; }

        private static bool Snapshot(Inventory inv, out bool[] occupied, out int w, out int h)
        {
            occupied = null; w = 0; h = 0;
            var owner = current;
            var player = Player.m_localPlayer;
            if (owner == null || depth == 0 || !owner.plugin.ReservationEnabled || player == null ||
                !ReferenceEquals(inv, player.GetInventory())) return false;
            w = inv.GetWidth(); h = inv.GetHeight();
            if (w < 2 || h < 3 || w > 32 || h > 32 || w * h - SlotLayout.EquipmentCount < w) return false;
            occupied = new bool[w*h];
            foreach (var item in inv.GetAllItems())
            {
                if (item == null) return false;
                var pos = item.m_gridPos;
                if (pos.x < 0 || pos.x >= w || pos.y < 0 || pos.y >= h) return false;
                int index = pos.y * w + pos.x;
                if (occupied[index]) return false;
                occupied[index] = true;
            }
            return true;
        }

        private static void FindPostfix(Inventory __instance, bool __0, ref Vector2i __result)
        {
            if (!Snapshot(__instance, out var occupied, out int w, out int h)) return;
            if (__result.x < 0 || __result.y < 0) return;
            int index = __result.y * w + __result.x;
            if (index < w*h - SlotLayout.EquipmentCount) return;
            int next = ReservationPolicy.FindFree(occupied,w,h,__0);
            __result = next < 0 ? new Vector2i(-1,-1) : new Vector2i(next%w,next/w);
        }

        private static void EmptyPostfix(Inventory __instance, ref int __result)
        { if (Snapshot(__instance,out var occupied,out int w,out int h)) __result = ReservationPolicy.CountFree(occupied,w,h); }

        private static void HavePostfix(Inventory __instance, ref bool __result)
        { if (Snapshot(__instance,out var occupied,out int w,out int h)) __result = ReservationPolicy.CountFree(occupied,w,h) > 0; }

        private static bool CanFit(Inventory inv, ItemDrop.ItemData item, int count)
        {
            if (item == null || item.m_shared == null || !Snapshot(inv,out var occupied,out int w,out int h)) return true;
            if (count <= 0) count = item.m_stack;
            int maxStack = item.m_shared.m_maxStackSize;
            int empty = ReservationPolicy.CountFree(occupied,w,h);
            if (ReservationPolicy.Fits(count,maxStack,empty,0)) return true;
            long stackSpace = 0;
            // Conservative: only count matching item identity fields and known
            // world level. Vanilla still decides whether merging is legal.
            if (maxStack > 1 && worldLevel != null)
            {
                var level = worldLevel.GetValue(item);
                foreach (var existing in inv.GetAllItems())
                {
                    if (existing == null || existing.m_shared == null || ReferenceEquals(existing,item)) continue;
                    if (existing.m_shared.m_name != item.m_shared.m_name ||
                        existing.m_quality != item.m_quality ||
                        !Equals(worldLevel.GetValue(existing),level)) continue;
                    stackSpace += Math.Max(0,existing.m_shared.m_maxStackSize-existing.m_stack);
                }
            }
            bool fits = ReservationPolicy.Fits(count,maxStack,empty,stackSpace);
            if (!fits && !current.loggedBlocked)
            {
                current.loggedBlocked = true;
                current.log("Pickup reservation: ordinary cells full; reserved equipment cells excluded.");
            }
            if (fits) current.loggedBlocked = false;
            return fits;
        }
        private static void CanPostfix(Inventory __instance, ItemDrop.ItemData __0, int __1, ref bool __result)
        { if (__result && !CanFit(__instance,__0,__1)) __result = false; }

        // Guard direct pickup additions before they can partially mutate an item
        // stack; do not override a successful vanilla capacity check globally.
        private static bool AddPrefix(Inventory __instance, ItemDrop.ItemData __0, ref bool __result)
        {
            if (CanFit(__instance,__0,__0 == null ? 0 : __0.m_stack)) return true;
            __result = false;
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
