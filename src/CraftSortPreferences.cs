using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using ValheimModCore;

namespace ValheimInventory
{
    internal sealed class CraftSortPreferences
    {
        private readonly ConfigFile config;
        private readonly ConfigEntry<bool>[] global;
        private readonly Dictionary<string,ConfigEntry<int>> stations=new Dictionary<string,ConfigEntry<int>>();
        private static readonly CraftRecipeSort[] Flags={CraftRecipeSort.Name,CraftRecipeSort.Type,CraftRecipeSort.Level,CraftRecipeSort.CraftableFirst};
        internal CraftSortPreferences(ConfigFile config, ModRegistration registration)
        {
            this.config=config;
            var section=registration.AddSection(()=>ModCore.Translate("Global recipe sorting","Глобальная сортировка рецептов","Globale Rezeptsortierung"));
            string[] en={"By name","By item type","By required station level","Craftable first"};
            string[] ru={"По названию","По типу предмета","По требуемому уровню станции","Доступные сначала"};
            string[] de={"Nach Name","Nach Gegenstandstyp","Nach Stationsstufe","Herstellbare zuerst"};
            global=new ConfigEntry<bool>[Flags.Length];
            for(int i=0;i<Flags.Length;i++)
            {
                int index=i;
                global[i]=config.Bind("Global recipe sorting",Flags[i].ToString(),false);
                section.AddToggle(global[i],()=>ModCore.Translate(en[index],ru[index],de[index]));
            }
        }
        private int Global
        {
            get { int flags=0; for(int i=0;i<Flags.Length;i++)if(global[i].Value)flags|=(int)Flags[i];return flags; }
        }
        private ConfigEntry<int> Entry(string key)
        {
            if(!stations.TryGetValue(key,out var entry))
            {
                // -1: never configured; 0..15: local; 16..31: global with saved local.
                entry=config.Bind("Station recipe sorting",key,-1);
                stations.Add(key,entry);
            }
            return entry;
        }
        internal bool Local(string key)=>key!=null && Entry(key).Value>=0 && Entry(key).Value<16;
        internal CraftRecipeSort Effective(string key)=>(CraftRecipeSort)(Local(key)?Entry(key).Value:Global);
        internal void ToggleMode(string key)
        {
            if(key==null)return;
            var e=Entry(key);int v=e.Value;
            e.Value=v>=0 && v<16?v+16:v>=16 && v<32?v-16:Global;
        }
        internal void Toggle(string key,CraftRecipeSort flag)
        {
            if(Local(key))Entry(key).Value^=(int)flag;
        }
    }
}
