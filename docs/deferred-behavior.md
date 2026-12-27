# Deferred behavior decisions

## Equipment swap from a manually locked coordinate

Reported during the 0.1.29 in-game test (both manual lock and reserve-empty-locked-cells enabled):
- A carrying-weight belt is worn in the utility/equipment cell.
- A wisp item (Wisplight) occupies a manually locked ordinary cell.
- Equipping the wisp correctly replaces the belt, but the displaced belt is moved to another free ordinary cell instead of the original, now-empty locked cell.

This follows the current automatic-equipment placement and empty-lock reservation policy. The desired behavior for a swap has not been decided. Revisit whether the displaced item should return to the source coordinate, whether this should apply only to equipment swaps, and what to do when the inventory is full or multiple utilities are involved. Do not change the behavior yet. Test manual equipping, unequipping, hotbar/quick/manual locks and both reservation settings before choosing a rule.
