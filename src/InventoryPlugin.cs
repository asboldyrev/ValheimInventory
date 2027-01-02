using System;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using ValheimModCore;

namespace ValheimInventory
{
    [BepInPlugin(Guid, "ValheimInventory", Version)]
    [BepInDependency(ModCore.Guid, ModCore.Version)]
    [BepInIncompatibility("randyknapp.mods.equipmentandquickslots")]
    [BepInIncompatibility("Azumatt.AzuExtendedPlayerInventory")]
    [BepInIncompatibility("aedenthorn.ExtendedPlayerInventory")]
    [BepInIncompatibility("shudnal.ExtraSlots")]
    public sealed class InventoryPlugin : BaseUnityPlugin
    {
        public const string Guid = "asboldyrev.valheim.inventory";
        public const string Version = "0.1.53";
        private ModRegistration registration;
        private ConfigEntry<bool> preview, arrange, reserveEquipment;
        private ConfigEntry<int> sortButtonSize;
        private float nextArrange;
        private bool arrangeFailed;
        private readonly EquipmentArrange arranger = new EquipmentArrange();
        private bool? lastArrangeEnabled;
        private EquipmentPreview view;
        private bool failed;
        private EquipmentDrag drag;
        private PickupReservation reservation;
        private QuickSlots quickSlots;
        private InventorySorter sorter;
        private InventoryStackMerger merger;
        private ManualSlotLocks locks;
        private bool quickViewFailed;
        private CraftingPreview crafting;
        private NativeCraftProgress craftProgress;
        private NativeBuildingPins buildingPins;
        private CompactRecipeTracker recipeTracker;
        private ConfigEntry<bool> showRecipeTracker;
        private ConfigEntry<bool> craftingEnabled;
        private ConfigEntry<CraftRecipeView> recipeView;
        private bool craftingFailed,declutterPresent;
        internal bool CraftSearchFocused=>crafting!=null && crafting.SearchFocused;
        private bool ReservationBase => isActiveAndEnabled && !failed && !arrangeFailed && preview != null && arrange != null && preview.Value && arrange.Value && !ModCore.SettingsOpen;
        internal bool ReservationEnabled => ReservationBase && reserveEquipment != null && reserveEquipment.Value;
        internal bool LockReservationEnabled => isActiveAndEnabled && !failed && !ModCore.SettingsOpen && locks!=null && locks.Reserve;
        internal bool AnyReservationEnabled => ReservationEnabled || LockReservationEnabled;
        internal int[] ReservedLockCells(Inventory inv) => LockReservationEnabled?locks.Cells(inv,preview.Value):new int[0];
        private int[] LockedCells(Inventory inv) => locks?.Cells(inv,preview.Value)??new int[0];
        internal bool DragEnabled => !failed && !arrangeFailed && preview.Value && arrange.Value && !ModCore.SettingsOpen && view != null && view.Active;

