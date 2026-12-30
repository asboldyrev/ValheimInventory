using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ValheimInventory
{
    // Recipe classification is presentation metadata only. The table contains
    // prefab facts, not executable Declutter code or game art. Unknown/modded
    // items use native type, conversion and ingredient information.
    internal sealed class NativeCraftClassification
    {
        private readonly Dictionary<string,CraftFilterFacts.Record> facts;
        private readonly Dictionary<string,ItemDrop> items=new Dictionary<string,ItemDrop>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string,List<Recipe>> recipes=new Dictionary<string,List<Recipe>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string,ItemDrop> products=new Dictionary<string,ItemDrop>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string,List<ItemDrop>> inputs=new Dictionary<string,List<ItemDrop>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string,CraftFilterBiome> biomeCache=new Dictionary<string,CraftFilterBiome>(StringComparer.OrdinalIgnoreCase);
        private ObjectDB database;
        private ZNetScene scene;
        private bool indexed;
        internal NativeCraftClassification()
        {
            using(var stream=typeof(NativeCraftClassification).Assembly.GetManifestResourceStream("ValheimInventory.RecipeFacts"))
            {
                if(stream==null)throw new InvalidOperationException("Recipe classification data missing");
                using(var reader=new StreamReader(stream))facts=CraftFilterFacts.Parse(reader);
            }
        }
        private static object Read(object value,string name)=>EquipmentPreview.Read(value,name);
        private static string Key(ItemDrop item)
        {
            if(item==null)return "";
            var name=item.gameObject.name;
            if(name.EndsWith("(Clone)",StringComparison.Ordinal))name=name.Substring(0,name.Length-7).TrimEnd();
            return name;
        }
        private static string StationName(CraftingStation station)
        {
            return station==null?"":station.gameObject.name+" "+(Read(station,"m_name") as string??"");
        }
        internal CraftFilterMode Mode(CraftingStation station)=>CraftFilterFacts.Mode(StationName(station));
        private void Index()
        {
            if(indexed && database==ObjectDB.instance && scene==ZNetScene.instance)return;
            database=ObjectDB.instance;scene=ZNetScene.instance;indexed=true;
            items.Clear();recipes.Clear();products.Clear();inputs.Clear();biomeCache.Clear();
            if(Read(database,"m_items") is IEnumerable prefabs)
                foreach(var p in prefabs)if(p is GameObject go && go!=null)
                {var item=go.GetComponent<ItemDrop>();if(item!=null)items[Key(item)]=item;}
            if(Read(database,"m_recipes") is IEnumerable entries)
                foreach(var entry in entries)if(entry is Recipe recipe && recipe!=null && recipe.m_item!=null)
                {
                    var key=Key(recipe.m_item);
                    if(!recipes.TryGetValue(key,out var list))recipes[key]=list=new List<Recipe>();
                    list.Add(recipe);
                }
            // Native converters also classify intermediates, e.g. unbaked
            // meals and mead bases, without relying on localized names.
            if(Read(scene,"m_prefabs") is IEnumerable scenePrefabs)
                foreach(var entry in scenePrefabs)if(entry is GameObject go && go!=null)
                {
                    AddConversions(go.GetComponent<CookingStation>());
                    AddConversions(go.GetComponent<Fermenter>());
                    AddConversions(go.GetComponent<Smelter>());
                }
        }
        private void AddConversions(Component station)
        {
            if(station==null)return;
            var raw=Read(station,"m_conversion")??Read(station,"m_conversions");
            if(!(raw is IEnumerable rows))return;
            foreach(var row in rows)
            {
                var from=Read(row,"m_from") as ItemDrop;var to=Read(row,"m_to") as ItemDrop;
                if(from==null || to==null || from==to)continue;
                var a=Key(from);var b=Key(to);
                if(a.Length==0 || b.Length==0 || a==b)continue;
                if(!products.ContainsKey(a))products[a]=to;
                if(!inputs.TryGetValue(b,out var list))inputs[b]=list=new List<ItemDrop>();
                if(!list.Contains(from))list.Add(from);
            }
        }
        private CraftFilterFacts.Record Fact(string key)=>facts.TryGetValue(key,out var fact)?fact:null;
        private ItemDrop FinalProduct(ItemDrop item)
        {
            string key=Key(item);
            // Resolve exact conventional names only when the target exists;
            // other modded conversions use the native conversion table.
            if(key.StartsWith("MeadBase",StringComparison.OrdinalIgnoreCase))
            {
                string target="Mead"+key.Substring(8);
                if(items.TryGetValue(target,out var mead))return mead;
            }
            if(key.EndsWith("Uncooked",StringComparison.OrdinalIgnoreCase) &&
                items.TryGetValue(key.Substring(0,key.Length-8),out var cooked))return cooked;
            return products.TryGetValue(key,out var product)?product:null;
        }
        private string Category(ItemDrop item,HashSet<string> path)
        {
            var key=Key(item);
            if(key.Length==0 || !path.Add(key))return "";
            try
            {
                // A mead base can be classified from its resulting mead even
                // if the runtime converter isn't accessible.
                var category=Fact(key)?.Category??"";
                if(category.Length>0 && category!="Materials" && category!="Food")return category;
                if(key.StartsWith("MeadBase",StringComparison.OrdinalIgnoreCase))
                {
                    var result=Fact("Mead"+key.Substring(8))?.Category;
                    if(!string.IsNullOrEmpty(result))return result;
                }
                if(key.EndsWith("Uncooked",StringComparison.OrdinalIgnoreCase))
                {
                    var result=Fact(key.Substring(0,key.Length-8))?.Category;
                    if(!string.IsNullOrEmpty(result))return result;
                }
                var product=FinalProduct(item);
                if(product!=null)
                {
                    var result=Category(product,path);
                    if(!string.IsNullOrEmpty(result))return result;
                }
                return category;
            }
            finally{path.Remove(key);}
        }
        private CraftFilterBiome ItemBiome(ItemDrop item,HashSet<string> path)
        {
            var key=Key(item);
            if(key.Length==0 || !path.Add(key))return CraftFilterBiome.Unknown;
            try
            {
                var known=Fact(key)?.Biome??CraftFilterBiome.Unknown;
                if(known!=CraftFilterBiome.Unknown)return known;
                if(biomeCache.TryGetValue(key,out var value))return value;
                var best=CraftFilterBiome.Unknown;
                if(recipes.TryGetValue(key,out var list))
                {
                    foreach(var recipe in list)
                    {
                        var estimate=RecipeBiome(recipe,path);
                        if(estimate!=CraftFilterBiome.Unknown && (best==CraftFilterBiome.Unknown || (int)estimate<(int)best))best=estimate;
                    }
                }
                if(best==CraftFilterBiome.Unknown && inputs.TryGetValue(key,out var inputItems))
                    foreach(var input in inputItems)best=CraftFilterFacts.Latest(best,ItemBiome(input,path));
                if(best!=CraftFilterBiome.Unknown)biomeCache[key]=best;
                return best;
            }
            finally{path.Remove(key);}
        }
        private CraftFilterBiome RecipeBiome(Recipe recipe,HashSet<string> path)
        {
            if(recipe==null)return CraftFilterBiome.Unknown;
            var result=CraftFilterFacts.StationBiome(StationName(Read(recipe,"m_craftingStation") as CraftingStation));
            if(recipe.m_resources!=null)
                foreach(var resource in recipe.m_resources)
                    if(resource!=null && resource.m_resItem!=null)
                        result=CraftFilterFacts.Latest(result,ItemBiome(resource.m_resItem,path));
            return result;
        }
        private static string WeaponSub(string skill,string ammo,string type)
        {
            if(type=="Shield")return "Shields";
            if(type=="Ammo" || type=="AmmoNonEquipable")
            {
                if(ammo.IndexOf("arrow",StringComparison.OrdinalIgnoreCase)>=0)return "Arrows";
                if(ammo.IndexOf("bolt",StringComparison.OrdinalIgnoreCase)>=0)return "Bolts";
                return "Missiles";
            }
            switch(skill)
            {
                case "Axes":case "Swords":case "Knives":case "Clubs":case "Spears":case "Polearms":case "Bows":case "Crossbows":case "Unarmed":return skill;
                case "ElementalMagic":return "Elemental Magic";
                case "BloodMagic":return "Blood Magic";
                default:return type=="Bow"?"Bows":"Other";
            }
        }
        private static string ArmorSub(string type)
        {
            switch(type)
            {
                case "Helmet":return "Head";
                case "Chest":return "Chest";
                case "Legs":return "Legs";
                case "Shoulder":return "Capes";
                case "Trinket":return "Trinket";
                case "Utility":return "Accessories";
                default:return "Armor";
            }
        }
        private static readonly HashSet<string> HarvestAxes=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {"AxeStone","AxeFlint","AxeBronze","AxeIron","AxeSilver_TW","AxeBlackMetal"};
        private static CraftFilterFacet Gear(ItemDrop item,CraftFilterBiome biome,string category)
        {
            var s=item?.m_itemData?.m_shared;var key=Key(item);
            string type=s?.m_itemType.ToString()??"",skill=s?.m_skillType.ToString()??"",ammo=s?.m_ammoType??"";
            string[] parts=(category??"").Split(new[]{" > "},StringSplitOptions.None);
            string group=parts[0],sub=parts.Length>1?parts[1]:parts[0];
            bool harvest=HarvestAxes.Contains(key);
            if(group=="Weapons")
                return new CraftFilterFacet(biome,CraftFilterGroup.Weapons,sub,harvest);
            if(group=="Armor" || group=="Trinket" || group=="Accessories")
                return new CraftFilterFacet(biome,CraftFilterGroup.Armor,sub=="Body"?"Chest":sub=="Armor"?ArmorSub(type):sub);
            if(group=="Tools" || group=="Light sources" || group=="Bait")
                return new CraftFilterFacet(biome,CraftFilterGroup.Tools,group=="Light sources"?"Light":sub);
            if(string.IsNullOrEmpty(group) || group=="Materials")
            {
                if(type=="Helmet" || type=="Chest" || type=="Legs" || type=="Shoulder" || type=="Utility" || type=="Trinket")
                    return new CraftFilterFacet(biome,CraftFilterGroup.Armor,ArmorSub(type));
                if(skill=="Pickaxes" || type=="Tool" || type=="Torch" || ammo.IndexOf("bait",StringComparison.OrdinalIgnoreCase)>=0)
                    return new CraftFilterFacet(biome,CraftFilterGroup.Tools,ammo.IndexOf("bait",StringComparison.OrdinalIgnoreCase)>=0?"Bait":type=="Torch"?"Light":"Tools");
                if(type=="OneHandedWeapon" || type=="TwoHandedWeapon" || type=="TwoHandedWeaponLeft" || type=="Bow" || type=="Shield" || type=="Ammo" || type=="AmmoNonEquipable")
                    return new CraftFilterFacet(biome,CraftFilterGroup.Weapons,WeaponSub(skill,ammo,type),harvest);
            }
            return new CraftFilterFacet(biome,CraftFilterGroup.Materials,string.IsNullOrEmpty(sub)?"Materials":sub=="Forsaken offerings"?"Boss":sub);
        }
        private static CraftFilterGroup MeadFromEffect(ItemDrop item)
        {
            var shared=item?.m_itemData?.m_shared;
            var effect=Read(shared,"m_consumeStatusEffect");
            if(effect==null)return CraftFilterGroup.Misc;
            float Num(string field){var value=Read(effect,field);return value is float f?f:0;}
            if(Num("m_healthOverTime")>0 || Num("m_healthOverTimeDuration")>0)return CraftFilterGroup.MeadHealth;
            if(Num("m_eitrOverTime")>0 || Num("m_eitrRegenMultiplier")>1)return CraftFilterGroup.MeadEitr;
            if(Num("m_staminaOverTime")>0 || Num("m_staminaRegenMultiplier")>1)return CraftFilterGroup.MeadStamina;
            if(Read(effect,"m_mods") is ICollection mods && mods.Count>0)return CraftFilterGroup.MeadResistance;
            return CraftFilterGroup.MeadUtility;
        }
        internal CraftFilterFacet Classify(Recipe recipe,CraftFilterMode mode)
        {
            Index();
            var item=recipe!=null?recipe.m_item:null;
            string key=Key(item);
            var biome=Fact(key)?.Biome??CraftFilterBiome.Unknown;
            // Documented corrections in Declutter 1.0.2.
            if(string.Equals(key,"HelmetPointyHat",StringComparison.OrdinalIgnoreCase))biome=CraftFilterBiome.BlackForest;
            if(string.Equals(key,"FishRaw",StringComparison.OrdinalIgnoreCase))biome=CraftFilterBiome.Swamp;
            if(biome==CraftFilterBiome.Unknown)biome=RecipeBiome(recipe,new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            else biome=CraftFilterFacts.Latest(biome,CraftFilterFacts.StationBiome(StationName(Read(recipe,"m_craftingStation") as CraftingStation)));
            // Hand-crafting with known data is exact; unknown items remain
            // Unknown unless the station/ingredient evidence supplies a biome.
            string category=Category(item,new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            var product=FinalProduct(item)??item;
            if(mode==CraftFilterMode.Gear)return Gear(string.IsNullOrEmpty(category)?product:item,biome,category);
            if(mode==CraftFilterMode.Food)
            {
                var group=CraftFilterFacts.FoodCategory(category);
                var data=product?.m_itemData?.m_shared;
                if(group==CraftFilterGroup.Misc && data!=null)
                    group=CraftFilterFacts.Food(data.m_food,data.m_foodStamina,data.m_foodEitr);
                return new CraftFilterFacet(biome,group);
            }
            var mead=CraftFilterFacts.MeadCategory(category);
            if(mead==CraftFilterGroup.Misc && !category.StartsWith("Food",StringComparison.Ordinal))
                mead=MeadFromEffect(product);
            return new CraftFilterFacet(biome,mead);
        }
    }
}
