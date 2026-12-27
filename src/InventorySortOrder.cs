using System;
using System.Collections.Generic;
using System.Linq;

namespace ValheimInventory
{
    internal enum InventorySortMode { Name, Weight, Category }

    internal struct InventorySortItem
    {
        internal readonly string Name;
        internal readonly float Weight;
        internal readonly int Category;
        internal InventorySortItem(string name,float weight,int category)
        { Name=name??""; Weight=weight; Category=category; }
    }

    // Only plans an in-place permutation of existing item IDs. Empty roles
    // are -1. No Unity objects, stack merging or changes to item metadata.
    internal static class InventorySortOrder
    {
        internal static bool[] ProtectedCells(SlotLayout layout,IEnumerable<int> bound,bool reserveEquipment = true,IEnumerable<int> manualLocks = null)
        {
            var result=new bool[layout.Capacity];
            for(int i=0;i<result.Length;i++)
                result[i]=i<layout.Width || (reserveEquipment && i>=layout.RegularCapacity);
            foreach(int i in bound??Enumerable.Empty<int>())
                if(i>=0 && i<result.Length) result[i]=true;
            foreach(int i in manualLocks??Enumerable.Empty<int>())
                if(i>=0 && i<result.Length) result[i]=true;
            return result;
        }

        internal static bool TryPlan(int[] cells,bool[] pinned,InventorySortItem[] items,
            InventorySortMode mode,out int[] result)
        {
            result=null;
            if(cells==null || pinned==null || items==null || cells.Length!=pinned.Length ||
                !Enum.IsDefined(typeof(InventorySortMode),mode)) return false;
            var seen=new bool[items.Length];
            foreach(int id in cells)
            {
                if(id==-1) continue;
                if(id<0 || id>=items.Length || seen[id]) return false;
                seen[id]=true;
            }
            if(seen.Any(x=>!x)) return false;
            if(items.Any(x=>float.IsNaN(x.Weight)||float.IsInfinity(x.Weight)||x.Weight<0)) return false;
            // Sequence order comes from original row-major positions, not
            // GetAllItems order. Stable ties and repeat sorts are predictable.
            var movable=cells.Where((id,i)=>!pinned[i] && id>=0);
            var comparer=StringComparer.CurrentCultureIgnoreCase;
            IOrderedEnumerable<int> ordered;
            switch(mode)
            {
                case InventorySortMode.Weight:
                    ordered=movable.OrderByDescending(id=>items[id].Weight).ThenBy(id=>items[id].Name,comparer);
                    break;
                case InventorySortMode.Category:
                    ordered=movable.OrderBy(id=>items[id].Category).ThenBy(id=>items[id].Name,comparer);
                    break;
                default:
                    ordered=movable.OrderBy(id=>items[id].Name,comparer);
                    break;
            }
            var sorted=ordered.ToArray();
            var plan=(int[])cells.Clone();
            int next=0;
            for(int i=0;i<plan.Length;i++)
                if(!pinned[i]) plan[i]=next<sorted.Length?sorted[next++]:-1;
            // Assert invariants before handing a complete plan to the adapter.
            if(next!=sorted.Length ||
                !plan.Where(id=>id>=0).OrderBy(id=>id).SequenceEqual(Enumerable.Range(0,items.Length)) ||
                plan.Where((id,i)=>pinned[i] && id!=cells[i]).Any()) return false;
            result=plan;
            return true;
        }
    }
}
