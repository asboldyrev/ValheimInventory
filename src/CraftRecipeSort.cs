using System;
using System.Collections.Generic;
using System.Globalization;

namespace ValheimInventory
{
    [Flags]
    internal enum CraftRecipeSort { None=0, Name=1, Type=2, Level=4, CraftableFirst=8 }

    internal readonly struct CraftRecipeSortKey
    {
        internal readonly string Name;
        internal readonly int? Type, Level;
        internal readonly bool? CanCraft;
        internal CraftRecipeSortKey(string name,int? type,int? level,bool? canCraft)
        {Name=name;Type=type;Level=level;CanCraft=canCraft;}
    }

    // Sort only indices of UI rows, never the input collection or native
    // recipe selection. Unknown metadata sorts last; exact ties remain native.
    internal static class CraftRecipeOrder
    {
        private static int Compare<T>(T? a,T? b) where T:struct,IComparable<T>
        {
            if(!a.HasValue)return b.HasValue?1:0;
            if(!b.HasValue)return -1;
            return a.Value.CompareTo(b.Value);
        }
        private static int Name(string a,string b)
        {
            if(string.IsNullOrEmpty(a))return string.IsNullOrEmpty(b)?0:1;
            if(string.IsNullOrEmpty(b))return -1;
            return CultureInfo.InvariantCulture.CompareInfo.Compare(a,b,CompareOptions.IgnoreCase);
        }
        private static int Availability(bool? a,bool? b)
        {
            // true before false, unknown after both.
            int Rank(bool? v)=>v==true?0:v==false?1:2;
            return Rank(a).CompareTo(Rank(b));
        }
        internal static int[] Order(IReadOnlyList<CraftRecipeSortKey> keys,CraftRecipeSort flags)
        {
            var order=new int[keys.Count];
            for(int i=0;i<order.Length;i++)order[i]=i;
            if(flags==CraftRecipeSort.None)return order;
            Array.Sort(order,(i,j)=>{
                var a=keys[i];var b=keys[j];int n;
                if((flags&CraftRecipeSort.CraftableFirst)!=0 && (n=Availability(a.CanCraft,b.CanCraft))!=0)return n;
                if((flags&CraftRecipeSort.Level)!=0 && (n=Compare(a.Level,b.Level))!=0)return n;
                if((flags&CraftRecipeSort.Type)!=0 && (n=Compare(a.Type,b.Type))!=0)return n;
                if((flags&CraftRecipeSort.Name)!=0 && (n=Name(a.Name,b.Name))!=0)return n;
                return i.CompareTo(j);
            });
            return order;
        }
    }
}
