using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ValheimInventory
{
    internal enum StackCellRole { Ordinary, Hotbar, QuickSlot, Excluded, ManualLock }

    // No Unity references or item mutation in the planner. All quantities
    // are indexed by actual native cell, not by ItemData list order.
    internal static class StackConsolidation
    {
        internal static StackCellRole[] Roles(SlotLayout layout,IEnumerable<int> bound,bool reserveEquipment,IEnumerable<int> manualLocks = null)
        {
            var roles=new StackCellRole[layout.Capacity];
            for(int i=0;i<layout.Width;i++) roles[i]=StackCellRole.Hotbar;
            foreach(int i in bound??Enumerable.Empty<int>())
                if(i>=0 && i<roles.Length && roles[i]==StackCellRole.Ordinary)
                    roles[i]=StackCellRole.QuickSlot;
            foreach(int i in manualLocks??Enumerable.Empty<int>())
                if(i>=0 && i<roles.Length && roles[i]==StackCellRole.Ordinary)
                    roles[i]=StackCellRole.ManualLock;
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
            foreach(var role in new[]{StackCellRole.Hotbar,StackCellRole.QuickSlot,StackCellRole.ManualLock,StackCellRole.Ordinary})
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
                    ((roles[i]==StackCellRole.Hotbar || roles[i]==StackCellRole.QuickSlot || roles[i]==StackCellRole.ManualLock) && plan[i]<counts[i]))
                    return false;
            }
            if(before!=after) return false;
            result=plan;
            return true;
        }
    }

    // Independently created ItemData records may refer to different runtime
    // objects and contain different transient state. Match stable item identity
    // and preserve meaningful per-stack metadata rather than object identity.
    internal sealed class StackIdentity
    {
        private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        private readonly Type type;
        private readonly Dictionary<string,FieldInfo> fields;
        private readonly FieldInfo name,usesDurability;
        private readonly Func<object,string> prefabName;
        private StackIdentity(Type type,Dictionary<string,FieldInfo> fields,FieldInfo name,
            FieldInfo usesDurability,Func<object,string> prefabName)
        { this.type=type; this.fields=fields; this.name=name; this.usesDurability=usesDurability; this.prefabName=prefabName; }

        internal static StackIdentity Resolve(Type type,Func<object,string> prefabName)
        {
            if(type==null || prefabName==null) return null;
            var fields=new Dictionary<string,FieldInfo>();
            foreach(string field in new[]{"m_shared","m_dropPrefab","m_quality","m_worldLevel","m_variant",
                "m_durability","m_crafterID","m_crafterName","m_customData","m_stack","m_gridPos"})
            {
                var info=type.GetField(field,Flags);
                if(info==null) return null;
                fields.Add(field,info);
            }
            // Newer ItemData stores a per-stack cheat flag. Do not lose or
            // propagate it by merging items with different flags.
            var cheated=type.GetField("m_cheated",Flags);
            if(cheated!=null)
            {
                if(cheated.FieldType!=typeof(bool)) return null;
                fields.Add("m_cheated",cheated);
            }
            var shared=fields["m_shared"].FieldType;
            var name=shared.GetField("m_name",Flags);
            var usesDurability=shared.GetField("m_useDurability",Flags);
            if(name==null || name.FieldType!=typeof(string) ||
                usesDurability==null || usesDurability.FieldType!=typeof(bool) ||
                !typeof(IDictionary<string,string>).IsAssignableFrom(fields["m_customData"].FieldType)) return null;
            return new StackIdentity(type,fields,name,usesDurability,prefabName);
        }

        private object Value(object item,string field)=>fields[field].GetValue(item);
        private static string Normalize(string value)=>value??"";
        private static string PrefabKey(string value)
        {
            const string clone="(Clone)";
            value=Normalize(value);
            return value.EndsWith(clone,StringComparison.Ordinal)?value.Substring(0,value.Length-clone.Length).TrimEnd():value;
        }

        private static bool SameData(IDictionary<string,string> a,IDictionary<string,string> b)
        {
            if(ReferenceEquals(a,b)) return true;
            if((a?.Count??0)!=(b?.Count??0)) return false;
            if((a?.Count??0)==0) return true;
            return a.OrderBy(p=>p.Key,StringComparer.Ordinal).SequenceEqual(b.OrderBy(p=>p.Key,StringComparer.Ordinal));
        }

        internal bool Compatible(object a,object b)=>Mismatch(a,b)==null;

        // A non-null reason also supports diagnostics for apparently identical items.
        // Never log values of custom data or crafter names.
        internal string Mismatch(object a,object b)
        {
            if(a==null || b==null || a.GetType()!=type || b.GetType()!=type || ReferenceEquals(a,b)) return "invalid records";
            var left=Value(a,"m_shared"); var right=Value(b,"m_shared");
            if(left==null || right==null) return "missing shared data";
            var itemName=name.GetValue(left) as string;
            if(string.IsNullOrEmpty(itemName) || !string.Equals(itemName,name.GetValue(right) as string,StringComparison.Ordinal))
                return "item name";
            string pa=PrefabKey(prefabName(Value(a,"m_dropPrefab"))),pb=PrefabKey(prefabName(Value(b,"m_dropPrefab")));
            if(pa.Length>0 && pb.Length>0 && !string.Equals(pa,pb,StringComparison.Ordinal)) return "prefab name";
            foreach(string field in new[]{"m_quality","m_worldLevel","m_variant","m_crafterID"})
                if(!Equals(Value(a,field),Value(b,field))) return field;
            if(fields.ContainsKey("m_cheated") && !Equals(Value(a,"m_cheated"),Value(b,"m_cheated"))) return "m_cheated";
            if(!string.Equals(Normalize(Value(a,"m_crafterName") as string),Normalize(Value(b,"m_crafterName") as string),
                StringComparison.Ordinal)) return "crafter name";
            bool durable=(bool)usesDurability.GetValue(left);
            if(durable!=(bool)usesDurability.GetValue(right)) return "durability mode";
            if(durable && !Equals(Value(a,"m_durability"),Value(b,"m_durability"))) return "durability";
            if(!SameData(Value(a,"m_customData") as IDictionary<string,string>,Value(b,"m_customData") as IDictionary<string,string>))
                return "custom data";
            return null;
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
