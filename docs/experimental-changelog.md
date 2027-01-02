# Changelog

## 0.1.54 (experimental)
- Pin equipment upgrades with the existing selected-recipe pin control in Upgrade. Edit the absolute target quality using the existing compact recipe editor, show current → target and cap at the native maximum.
- Sum the native fixed ingredients at each destination quality and share the totals with the resource tab and adaptive HUD. Advance on confirmed successful native upgrades, independently of creation pins and favorites.
- Support mixed upgrade, building and crafting goals in saved sets; duplicate upgrade goals merge by the higher target, not by additive quantity. Existing v1/v2 plans are supported, and v3 stores quality ranges. One goal per recipe and expected quality, without modifying item data.
- Add regression tests for quality bounds, delivery, level-specific material totals, snapshots and merging.

## 0.1.53 (experimental)
- Align the compact gameplay resource tracker to the actual right edge of the minimap, beneath the navigation legend; prefer fewer rows before moving to another safe dock.
- Subtract the actual delivered output quantity from active recipe pins, including Shift multi-craft, existing stack growth and bonus output; calculate direct material totals from the remaining full batches. Preserve exact partial-batch progress in active pins and named sets, while still reading existing whole-batch configurations.
- Add regression tests for exact delivery, batch quantities, partial saved sets and responsive minimap docking.

## 0.1.52 (experimental)
- Add an optional always-compact, non-interactive HUD of aggregated pinned-recipe materials, with live inventory/needed counts and missing materials first. Hide when no plan is active or the explicit editor is open.
- Dock in measured free screen space in gameplay, inventory, crafting stations, containers and the native building menu, accounting for vanilla HUD and known ValheimHUD/navigation widgets across canvas scales. Fit fewer rows or hide if space is insufficient; show overflow and unresolved-recipe counts. Keep the existing editor for all recipes, sets and detailed resources.
- Hide on loading, portals, death, map, settings and other modal gameplay contexts. Add one settings toggle (on by default); use Core interface scale with no additional layout dependency.

## 0.1.51 (experimental)
- Show a small gold Lucide pin badge on pinned building tiles in the native build menu, updating against each tile's current piece identity after tab/tool changes, pin toggles and completed targets. The badge is non-interactive, uses no native favorite state and normally docks in the lower-right corner.
- Keep the shortcut and progress tracking independent if rendering indicators is unavailable.

## 0.1.50 (experimental)
- Add a configurable Core hotkey (Alt+P by default) for pinning/unpinning the actual native building-menu recipe under the pointer. Show a short localized notification; leave native selection and favorites unchanged.
- Track construction targets by stable prefab identity alongside crafting targets, with quantity editing, persistent reusable sets, native piece icons and aggregated fixed materials.
- Decrement one construction target after a successful local native placement only; failed placement and removal do not advance plans. Unsupported native signatures safely disable the corresponding feature.

## 0.1.49 (experimental)
- Render the pinned recipe editor and its non-interactive tooltips on one shared sorting canvas, keeping hints as the last sibling after opening, changing pages or switching tabs.
- Show full localized recipe names when hovering either the recipe icon or the entire label/batch area, without expanding rows or intercepting quantity buttons.

## 0.1.48 (experimental)
- Add a compact Sets tab for named, reusable snapshots of the current pinned recipes and target batch counts. Save, activate, rename and delete sets independently of crafting progress and favorites.
- Activation into a non-empty active list offers Add (sum matching recipe quantities), Replace or Cancel. Completed recipes never mutate saved sets; duplicate names and excessive merged quantities are rejected without partial changes.
- Store sets in the mod configuration across sessions and stations; use guarded text input, inline confirmation, Lucide action icons and existing adaptive dock.

## 0.1.47 (experimental)
- Dock the active recipe and material editor beside the crafting station using live window bounds, with compact pagination and a safe description-only fallback. Do not cover inventory, chest, repair or the craft action.
- Put editor and hover hints on the same root canvas and keep tooltips above the hovered overlay, including when switching ingredients.

