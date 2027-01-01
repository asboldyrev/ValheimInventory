using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;
using ValheimModCore;

namespace ValheimInventory
{
    // No item duplication, movement, storage expansion, or player-save changes.
    // Key actions are registered with Core; normal gameplay uses native UseItem.
    internal sealed class QuickSlots : IDisposable
    {
        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private readonly InventoryPlugin plugin;
        private readonly Action<string> log, warn;
        private readonly ConfigEntry<int> count;
        private readonly ConfigEntry<QuickSlotHudPosition> hudPosition;
        private readonly ConfigEntry<QuickSlotHudRows> hudRows;
        private string lastLayout;
        private readonly ConfigEntry<KeyboardShortcut>[] keys = new ConfigEntry<KeyboardShortcut>[QuickSlotBinding.Maximum];
        private readonly ConfigEntry<string>[] cells = new ConfigEntry<string>[QuickSlotBinding.Maximum];
        private readonly QuickSlotDisplay display;
        private readonly MethodInfo use, cancelDrag;
        private bool reportedError;
        private float nextDisplay;
        private bool lastInventoryVisible, lastShowInventory;
        private int lastCount;
        private RectTransform lastHost;
        internal int Count => QuickSlotBinding.Count(count.Value);
        internal QuickSlotHudPosition HudPosition => hudPosition.Value;
        internal QuickSlotHudRows HudRows => hudRows.Value;
        internal QuickSlots(InventoryPlugin plugin, ConfigFile config, ModRegistration registration, Action<string> log, Action<string> warn)
        {
            this.plugin = plugin; this.log = log; this.warn = warn;
            count = config.Bind("Quick slots", "Count", 3, new ConfigDescription("Number of virtual shortcuts, not extra inventory cells.", new AcceptableValueRange<int>(0, QuickSlotBinding.Maximum)));
            var section = registration.AddSection(() => ModCore.Translate("Quick slots","Быстрые слоты","Schnellplätze"));
            section.AddSlider(count, () => ModCore.Translate("Slot count","Количество слотов","Anzahl der Plätze"), 0, QuickSlotBinding.Maximum);
            hudPosition = config.Bind("Quick slots", "HUD position", QuickSlotHudPosition.Top, "Top below the main hotbar or Bottom beside the health / guardian power HUD. A visible ValheimHUD food column takes priority.");
            section.AddChoice(hudPosition, () => ModCore.Translate("HUD position (without ValheimHUD)","Положение (без ValheimHUD)","HUD-Position (ohne ValheimHUD)"),
                new[] { QuickSlotHudPosition.Top, QuickSlotHudPosition.Bottom },
                v => v == QuickSlotHudPosition.Top
                    ? ModCore.Translate("Top (below hotbar)","Сверху (под панелью)","Oben (unter Schnellleiste)")
                    : ModCore.Translate("Bottom (near health)","Снизу (рядом со здоровьем)","Unten (bei Gesundheit)"));
            hudRows = config.Bind("Quick slots", "HUD rows", QuickSlotHudRows.One, "One or two rows in either HUD position; the inventory layout is unchanged.");
            section.AddChoice(hudRows, () => ModCore.Translate("HUD rows","Рядов в HUD","HUD-Reihen"),
                new[] { QuickSlotHudRows.One, QuickSlotHudRows.Two },
                v => v == QuickSlotHudRows.Two
                    ? ModCore.Translate("2 rows","2 ряда","2 Reihen")
                    : ModCore.Translate("1 row","1 ряд","1 Reihe"));
            var defaults = new[] { KeyCode.F6, KeyCode.F7, KeyCode.F8 };
            for (int i = 0; i < keys.Length; i++)
            {
                int slot = i;
                keys[i] = config.Bind("Quick slots", "Key " + (i+1), new KeyboardShortcut(i < defaults.Length ? defaults[i] : KeyCode.None));
                cells[i] = config.Bind("Quick slots", "Cell " + (i+1), "", "Zero-based player inventory coordinate x,y. Empty means unbound.");
                section.AddHotkey("quickslot" + (i+1), keys[i], () => ModCore.Translate("Use / bind slot","Использовать / привязать слот","Platz nutzen / belegen") + " " + (slot+1), () => Press(slot));
            }
            section.AddAction(() => ModCore.Translate("Clear all bindings","Очистить все привязки","Alle Belegungen löschen"),
                () => { foreach (var cell in cells) cell.Value = ""; });
            use = typeof(Humanoid).GetMethods(Flags).FirstOrDefault(m =>
            {
                var p = m.GetParameters();
                return m.Name == "UseItem" && !m.IsStatic && p.Length == 3 && p[0].ParameterType == typeof(Inventory) &&
                    p[1].ParameterType == typeof(ItemDrop.ItemData) && p[2].ParameterType == typeof(bool);
            });
            var candidates = typeof(InventoryGui).GetMethods(Flags).Where(m =>
            {
                var p = m.GetParameters();
                return m.Name == "SetupDragItem" && !m.IsStatic && p.Length >= 3 &&
                    ((p[0].ParameterType == typeof(ItemDrop.ItemData) && p[1].ParameterType == typeof(Inventory)) ||
                     (p[0].ParameterType == typeof(Inventory) && p[1].ParameterType == typeof(ItemDrop.ItemData))) &&
                    p[2].ParameterType == typeof(int) && DragCallbackSignature.OptionalTail(p,3);
            }).OrderBy(m=>m.GetParameters().Length).ToArray();
            if (candidates.Length > 0 && (candidates.Length == 1 || candidates[0].GetParameters().Length < candidates[1].GetParameters().Length))
                cancelDrag = candidates[0];
            display = new QuickSlotDisplay(this);
            log($"Quick slots: native use={use != null}, native drag cancel={cancelDrag != null}; default keys F6–F8.");
        }

