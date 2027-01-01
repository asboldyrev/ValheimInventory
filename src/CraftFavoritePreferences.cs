using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace ValheimInventory
{
    internal sealed class CraftFavoritePreferences
    {
        private readonly ConfigFile config;
        private readonly ConfigEntry<string> saved;
        private readonly Action<string> log;
        private readonly Dictionary<string,ConfigEntry<bool>> filters=new Dictionary<string,ConfigEntry<bool>>();
        internal readonly CraftFavorites Favorites=new CraftFavorites();
        internal CraftFavoritePreferences(ConfigFile config,Action<string> log)
        {
            this.config=config;this.log=log;
            saved=config.Bind("Recipe favorites","Recipes","","Stable favorite recipe IDs; independent of language and station filters.");
            if(!Favorites.Restore(saved.Value))log("Ignoring malformed favorite recipe preference.");
        }
        internal static string Key(Recipe recipe)
        {
            if(recipe==null||recipe.m_item==null)return null;
            return CraftFavorites.Key(recipe.name,recipe.m_item.gameObject.name,recipe.m_amount);
        }
        internal bool Contains(Recipe recipe)=>Favorites.Contains(Key(recipe));
        internal bool Toggle(Recipe recipe)
        {
            var key=Key(recipe);
            if(!Favorites.Toggle(key))return false;
            try{saved.Value=Favorites.Serialize();return true;}
            catch(Exception e)
            {
                Favorites.Toggle(key);
                log("Unable to save recipe favorite: "+e.Message);return false;
            }
        }
        private ConfigEntry<bool> Entry(string key)
        {
            if(!filters.TryGetValue(key,out var entry))
            {
                entry=config.Bind("Station favorite filters",key,false);
                filters.Add(key,entry);
            }
            return entry;
        }
        internal bool Only(string key)
        {
            if(key==null)return false;
            try{return Entry(key).Value;}
            catch(Exception e){log("Favorite filter preference unavailable: "+e.Message);return false;}
        }
        internal void SaveOnly(string key,bool value)
        {
            if(key==null)return;
            try{var entry=Entry(key);if(entry.Value!=value)entry.Value=value;}
            catch(Exception e){log("Unable to save favorite filter preference: "+e.Message);}
        }
    }
}
