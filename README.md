# ValheimInventory

Client-side inventory improvements for Valheim. Development version; not ready for installation.

## Design

- Standard mode: reserve equipment cells within the vanilla inventory capacity.
- Expanded mode: additional equipment cells; disabled until save/load and uninstall behavior are verified.
- Quick slots reference inventory coordinates rather than storing copies of items.
- Keep vanilla item serialization authoritative. Never automatically restore a stale backup.
- Derive capacity from the character's current inventory dimensions, including purchased rows.

## First milestone

Read-only inventory diagnostics and a pure slot-layout model. No item movement, inventory resize or save patches yet. Equipment type mapping, UI, hotkeys and compatibility checks follow after validating the game API.

Build: `dotnet build src/ValheimInventory.csproj -c Release`.

Do not test future inventory-mutating builds on a main character without a backup.
