using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ValheimInventory
{
    internal enum StackCellRole { Ordinary, Hotbar, QuickSlot, Excluded }

    // No Unity references or item mutation in the planner. All quantities
    // are indexed by actual native cell, not by ItemData list order.
    internal static class StackConsolidation
    {
        internal static StackCellRole[] Roles(SlotLayout layout,IEnumerable<int> bound,bool reserveEquipment)
        {
            var roles=new StackCellRole[layout.Capacity];
            for(int i=0;i<layout.Width;i++) roles[i]=StackCellRole.Hotbar;
            foreach(int i in bound??Enumerable.Empty<int>())
                if(i>=0 && i<roles.Length && roles[i]==StackCellRole.Ordinary)
                    roles[i]=StackCellRole.QuickSlot;
            if(reserveEquipment)
                for(int i=layout.RegularCapacity;i<roles.Length;i++) roles[i]=StackCellRole.Excluded;
            return roles;
        }

        internal static bool TryPlan(int[] counts,int[] limits,StackCellRole[] roles,
            Func<int,int,bool> compatible,out int[] result)
        {
            result=null;
            if(counts==null || limits==null || roles==null || compatible==null ||
                counts.Length!=limits.Length || counts.Length!=roles.Length) return false;
            for(int i=0;i<counts.Length;i++)
                if(counts[i]<0 || limits[i]<counts[i] || !Enum.IsDefined(typeof(StackCellRole),roles[i])) return false;

            var plan=(int[])counts.Clone();
            // Priority cells are destinations only. They are never emptied,
            // even if two priority cells hold identical items. Empty cells
            // are never used; only top up a stack that already exists.
            foreach(var role in new[]{StackCellRole.Hotbar,StackCellRole.QuickSlot,StackCellRole.Ordinary})
            {
                for(int dst=0;dst<plan.Length;dst++)
                {
                    if(roles[dst]!=role || plan[dst]==0 || plan[dst]>=limits[dst]) continue;
                    // In the ordinary phase fill earlier stacks using later
                    // ones. This maximizes freed cells without relocating any
                    // surviving item or making an earlier stack partial again.
                    int start=role==StackCellRole.Ordinary?dst+1:0;
                    for(int src=start;src<plan.Length && plan[dst]<limits[dst];src++)
                    {
                        if(src==dst || roles[src]!=StackCellRole.Ordinary || plan[src]==0 ||
                            limits[src]!=limits[dst] || !compatible(dst,src)) continue;
                        int amount=Math.Min(limits[dst]-plan[dst],plan[src]);
                        plan[dst]+=amount;
                        plan[src]-=amount;
                    }
                }
            }

            // Fail closed on any invalid proposal before touching game data.
            long before=0,after=0;
            for(int i=0;i<plan.Length;i++)
            {
                before+=counts[i]; after+=plan[i];
                if(plan[i]<0 || plan[i]>limits[i] ||
                    (counts[i]==0 && plan[i]!=0) ||
                    (roles[i]==StackCellRole.Excluded && counts[i]!=plan[i]) ||
                    ((roles[i]==StackCellRole.Hotbar || roles[i]==StackCellRole.QuickSlot) && plan[i]<counts[i]))
                    return false;
            }
            if(before!=after) return false;
            result=plan;
            return true;
        }
    }

    // Conservative identity check: stricter than the game's normal
    // name/quality/world-level matching. Require every remaining ItemData
    // field to agree so no metadata is silently discarded. Unknown reference
    // fields are only compatible if they share the exact same object.
    internal sealed class StackIdentity
    {
        private readonly Type type;
        private readonly FieldInfo[] fields;
        private StackIdentity(Type type,FieldInfo[] fields) { this.type=type; this.fields=fields; }

        internal static StackIdentity Resolve(Type type)
        {
            if(type==null) return null;
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
            var fields=new List<FieldInfo>();
            for(Type t=type;t!=null;t=t.BaseType) fields.AddRange(t.GetFields(flags));
            // Modern Valheim stacks distinguish world level. If any expected
            // identity field has changed, don't guess at compatibility.
            foreach(string name in new[]{"m_shared","m_quality","m_worldLevel","m_stack","m_gridPos"})
                if(fields.Count(f=>f.Name==name)!=1) return null;
            return new StackIdentity(type,fields.Where(f=>f.Name!="m_stack" && f.Name!="m_gridPos").ToArray());
        }

        internal bool Compatible(object a,object b)
        {
            if(a==null || b==null || a.GetType()!=type || b.GetType()!=type || ReferenceEquals(a,b)) return false;
            foreach(var field in fields)
            {
                object left=field.GetValue(a),right=field.GetValue(b);
                if(ReferenceEquals(left,right)) continue;
                if(left==null || right==null) return false;
                if(left is IDictionary<string,string> ld && right is IDictionary<string,string> rd)
                {
                    if(ld.Count!=rd.Count || !ld.OrderBy(p=>p.Key,StringComparer.Ordinal)
                        .SequenceEqual(rd.OrderBy(p=>p.Key,StringComparer.Ordinal))) return false;
                }
                else if(field.FieldType.IsValueType || left is string)
                {
                    if(!Equals(left,right)) return false;
                }
                else return false;
            }
            return true;
        }
    }

    // Commit once to a verified backing list. A failed native notification
    // restores both exact item records and stack quantities, not cloned data.
    internal static class StackMergeTransaction
    {
        internal static bool TryApply<T>(List<T> inventory,T[] snapshot,int[] before,int[] after,
            Func<T,int> read,Action<T,int> write,Action notify) where T:class
        {
            if(inventory==null || snapshot==null || before==null || after==null || read==null || write==null || notify==null ||
                inventory.Count!=snapshot.Length || before.Length!=snapshot.Length || after.Length!=snapshot.Length) return false;
            long oldTotal=0,newTotal=0;
            bool changed=false;
            for(int i=0;i<snapshot.Length;i++)
            {
                if(snapshot[i]==null || !ReferenceEquals(inventory[i],snapshot[i]) || before[i]<=0 ||
                    after[i]<0 || read(snapshot[i])!=before[i]) return false;
                changed|=before[i]!=after[i]; oldTotal+=before[i]; newTotal+=after[i];
            }
            if(oldTotal!=newTotal) return false;
            if(!changed) return true;
            try
            {
                for(int i=0;i<snapshot.Length;i++)
                    if(before[i]!=after[i]) write(snapshot[i],after[i]);
                for(int i=snapshot.Length-1;i>=0;i--)
                    if(after[i]==0) inventory.RemoveAt(i);
                notify();
                return true;
            }
            catch
            {
                for(int i=0;i<snapshot.Length;i++)
                    if(before[i]!=after[i]) write(snapshot[i],before[i]);
                inventory.Clear(); inventory.AddRange(snapshot);
                throw;
            }
        }
    }
}
