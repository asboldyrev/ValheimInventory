# ValheimInventory

Client-only inventory improvements. Experimental 0.1.10; requires ValheimModCore 0.2.1 or later compatible API.

## Test

If worn equipment does not move, capture BepInEx lines containing ValheimInventory, Equipment scan, Worn item and Equipment arrangement. This build logs the actual guard state and item classification.

Disable EquipmentAndQuickSlots and other slot mods. Back up your character first. Open inventory. Worn items of the six supported types move to the matching equipment cell. Unequipped items move to empty regular cells where available; if the grid is full, overflow stays visible and nothing is dropped. Existing inventory coordinates are rearranged without creating, deleting or cloning items. This changes vanilla item positions, but not capacity or save format.

Check the panel, armor/weight badges, equipping/unequipping, replacement, full inventory, chests, crafting, reconnect and toggles in Escape → Mod settings → ValheimInventory. Drag matching items from normal inventory onto equipment cells to queue native equip; wrong types are rejected. Drag worn equipment toward an empty regular cell to queue unequip (arrangement selects a free regular cell, not necessarily the clicked cell). Direct drops from containers onto equipment cells are blocked for this iteration; use ordinary inventory first. A single Reserve equipment cells setting (enabled by default) controls all implemented reservation contexts: ground pickup, individual chest transfers and ordinary-container Take All. Old separate settings are migrated; either old setting disabled means the new setting defaults to disabled, unless the unified setting already exists. Crafting, upgrades, tombstones and load are not restricted yet. Future reservation contexts must use the same setting. Take All currently relies on the native capacity hooks and needs in-game validation. Test quick transfer from a chest into the last regular cell, full regular inventory, matching stacks, outgoing transfer, and disabling the unified reservation. Direct drag into equipment cells is still controlled separately by drag rules. A full incoming stack may be refused if only a partial stack fits through the guarded AddItem overload; native explicit partial transfers remain available. Test automatic and manual ground pickup with all regular cells full, then with partial matching stacks and one regular free cell. Check the `Pickup reservation installed` log for API compatibility. Drag rules apply while panel and automatic arrangement are enabled. Runtime callback and queue access are checked at startup. Disable automatic arrangement to return to unrestricted movement. Turning off the panel stops automatic arrangement as well and restores vanilla UI positions, not historical item order.

CI tests pure ordering and compiles DLL. Runtime behavior needs in-game validation. No public release yet. Expanded capacity and virtual quick slots are future milestones.

Build with .NET 8 and Core at 7da3eec3c038f7e6332f8f7e0ba35b85ec2a7f5c.

For drag issues, send BepInEx lines containing `Equipment drag`. The log includes callback signatures, relevant decisions and native right-click requests. The game runtime still needs validation.
