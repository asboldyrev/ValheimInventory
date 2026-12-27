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

        internal bool Available => !disabled;
        internal bool CanMerge(Player player,QuickSlots quickSlots)
            => Available && InventorySorter.CanEdit(player,quickSlots);

        internal void Merge(Player player,QuickSlots quickSlots,bool reserveEquipment,IEnumerable<int> manualLocks = null)
        {
            if(!CanMerge(player,quickSlots)) return;
            MergeTarget(player.GetInventory(),player,quickSlots,reserveEquipment,manualLocks,null);
        }

        internal void MergeContainer(Inventory inv,Func<bool> canCommit)
        {
            if(!Available || canCommit==null) return;
            MergeTarget(inv,null,null,false,null,canCommit);
        }

        private void MergeTarget(Inventory inv,Player player,QuickSlots quickSlots,
            bool reserveEquipment,IEnumerable<int> manualLocks,Func<bool> canCommit)
        {
            bool container=canCommit!=null;
            try
            {
                if(inv==null) return;
                int width=inv.GetWidth(),height=inv.GetHeight();
                if(!ContainerActionPolicy.TryCapacity(width,height,out int capacity) ||
                    (!container&&(width<4||height<3))) return;
                // Only commit to the verified real native backing list.
                // Never assume GetAllItems is a mutable view in future builds.
                var items=backing.GetValue(inv) as List<ItemDrop.ItemData>;
                if(items==null || !ReferenceEquals(items,inv.GetAllItems()))
                {
                    if(!reportedBacking) warn("Stack consolidation skipped: native item list could not be verified.");
                    reportedBacking=true; disabled=true; return;
                }
                var snapshot=items.ToArray();
                var cells=new ItemDrop.ItemData[capacity];
                var counts=new int[capacity];
                var limits=new int[capacity];
                var roles=container?new StackCellRole[capacity]:StackConsolidation.Roles(new SlotLayout(width,height),quickSlots.SortProtectedCells(inv),reserveEquipment,manualLocks);
                var positions=new int[snapshot.Length];
                for(int i=0;i<snapshot.Length;i++)
                {
                    var item=snapshot[i];
                    if(item==null || item.m_shared==null || item.m_stack<=0 ||
                        item.m_shared.m_maxStackSize<item.m_stack)
                    { warn("Stack consolidation skipped: invalid or overfull stack."); return; }
                    var pos=item.m_gridPos;
                    if(pos.x<0||pos.y<0||pos.x>=width||pos.y>=height)
                    { warn("Stack consolidation skipped: item outside native grid."); return; }
                    int cell=pos.y*width+pos.x;
                    if(cells[cell]!=null || !ReferenceEquals(inv.GetItemAt(pos.x,pos.y),item))
                    { warn("Stack consolidation skipped: inconsistent native grid."); return; }
                    cells[cell]=item; positions[i]=cell;
                    counts[cell]=item.m_stack; limits[cell]=item.m_shared.m_maxStackSize;
                    if(!container && (item.m_equipped || player.IsItemEquiped(item))) roles[cell]=StackCellRole.Excluded;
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
                // Recheck ownership and the saved copy immediately before writing.
                if(container&&!canCommit()) return;
                if(!StackMergeTransaction.TryApply(items,snapshot,oldCounts,newCounts,
                    i=>i.m_stack,(i,n)=>i.m_stack=n,()=>notification.Notify(inv)))
                { warn("Stack consolidation skipped: stale item list."); return; }
                int freed=newCounts.Count(n=>n==0);
                log(container?$"Container stacks consolidated: {freed} cells freed.":
                    $"Inventory stacks consolidated: {freed} cells freed; priority cells replenished, equipped and bound items preserved.");
            }
            catch(Exception e)
            {
                disabled=true;
                warn((container?"Container stack":"Stack")+" consolidation disabled after error: "+e);
            }
        }
    }
}
