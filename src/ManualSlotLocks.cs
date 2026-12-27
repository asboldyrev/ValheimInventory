using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using ValheimModCore;

namespace ValheimInventory
{
    internal sealed class ManualSlotLocks
    {
        private readonly ConfigEntry<bool> enabled,reserve;
        private readonly ConfigEntry<string> coordinates;
        internal bool Enabled=>enabled.Value;
        internal bool Reserve=>Enabled && reserve.Value;

        internal ManualSlotLocks(ConfigFile config,ModRegistration registration,Action toggle)
        {
            enabled=config.Bind("Slot locks","Enabled",false,"Enable manual locking of player inventory coordinates.");
            reserve=config.Bind("Slot locks","Reserve empty locked cells",false,"Skip empty manually locked cells during supported automatic additions.");
            coordinates=config.Bind("Slot locks","Coordinates","","Zero-based x,y pairs separated by semicolons. Retained when disabled.");
            var key=config.Bind("Slot locks","Toggle lock",new KeyboardShortcut(KeyCode.L,KeyCode.LeftAlt));
            var section=registration.AddSection(()=>ModCore.Translate("Slot locks","Закрепление ячеек","Platzsperren"));
            section.AddToggle(enabled,()=>ModCore.Translate("Enable manual slot locks","Включить ручное закрепление ячеек","Manuelle Platzsperren aktivieren"));
            section.AddToggle(reserve,()=>ModCore.Translate("Reserve empty locked cells","Резервировать пустые закреплённые ячейки","Leere gesperrte Plätze reservieren"));
            section.AddHotkey("toggleslotlock",key,()=>ModCore.Translate("Lock / unlock hovered cell","Закрепить / открепить ячейку под курсором","Platz unter Mauszeiger sperren / entsperren"),toggle);
            section.AddAction(()=>ModCore.Translate("Clear all slot locks","Снять все закрепления","Alle Platzsperren aufheben"),()=>coordinates.Value="");
        }

        internal int[] Cells(Inventory inv,bool showEquipment)
        {
            if(!Enabled || inv==null || !Valid(inv)) return new int[0];
            return SlotLockPolicy.ActiveCells(coordinates.Value,new SlotLayout(inv.GetWidth(),inv.GetHeight()),true,showEquipment);
        }

        private static bool Valid(Inventory inv)
            => inv.GetWidth()>=4 && inv.GetHeight()>=3 && inv.GetWidth()<=32 && inv.GetHeight()<=32;

        internal bool Toggle(Inventory inv,int index,bool showEquipment)
        {
            if(!Enabled || inv==null || !Valid(inv) || index<0 || index>=inv.GetWidth()*inv.GetHeight()) return false;
            var next=SlotLockPolicy.Toggle(coordinates.Value,new SlotLayout(inv.GetWidth(),inv.GetHeight()),
                index%inv.GetWidth(),index/inv.GetWidth(),true,showEquipment);
            if(next==coordinates.Value) return false;
            coordinates.Value=next;
            return true;
        }
    }
}
