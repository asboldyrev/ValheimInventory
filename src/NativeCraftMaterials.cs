using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ValheimInventory
{
    internal sealed class NativeCraftMaterials
    {
        internal sealed class Material
        {
            internal string Key,Name;
            internal Sprite Icon;
            internal long Required,Available;
        }
        internal readonly List<Material> Items=new List<Material>();
        internal readonly List<string> Omitted=new List<string>();
        // An OR recipe cannot be represented by an additive fixed bill.
        // Leave it explicit instead of falsely requiring every alternative.
        internal static Dictionary<string,Recipe> Recipes()
        {
            var result=new Dictionary<string,Recipe>(StringComparer.Ordinal);
            if(ObjectDB.instance==null||!(EquipmentPreview.Read(ObjectDB.instance,"m_recipes") is IList recipes))return result;
            foreach(var value in recipes)
            {
                if(!(value is Recipe recipe))continue;
                string key=CraftFavoritePreferences.Key(recipe);
                if(key!=null&&!result.ContainsKey(key))result.Add(key,recipe);
            }
            return result;
        }
        internal static string Name(string token)=>Localization.instance!=null?Localization.instance.Localize(token??""):token??"";
        private static string PinName(CraftPins.Pin pin,Recipe recipe,Piece piece=null)
        {
            string token=piece?.m_name??recipe?.m_item?.m_itemData?.m_shared?.m_name??pin.Name;
            string label=!string.IsNullOrEmpty(token)?Name(token):pin.FallbackName;
            return pin.IsUpgrade?label+" ("+pin.QualityRange+")":label;
        }
        internal static NativeCraftMaterials Calculate(CraftPins pins,Inventory inventory)
        {
            var snapshot=new NativeCraftMaterials();
            var totals=new CraftMaterialTotals();
            var definitions=new Dictionary<string,ItemDrop.ItemData>(StringComparer.Ordinal);
            var recipes=Recipes();
            var buildings=NativeBuildPieces.Resolve(pins);
            foreach(var pin in pins.Items)
            {
                recipes.TryGetValue(pin.RecipeKey,out var recipe);
                buildings.TryGetValue(pin.Key,out var piece);
                var resources=pin.IsBuilding?piece?.m_resources:recipe?.m_resources;
                if(resources==null||(!pin.IsBuilding&&recipe.m_requireOnlyOneIngredient)||
                    (pin.IsUpgrade&&pin.TargetQuality>(recipe?.m_item?.m_itemData?.m_shared?.m_maxQuality??0)))
                {
                    snapshot.Omitted.Add(PinName(pin,recipe,piece));continue;
                }
                // Validate the entire recipe first, so an unavailable modded
                // ingredient never produces a misleading partial total.
                var ingredients=new List<KeyValuePair<ItemDrop.ItemData,int>>();
                bool valid=true;
                foreach(int quality in pin.RequiredQualities())
                {
                    foreach(var resource in resources)
                    {
                        if(resource==null||(!pin.IsBuilding&&!pin.IsUpgrade&&resource.m_resItem==null))continue;
                        int count=resource.GetAmount(quality);
                        if(count<=0)continue;
                        var item=resource.m_resItem?.m_itemData;
                        if(string.IsNullOrEmpty(item?.m_shared?.m_name)){valid=false;break;}
                        ingredients.Add(new KeyValuePair<ItemDrop.ItemData,int>(item,count));
                    }
                    if(!valid)break;
                }
                if(!valid){snapshot.Omitted.Add(PinName(pin,recipe,piece));continue;}
                foreach(var ingredient in ingredients)
                {
                    string key=ingredient.Key.m_shared.m_name;
                    definitions[key]=ingredient.Key;
                    totals.Add(key,ingredient.Value,pin.IsUpgrade?1:pin.Operations);
                }
            }
            var available=new Dictionary<string,long>(StringComparer.Ordinal);
            if(inventory!=null)
                foreach(var item in inventory.GetAllItems())
                {
                    string key=item?.m_shared?.m_name;
                    if(string.IsNullOrEmpty(key)||item.m_stack<=0||!totals.Required.ContainsKey(key))continue;
                    available.TryGetValue(key,out long count);
                    available[key]=count+item.m_stack;
                }
            foreach(var entry in totals.Required)
            {
                available.TryGetValue(entry.Key,out long have);
                snapshot.Items.Add(new Material{Key=entry.Key,Name=Name(entry.Key),Icon=definitions[entry.Key].GetIcon(),Required=entry.Value,Available=have});
            }
            snapshot.Items.Sort((a,b)=>
            {
                int compare=StringComparer.CurrentCultureIgnoreCase.Compare(a.Name,b.Name);
                return compare!=0?compare:StringComparer.Ordinal.Compare(a.Key,b.Key);
            });
            return snapshot;
        }
    }
}
