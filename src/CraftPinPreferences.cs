using System;
using BepInEx.Configuration;

namespace ValheimInventory
{
    internal sealed class CraftPinPreferences
    {
        private readonly ConfigEntry<string> saved,savedSets;
        private readonly Action<string> log;
        internal int Revision {get;private set;}
        internal readonly CraftPins Pins=new CraftPins();
        internal readonly CraftPinSets Sets=new CraftPinSets();
        internal CraftPinPreferences(ConfigFile config,Action<string> log)
        {
            this.log=log;
            saved=config.Bind("Recipe pins","Active recipes","","Active crafting plans, including stable recipe identity and remaining output quantity.");
            if(!Pins.Restore(saved.Value))log("Ignoring malformed active recipe pins.");
            savedSets=config.Bind("Recipe pins","Saved sets","","Named reusable recipe targets; independent of active crafting progress.");
            if(!Sets.Restore(savedSets.Value))log("Ignoring malformed saved recipe sets.");
        }
        private bool Change(Func<bool> change)
        {
            string previous=Pins.Serialize();
            if(!change())return false;
            try{saved.Value=Pins.Serialize();unchecked{Revision++;}return true;}
            catch(Exception e){Pins.Restore(previous);log("Unable to save recipe pins: "+e.Message);return false;}
        }
        private bool ChangeSets(Func<bool> change)
        {
            string previous=Sets.Serialize();
            if(!change())return false;
            try{savedSets.Value=Sets.Serialize();return true;}
            catch(Exception e){Sets.Restore(previous);log("Unable to save recipe sets: "+e.Message);return false;}
        }
        internal bool SaveSet(string name,string snapshot)=>ChangeSets(()=>Sets.Create(name,snapshot));
        internal bool RenameSet(string id,string name)=>ChangeSets(()=>Sets.Rename(id,name));
        internal bool RemoveSet(string id)=>ChangeSets(()=>Sets.Remove(id));
        internal bool ActivateSet(string id,bool append)
        {
            var entry=Sets.Find(id);
            return entry!=null&&Change(()=>Pins.ApplySnapshot(entry.Snapshot,append));
        }
        internal bool Toggle(Recipe recipe)
        {
            if(recipe==null||recipe.m_item==null)return false;
            return Change(()=>Pins.Toggle(CraftFavoritePreferences.Key(recipe),recipe.m_item.m_itemData.m_shared.m_name));
        }
        internal bool ToggleUpgrade(Recipe recipe,ItemDrop.ItemData item)
        {
            if(!NativeUpgradePlans.Pinnable(recipe,item))return false;
            return Change(()=>Pins.ToggleUpgrade(CraftFavoritePreferences.Key(recipe),item.m_shared.m_name,item.m_quality,item.m_shared.m_maxQuality));
        }
        internal bool AdvanceUpgrade(string key,int from,int to)=>Change(()=>Pins.AdvanceUpgrade(key,from,to));
        internal bool ToggleBuilding(Piece piece)
        {
            string key=NativeBuildPieces.Key(piece);
            return key!=null&&Change(()=>Pins.Toggle(key,piece.m_name));
        }
        internal bool Complete(string key,int operations)=>Change(()=>Pins.Complete(key,operations));
        internal bool CompleteQuantity(string key,long units)=>Change(()=>Pins.CompleteQuantity(key,units));
        internal bool Remove(string key)=>Change(()=>Pins.Remove(key));
        internal bool Quantity(string key,long quantity)=>Change(()=>Pins.SetEditValue(key,quantity));
        internal bool Adjust(string key,int delta)=>Change(()=>Pins.Adjust(key,delta));
    }
}