## 0.1.46 (experimental)
- Add a compact Materials tab beside Recipes in the active pin editor. Aggregate direct fixed ingredient requirements across remaining crafting batches, show live player-inventory vs required counts, and flag unresolved or alternative-ingredient recipes without inventing totals.
- Decrement the matching active pin only after a native local-player creation operation actually delivers a complete output batch. Remove completed pins; keep favorites unchanged. Ignore failed/cancelled crafts, upgrades, ordinary pickups and chest transfers. No adaptive HUD or saved sets yet.

## 0.1.45 (experimental)
- Add independent persistent active crafting plans with a Lucide pin on the selected creation recipe and a compact, explicitly opened list editor beside recipe search.
- Edit target output quantities directly or adjust by a crafting batch; display batch multiplication for multi-output recipes. Remove entries individually, page through longer lists, and retain plans across station changes and restarts.
- Extend the existing game-input guard to cover numeric quantity editing. No automatic crafting, progress or material tracking yet.

## 0.1.44 (experimental)
- Add persistent recipe favorites via a selected-recipe Lucide star and a separate favorites-only filter beside G/L. The filter combines with existing search/type/biome filters and is saved per station type. Favorites use stable recipe/prefab/batch identity, independent of language and recipe sorting. No pin/quantity or HUD tracking changes yet.

## 0.1.43 (experimental)
- Align the gameplay quick-slot strip to the bottom of the ValheimHUD food column; extra rows grow upward. Use the original native quick-slot sizing and spacing, converted through screen coordinates, independent of food icon size. Alternative docks never shrink the cells.

## 0.1.42 (experimental)
- Dock gameplay quick slots beside the active ValheimHUD food column: same canvas and scale, follow live food offsets and icon size, retain configured row count, avoid resource meters and screen bounds. Fall back to the existing native position when no compatible dock is available.
- Hide durability tracks on fully repaired items; retain damaged and broken tool indicators.

## 0.1.41 (experimental)
- Fix intermittent first-hover tooltip wrapping/overflow: measure an active invisible unwrapped layout before sizing the wrapped text, then verify the rendered mesh height. Apply to both sort and filter hints.
- Persist selected recipe types, subcategories and biomes per station type, independently of G/L and across restarts. Search text stays temporary. Save explicit changes only; ignore malformed config safely and test serialization.

## 0.1.40 (experimental)
- Add separate compact category and biome filter rows above recipe details, without reducing recipe-list width. Native details use a shorter vertical area; unsupported geometry skips filters safely.
- Station-dependent categories and subcategories, all nine biomes including Ocean, plus unknown classification. Combine with search and sorting in List/Grid.
- Native recipes are filtered on a copied input; options derive from the complete native list. Temporary filters reset on close or station change.
- Import factual item classification data from MIT-licensed Declutter (Valheim Wiki) and infer missing categories/biomes from native metadata; add original Lucide filter icons and regression tests.

## 0.1.39 (experimental)
- Move crafting sort tooltips onto a non-interactive root-canvas overlay above recipe rows and details. Measure wrapped text, size the opaque background accordingly, and clamp to screen bounds. Hide on closing, settings, station changes and disposal.
- Derive CI artifact names from the manifest version.

## 0.1.38 (experimental)
- Persistent global recipe sorting in Core settings, with per-station local overrides and a G/L toggle. Local choices survive switching back to global.

## 0.1.37 — experimental
- Refresh the native unfiltered recipe panel once after the search/sort header has reserved viewport space on initial opening, reopening and station changes. Addresses the reported Oat Milk recipe missing in List mode until searching. Use the same native refresh path as search, force layout before/after, reset scroll to top, defer during crafting/dragging and coalesce an immediate search with initialization. Include diagnostic native row counts/content height when changed and lifecycle regression tests. No recipe eligibility changes.

