namespace ValheimInventory
{
    internal enum DragDecision { Native, Reject, EquipDragged, UnequipDragged, EquipTarget }

    internal static class EquipmentDragRules
    {
        internal static DragDecision Decide(bool fromPlayer, bool toPlayer, int sourceSlot, int targetSlot,
            int draggedType, bool worn, bool occupied, int targetType, bool targetWorn, bool sameCell)
        {
            if (sameCell) return DragDecision.Native;
            if (toPlayer && targetSlot >= 0)
            {
                if (draggedType != targetSlot) return DragDecision.Reject;
                // Keep transfers from containers on native ordinary cells until container
                // transactions and replacement at full capacity have their own tests.
                if (!fromPlayer) return DragDecision.Reject;
                return worn ? DragDecision.Reject : DragDecision.EquipDragged;
            }
            if (fromPlayer && sourceSlot >= 0)
            {
                if (!toPlayer) return occupied ? DragDecision.Reject : DragDecision.Native;
                if (worn)
                {
                    if (!occupied) return DragDecision.UnequipDragged;
                    return targetType == sourceSlot && !targetWorn
                        ? DragDecision.EquipTarget : DragDecision.Reject;
                }
                // Do not swap an ordinary item into a reserved cell.
                if (occupied) return DragDecision.Reject;
            }
            return DragDecision.Native;
        }
    }
}
