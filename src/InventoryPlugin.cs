using System;
using BepInEx;
using UnityEngine;

namespace ValheimInventory
{
    [BepInPlugin(Guid, "ValheimInventory", Version)]
    public sealed class InventoryPlugin : BaseUnityPlugin
    {
        public const string Guid = "asboldyrev.valheim.inventory";
        public const string Version = "0.1.0";
        private Player observedPlayer;
        private int observedWidth = -1;
        private int observedRows = -1;
        private float nextCheck;

        private void Awake()
        {
            if (Application.isBatchMode)
            {
                enabled = false;
                return;
            }
            Logger.LogInfo("ValheimInventory " + Version + ": read-only diagnostics enabled.");
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + 1f;
            var player = Player.m_localPlayer;
            if (player == null)
            {
                observedPlayer = null;
                return;
            }

            try
            {
                var inventory = player.GetInventory();
                if (inventory == null)
                    return;
                int width = inventory.GetWidth();
                int rows = inventory.GetHeight();
                if (observedPlayer == player && observedWidth == width && observedRows == rows)
                    return;
                observedPlayer = player;
                observedWidth = width;
                observedRows = rows;
                var layout = new SlotLayout(width, rows);
                Logger.LogInfo($"Inventory: {width}x{rows}; proposed layout: {layout.RegularCapacity} regular + {SlotLayout.EquipmentCount} equipment. No cells modified.");
            }
            catch (Exception exception)
            {
                Logger.LogError("Inventory diagnostics disabled: " + exception);
                enabled = false;
            }
        }
    }
}