## 0.1.36 — experimental
- Add four composable Core/Lucide recipe sorting toggles below search, shared by List and Grid: localized name, native item type, ascending required station level, and craftable first. Fixed precedence: craftable, level, type, name, native order; all off restores native order.
- Reposition existing recipe rows without changing native indices, selection, listeners, or requirements. Refresh order on native metadata changes; retain search input guard. Sorting options are session-wide; controller index navigation may retain native order. Category filters and per-station persistence deferred. Add deterministic permutation tests.

## 0.1.35 — experimental
- Isolate recipe search typing from gameplay: block the native input path responsible for the reported Cyrillic й/physical Q autorun; don't special-case individual bindings. Advertise the keyboard capture through the native chat-focus check (also used by Core), gate player/controller input and named ZInput actions and keyboard queries. Keep raw TMP input and pointer events intact.
- Protect the frame in which Escape, Enter or a click ends editing, preserve the current query on Escape, and release capture on close, hidden field, scene change or disposal. No gameplay key rebinding, persistent input state or Core update.
- Fail closed for search on unsupported input signatures. Add focus-lifetime regression tests; verify actual vanilla and mod shortcuts in-game. Mods polling raw Unity input without a focus check may still need compatibility work.

## 0.1.34 — experimental
- Add a compact Core search field with Lucide search and clear glyphs above the native recipe column, shared by List and Grid; reserve a separate header area for subsequent sorting/filter controls. Preserve the rest of the crafting panel.
- Case- and accent-insensitive localized name matching, whitespace-separated AND terms, stable native order; filter a copy of the input to the native recipe-list UI only. Native selection, craft/upgrade and requirements remain authoritative. Keep the query across tabs and reset on close or station change.
- Defer manual refresh during an active craft/drag, prevent local shortcut actions while typing, indicate empty results and restore unfiltered native crafting when disabled. Declutter guard retained; unknown APIs/geometry skip search.
- Regression tests for normalization, multiple terms, empty results, original list identity and order; game runtime verification required.

## 0.1.33 — experimental
- Remove the separate vanilla repair-button backing plate and use Core button state colors for all repair states; retain the native hammer, repair availability glow, tooltip and action.
- Keep grid content at least viewport-height and align short grids at the top; preserve long-grid scroll position and restore ordinary list geometry.
- Add regression tests for short/long grids, nested padding and UI scale.

## 0.1.32 — experimental
- First crafting UI iteration: shared dark Core window for inventory and station crafting, native controls retained; independently toggle theming and List/Grid recipe presentation.
- Preserve native recipe order, selected details, crafting/upgrade requirements, repair, variant controls and scroll interaction. Grid geometry is reversible; no recipe/item mutation.
- Skip crafting theming when Declutter is loaded; inventory features remain available. Record future search, sorting and filters as separate work.
- Add pure recipe grid geometry tests; verify visual layout and native interactions in-game on multiple stations.

## 0.1.31 — experimental
- Add independent container-only sorting (name, weight, item type) and combine stacks to a vertical detached toolbar outside the container's upper-right corner. Share native Core button style, Lucide icons, hover hints, action divider and size setting with the player toolbar.
- All container cells participate, including the first row and single-slot gifts. No player equipment, locks or quick-slot reservations apply. Separate sorting and merging preserve quantities, positions of remaining stacks and meaningful identity, including cheat-state compatibility.
- Require the open container's native write ownership, in-use state, valid network view, current saved contents and native save callback before mutation; notify once using the vanilla inventory API. Never claim ownership or add RPCs. Skip tombstones and stale or unsupported containers. Keep native scroll and action buttons unchanged.
- Add container layout, ownership/snapshot, small-grid, permutation and consolidation regression tests. Local and multiplayer game checks required.

