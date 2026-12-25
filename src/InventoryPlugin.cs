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
        public const string Version = "0.1.9";
        private ModRegistration registration;
        private ConfigEntry<bool> preview, arrange, reservePickup, reserveChest;
        private float nextArrange;
        private bool arrangeFailed;
        private readonly EquipmentArrange arranger = new EquipmentArrange();
        private bool? lastArrangeEnabled;
        private EquipmentPreview view;
        private bool failed;
        private EquipmentDrag drag;
        private PickupReservation reservation;
        private bool ReservationBase => isActiveAndEnabled && !failed && !arrangeFailed && preview != null && arrange != null && preview.Value && arrange.Value && !ModCore.SettingsOpen;
        internal bool ReservationEnabled => ReservationBase && reservePickup != null && reservePickup.Value;
        internal bool ChestReservationEnabled => ReservationBase && reserveChest != null && reserveChest.Value;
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
            reservePickup = Config.Bind("Inventory", "Reserve equipment cells during pickup", true);
            reserveChest = Config.Bind("Inventory", "Reserve equipment cells during chest transfer", true);
            registration = ModCore.RegisterMod(Guid, "ValheimInventory");
            var section = registration.AddSection(() => ModCore.Translate("Inventory", "Инвентарь", "Inventar"))
                ;
            section.AddToggle(preview, () => ModCore.Translate("Equipment panel", "Панель экипировки", "Ausrüstung"));
            section.AddToggle(arrange, () => ModCore.Translate("Automatically arrange worn equipment", "Автоматически размещать надетую экипировку", "Getragene Ausrüstung automatisch anordnen"));
            section.AddToggle(reservePickup, () => ModCore.Translate("Reserve equipment cells during pickup", "Резервировать ячейки экипировки при подборе", "Ausrüstungsplätze beim Aufheben reservieren"));
            section.AddToggle(reserveChest, () => ModCore.Translate("Reserve equipment cells during chest transfer", "Резервировать ячейки при переносе из сундука", "Ausrüstungsplätze bei Truhentransfer reservieren"));
            view = new EquipmentPreview(m => Logger.LogInfo(m));
            drag = new EquipmentDrag(this, m => Logger.LogWarning(m), m => Logger.LogInfo(m));
            drag.Install();
            reservation = new PickupReservation(this, m => Logger.LogWarning(m), m => Logger.LogInfo(m));
            reservation.Install();
            Logger.LogInfo("ValheimInventory " + Version + ": standard mode; native inventory coordinates only.");
        }

        private void LateUpdate()
        {
            if (view == null || failed) return;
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
                try { arranger.Tick(Player.m_localPlayer, m => Logger.LogInfo(m)); }
                catch (Exception e) { arrangeFailed = true; Logger.LogWarning("Equipment arrangement disabled: " + e); }
            }
            try
            {
                if (!preview.Value || ModCore.SettingsOpen || Player.m_localPlayer == null || !InventoryGui.IsVisible())
                    view.Restore();
                else
                    view.Tick(Player.m_localPlayer);
            }
            catch (Exception e)
            {
                failed = true;
                view.Restore();
                Logger.LogWarning("Equipment preview disabled; vanilla layout restored: " + e);
            }
        }

        private void OnDisable() { view?.Restore(); }
        private void OnDestroy() { reservation?.Dispose(); drag?.Dispose(); view?.Restore(); registration?.Dispose(); }
    }
}