        internal string KeyLabel(int slot) => keys[slot].Value.MainKey == KeyCode.None ? "—" : keys[slot].Value.ToString();
        internal bool HasBinding(int slot) => !string.IsNullOrEmpty(cells[slot].Value);
        internal ItemDrop.ItemData Item(int slot, Inventory inv)
        {
            if (inv == null || slot < 0 || slot >= Count ||
                !QuickSlotBinding.TryResolve(cells[slot].Value, inv.GetWidth(), inv.GetHeight(), out int x, out int y))
                return null;
            return inv.GetItemAt(x,y);
        }
        internal string CellLabel(int slot, Inventory inv)
        {
            if (inv != null && QuickSlotBinding.TryResolve(cells[slot].Value,inv.GetWidth(),inv.GetHeight(),out int x,out int y))
                return (x+1) + ":" + (y+1);
            return HasBinding(slot) ? "!" : "—";
        }
        internal Dictionary<int,string> BoundKeys(Inventory inv)
        {
            var result=new Dictionary<int,string>();
            if (inv==null) return result;
            for (int i=0;i<Count;i++)
            {
                if (keys[i].Value.MainKey==KeyCode.None ||
                    !QuickSlotBinding.TryResolve(cells[i].Value,inv.GetWidth(),inv.GetHeight(),out int x,out int y)) continue;
                int index=y*inv.GetWidth()+x;
                result[index]=result.TryGetValue(index,out var previous)?previous+" / "+KeyLabel(i):KeyLabel(i);
            }
            return result;
        }
        // Keep even empty coordinates and temporarily disabled shortcuts
        // intact when sorting, so reenabling one cannot silently bind a different item.
        internal IEnumerable<int> SortProtectedCells(Inventory inv)
        {
            if(inv==null) yield break;
            for(int i=0;i<cells.Length;i++)
                if(QuickSlotBinding.TryResolve(cells[i].Value,inv.GetWidth(),inv.GetHeight(),out int x,out int y))
                    yield return y*inv.GetWidth()+x;
        }
        private bool Active(int slot) => plugin != null && plugin.isActiveAndEnabled && slot >= 0 && slot < Count && !ModCore.SettingsOpen;
        private static bool CommonBlocked(Player player)
            => player == null || player.IsDead() || player.IsTeleporting() || player.InCutscene() ||
                !Application.isFocused || Menu.IsVisible() || global::Console.IsVisible() || TextInput.IsVisible() ||
                (Chat.instance != null && Chat.instance.HasFocus()) || ModCore.SettingsOpen;