## 0.1.30 — experimental
- Guard recognized positional add/move calls in ordinary-container Take All, including the granted network response. Skip only empty reserved targets so the native bulk transfer can retry ordinary placement; keep existing stack additions, manual drops and grave recovery unchanged.
- Move the Lucide manual-lock marker to the right, above the stack count.
- Record the reported equipment-swap case from a reserved locked source as a deferred behavior decision. Do not change equipment arrangement.
- Add batch-position regression tests for both reservation settings, ordinary and grave transfers, occupied locked stacks, native fallback and full inventories.

## 0.1.29 — experimental
- Add opt-in manual inventory slot locks (disabled by default); configurable Alt+L while hovering a cell, Lucide lock marker only for active locks, local coordinate persistence and clear-all action. Disabled/dormant coordinates are retained but inactive.
- Protect empty and occupied locks from sorting; replenish manual locks after hotbar and saved quick slots but before ordinary stacks, never drain them. Exclude equipment cells while displayed as equipment.
- Add independent Reserve empty locked cells option (off by default). Respect it for existing supported pickup/container/crafting scopes and equipment evacuation, bypass it for explicit chest drops; keep safe native grave and committed craft fallbacks. No capacity or save format changes.
- Add tests for coordinate encoding, resizing, disabled settings, sort/merge precedence, empty-cell masks, upgrade/recovery fallback and equipment displacement.

## 0.1.28 — experimental
- Visually separate the three sorting modes from the combine-stacks action with a subtle Core-colored rule and wider scaled gap. Keep them within the same toolbar, with vertical rule inline and horizontal rule when detached.
- Preserve the original button size slider, sorting pitch, bottom/right alignment, detached frame top anchor, tooltips and inventory/container dimensions. Extend geometry tests across every slider value and several UI scales and grid sizes.
- No changes to sorting, merging, inventory data or Core dependency.

## 0.1.27 — experimental
- Fix combine stacks rejecting independent records of the same resource because of runtime reference equality or transient fields. Match stable shared item/prefab names, quality, world level, variant, crafter and custom data, and durability only when used.
- Keep hotbar → bound quick slots → ordinary cells priority and transactional commit unchanged. Log the reason when same-name stacks are incompatible and when a manual click has no eligible transfers.
- Add regression tests for the reported wood splits (25 + 13 + 12, then 25 from a second stack, then the remaining 25), independent data objects, protected-only stacks, and meaningful metadata differences.

## 0.1.26 — experimental
- Add separate Lucide combine-stack button to both toolbar layouts. Keep the existing per-button size setting and right/top alignment.
- Replenish native hotbar stacks first, then saved quick-slot stacks from ordinary cells; never drain protected slots or fill empty protected slots. Exclude equipped items and reserved equipment cells. Consolidate remaining ordinary stacks in row-major order without moving survivors.
- Require conservative metadata compatibility, validate the entire quantity plan, verify native backing list and item coordinates, remove exhausted donors and notify native inventory once. Roll back list and counts if commit fails. No container changes or automatic merging on sort.
- Add deterministic/randomized conservation, priority, identity, rollback, and four-button geometry regression tests.

## 0.1.25 — experimental
- Right-align the inline sorting controls to the last ordinary-grid column, keeping their bottom alignment. Move the hover hint directly above the new control position.
- Add a shared Sort button size slider (0–100, default 50) for both sidebar modes. At minimum the three buttons and gaps span one native cell; at maximum retain the original 0.1.24 button dimensions. Scale the icon, inter-button gaps and detached toolbar padding together.
- Add tests for endpoint geometry, right alignment, intermediate values, both sidebar modes and unchanged grid/chest dimensions.

## 0.1.24 — experimental
- Keep the themed inventory/container when the equipment and quick-slot sidebar is disabled. Restore all native cells to the main grid, use its full capacity, preserve items and bindings, suppress the separate inventory shortcut fallback, and keep gameplay HUD shortcuts active.
- Replace textual sorting buttons with three Lucide icons and localized hover hints. Keep the controls in the vacant last-row area with the sidebar on; place them in a separate compact vertical block at the bag's upper right with the sidebar off.
- Sort the full ordinary grid when the sidebar is disabled; always protect equipped items, the native hotbar and saved shortcut coordinates. Preserve existing arrangement/reservation enablement semantics.
- Adopt Lucide as the icon standard; bundle only the needed raster masks, original SVGs and license. Add regression tests for both layouts, toolbar clearance, capacity, chest width and conditional protection.

