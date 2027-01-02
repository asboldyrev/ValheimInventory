# Deferred behavior decisions

## Equipment swap from a manually locked coordinate

Reported during the 0.1.29 in-game test (both manual lock and reserve-empty-locked-cells enabled):
- A carrying-weight belt is worn in the utility/equipment cell.
- A wisp item (Wisplight) occupies a manually locked ordinary cell.
- Equipping the wisp correctly replaces the belt, but the displaced belt is moved to another free ordinary cell instead of the original, now-empty locked cell.

This follows the current automatic-equipment placement and empty-lock reservation policy. The desired behavior for a swap has not been decided. Revisit whether the displaced item should return to the source coordinate, whether this should apply only to equipment swaps, and what to do when the inventory is full or multiple utilities are involved. Do not change the behavior yet. Test manual equipping, unequipping, hotbar/quick/manual locks and both reservation settings before choosing a rule.

**Decision (2027-01-02):** Deferred beyond the initial publication. The owner is comfortable with the existing placement behavior and does not currently need a change. Revisit only if the owner identifies a concrete need or users request it. No change to equipment or reservation logic for now.

## Intermediate recipe resource calculation

**Decision (2027-01-02):** Deferred. Recursively expanding missing crafted ingredients into their own ingredients would complicate both the calculation and the compact resource interface (multiple recipes, production buildings, inventory quantities, and intermediate outputs). Keep the existing direct-ingredient totals for the initial publication. Revisit only if there is a concrete need for production-chain planning.

## Resources in nearby containers

**Decision (2027-01-02):** Deferred. The owner does not currently see a useful personal use case. Keep the existing inventory-only availability counts. Revisit if users request this feature and its scope is agreed.

## Initial publication

Upgrade tracking in 0.1.54 has been checked in-game by the owner and appears to work. All three deferred features are outside the initial publication scope; proceed with initial public release 1.0.0; no deferred feature is included.
