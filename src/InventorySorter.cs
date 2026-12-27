using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using ValheimModCore;

namespace ValheimInventory
{
    internal sealed class InventorySorter
    {
        private readonly NativeInventoryChanged notification;
        private readonly Action<string> log, warn;
        private bool disabled;
        internal InventorySorter(Action<string> log,Action<string> warn)
        {
            this.log=log; this.warn=warn;
            notification=NativeInventoryChanged.Resolve(typeof(Inventory));
            if(notification==null) warn("Inventory sort unavailable: unsupported native inventory Changed signature.");
        }


        internal bool CanSort(Player player,QuickSlots quickSlots)
            => !disabled && notification!=null && CanEdit(player,quickSlots);

        internal static bool CanEdit(Player player,QuickSlots quickSlots)
        {
            if(quickSlots==null || player==null || player.IsDead() ||
                player.IsTeleporting() || player.InCutscene() || ModCore.SettingsOpen || !InventoryGui.IsVisible()) return false;
            var gui=InventoryGui.instance;
            if(gui==null) return false;
            if(EquipmentPreview.Read(gui,"m_dragGo") is GameObject drag && drag!=null) return false;
            if(EquipmentPreview.Read(gui,"m_craftTimer") is float timer && timer>=0) return false;
            return true;
        }

        internal void Sort(Player player,QuickSlots quickSlots,InventorySortMode mode,bool reserveEquipment,IEnumerable<int> manualLocks = null)
        {
            if(!CanSort(player,quickSlots)) return;
            try
            {
                var inv=player.GetInventory();
                if(inv==null) return;
                int width=inv.GetWidth(),height=inv.GetHeight();
                if(width<4 || height<3 || width>32 || height>32) return;
                var layout=new SlotLayout(width,height);
                var items=inv.GetAllItems().ToArray();
                var cells=Enumerable.Repeat(-1,layout.Capacity).ToArray();
                var pinned=InventorySortOrder.ProtectedCells(layout,quickSlots.SortProtectedCells(inv),reserveEquipment,manualLocks);
                var keys=new InventorySortItem[items.Length];
                for(int id=0;id<items.Length;id++)
                {
                    var item=items[id];
                    if(item==null || item.m_shared==null || item.m_stack<=0)
                    { warn("Inventory sort skipped: invalid item data."); return; }
                    var pos=item.m_gridPos;
                    if(!layout.Contains(pos.x,pos.y))
                    { warn("Inventory sort skipped: item outside native grid."); return; }
                    int cell=pos.y*width+pos.x;
                    if(cells[cell]!=-1 || !ReferenceEquals(inv.GetItemAt(pos.x,pos.y),item))
                    { warn("Inventory sort skipped: inconsistent native grid."); return; }
                    cells[cell]=id;
                    if(item.m_equipped || player.IsItemEquiped(item)) pinned[cell]=true;
                    string name=item.m_shared.m_name??"";
                    if(Localization.instance!=null) name=Localization.instance.Localize(name);
                    keys[id]=new InventorySortItem(name,item.GetWeight(),(int)item.m_shared.m_itemType);
                }
                if(!InventorySortOrder.TryPlan(cells,pinned,keys,mode,out var planned))
                { warn("Inventory sort skipped: invalid permutation."); return; }
                if(planned.SequenceEqual(cells)) return;
                var original=items.Select(i=>i.m_gridPos).ToArray();
                int moved=0;
                try
                {
                    for(int i=0;i<planned.Length;i++)
                    {
                        if(planned[i]<0 || planned[i]==cells[i]) continue;
                        items[planned[i]].m_gridPos=new Vector2i(i%width,i/width);
                        moved++;
                    }
                    // Native Changed is resolved against the running game;
                    // a single notification refreshes the normal inventory.
                    notification.Notify(inv);
                }
                catch
                {
                    for(int i=0;i<items.Length;i++) items[i].m_gridPos=original[i];
                    throw;
                }
                log($"Inventory sorted: {mode}, {moved} item positions changed; stacks and protected cells unchanged.");
            }
            catch(Exception e)
            {
                disabled=true;
                warn("Inventory sort disabled after error: "+e);
            }
        }
    }
}