## 0.1.23 — experimental
- Add explicit Name, Weight (heaviest stack first) and Type sorting to the ordinary inventory. Use the existing vacant bottom-row footprint, without changing panel height or container docking.
- Keep the entire native hotbar, all equipment positions, held/equipped items and all valid saved virtual shortcut coordinates (even empty or inactive) fixed. Validate the entire permutation, notify the native inventory once and revert positions on notification error. No stack merging, new capacity or item metadata changes.
- Add permutation, stable order, protection, full-inventory and invalid-snapshot regression tests. Manual slot locks and stack consolidation remain separate next iterations.

## 0.1.22 — experimental
- Correct the gameplay quick-slot backing: prefer a live visible neutral slot background, reject opaque white and selected-sample tints, and keep a dark translucent fallback with no extra border.
- Show a separate blue tint for equipped items, left-align arbitrary shortcut labels at the top, and center stack quantities with spaced separators in the HUD. Preserve compact inventory quantities, durability, existing placement/row settings and all bindings.
- Add regression tests for tint safety and HUD quantity formatting. Final visual comparison requires the running game.

## 0.1.21 — experimental
- Add an independent one/two-row gameplay HUD setting alongside Top/Bottom position; keep one row as the default for existing configurations.
- Distribute shortcuts evenly in row-major order (8 = 4+4, 5 = 3+2). Preserve the previous bottom-row alignment by growing upward; top rows grow downward.
- Fit HUD width using the longest row only. Keep native visual styling, existing HUD placement fallbacks, bindings and integrated inventory layout unchanged.
- Add layout regression tests for all slot counts and row preferences. Notification/building-menu collision avoidance remains deferred.

## 0.1.20 — experimental
- Read native hotbar sprites, icon and label styling from the running game for the virtual gameplay HUD; retain a lightweight visual fallback when native parts are unavailable. Display live stack amounts (including one remaining stackable item) and durability.
- Show current/maximum stack amounts in inventory shortcuts without changing their binding coordinates.
- Keep existing Top/Bottom HUD positions, dimensions and placement logic unchanged while placement alternatives are evaluated.
- Expand the container height when action buttons wrap and make room for four complete rows and native content padding when the available canvas permits it. Large containers retain the native scroll viewport and full-size cells.
- Add quantity and height regression tests. No changes to inventory data, storage, item use or transfer logic.

## 0.1.19 — experimental
- Dock the container at the width of the regular player grid, excluding equipment and virtual slots.
- Keep the action buttons on the header row when their full widths fit; otherwise move them to their own right-aligned row. Reserve space for the title, count and current weight.
- Give the vertical scrollbar a separate gutter, fit the native viewport below the header, and keep native cell pitch, clipping, vertical offset and input handling.
- Defer restoring the vanilla inventory and container visuals until their native hierarchy is hidden; retain the integrated quick slots through the closing animation.
- Add layout regression tests. No changes to item data, grid capacity, transfer logic or hotkey bindings.

## 0.1.18 — experimental
- Compact one-row inventory header: title, adjacent occupancy fraction, weight meter, armor, equipment. Remove equipment collapse and keep the original six equipment cells always visible at native grid pitch.
- Place up to eight virtual inventory slots beneath equipment in four columns, without changing normal gameplay HUD or bindings.
- Display a full solid red weight meter and flashing red weight number when overweight.
- Dock the container flush beneath the player window with matching width/background, matching title styling, adjacent occupied/total count, weight card and compact native action buttons on the right.
- Fix scroll-dependent container positioning: use the stable native background, never off-screen content-cell bounds, never scale the container root or switch sides. Preserve native scroll and resize its fixed viewport only on constrained layouts where supported.
- Add layout regression tests and restore native container geometry and visual state when disabled; no change to transfer or save mechanics.