        private void Awake()
        {
            if (Application.isBatchMode || !ModCore.Ready)
            {
                enabled = false;
                return;
            }
            preview = Config.Bind("Inventory", "Equipment layout preview", true);
            arrange = Config.Bind("Inventory", "Arrange equipment", true);
            sortButtonSize = Config.Bind("Inventory", "Sort button size", InventoryWindowLayout.DefaultSortSize,
                new ConfigDescription("Sorting button size: 0 = smallest (three buttons and gaps span one cell); 100 = original size.",
                    new AcceptableValueRange<int>(InventoryWindowLayout.MinSortSize,InventoryWindowLayout.MaxSortSize)));
            BindReservationSetting();
            registration = ModCore.RegisterMod(Guid, "ValheimInventory");
            var section = registration.AddSection(() => ModCore.Translate("Inventory", "Инвентарь", "Inventar"))
                ;
            section.AddToggle(preview, () => ModCore.Translate("Equipment and quick-slot panel", "Панель экипировки и быстрых слотов", "Ausrüstung und Schnellplätze"));
            section.AddToggle(arrange, () => ModCore.Translate("Automatically arrange worn equipment", "Автоматически размещать надетую экипировку", "Getragene Ausrüstung automatisch anordnen"));
            section.AddToggle(reserveEquipment, () => ModCore.Translate("Reserve equipment cells", "Резервировать ячейки экипировки", "Ausrüstungsplätze reservieren"));
            section.AddSlider(sortButtonSize, () => ModCore.Translate("Sort button size", "Размер кнопок сортировки", "Größe der Sortierschaltflächen"),
                InventoryWindowLayout.MinSortSize, InventoryWindowLayout.MaxSortSize);
            var craftSettings=registration.AddSection(()=>ModCore.Translate("Crafting","Ремесло","Handwerk"));
            craftingEnabled=Config.Bind("Crafting","Themed crafting",true,"Apply the Core theme to hand crafting and crafting stations.");
            recipeView=Config.Bind("Crafting","Recipe view",CraftRecipeView.List,"List or icon grid. The native recipe order and crafting mechanics are unchanged.");
            craftSettings.AddToggle(craftingEnabled,()=>ModCore.Translate("Custom crafting interface","Новый интерфейс ремесла","Eigene Handwerksoberfläche"));
            craftSettings.AddChoice(recipeView,()=>ModCore.Translate("Recipe view","Вид рецептов","Rezeptansicht"),
                new[]{CraftRecipeView.List,CraftRecipeView.Grid},
                v=>v==CraftRecipeView.Grid?ModCore.Translate("Grid","Сетка","Raster"):ModCore.Translate("List","Список","Liste"));
            var pinKey=Config.Bind("Recipe pins","Toggle hovered building",new KeyboardShortcut(KeyCode.P,KeyCode.LeftAlt),
                "Pin or unpin the building recipe under the mouse cursor in the native build menu.");
            craftSettings.AddHotkey("togglebuildingpin",pinKey,
                ()=>ModCore.Translate("Pin / unpin hovered building","Закрепить / открепить постройку под курсором","Bauwerk unter Mauszeiger anheften / lösen"),
                ()=>buildingPins?.ToggleHovered());
            showRecipeTracker=Config.Bind("Recipe pins","Show resource tracker",true,
                "Show a compact passive materials tracker in free HUD space whenever a plan is active.");
            craftSettings.AddToggle(showRecipeTracker,()=>ModCore.Translate("Show pinned recipe materials","Показывать ресурсы закреплённых рецептов","Material angehefteter Rezepte anzeigen"));
            var pinPreferences=new CraftPinPreferences(Config,m=>Logger.LogWarning(m));
            crafting=new CraftingPreview(m=>Logger.LogInfo(m),new CraftSortPreferences(Config,registration),new CraftFilterPreferences(Config,m=>Logger.LogWarning(m)),new CraftFavoritePreferences(Config,m=>Logger.LogWarning(m)),pinPreferences);
            foreach(var mod in BepInEx.Bootstrap.Chainloader.PluginInfos.Values)
                if(mod.Metadata.GUID.IndexOf("declutter",StringComparison.OrdinalIgnoreCase)>=0 ||
                    mod.Metadata.Name.IndexOf("declutter",StringComparison.OrdinalIgnoreCase)>=0)
                    declutterPresent=true;
            if(declutterPresent)Logger.LogWarning("Declutter detected; crafting preview is disabled to avoid competing recipe layouts. Other inventory features remain enabled.");
            else
            {
                craftProgress=new NativeCraftProgress(pinPreferences,()=>isActiveAndEnabled&&craftingEnabled.Value&&!craftingFailed,m=>Logger.LogWarning(m));
                craftProgress.Install();
                buildingPins=new NativeBuildingPins(pinPreferences,()=>isActiveAndEnabled&&craftingEnabled.Value&&!craftingFailed,
                    ()=>CraftSearchFocused,m=>Logger.LogWarning(m));
                buildingPins.Install();
                recipeTracker=new CompactRecipeTracker(pinPreferences,m=>Logger.LogWarning(m));
            }
            locks = new ManualSlotLocks(Config,registration,ToggleHoveredLock);
            sorter = new InventorySorter(m => Logger.LogInfo(m),m => Logger.LogWarning(m));
            merger = new InventoryStackMerger(m => Logger.LogInfo(m),m => Logger.LogWarning(m));
            var containerActions=new ContainerActions(m=>Logger.LogInfo(m),m=>Logger.LogWarning(m));
            view = new EquipmentPreview(m => Logger.LogInfo(m),SortInventory,MergeInventory,containerActions);
            drag = new EquipmentDrag(this, m => Logger.LogWarning(m), m => Logger.LogInfo(m));
            drag.Install();
            reservation = new PickupReservation(this, m => Logger.LogWarning(m), m => Logger.LogInfo(m));
            reservation.Install();
            try { quickSlots = new QuickSlots(this, Config, registration, m => Logger.LogInfo(m), m => Logger.LogWarning(m)); }
            catch (Exception e) { Logger.LogWarning("Quick slots unavailable: " + e); }
            Logger.LogInfo("ValheimInventory " + Version + ": standard mode; native inventory coordinates only.");
        }

        private void BindReservationSetting()
        {
            // Bind the old keys to read BepInEx's orphaned values. An already
            // saved unified setting takes precedence over the migration default.
            bool autoSave = Config.SaveOnConfigSet;
            Config.SaveOnConfigSet = false;
            try
            {
                var oldPickup = Config.Bind("Inventory", "Reserve equipment cells during pickup", true);
                var oldChest = Config.Bind("Inventory", "Reserve equipment cells during chest transfer", true);
                reserveEquipment = Config.Bind("Inventory", "Reserve equipment cells",
                    ReservationPolicy.Migrate(oldPickup.Value, oldChest.Value),
                    "Reserve equipment cells during all supported inventory transfer operations.");
                Config.Remove(oldPickup.Definition);
                Config.Remove(oldChest.Definition);
                Config.Save();
            }
            finally { Config.SaveOnConfigSet = autoSave; }
        }

