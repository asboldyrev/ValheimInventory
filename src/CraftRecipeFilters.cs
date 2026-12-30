using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ValheimInventory
{
    internal enum CraftFilterGroup
    {
        Tools, Materials, Weapons, Armor,
        FoodHealth, FoodStamina, FoodEitr, FoodBalanced,
        MeadHealth, MeadStamina, MeadEitr, MeadResistance, MeadUtility, Misc
    }
    internal enum CraftFilterBiome
    {
        Unknown=-1, Meadows, BlackForest, Ocean, Swamp, Mountains, Plains, Mistlands, Ashlands, DeepNorth
    }
    internal enum CraftFilterMode { Gear, Food, Mead }
    internal sealed class CraftFilterFacet
    {
        internal readonly CraftFilterBiome Biome;
        internal readonly CraftFilterGroup Group;
        internal readonly string Sub;
        internal readonly bool AlsoTool;
        internal CraftFilterFacet(CraftFilterBiome biome,CraftFilterGroup group,string sub="",bool alsoTool=false)
        {Biome=biome;Group=group;Sub=sub??"";AlsoTool=alsoTool;}
    }
    internal sealed class CraftFilterOptions
    {
        private readonly SortedDictionary<CraftFilterGroup,SortedSet<string>> groups=new SortedDictionary<CraftFilterGroup,SortedSet<string>>();
        private readonly SortedSet<CraftFilterBiome> biomes=new SortedSet<CraftFilterBiome>();
        internal IEnumerable<CraftFilterGroup> Groups=>groups.Keys;
        internal IEnumerable<CraftFilterBiome> Biomes=>biomes.OrderBy(b=>b==CraftFilterBiome.Unknown?100:(int)b);
        internal IEnumerable<string> Subs(CraftFilterGroup group)=>groups.TryGetValue(group,out var subs)?subs:Enumerable.Empty<string>();
        internal void Add(CraftFilterFacet facet)
        {
            if(facet==null)return;
            biomes.Add(facet.Biome);
            AddGroup(facet.Group,facet.Sub);
            if(facet.AlsoTool && facet.Group!=CraftFilterGroup.Tools)AddGroup(CraftFilterGroup.Tools,"Tools");
        }
        private void AddGroup(CraftFilterGroup group,string sub)
        {
            if(!groups.TryGetValue(group,out var list))groups[group]=list=new SortedSet<string>(StringComparer.Ordinal);
            if(!string.IsNullOrEmpty(sub))list.Add(sub);
        }
        internal string Signature()=>string.Join(";",groups.Select(k=>k.Key+":"+string.Join(",",k.Value)))+"|"+string.Join(",",Biomes);
    }
    // Positive selection: OR within one dimension, AND between dimensions.
    // An empty dimension is unrestricted, never a hidden "none" state.
    internal sealed class CraftFilterSelection
    {
        // null means every subcategory of the selected group.
        private readonly Dictionary<CraftFilterGroup,HashSet<string>> groups=new Dictionary<CraftFilterGroup,HashSet<string>>();
        private readonly HashSet<CraftFilterBiome> biomes=new HashSet<CraftFilterBiome>();
        internal bool Active=>groups.Count>0 || biomes.Count>0;
        internal IEnumerable<CraftFilterGroup> SelectedGroups=>groups.Keys;
        internal IEnumerable<CraftFilterBiome> SelectedBiomes=>biomes;
        internal bool HasGroup(CraftFilterGroup group)=>groups.ContainsKey(group);
        internal bool HasBiome(CraftFilterBiome biome)=>biomes.Contains(biome);
        internal bool WholeGroup(CraftFilterGroup group)=>groups.TryGetValue(group,out var subs) && subs==null;
        internal IEnumerable<string> SelectedSubs(CraftFilterGroup group)=>groups.TryGetValue(group,out var subs)&&subs!=null?subs:Enumerable.Empty<string>();
        internal bool HasSub(CraftFilterGroup group,string sub)=>groups.TryGetValue(group,out var subs) && (subs==null || subs.Contains(sub));
        internal void ToggleGroup(CraftFilterGroup group)
        {if(!groups.Remove(group))groups[group]=null;}
        internal void ToggleBiome(CraftFilterBiome biome)
        {if(!biomes.Remove(biome))biomes.Add(biome);}
        internal void SetGroup(CraftFilterGroup group,bool all)
        {if(all)groups[group]=null;else groups.Remove(group);}
        internal void ToggleSub(CraftFilterGroup group,string sub,IEnumerable<string> options)
        {
            if(!groups.TryGetValue(group,out var subs))subs=new HashSet<string>(StringComparer.Ordinal);
            else if(subs==null)subs=new HashSet<string>(options??Enumerable.Empty<string>(),StringComparer.Ordinal);
            if(!subs.Remove(sub))subs.Add(sub);
            if(subs.Count==0)groups.Remove(group);else groups[group]=subs;
        }
        internal bool Matches(CraftFilterFacet facet)
        {
            if(facet==null)return !Active;
            return (biomes.Count==0 || biomes.Contains(facet.Biome)) &&
                (groups.Count==0 || HasSub(facet.Group,facet.Sub) || (facet.AlsoTool && HasSub(CraftFilterGroup.Tools,"Tools")));
        }
        internal void Clear(){groups.Clear();biomes.Clear();}
        // Stable, versioned and deterministic configuration value. URI
        // escaping keeps separators in modded subcategory names unambiguous.
        internal string Serialize()
        {
            if(!Active)return "";
            var groupPart=string.Join(";",groups.OrderBy(g=>g.Key).Select(g=>g.Key.ToString()+
                (g.Value==null?"":":"+string.Join(",",g.Value.OrderBy(v=>v,StringComparer.Ordinal).Select(Uri.EscapeDataString)))));
            return "v1|"+groupPart+"|"+string.Join(",",biomes.OrderBy(b=>b));
        }
        internal bool Restore(string value)
        {
            Clear();
            if(string.IsNullOrEmpty(value))return true;
            var parsed=new CraftFilterSelection();
            try
            {
                var parts=value.Split('|');
                if(parts.Length!=3 || parts[0]!="v1")return false;
                foreach(string entry in parts[1].Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries))
                {
                    var pair=entry.Split(new[]{':'},2);
                    if(!Enum.TryParse(pair[0],false,out CraftFilterGroup group) || !Enum.IsDefined(typeof(CraftFilterGroup),group) ||
                        parsed.groups.ContainsKey(group))return false;
                    if(pair.Length==1)parsed.groups[group]=null;
                    else
                    {
                        var subs=new HashSet<string>(StringComparer.Ordinal);
                        foreach(string sub in pair[1].Split(','))
                        {
                            if(string.IsNullOrEmpty(sub))return false;
                            subs.Add(Uri.UnescapeDataString(sub));
                        }
                        if(subs.Count==0)return false;
                        parsed.groups[group]=subs;
                    }
                }
                foreach(string entry in parts[2].Split(new[]{','},StringSplitOptions.RemoveEmptyEntries))
                {
                    if(!Enum.TryParse(entry,false,out CraftFilterBiome biome) || !Enum.IsDefined(typeof(CraftFilterBiome),biome))return false;
                    parsed.biomes.Add(biome);
                }
                foreach(var group in parsed.groups)groups.Add(group.Key,group.Value);
                foreach(var biome in parsed.biomes)biomes.Add(biome);
                return true;
            }
            catch(Exception){Clear();return false;}
        }
    }
    internal static class CraftFilterFacts
    {
        internal static CraftFilterBiome Biome(string s)
        {
            switch(s)
            {
                case "Meadows":return CraftFilterBiome.Meadows;
                case "Black Forest":return CraftFilterBiome.BlackForest;
                case "Ocean":return CraftFilterBiome.Ocean;
                case "Swamp":return CraftFilterBiome.Swamp;
                case "Mountain":case "Mountains":return CraftFilterBiome.Mountains;
                case "Plains":return CraftFilterBiome.Plains;
                case "Mistlands":return CraftFilterBiome.Mistlands;
                case "Ashlands":return CraftFilterBiome.Ashlands;
                case "Deep North":return CraftFilterBiome.DeepNorth;
                default:return CraftFilterBiome.Unknown;
            }
        }
        internal static CraftFilterBiome Latest(CraftFilterBiome a,CraftFilterBiome b)=>(int)a>(int)b?a:b;
        internal static CraftFilterGroup Food(float health,float stamina,float eitr)
        {
            if(health+stamina+eitr<=0)return CraftFilterGroup.Misc;
            if(eitr>2*health && eitr>2*stamina)return CraftFilterGroup.FoodEitr;
            if(health>2*stamina)return CraftFilterGroup.FoodHealth;
            if(stamina>2*health)return CraftFilterGroup.FoodStamina;
            return CraftFilterGroup.FoodBalanced;
        }
        internal static CraftFilterGroup FoodCategory(string category)
        {
            switch(category)
            {
                case "Food > Health":return CraftFilterGroup.FoodHealth;
                case "Food > Stamina":return CraftFilterGroup.FoodStamina;
                case "Food > Eitr":return CraftFilterGroup.FoodEitr;
                case "Food > Balanced":return CraftFilterGroup.FoodBalanced;
                default:return CraftFilterGroup.Misc;
            }
        }
        internal static CraftFilterGroup MeadCategory(string category)
        {
            switch(category)
            {
                case "Mead > Health":return CraftFilterGroup.MeadHealth;
                case "Mead > Stamina":return CraftFilterGroup.MeadStamina;
                case "Mead > Eitr":return CraftFilterGroup.MeadEitr;
                case "Mead > Resistance":return CraftFilterGroup.MeadResistance;
                case "Mead > Bog Witch":case "Mead > Utility":return CraftFilterGroup.MeadUtility;
                default:return CraftFilterGroup.Misc;
            }
        }
        internal static CraftFilterMode Mode(string station)
        {
            var key=(station??"").Replace("_","").Replace(" ","").ToLowerInvariant();
            if(key.Contains("meadketill") || key.Contains("meadkettle") || key.Contains("meadcauldron"))return CraftFilterMode.Mead;
            if(key.Contains("cauldron") || key.Contains("foodpreparation") || key.Contains("foodprep") || key.Contains("preptable"))return CraftFilterMode.Food;
            return CraftFilterMode.Gear;
        }
        internal static CraftFilterBiome StationBiome(string name)
        {
            var key=(name??"").Replace("_","").Replace(" ","").ToLowerInvariant();
            if(key.Contains("deepnorth") || key.Contains("bloodgold") || key.Contains("goldforge"))return CraftFilterBiome.DeepNorth;
            if(key.Contains("blackforge") || key.Contains("galdr") || key.Contains("mage"))return CraftFilterBiome.Mistlands;
            if(key.Contains("artisan"))return CraftFilterBiome.Plains;
            if(key.Contains("foodpreparation") || key.Contains("foodprep") || key.Contains("preptable"))return CraftFilterBiome.Swamp;
            if(key.Contains("forge") || key.Contains("cauldron") || key.Contains("meadketill") || key.Contains("meadkettle") || key.Contains("meadcauldron"))return CraftFilterBiome.BlackForest;
            if(key.Contains("workbench"))return CraftFilterBiome.Meadows;
            return CraftFilterBiome.Unknown;
        }
        internal sealed class Record
        {
            internal readonly CraftFilterBiome Biome;
            internal readonly string Category;
            internal Record(CraftFilterBiome biome,string category){Biome=biome;Category=category;}
        }
        internal static Dictionary<string,Record> Parse(TextReader reader)
        {
            var result=new Dictionary<string,Record>(StringComparer.OrdinalIgnoreCase);
            string line;
            while((line=reader.ReadLine())!=null)
            {
                if(line.Length==0 || line[0]=='#')continue;
                var fields=line.Split('\t');
                if(fields.Length==3 && !string.IsNullOrEmpty(fields[0]))
                    result[fields[0]]=new Record(Biome(fields[1]),fields[2]);
            }
            return result;
        }
    }
}