## 0.1.17 — experimental
- Make the player and native container backgrounds opaque with solid Core-colored underlays.
- Add understated cell surfaces/borders and a separate warm outline for quick-slot bindings without blocking item icons. Replace the blue worn-item decoration with a tinted frame.
- Strengthen inventory title hierarchy; compact armor and weight cards and their meter independently of window width. Match quick-slot cell spacing to the native grid.
- Restyle the native container background, cells, title and actions. Move the entire container below the complete player window or beside it when space is limited; fit the native root to the available canvas area. Preserve all native interactions and restore transforms/visuals on close.
- Add geometry tests for container placement and compact metrics. No change to reservation, binding, capacity or inventory transfer logic.

## 0.1.16 — experimental
- Introduce the unified Core-themed inventory, equipment and quick-slot window while retaining all existing native grid controls.
- Show regular-cell occupancy, armor, current/capacity weight and meter, quality and hotkey-bound ordinary cell highlights.
- Add an equipment collapse toggle; show equipment during drag/gamepad activity or overflow. Restore native visuals when disabled or on failure.
- Keep item movement, reservation settings, virtual binding and HUD placement unchanged. No new capacity. Sorting, locks and stack consolidation remain planned.

## 0.1.15 — experimental
- Add a fitted shared inventory quick-slot background and compact instructions; use the native inventory skin at runtime.
- Improve HUD tile transparency, icon size and label contrast.
- Add a persisted Top / Bottom HUD position in Core settings. Top aligns below actual native hotbar bounds; Bottom aligns beside guardian power or the health / food group with width fitting and a safe top fallback.
- Preserve bindings, count, native use, inventory interaction and all reservation behavior. Add layout geometry tests.

## 0.1.14 — experimental
- Add capacity-neutral, coordinate-bound virtual quick slots (default three, configurable 0–8).
- Use Core hotkeys (F6–F8 initially; additional slots unassigned), native item use and native drag cancellation. Bind via selected ordinary inventory item; clear via RMB or settings.
- Show a noninteractive HUD strip and separate inventory binding strip with live icon, stack and key labels. Config stores coordinates only; no item placement or save changes.
- Keep equipment reservation and grave recovery unchanged. Add coordinate, resize and live-cell binding regression tests.

## 0.1.13 — experimental
- Apply unified reservation to grave recovery as a soft ordinary-cell placement preference, never a capacity restriction.
- Scope incoming tombstone UI transfers and recognized world Take All / granted RPC response to the local player; fail open on unsupported signatures.
- Preserve native explicit positions, native transfer failures and valid reserved placement when ordinary space is exhausted. No changes to death handling, saves, item counts, access checks or inventory size.
- Add regression tests for full recovery capacity and nested scope precedence.

## 0.1.12 — experimental
- Apply unified reservation to local equipment upgrades, without the new-item craft capacity preflight.
- Preserve in-place changes and ordinary native placement; for a native reserved-cell placement, prefer the free original ordinary cell, matching worn origin or another ordinary cell.
- Keep native capacity checks, material consumption, equipment state and placement fallback; never reject an upgrade output.
- Add upgrade placement tests across multiple inventory heights. Grave recovery and save/load remain native.

## 0.1.11 — experimental
- Apply the unified equipment reservation to new fixed-output crafting via a preflight before native DoCrafting.
- Count already-empty ordinary cells conservatively, including batch output; prefer regular cells during native placement.
- Do not reject item additions or capacity checks after crafting starts. Retain vanilla placement fallback if an unexpected shortage occurs.
- Leave upgrades, variable-output recipes, grave recovery and save/load on native behavior; no new setting.
- Add quantity and overflow regression tests.

