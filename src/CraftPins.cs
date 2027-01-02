using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ValheimInventory
{
    // Store remaining output units; derive the number of full operations needed.
    internal sealed class CraftPins
    {
        internal sealed class Pin
        {
            internal string Key {get;}
            internal string Name {get;}
            internal int Batch {get;}
            internal bool IsBuilding=>Key.StartsWith(BuildingPrefix,StringComparison.Ordinal);
            internal bool IsUpgrade=>Key.StartsWith(UpgradePrefix,StringComparison.Ordinal);
            internal string RecipeKey=>IsUpgrade?Key.Substring(UpgradePrefix.Length):Key;
            internal string FallbackName=>Uri.UnescapeDataString(RecipeKey.Split('|')[1]);
            internal int CurrentQuality {get;set;}
            internal int MaxQuality {get;}
            internal int TargetQuality=>CurrentQuality+Quantity;
            internal int EditValue=>IsUpgrade?TargetQuality:Quantity;
            internal string QualityRange=>CurrentQuality+" → "+TargetQuality;
            internal IEnumerable<int> RequiredQualities()
            {
                if(!IsUpgrade){yield return 1;yield break;}
                for(int quality=CurrentQuality+1;quality<=TargetQuality;quality++)yield return quality;
            }
            internal int Quantity {get;set;}
            internal int Operations=>(int)(((long)Quantity+Batch-1)/Batch);
            internal int MaxQuantity=>Batch*MaxOperations;
            internal int MaxOperations=>IsUpgrade?MaxQuality-CurrentQuality:Math.Min(9999,int.MaxValue/Batch);
            internal Pin(string key,string name,int batch,int quantity,int currentQuality=0,int maxQuality=0)
            {Key=key;Name=name;Batch=batch;Quantity=quantity;CurrentQuality=currentQuality;MaxQuality=maxQuality;}
        }
        private readonly List<Pin> pins=new List<Pin>();
        internal IReadOnlyList<Pin> Items=>pins;
        internal Pin Find(string key)=>pins.Find(p=>p.Key==key);
        // Raw @ is never a recipe-name character in CraftFavorites.Key's
        // escaped first segment. Keep existing v1 item recipe IDs unchanged.
        private const string BuildingPrefix="@piece|",UpgradePrefix="@upgrade|";
        internal const int MaxSupportedQuality=9999;
        internal static string UpgradeKey(string recipeKey)
            =>recipeKey!=null&&!recipeKey.StartsWith(BuildingPrefix,StringComparison.Ordinal)&&BatchSize(recipeKey,out _)?UpgradePrefix+recipeKey:null;
        internal static bool ValidUpgradeRange(int current,int target,int max)
            =>current>=1&&target>current&&max>=target&&max<=MaxSupportedQuality;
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
            pins.Add(new Pin(key,name??"",batch,batch));return true;
        }
        internal bool ToggleUpgrade(string recipeKey,string name,int current,int max)
        {
            string key=UpgradeKey(recipeKey);
            if(key==null||current<1||current>=max||max>MaxSupportedQuality)return false;
            var pin=Find(key);
            if(pin!=null)return pins.Remove(pin);
            pins.Add(new Pin(key,name??"",1,1,current,max));return true;
        }
        internal bool AdvanceUpgrade(string key,int from,int to)
        {
            var pin=Find(key);
            if(pin==null||!pin.IsUpgrade||from!=pin.CurrentQuality||to<=from||to>pin.MaxQuality)return false;
            int target=pin.TargetQuality;
            if(to>=target)return pins.Remove(pin);
            pin.CurrentQuality=to;pin.Quantity=target-to;return true;
        }
        internal bool Remove(string key)
        {
            var pin=Find(key);return pin!=null&&pins.Remove(pin);
        }
        internal bool Complete(string key,int operations)
        {
            var pin=Find(key);
            return pin!=null&&!pin.IsUpgrade&&operations>0&&CompleteQuantity(key,(long)operations*pin.Batch);
        }
        internal bool CompleteQuantity(string key,long units)
        {
            var pin=Find(key);
            if(pin==null||pin.IsUpgrade||units<=0)return false;
            if(units>=pin.Quantity)return pins.Remove(pin);
            pin.Quantity-=(int)units;return true;
        }
        internal bool Adjust(string key,int delta)
        {
            var pin=Find(key);
            if(pin==null||delta==0)return false;
            if(delta<0&&pin.Operations==1)return false;
            return SetRemaining(pin,(long)pin.Quantity+(long)delta*pin.Batch);
        }
        private static bool SetRemaining(Pin pin,long quantity)
        {
            int next=(int)Math.Max(1,Math.Min(pin.MaxQuantity,quantity));
            if(next==pin.Quantity)return false;
            pin.Quantity=next;return true;
        }
        internal bool SetOperations(string key,long operations)
        {
            var pin=Find(key);if(pin==null||pin.IsUpgrade)return false;
            int next=(int)Math.Max(1,Math.Min(pin.MaxOperations,operations));
            return SetRemaining(pin,(long)next*pin.Batch);
        }
        internal bool SetEditValue(string key,long value)
        {
            var pin=Find(key);if(pin==null)return false;
            if(!pin.IsUpgrade)return SetQuantity(key,value);
            long target=Math.Max(pin.CurrentQuality+1,Math.Min(pin.MaxQuality,value));
            return SetRemaining(pin,target-pin.CurrentQuality);
        }
        internal bool SetQuantity(string key,long quantity)
        {
            var pin=Find(key);if(pin==null||pin.IsUpgrade)return false;
            // A user-entered new target rounds up; simply editing and leaving
            // an exact remaining count unchanged must not undo progress.
            if(quantity==pin.Quantity)return false;
            quantity=Math.Max(1,Math.Min(int.MaxValue,quantity));
            return SetOperations(key,(quantity+pin.Batch-1)/pin.Batch);
        }
        internal bool ApplySnapshot(string snapshot,bool append)
        {
            var incoming=new CraftPins();
            if(!incoming.Restore(snapshot)||incoming.Items.Count==0)return false;
            if(!append)return Restore(incoming.Serialize());
            // Validate the entire merge before changing any active target.
            // Matching stable identities add exact remaining output quantities.
            var result=new CraftPins();
            if(!result.Restore(Serialize()))return false;
            foreach(var next in incoming.Items)
            {
                var current=result.Find(next.Key);
                if(current==null)
                    result.pins.Add(new Pin(next.Key,next.Name,next.Batch,next.Quantity,next.CurrentQuality,next.MaxQuality));
                else if(current.IsUpgrade)
                {
                    // A level target is not an additive item count. Keep the
                    // active starting level and extend to the higher goal.
                    int target=Math.Max(current.TargetQuality,next.TargetQuality);
                    if(target>current.MaxQuality)return false;
                    current.Quantity=target-current.CurrentQuality;
                }
                else
                {
                    long quantity=(long)current.Quantity+next.Quantity;
                    if(quantity>current.MaxQuantity)return false;
                    current.Quantity=(int)quantity;
                }
            }
            return Restore(result.Serialize());
        }
        internal string Serialize()
        {
            if(pins.Count==0)return "";
            // Preserve v1 for whole-batch targets. v2 stores exact output
            // units when a bonus/partial delivery leaves a fractional batch.
            bool upgrades=pins.Any(p=>p.IsUpgrade);
            bool exact=upgrades||pins.Any(p=>p.Quantity%p.Batch!=0);
            return (upgrades?"v3|":exact?"v2|":"v1|")+string.Join(",",pins.Select(p=>
                Uri.EscapeDataString(p.Key)+":"+Uri.EscapeDataString(p.Name)+":"+
                (p.IsUpgrade?p.TargetQuality:exact?p.Quantity:p.Operations).ToString(CultureInfo.InvariantCulture)+
                (p.IsUpgrade?":"+p.CurrentQuality.ToString(CultureInfo.InvariantCulture)+":"+p.MaxQuality.ToString(CultureInfo.InvariantCulture):"")));
        }
        internal bool Restore(string value)
        {
            if(string.IsNullOrEmpty(value)){pins.Clear();return true;}
            bool upgrades=value.StartsWith("v3|",StringComparison.Ordinal);
            bool exact=upgrades||value.StartsWith("v2|",StringComparison.Ordinal);
            if(!exact&&!value.StartsWith("v1|",StringComparison.Ordinal))return false;
            var parsed=new List<Pin>();var seen=new HashSet<string>(StringComparer.Ordinal);
            try
            {
                foreach(var field in value.Substring(3).Split(','))
                {
                    var parts=field.Split(':');if(parts.Length!=3&&parts.Length!=5)return false;
                    string key=Uri.UnescapeDataString(parts[0]);
                    if(!seen.Add(key)||!int.TryParse(parts[2],NumberStyles.None,CultureInfo.InvariantCulture,out int valueCount)||valueCount<1)return false;
                    if(key.StartsWith(UpgradePrefix,StringComparison.Ordinal))
                    {
                        if(!upgrades||parts.Length!=5||UpgradeKey(key.Substring(UpgradePrefix.Length))!=key||
                            !int.TryParse(parts[3],NumberStyles.None,CultureInfo.InvariantCulture,out int current)||
                            !int.TryParse(parts[4],NumberStyles.None,CultureInfo.InvariantCulture,out int max)||
                            !ValidUpgradeRange(current,valueCount,max))return false;
                        parsed.Add(new Pin(key,Uri.UnescapeDataString(parts[1]),1,valueCount-current,current,max));
                        continue;
                    }
                    if(parts.Length!=3||!BatchSize(key,out int batch))return false;
                    int maxOperations=Math.Min(9999,int.MaxValue/batch);
                    long quantity=exact?valueCount:(long)valueCount*batch;
                    if(quantity>(long)maxOperations*batch)return false;
                    parsed.Add(new Pin(key,Uri.UnescapeDataString(parts[1]),batch,(int)quantity));
                }
                pins.Clear();pins.AddRange(parsed);return true;
            }
            catch(Exception){return false;}
        }
    }
}
