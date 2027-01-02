# ValheimInventory

**A unified client-side inventory and crafting overhaul for Valheim, powered by [ValheimModCore](https://thunderstore.io/c/valheim/p/asboldyrev/ValheimModCore/).**

Keep equipment organized, use configurable quick slots, sort and consolidate stacks, find recipes more easily, and plan crafting, upgrades and construction with a shared resource checklist.

Version **1.0.0** is the first public release.

Screenshots show ValheimInventory in use alongside the optional ValheimHUD and ValheimNavigation mods.

## Features

### Inventory and equipment

- Themed inventory and container windows with occupied slots, weight, armor, item quality and stack counts.
- Optional six-cell equipment sidebar with automatic arrangement of worn items and configurable reservation of equipment cells.
- No extra physical storage: equipment positions use the existing native inventory grid and can be returned to the ordinary grid by hiding the sidebar.
- Sort by localized name, total stack weight or item type. Independently combine compatible partial stacks.
- Player sorting preserves the hotbar, equipped items, reserved equipment and assigned quick-slot coordinates. Combine stacks fills existing protected hotbar/quick-slot stacks first, without using them as donors.
- Independent sorting and stack combining for the opened chest or other supported ordinary container. No nearby-container scanning or remote ownership changes.
- Optional manual cell locks, including a separate setting to reserve empty locked cells during supported automatic additions.

![Inventory with equipment, quick slots, slot locks and a separate chest toolbar](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/inventory-and-container.webp)

[Alternative inventory layout without the equipment sidebar](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/inventory-without-sidebar.webp)

### Virtual quick slots

Configure **0–8** shortcuts for existing inventory cells. Three are enabled by default (F6, F7 and F8); additional keys can be assigned in settings.

- In the inventory, pick up an item and press the desired shortcut or click its virtual slot to bind the item's coordinate. The item stays in its original inventory cell.
- Close the inventory and use the shortcut to use the current item at that coordinate.
- Right-click a virtual slot in the inventory to clear its binding.
- Choose one or two HUD rows and top or bottom placement. With ValheimHUD active, the quick slots dock beside the food column when space permits, retaining their normal size.

Bindings refer to **cells, not individual items**. An empty cell does nothing; moving a different item into a bound cell changes what the shortcut uses.

[Quick-slot configuration screenshot](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/quick-slot-settings.webp)

### Crafting interface

- Core-themed hand crafting and crafting stations, with a choice of native-style list or compact icon grid.
- Live localized search by item name, independent of filters and sorting.
- Combine sorting by craftability, station level, item type and name. The **G/L** button switches between global defaults and a remembered local sorting preference for each station type.
- Context-specific item type and biome filters, including subcategories for gear, food and meads. Filter choices are remembered per station type.
- Recipe favorites: click the star beside the selected recipe; use the star in the toolbar to show favorites only.
- Native crafting, upgrading, repairing and recipe availability remain under the game's control.

**List view**

![Forge recipes in list view with sorting and biome filters](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/crafting-list.webp)

**Grid view**

![Forge recipes in compact grid view](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/crafting-grid.webp)

### Pinned recipes, upgrades and building plans

1. Select a creation recipe and click the pin beside its favorite star.
2. Open the compact plan editor with the checklist icon beside the search field.
3. In **Recipes**, enter the desired number of output items or use +/- to adjust by one crafting batch. The target initially rounds up to a complete batch; actual progress subtracts the delivered quantity, including multi-craft output.
4. In **Materials**, view the combined inventory/required ingredient counts for all active plans.
5. In **Sets**, save the current plan under a name, then activate it again later. Choose Add or Replace when an active plan already exists.

**Active recipes and reusable sets**

![Pinned recipes with editable output quantities](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/pinned-recipes.webp)

![Named recipe sets with a hover preview of their contents](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/saved-sets.webp)

To plan equipment upgrades, select an item in **Upgrade**, pin it and choose the target quality in the same editor. The material list includes the requirements of every remaining upgrade level. Each confirmed upgrade updates the plan until the goal is reached.

**Upgrade planning**

![Pinned staff upgrade with a target quality of 4](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/upgrade-goals.webp)

![Combined material requirements for all remaining upgrade levels](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/upgrade-materials.webp)

To pin a building, open the native building menu, hover over a piece and press **Alt+P** (configurable). A pin badge identifies planned pieces; successful local placements reduce the remaining count.

![Pinned building pieces and compact material tracker beside the building menu](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/building-plans.webp)

The compact resource HUD displays missing materials first, updates as crafting and construction progress, and moves to measured free space beside open windows or below the minimap. It hides when there is no active plan, when the full editor is open or when the game's modal UI needs the space.

**Adaptive resource tracker**

![Compact materials tracker beside the crafting window](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/materials-inventory.webp)

![In-game resource checklist below the minimap](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/materials-hud.webp)

Saved sets preserve their original targets independently of active progress. When adding a set, ordinary quantities are combined; matching upgrade goals keep the higher target rather than adding levels.

## Installation

Install through r2modman, Thunderstore Mod Manager or a compatible manager; dependencies are installed automatically.

Required:
- [BepInExPack Valheim 5.4.2360](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/)
- [ValheimModCore 0.2.4](https://thunderstore.io/c/valheim/p/asboldyrev/ValheimModCore/)

For manual installation, install both dependencies and place the included `plugins/ValheimInventory.dll` in `BepInEx/plugins/ValheimInventory/`. Remove older duplicate copies before launching.

**Client-side only.** Dedicated servers and other players do not need to install this mod. Back up your character before switching between inventory mods.

## Settings and shortcuts

Open **Escape → Mod settings → ValheimInventory** in a loaded world. The interface uses Core's theme, scale and language preferences (English, Russian and German labels).

| Setting | Default |
| --- | --- |
| Equipment and quick-slot panel | On |
| Automatically arrange worn equipment | On |
| Reserve equipment cells | On |
| Sort button size | 50% |
| Virtual quick-slot count | 3 (F6–F8) |
| HUD position (without ValheimHUD) | Top |
| Quick-slot HUD rows | One |
| Enable manual slot locks | Off |
| Reserve empty locked cells | Off |
| Lock/unlock hovered inventory cell | Alt+L |
| Custom crafting interface | On |
| Recipe view | List |
| Pin/unpin hovered building | Alt+P |
| Show pinned recipe materials | On |

Global recipe sorting toggles are off by default. Local sorting/filter choices, slot locks, shortcut bindings, favorites, active plans and saved sets are persisted in the local BepInEx configuration and shared across characters on that installation.

Config: `BepInEx/config/asboldyrev.valheim.inventory.cfg`.

![In-game settings for inventory, crafting and building shortcuts](https://raw.githubusercontent.com/asboldyrev/ValheimInventory/release/1.0.0/docs/screenshots/settings.webp)

## Compatibility and limitations

- Do not use simultaneously with EquipmentAndQuickSlots, AzuExtendedPlayerInventory, ExtendedPlayerInventory or ExtraSlots. ValheimInventory declares conflicts with their known plugin GUIDs. Other inventory-replacement mods may also conflict.
- If Declutter is detected, ValheimInventory disables its own crafting interface and recipe tracking to avoid competing layouts. The player's inventory features remain available.
- ValheimHUD and ValheimNavigation are optional integrations, not dependencies. Other HUD or UI mods may need separate integration.
- Container actions use the game's existing ownership and save mechanisms. They are unavailable for tombstones or when native access/safe synchronization cannot be confirmed.
- Equipment reservation retains a conservative capacity check for fixed-output crafting. Current gameplay mechanics are not replaced; supported grave recovery prefers unreserved cells but allows native capacity when necessary.
- Material totals include direct fixed ingredients and current player-inventory counts, not nearby chests or recursive production chains. Unknown or alternative-ingredient recipes are marked as omitted.
- Upgrade plans track one goal per recipe and expected current quality, not a unique persistent item ID. An identical item at that quality can satisfy the goal. Saved upgrade sets capture the original starting and target qualities; if the intended item is at a different quality, unpin and pin it again.
- The mod does not increase native inventory capacity, add game prefabs, or require custom item-save data. Settings and coordinates are retained locally.
- Controller-specific traversal and all third-party mod combinations have not been comprehensively tested. Unsupported native signatures or geometry may disable individual features rather than interfere with vanilla operations.

If something goes wrong, include the game version, mod versions, steps to reproduce and the relevant BepInEx log (`BepInEx/LogOutput.log`) in a [GitHub issue](https://github.com/asboldyrev/ValheimInventory/issues).

## Credits and source

- [ValheimModCore](https://github.com/asboldyrev/ValheimModCore) — shared native UI, settings and shortcut framework.
- [Lucide](https://lucide.dev/) — icon library.
- [Declutter](https://github.com/bazilisx/Declutter) and [Valheim Wiki](https://valheim.weirdgloop.org/) — recipe classification facts and functional inspiration. ValheimInventory uses its own UI, layout and implementation.
- Licensed under MIT. See [third-party notices](https://github.com/asboldyrev/ValheimInventory/blob/release/1.0.0/THIRD_PARTY_NOTICES.md).

[Source code](https://github.com/asboldyrev/ValheimInventory/tree/release/1.0.0) · [Changelog](https://github.com/asboldyrev/ValheimInventory/blob/release/1.0.0/CHANGELOG.md) · [Test plan](https://github.com/asboldyrev/ValheimInventory/blob/release/1.0.0/docs/test-plan.md)
