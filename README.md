# ValheimInventory

Client-only inventory improvements for Valheim. Experimental 0.1.1. Requires ValheimModCore 0.2.1 or later compatible API.

## Test this build

Disable EquipmentAndQuickSlots and other inventory slot mods first. Back up your character. Open inventory: the last six native cells should move into a labeled two-column group on the right. All slots remain ordinary cells: any item may be placed there; no equipment logic yet. Check clicks, dragging, tooltips, crafting and containers, repeated opening/closing and different row counts. Escape → Mod settings → ValheimInventory toggles the preview and restores the original positions. Report screenshots and BepInEx errors.

No items, inventory capacity or save files are modified by this preview. It is not a public release. The arrangement is a prototype, not final.

## Design

Standard mode reserves six existing cells; expanded mode will add equipment-only cells after verifying vanilla load and uninstall behavior. Quick slots will reference existing inventory coordinates. No separate authoritative item store or automatic stale-backup restore.

Build with .NET 8, using ValheimModCore at 7da3eec3c038f7e6332f8f7e0ba35b85ec2a7f5c. See CI.
