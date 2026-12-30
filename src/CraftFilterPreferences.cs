using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace ValheimInventory
{
    // Same station-type key as sorting, but independent of its G/L mode.
    // Store only explicit user changes: closing/disabling the UI must never
    // replace a saved selection with the cleared transient native context.
    internal sealed class CraftFilterPreferences
    {
        private readonly ConfigFile config;
        private readonly Action<string> log;
        private readonly Dictionary<string,ConfigEntry<string>> entries=new Dictionary<string,ConfigEntry<string>>();
        internal CraftFilterPreferences(ConfigFile config,Action<string> log){this.config=config;this.log=log;}
        private ConfigEntry<string> Entry(string key)
        {
            if(!entries.TryGetValue(key,out var entry))
            {
                entry=config.Bind("Station recipe filters",key,"");
                entries.Add(key,entry);
            }
            return entry;
        }
        internal void Load(string key,CraftFilterSelection target)
        {
            target.Clear();
            if(key==null)return;
            try
            {
                if(!target.Restore(Entry(key).Value))log("Ignoring malformed recipe filter preference: "+key);
            }
            catch(Exception e){target.Clear();log("Recipe filter preference unavailable: "+e.Message);}
        }
        internal void Save(string key,CraftFilterSelection source)
        {
            if(key==null)return;
            try
            {
                var entry=Entry(key);string value=source.Serialize();
                if(entry.Value!=value)entry.Value=value;
            }
            catch(Exception e){log("Unable to save recipe filter preference: "+e.Message);}
        }
    }
}
