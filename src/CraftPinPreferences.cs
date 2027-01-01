using System;
using BepInEx.Configuration;

namespace ValheimInventory
{
    internal sealed class CraftPinPreferences
    {
        private readonly ConfigEntry<string> saved;
        private readonly Action<string> log;
        internal readonly CraftPins Pins=new CraftPins();
        internal CraftPinPreferences(ConfigFile config,Action<string> log)
        {
            this.log=log;
            saved=config.Bind("Recipe pins","Active recipes","","Active crafting plans, including stable recipe identity and remaining batch count.");
            if(!Pins.Restore(saved.Value))log("Ignoring malformed active recipe pins.");
        }
        private bool Change(Func<bool> change)
        {
            string previous=Pins.Serialize();
            if(!change())return false;
            try{saved.Value=Pins.Serialize();return true;}
            catch(Exception e){Pins.Restore(previous);log("Unable to save recipe pins: "+e.Message);return false;}
        }
        internal bool Toggle(Recipe recipe)
        {
            if(recipe==null||recipe.m_item==null)return false;
            return Change(()=>Pins.Toggle(CraftFavoritePreferences.Key(recipe),recipe.m_item.m_itemData.m_shared.m_name));
        }
        internal bool Complete(string key,int operations)=>Change(()=>Pins.Complete(key,operations));
        internal bool Remove(string key)=>Change(()=>Pins.Remove(key));
        internal bool Quantity(string key,long quantity)=>Change(()=>Pins.SetQuantity(key,quantity));
        internal bool Adjust(string key,int delta)
        {
            var pin=Pins.Find(key);
            return pin!=null&&Change(()=>Pins.SetOperations(key,(long)pin.Operations+delta));
        }
    }
}
