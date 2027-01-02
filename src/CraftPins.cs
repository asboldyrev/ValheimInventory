using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ValheimInventory
{
    // Plans count crafting or construction operations; display quantities of the actual output.
    internal sealed class CraftPins
    {
        internal sealed class Pin
        {
            internal string Key {get;}
            internal string Name {get;}
            internal int Batch {get;}
            internal bool IsBuilding=>Key.StartsWith(BuildingPrefix,StringComparison.Ordinal);
            internal int Operations {get;set;}
            internal int Quantity=>Batch*Operations;
            internal int MaxOperations=>Math.Min(9999,int.MaxValue/Batch);
            internal Pin(string key,string name,int batch,int operations)
            {Key=key;Name=name;Batch=batch;Operations=operations;}
        }
        private readonly List<Pin> pins=new List<Pin>();
        internal IReadOnlyList<Pin> Items=>pins;
        internal Pin Find(string key)=>pins.Find(p=>p.Key==key);
        // Raw @ is never a recipe-name character in CraftFavorites.Key's
        // escaped first segment. Keep existing v1 item recipe IDs unchanged.
        private const string BuildingPrefix="@piece|";
        internal static string BuildingKey(string prefab)
        {
            if(string.IsNullOrEmpty(prefab))return null;
            const string clone="(Clone)";
            if(prefab.EndsWith(clone,StringComparison.Ordinal))prefab=prefab.Substring(0,prefab.Length-clone.Length);
            return string.IsNullOrEmpty(prefab)?null:BuildingPrefix+Uri.EscapeDataString(prefab)+"|1";
        }
        internal static string BuildingPrefab(string key)
        {
            if(key==null||!key.StartsWith(BuildingPrefix,StringComparison.Ordinal))return null;
            var parts=key.Split('|');
            if(parts.Length!=3||parts[1].Length==0||parts[2]!="1")return null;
            try
            {
                string prefab=Uri.UnescapeDataString(parts[1]);
                return BuildingKey(prefab)==key?prefab:null;
            }
            catch(Exception){return null;}
        }
        private static bool BatchSize(string key,out int batch)
        {
            batch=0;
            if(key!=null&&key.StartsWith(BuildingPrefix,StringComparison.Ordinal))
            {if(BuildingPrefab(key)==null)return false;batch=1;return true;}
            var parts=key?.Split('|');
            return parts!=null&&parts.Length==3&&parts[1].Length>0&&
                int.TryParse(parts[2],NumberStyles.None,CultureInfo.InvariantCulture,out batch)&&batch>0;
        }
        internal bool Toggle(string key,string name)
        {
            var pin=Find(key);
            if(pin!=null)return pins.Remove(pin);
            if(!BatchSize(key,out int batch))return false;
            pins.Add(new Pin(key,name??"",batch,1));return true;
        }
        internal bool Remove(string key)
        {
            var pin=Find(key);return pin!=null&&pins.Remove(pin);
        }
        internal bool Complete(string key,int operations)
        {
            var pin=Find(key);
            if(pin==null||operations<=0)return false;
            if(operations>=pin.Operations)return pins.Remove(pin);
            pin.Operations-=operations;return true;
        }
        internal bool SetOperations(string key,long operations)
        {
            var pin=Find(key);if(pin==null)return false;
            int next=(int)Math.Max(1,Math.Min(pin.MaxOperations,operations));
            if(next==pin.Operations)return false;
            pin.Operations=next;return true;
        }
        internal bool SetQuantity(string key,long quantity)
        {
            var pin=Find(key);if(pin==null)return false;
            // Avoid overflow and round up to a realizable batch.
            quantity=Math.Max(1,Math.Min(int.MaxValue,quantity));
            return SetOperations(key,(quantity+pin.Batch-1)/pin.Batch);
        }
        internal bool ApplySnapshot(string snapshot,bool append)
        {
            var incoming=new CraftPins();
            if(!incoming.Restore(snapshot)||incoming.Items.Count==0)return false;
            if(!append)return Restore(incoming.Serialize());
            // Validate the entire merge before changing any active target.
            // Matching stable identities add operations, not item stacks.
            var result=new CraftPins();
            if(!result.Restore(Serialize()))return false;
            foreach(var next in incoming.Items)
            {
                var current=result.Find(next.Key);
                if(current==null)
                    result.pins.Add(new Pin(next.Key,next.Name,next.Batch,next.Operations));
                else
                {
                    long quantity=(long)current.Operations+next.Operations;
                    if(quantity>current.MaxOperations)return false;
                    current.Operations=(int)quantity;
                }
            }
            return Restore(result.Serialize());
        }
        internal string Serialize()=>pins.Count==0?"":"v1|"+string.Join(",",pins.Select(p=>
            Uri.EscapeDataString(p.Key)+":"+Uri.EscapeDataString(p.Name)+":"+p.Operations.ToString(CultureInfo.InvariantCulture)));
        internal bool Restore(string value)
        {
            if(string.IsNullOrEmpty(value)){pins.Clear();return true;}
            if(!value.StartsWith("v1|",StringComparison.Ordinal))return false;
            var parsed=new List<Pin>();var seen=new HashSet<string>(StringComparer.Ordinal);
            try
            {
                foreach(var field in value.Substring(3).Split(','))
                {
                    var parts=field.Split(':');if(parts.Length!=3)return false;
                    string key=Uri.UnescapeDataString(parts[0]);
                    if(!BatchSize(key,out int batch)||!seen.Add(key)||
                        !int.TryParse(parts[2],NumberStyles.None,CultureInfo.InvariantCulture,out int operations)||
                        operations<1||operations>Math.Min(9999,int.MaxValue/batch))return false;
                    parsed.Add(new Pin(key,Uri.UnescapeDataString(parts[1]),batch,operations));
                }
                pins.Clear();pins.AddRange(parsed);return true;
            }
            catch(Exception){return false;}
        }
    }
}