        private void Report(Exception e)
        {
            if (reportedError) return;
            reportedError = true;
            warn("Quick slots: native action unavailable: " + e);
        }

        private void Press(int slot)
        {
            if(plugin.CraftSearchFocused)return;
            if (!Active(slot)) return;
            try
            {
                var player = Player.m_localPlayer;
                if (CommonBlocked(player)) return;
                if (InventoryGui.IsVisible()) { BindSelected(slot); return; }
                if (Minimap.IsOpen() || StoreGui.IsVisible() || Hud.InRadial() || use == null) return;
                var inv = player.GetInventory();
                var item = Item(slot, inv);
                if (item == null || item.m_stack <= 0 ||
                    !ReferenceEquals(inv.GetItemAt(item.m_gridPos.x,item.m_gridPos.y), item)) return;
                use.Invoke(player, new object[] { inv, item, false });
            }
            catch (Exception e) { Report(e); }
        }

        internal void BindSelected(int slot)
        {
            if (!Active(slot) || !InventoryGui.IsVisible()) return;
            try
            {
                var player = Player.m_localPlayer;
                var gui = InventoryGui.instance;
                if (CommonBlocked(player) || gui == null || cancelDrag == null) return;
                var inv = player.GetInventory();
                if (inv == null || !(EquipmentPreview.Read(gui,"m_dragGo") is UnityEngine.Object visual) || visual == null) return;
                var source = EquipmentPreview.Read(gui,"m_dragInventory") as Inventory;
                var item = EquipmentPreview.Read(gui,"m_dragItem") as ItemDrop.ItemData;
                if (!ReferenceEquals(inv,source) || item == null) return;
                var pos = item.m_gridPos;
                if (!QuickSlotBinding.IsOrdinary(inv.GetWidth(),inv.GetHeight(),pos.x,pos.y) ||
                    !ReferenceEquals(inv.GetItemAt(pos.x,pos.y),item)) return;
                // Cancel the native cursor drag without dropping or moving the item.
                var p = cancelDrag.GetParameters();
                var args = new object[p.Length];
                args[2] = 1;
                for (int i=3;i<args.Length;i++) args[i] = p[i].DefaultValue;
                cancelDrag.Invoke(gui,args);
                cells[slot].Value = QuickSlotBinding.Encode(pos.x,pos.y);
                log($"Quick slots: slot {slot+1} bound to ({pos.x},{pos.y}).");
            }
            catch (Exception e) { Report(e); }
        }

        internal void Clear(int slot)
        {
            if (!Active(slot) || !InventoryGui.IsVisible()) return;
            cells[slot].Value = "";
        }

        internal void ReportLayout(string layout)
        {
            if (layout == lastLayout) return;
            lastLayout = layout;
            log("Quick slots: HUD layout " + layout + ".");
        }

        internal void Tick(RectTransform inventoryHost = null,bool showInventory = true,bool windowVisible = false)
        {
            var player = Player.m_localPlayer;
            if (player == null || player.IsDead() || Count == 0 || ModCore.SettingsOpen)
            { display.Hide(); return; }
            bool visible = InventoryGui.IsVisible() || windowVisible || (inventoryHost != null && inventoryHost.gameObject.activeInHierarchy);
            if (Time.realtimeSinceStartup < nextDisplay && lastInventoryVisible == visible && lastShowInventory == showInventory && lastCount == Count && ReferenceEquals(lastHost, inventoryHost)) return;
            nextDisplay = Time.realtimeSinceStartup + .10f;
            lastInventoryVisible = visible; lastShowInventory = showInventory; lastCount = Count; lastHost = inventoryHost;
            display.Tick(player, inventoryHost,showInventory,windowVisible);
        }
        internal void Hide() => display.Hide();
        public void Dispose() => display.Dispose();
    }
}

