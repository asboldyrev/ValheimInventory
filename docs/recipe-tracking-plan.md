# Recipe tracking UX (agreed 2027-01-01)

- Skip recipe grouping. Keep the existing recipe list/grid, search, filters and sorting.
- Distinguish favorites (persistent), active pinned recipe quantities, and reusable named recipe sets. Save sets independently of current progress; activating a set copies target quantities into active tracking.
- Crafting: explicit star/pin in selected recipe information, optional configurable pin hotkey. Quantity edited directly in pin management, not via a held mouse button/slider. Show output quantities and batch operations explicitly; update remaining quantities after successful player crafting.
- Building: configurable keyboard hotkey on hovered build piece, no middle-button override or changes to vanilla building favorites.
- Compact resource-tracking view in all gameplay/interface contexts; no separate expanded automatic display. Reposition relative to actual inventory, chest, station, building menu or HUD geometry so it does not obstruct the interfaces. Hide during loading/settings/map. Detailed editing of reusable sets and quantities remains an explicit management action.
- Keep functionality in ValheimInventory with optional ValheimHUD awareness, not a hard dependency.
- Quick-slot fixes verified by the owner; resumed with recipe favorites (0.1.44). 0.1.45 adds active creation pins and quantity editing as a separate compact, explicit editor. Local active plans survive reload; each multi-output target rounds up to full craft batches. Upgrades are excluded until quality-specific tracking is designed. Next: resources/progress, reusable sets, building hotkey, compact adaptive HUD.
