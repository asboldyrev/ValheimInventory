# Save compatibility acceptance tests

Use a disposable local character and a separate world, with backed-up character and world files.

1. Record each item, quality, stack, durability and equipped state before testing.
2. Check stock inventory and inventory with purchased rows.
3. In standard mode, verify reserved equipment cells, equipment changes, full inventory, crafting upgrades, death, tombstone pickup, save and reload.
4. Remove the plugin and reload: each original item must still exist exactly once.
5. Expanded mode remains disabled until verified against the actual game build: empty and full vanilla inventory, save/load, removal, reinstallation, purchased rows, death and tombstone retrieval.
6. Verify both local and dedicated-server play. Do not enable automatic restoration from stale backups.
7. Test with EquipmentAndQuickSlots disabled; later add an explicit compatibility guard before enabling mutations.

For 0.1.12, additionally test worn and unworn upgrades with ordinary space available and full, with reservation on and off. Record inputs and outputs, quality and equipped state. The upgrade scope changes only a successful native reserved-cell placement when an eligible cell is available; native refusals are unchanged. For 0.1.13, test direct world interaction, Take All and individual incoming grave transfers with empty, partially filled and fully occupied ordinary space, also with reservation disabled. Record exact item counts, stack sizes, quality and equipped state before death and after recovery. Native original positions or reserved-cell fallback may temporarily contain unequipped items; normal arrangement should evacuate them when ordinary space exists. If genuine capacity is exhausted, verify remaining items are still in the tombstone. Verify reloading and recovering after a second death, and test on a dedicated server. Capture `Grave reservation installed` and `Grave reservation:` log lines if behavior differs from vanilla.


For 0.1.14, bind three ordinary cells with F6–F8 while holding an item in the native cursor, then close inventory and use food, potion, weapon/tool as applicable. Verify the cell remains bound after moving, consuming or replacing the item, and the empty cell is inert. Verify clicking an inventory quick slot to bind, RMB to clear, changing count 0–8, configurable shortcuts and settings/chat/console/map blocking gameplay use. Reopen after reload, check purchased rows and removing the plugin without any changes to item count or save format. Confirm the HUD strip and inventory strip do not overlap native indicators at the player's resolution. No test should cause an item in another inventory or equipment cell to be used or rebound.

For 0.1.15, confirm the new inventory strip background encloses the slots and hint, and the strip is below the native inventory at different slot counts and row counts. Test Top against the full vanilla bar (no overlap), then Bottom beside guardian power and health, with and without a selected power, and at different GUI scales/resolutions. Reconnect and verify the selected position persists; existing slots and hotkeys remain unchanged. If a HUD overhaul prevents the bottom anchor from being measured, the default top layout remains available. Log lines starting with `Quick slots: HUD layout` identify the anchor chosen.