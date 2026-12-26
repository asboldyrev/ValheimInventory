# Save compatibility acceptance tests

Use a disposable local character and a separate world, with backed-up character and world files.

1. Record each item, quality, stack, durability and equipped state before testing.
2. Check stock inventory and inventory with purchased rows.
3. In standard mode, verify reserved equipment cells, equipment changes, full inventory, crafting upgrades, death, tombstone pickup, save and reload.
4. Remove the plugin and reload: each original item must still exist exactly once.
5. Expanded mode remains disabled until verified against the actual game build: empty and full vanilla inventory, save/load, removal, reinstallation, purchased rows, death and tombstone retrieval.
6. Verify both local and dedicated-server play. Do not enable automatic restoration from stale backups.
7. Test with EquipmentAndQuickSlots disabled; later add an explicit compatibility guard before enabling mutations.

For 0.1.12, additionally test worn and unworn upgrades with ordinary space available and full, with reservation on and off. Record inputs and outputs, quality and equipped state. The upgrade scope changes only a successful native reserved-cell placement when an eligible cell is available; native refusals are unchanged. Grave recovery is not intercepted yet.