## 0.1.10 — experimental
- Unify pickup and chest reservation into one setting for all supported reservation contexts.
- Migrate previous values conservatively (either old opt-out disables the new setting); existing unified value wins. Remove obsolete keys.
- Scope ordinary-container Take All to the existing native capacity hooks; explicitly exclude tombstones. Runtime bulk-transfer behavior needs testing.
- Future crafting and other reservation contexts must use the same setting, not independent user switches.
- Equipment type validation and automatic arrangement remain independent of capacity reservation.

## 0.1.9 — experimental
- Extend reservation to ordinary container selection/release transfers with an independent setting.
- Scope only incoming transfers from the current non-tombstone container; no change to Take All, crafting, save/load, grave retrieval or outgoing transfers.
- Reuse the tested native free-slot and capacity hooks without resizing the inventory.
- Add transfer-context tests and installation diagnostics.

## 0.1.8 — experimental
- Scope equipment-cell reservation to local ground pickup only (automatic and recognized manual Pickup callbacks).
- Preserve normal last-row cells, matching stack space and native capacity checks; refuse new stacks when ordinary cells are full.
- No temporary resizing or inventory-list modification. Load, crafting, tombstones and container transfers remain unchanged.
- Add independent settings toggle, API diagnostics and pure capacity tests.

## 0.1.7 — experimental
- Match Valheim 1.0.32 callback signatures confirmed by runtime logs, including ItemData in selection/release and Vector2i in right-click.
- Read position from the correct callback argument using Harmony __args; pass the actual action item's grid position to native right-click.
- Add regression tests for modern and legacy callback signatures and argument forwarding.
- Keep layout, arrangement and drag rules unchanged.

## 0.1.6 — experimental
- Route drag equip/unequip through the native inventory right-click callback instead of inspecting the private action queue.
- Resolve actual callback signatures, including optional trailing arguments; detect both setup parameter orders.
- Handle the native release callback when its signature matches, as well as selection.
- Log runtime API signatures, relevant drag decisions and native action requests.
- Keep arrangement, slot policy, capacity and visuals unchanged.

## 0.1.5 — experimental
- Reject invalid drag targets in equipment cells and unsafe swaps.
- Drag matching items from player inventory to equip using the native animated action queue.
- Drag worn items toward empty regular cells to unequip; arrangement selects a free regular cell.
- Drag worn items onto unworn same-type items to request replacement.
- Container-to-equipment direct drops deferred; use normal inventory first.
- No changes to capacity, pickup reservation, or quick slots.

## 0.1.4 — experimental
- Fix runtime MethodAccessException on private Inventory.Changed(bool,bool).
- Resolve exact runtime signature and optional defaults before moving items; support legacy no-argument method.
- Roll back item coordinates if notification fails; refuse unsupported signatures.
- Test repeated private invocation and default argument forwarding.

## 0.1.3 — experimental
- Replace legacy mouse input and stale drag reference guard with native drag visual.
- Recognize native equipped state and item equipped flag.
- Notify inventory via native Changed API directly; log scan, blockers and movements.
- Keep layout and capacity unchanged from 0.1.2.

## 0.1.2 — experimental
- Native-style equipment background, adjusted position and readable heading.
- Automatically arrange worn equipment within existing grid; no item creation, deletion, drop or capacity changes.
- Preserve ordinary overflow when full. Toggle arrangement independently.
- No drag-to-equip or strict reserved-cell validation yet.

## 0.1.1 — experimental
- Preview six native inventory cells as a paperdoll-style two-column group, without changing their inventory coordinates.
- Core settings toggle and EN/RU/DE labels.
- Block known conflicting inventory slot mods.
- No item type enforcement, equipment automation, new physical cells or virtual quick slots yet.

## 0.1.0 — experimental
- Read-only inventory dimension diagnostics.
- Capacity-neutral equipment layout model.
- Automated layout checks and reproducible DLL/Thunderstore packaging.
