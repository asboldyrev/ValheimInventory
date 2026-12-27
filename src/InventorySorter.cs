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


        internal bool Available => !disabled && notification!=null;
        internal bool CanSort(Player player,QuickSlots quickSlots)
            => Available && CanEdit(player,quickSlots);

        internal static bool CanEdit(Player player,QuickSlots quickSlots)
            => quickSlots!=null && CanEditInventory(player);

        internal static bool CanEditInventory(Player player)
        {
            if(player==null || player.IsDead() ||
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
            SortTarget(player.GetInventory(),player,quickSlots,mode,reserveEquipment,manualLocks,null);
        }

        internal void SortContainer(Inventory inv,InventorySortMode mode,Func<bool> canCommit)
        {
            if(!Available || canCommit==null) return;
            SortTarget(inv,null,null,mode,false,null,canCommit);
        }

        private void SortTarget(Inventory inv,Player player,QuickSlots quickSlots,InventorySortMode mode,
            bool reserveEquipment,IEnumerable<int> manualLocks,Func<bool> canCommit)
        {
            bool container=canCommit!=null;
            try
            {
                if(inv==null) return;
                int width=inv.GetWidth(),height=inv.GetHeight();
                if(!ContainerActionPolicy.TryCapacity(width,height,out int capacity) ||
                    (!container&&(width<4||height<3))) return;
                var items=inv.GetAllItems().ToArray();
                var cells=Enumerable.Repeat(-1,capacity).ToArray();
                var pinned=container?new bool[capacity]:InventorySortOrder.ProtectedCells(new SlotLayout(width,height),quickSlots.SortProtectedCells(inv),reserveEquipment,manualLocks);
                var keys=new InventorySortItem[items.Length];
                for(int id=0;id<items.Length;id++)
                {
                    var item=items[id];
                    if(item==null || item.m_shared==null || item.m_stack<=0 || (container && item.m_shared.m_maxStackSize<item.m_stack))
                    { warn("Inventory sort skipped: invalid item data."); return; }
                    var pos=item.m_gridPos;
                    if(pos.x<0||pos.y<0||pos.x>=width||pos.y>=height)
                    { warn("Inventory sort skipped: item outside native grid."); return; }
                    int cell=pos.y*width+pos.x;
                    if(cells[cell]!=-1 || !ReferenceEquals(inv.GetItemAt(pos.x,pos.y),item))
                    { warn("Inventory sort skipped: inconsistent native grid."); return; }
                    cells[cell]=id;
                    if(!container && (item.m_equipped || player.IsItemEquiped(item))) pinned[cell]=true;
                    string name=item.m_shared.m_name??"";
                    if(Localization.instance!=null) name=Localization.instance.Localize(name);
                    keys[id]=new InventorySortItem(name,item.GetWeight(),(int)item.m_shared.m_itemType);
                }
                if(!InventorySortOrder.TryPlan(cells,pinned,keys,mode,out var planned))
                { warn("Inventory sort skipped: invalid permutation."); return; }
                if(planned.SequenceEqual(cells)) return;
                var original=items.Select(i=>i.m_gridPos).ToArray();
                // Recheck the live grid and the container's write authority after planning.
                if(container && (!inv.GetAllItems().SequenceEqual(items) ||
                    cells.Where((id,cell)=>id>=0&&!ReferenceEquals(inv.GetItemAt(cell%width,cell/width),items[id])).Any() || !canCommit())) return;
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
                log($"{(container?"Container":"Inventory")} sorted: {mode}, {moved} item positions changed; stacks unchanged.");
            }
            catch(Exception e)
            {
                disabled=true;
                warn((container?"Container":"Inventory")+" sort disabled after error: "+e);
            }
        }
    }
}
