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
        public const string Version = "0.1.1";
        private ModRegistration registration;
        private ConfigEntry<bool> preview;
        private EquipmentPreview view;
        private bool failed;

        private void Awake()
        {
            if (Application.isBatchMode || !ModCore.Ready)
            {
                enabled = false;
                return;
            }
            preview = Config.Bind("Inventory", "Equipment layout preview", true);
            registration = ModCore.RegisterMod(Guid, "ValheimInventory");
            registration.AddSection(() => ModCore.Translate("Inventory", "Инвентарь", "Inventar"))
                .AddToggle(preview, () => ModCore.Translate("Equipment layout preview", "Предпросмотр ячеек экипировки", "Ausrüstungsvorschau"));
            view = new EquipmentPreview(m => Logger.LogInfo(m));
            Logger.LogInfo("ValheimInventory " + Version + ": layout preview; no item or save changes.");
        }

        private void LateUpdate()
        {
            if (view == null || failed) return;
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
        private void OnDestroy() { view?.Restore(); registration?.Dispose(); }
    }
}
