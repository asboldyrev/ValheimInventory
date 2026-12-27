using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ValheimInventory
{
    internal sealed class InventoryStackMerger
    {
        private readonly NativeInventoryChanged notification;
        private readonly StackIdentity identity;
        private readonly FieldInfo backing;
        private readonly Action<string> log,warn;
        private bool disabled, reportedBacking;
        internal InventoryStackMerger(Action<string> log,Action<string> warn)
        {
            this.log=log; this.warn=warn;
            notification=NativeInventoryChanged.Resolve(typeof(Inventory));
            identity=StackIdentity.Resolve(typeof(ItemDrop.ItemData),
                p=>p is UnityEngine.GameObject go && go!=null?go.name:null);
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            backing=typeof(Inventory).GetField("m_inventory",flags);
            if(notification==null || identity==null || backing==null)
            {
                disabled=true;
                warn("Stack consolidation unavailable: unsupported native inventory/ItemData API.");
            }
        }

        internal bool CanMerge(Player player,QuickSlots quickSlots)
            => !disabled && InventorySorter.CanEdit(player,quickSlots);

        internal void Merge(Player player,QuickSlots quickSlots,bool reserveEquipment,IEnumerable<int> manualLocks = null)
        {
            if(!CanMerge(player,quickSlots)) return;
            try
            {
                var inv=player.GetInventory();
                if(inv==null) return;
                int width=inv.GetWidth(),height=inv.GetHeight();
                if(width<4 || height<3 || width>32 || height>32) return;
                var layout=new SlotLayout(width,height);
                // Only commit to the verified real native backing list.
                // Never assume GetAllItems is a mutable view in future builds.
                var items=backing.GetValue(inv) as List<ItemDrop.ItemData>;
                if(items==null || !ReferenceEquals(items,inv.GetAllItems()))
                {
                    if(!reportedBacking) warn("Stack consolidation skipped: native item list could not be verified.");
                    reportedBacking=true; disabled=true; return;
                }
                var snapshot=items.ToArray();
                var cells=new ItemDrop.ItemData[layout.Capacity];
                var counts=new int[layout.Capacity];
                var limits=new int[layout.Capacity];
                var roles=StackConsolidation.Roles(layout,quickSlots.SortProtectedCells(inv),reserveEquipment,manualLocks);
                var positions=new int[snapshot.Length];
                for(int i=0;i<snapshot.Length;i++)
                {
                    var item=snapshot[i];
                    if(item==null || item.m_shared==null || item.m_stack<=0 ||
                        item.m_shared.m_maxStackSize<item.m_stack)
                    { warn("Stack consolidation skipped: invalid or overfull stack."); return; }
                    var pos=item.m_gridPos;
                    if(!layout.Contains(pos.x,pos.y))
                    { warn("Stack consolidation skipped: item outside native grid."); return; }
                    int cell=pos.y*width+pos.x;
                    if(cells[cell]!=null || !ReferenceEquals(inv.GetItemAt(pos.x,pos.y),item))
                    { warn("Stack consolidation skipped: inconsistent native grid."); return; }
                    cells[cell]=item; positions[i]=cell;
                    counts[cell]=item.m_stack; limits[cell]=item.m_shared.m_maxStackSize;
                    if(item.m_equipped || player.IsItemEquiped(item)) roles[cell]=StackCellRole.Excluded;
                }
                var blocked=new HashSet<string>();
                bool Compatible(int dst,int src)
                {
                    if(!string.Equals(cells[dst].m_shared.m_name,cells[src].m_shared.m_name,StringComparison.Ordinal))
                        return false;
                    string reason=identity.Mismatch(cells[dst],cells[src]);
                    if(reason==null) return true;
                    if(blocked.Count<8)
                        blocked.Add($"{cells[dst].m_shared.m_name} ({dst%width+1},{dst/width+1}) <- ({src%width+1},{src/width+1}): {reason}");
                    return false;
                }
                if(!StackConsolidation.TryPlan(counts,limits,roles,Compatible,out var plan))
                { warn("Stack consolidation skipped: invalid plan."); return; }
                if(blocked.Count>0) log("Stack consolidation: incompatible matching names: "+string.Join("; ",blocked));
                if(plan.SequenceEqual(counts)) { log("Stack consolidation: no eligible transfers."); return; }
                // The plan uses the existing record in each destination. It
                // changes only stack sizes and removes exhausted donors.
                var oldCounts=positions.Select(p=>counts[p]).ToArray();
                var newCounts=positions.Select(p=>plan[p]).ToArray();
                for(int i=0;i<positions.Length;i++)
                {
                    int p=positions[i];
                    if(!ReferenceEquals(inv.GetItemAt(p%width,p/width),snapshot[i]))
                    { warn("Stack consolidation skipped: grid changed before commit."); return; }
                }
                if(!StackMergeTransaction.TryApply(items,snapshot,oldCounts,newCounts,
                    i=>i.m_stack,(i,n)=>i.m_stack=n,()=>notification.Notify(inv)))
                { warn("Stack consolidation skipped: stale item list."); return; }
                int freed=newCounts.Count(n=>n==0);
                log($"Inventory stacks consolidated: {freed} cells freed; priority cells replenished, equipped and bound items preserved.");
            }
            catch(Exception e)
            {
                disabled=true;
                warn("Stack consolidation disabled after error: "+e);
            }
        }
    }
}