        private void LateUpdate()
        {
            if (view == null || failed) { TickCrafting(); TickQuickSlots(); TickRecipeTracker(); return; }
            bool arrangementEnabled = preview.Value && arrange.Value;
            if (lastArrangeEnabled != arrangementEnabled)
            {
                lastArrangeEnabled = arrangementEnabled;
                Logger.LogInfo("Equipment arrangement: " + (arrangementEnabled ? "enabled" : "disabled by settings"));
                if (arrangementEnabled) { arrangeFailed = false; arranger.Reset(); }
            }
            if (preview.Value && arrange.Value && !arrangeFailed && !ModCore.SettingsOpen && Time.realtimeSinceStartup >= nextArrange)
            {
                nextArrange = Time.realtimeSinceStartup + .35f;
                try { arranger.Tick(Player.m_localPlayer, m => Logger.LogInfo(m),ReservedLockCells(Player.m_localPlayer?.GetInventory())); }
                catch (Exception e) { arrangeFailed = true; Logger.LogWarning("Equipment arrangement disabled: " + e); }
            }
            try
            {
                if (ModCore.SettingsOpen || Player.m_localPlayer == null)
                    view.Restore();
                else if (InventoryGui.IsVisible())
                    view.Tick(Player.m_localPlayer, quickViewFailed ? null : quickSlots, sorter.CanSort(Player.m_localPlayer,quickSlots), merger.CanMerge(Player.m_localPlayer,quickSlots), preview.Value, sortButtonSize.Value,locks);
                else if (!view.VisualsVisible)
                    view.Restore();
                // IsVisible can turn false at the start of the game's closing
                // animation. Keep the existing styled hierarchy until hidden.
            }
            catch (Exception e)
            {
                failed = true;
                view.Restore();
                Logger.LogWarning("Equipment preview disabled; vanilla layout restored: " + e);
            }
            TickCrafting();
            TickQuickSlots();
            TickRecipeTracker();
        }

        private void TickRecipeTracker()
        {
            recipeTracker?.Tick(isActiveAndEnabled&&craftingEnabled.Value&&!craftingFailed&&showRecipeTracker.Value,
                crafting?.PinEditorOpen==true,InventoryGui.IsVisible()||view?.VisualsVisible==true||crafting?.VisualsVisible==true);
        }

        private void TickCrafting()
        {
            buildingPins?.TickBadges();
            if(crafting==null || craftingFailed || declutterPresent)return;
            try
            {
                if(!craftingEnabled.Value || Player.m_localPlayer==null)crafting.Restore();
                else if(InventoryGui.IsVisible())
                {
                    if(!ModCore.SettingsOpen)crafting.Tick(recipeView.Value);
                    else crafting.BlurSearch();
                }
                else
                {
                    crafting.CloseSearch();
                    if(!crafting.VisualsVisible)crafting.Restore();
                }
                // Do not unskin the still-visible native closing animation.
            }
            catch(Exception e)
            {
                craftingFailed=true;
                try { crafting.Restore(); } catch(Exception restore) { Logger.LogWarning("Crafting restore: "+restore); }
                Logger.LogWarning("Crafting preview disabled; native crafting retained: "+e);
            }
        }

        private void SortInventory(InventorySortMode mode)
        {
            if(!isActiveAndEnabled || failed || view==null || !view.Active) return;
            sorter?.Sort(Player.m_localPlayer,quickSlots,mode,preview.Value,LockedCells(Player.m_localPlayer?.GetInventory()));
        }

        private void MergeInventory()
        {
            if(!isActiveAndEnabled || failed || view==null || !view.Active) return;
            merger?.Merge(Player.m_localPlayer,quickSlots,preview.Value,LockedCells(Player.m_localPlayer?.GetInventory()));
        }

        private void ToggleHoveredLock()
        {
            var player=Player.m_localPlayer;
            if(locks==null || !locks.Enabled || failed || !isActiveAndEnabled || view==null ||
                !view.Active || !InventorySorter.CanEdit(player,quickSlots) || CraftSearchFocused || !Application.isFocused ||
                Menu.IsVisible() || global::Console.IsVisible() || TextInput.IsVisible() ||
                (Chat.instance!=null && Chat.instance.HasFocus())) return;
            view.ToggleHoveredLock(player,locks,preview.Value);
        }

        private void TickQuickSlots()
        {
            if (quickSlots == null || quickViewFailed) return;
            try { quickSlots.Tick(view?.QuickHost,preview.Value,view?.VisualsVisible==true); }
            catch (Exception e) { quickViewFailed = true; quickSlots.Hide(); Logger.LogWarning("Quick slot display disabled: " + e); }
        }

        private void OnDisable() { recipeTracker?.Hide(); buildingPins?.HideBadges(); crafting?.Restore(); view?.Restore(); quickSlots?.Hide(); }
        private void OnDestroy() { recipeTracker?.Dispose(); buildingPins?.Dispose(); craftProgress?.Dispose(); crafting?.Dispose(); quickSlots?.Dispose(); reservation?.Dispose(); drag?.Dispose(); view?.Dispose(); registration?.Dispose(); }
    }
}
