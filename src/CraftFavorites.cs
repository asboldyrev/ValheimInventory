using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ValheimInventory
{
    // Recipe identity, not localized item names, list indices, or item instances.
    // The amount distinguishes alternative batch-size recipes for one output.
    internal sealed class CraftFavorites
    {
        private readonly HashSet<string> values=new HashSet<string>(StringComparer.Ordinal);
        internal int Count=>values.Count;
        private static string StableName(string name)
        {
            name=name??"";
            const string clone="(Clone)";
            return name.EndsWith(clone,StringComparison.Ordinal)?name.Substring(0,name.Length-clone.Length):name;
        }
        internal static string Key(string recipe,string output,int amount)
        {
            output=StableName(output);
            if(string.IsNullOrEmpty(output)||amount<1)return null;
            return Uri.EscapeDataString(StableName(recipe))+"|"+Uri.EscapeDataString(output)+"|"+amount.ToString(CultureInfo.InvariantCulture);
        }
        internal bool Contains(string key)=>key!=null&&values.Contains(key);
        internal bool Toggle(string key)
        {
            if(string.IsNullOrEmpty(key))return false;
            if(!values.Remove(key))values.Add(key);
            return true;
        }
        internal string Serialize()=>values.Count==0?"":"v1|"+string.Join(",",values.OrderBy(k=>k,StringComparer.Ordinal).Select(Uri.EscapeDataString));
        internal bool Restore(string value)
        {
            values.Clear();
            if(string.IsNullOrEmpty(value))return true;
            if(!value.StartsWith("v1|",StringComparison.Ordinal))return false;
            var parsed=new HashSet<string>(StringComparer.Ordinal);
            try
            {
                foreach(var field in value.Substring(3).Split(','))
                {
                    if(string.IsNullOrEmpty(field))return false;
                    var key=Uri.UnescapeDataString(field);
                    var parts=key.Split('|');
                    if(parts.Length!=3||string.IsNullOrEmpty(parts[1])||
                        !int.TryParse(parts[2],NumberStyles.None,CultureInfo.InvariantCulture,out int amount)||amount<1)return false;
                    parsed.Add(key);
                }
                foreach(var key in parsed)values.Add(key);
                return true;
            }
            catch(Exception){values.Clear();return false;}
        }
        internal static List<T> Filter<T>(List<T> recipes,bool only,CraftFavorites favorites,Func<T,string> key)
        {
            if(!only||recipes==null)return recipes;
            var result=new List<T>();
            foreach(var recipe in recipes)if(favorites.Contains(key(recipe)))result.Add(recipe);
            return result;
        }
    }
}
