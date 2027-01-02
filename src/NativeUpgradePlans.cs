using System;
using System.Collections.Generic;

namespace ValheimInventory
{
    // One quality goal per stable recipe. No item custom-data/ID mutation.
    internal static class NativeUpgradePlans
    {
        private static string PrefabName(string name)
        {
            const string clone="(Clone)";
            return name!=null&&name.EndsWith(clone,StringComparison.Ordinal)?name.Substring(0,name.Length-clone.Length):name;
        }
        internal static bool Matches(Recipe recipe,ItemDrop.ItemData item)
        {
            if(recipe==null||recipe.m_item==null||item?.m_shared==null||
                item.m_shared.m_name!=recipe.m_item.m_itemData?.m_shared?.m_name)return false;
            return item.m_dropPrefab==null||PrefabName(item.m_dropPrefab.name)==PrefabName(recipe.m_item.gameObject.name);
        }
        internal static bool Pinnable(Recipe recipe,ItemDrop.ItemData item)
            =>CraftFavoritePreferences.Key(recipe)!=null&&Matches(recipe,item)&&item.m_stack==1&&
                item.m_quality>=1&&item.m_quality<item.m_shared.m_maxQuality&&item.m_shared.m_maxQuality<=CraftPins.MaxSupportedQuality;
        internal static Dictionary<int,long> Counts(Inventory inventory,Recipe recipe)
        {
            var counts=new Dictionary<int,long>();
            foreach(var item in inventory.GetAllItems())
            {
                if(!Matches(recipe,item)||item.m_stack<=0)continue;
                counts.TryGetValue(item.m_quality,out long count);
                counts[item.m_quality]=count+item.m_stack;
            }
            return counts;
        }
    }
}
