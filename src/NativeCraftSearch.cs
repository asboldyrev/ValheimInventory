using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ValheimInventory
{
    // Only the native recipe-list UI consumes the filtered copy. The global
    // recipe catalog, native ownership, discovery, requirements, order and
    // gameplay APIs are not changed. The native panel rebuilds its own rows
    // and selects a valid recipe (or none) in its usual way.
    internal sealed class NativeCraftSearch : IDisposable
    {
        private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        private static NativeCraftSearch current;
        private readonly Action<string> log;
        private readonly CraftFavoritePreferences favorites;
        internal bool FavoritesOnly {get;set;}
        private Harmony harmony;
        private MethodInfo refresh;
        private InventoryGui gui;
        private CraftingStation station;
        private string[] terms=Array.Empty<string>();
        internal bool Available {get;private set;}
        private NativeCraftClassification classification;
        private bool filtersEnabled,classificationFailed;
        private readonly Dictionary<Recipe,CraftFilterFacet> facets=new Dictionary<Recipe,CraftFilterFacet>();
        internal readonly CraftFilterSelection Filters=new CraftFilterSelection();
        internal CraftFilterOptions Options {get;private set;}=new CraftFilterOptions();
        internal bool FiltersAvailable=>filtersEnabled && !classificationFailed;
        internal bool Active=>terms.Length!=0 || Filters.Active || FavoritesOnly;
        internal bool EnableFilters()
        {
            if(classificationFailed)return false;
            try
            {
                if(classification==null)classification=new NativeCraftClassification();
                filtersEnabled=true;return true;
            }
            catch(Exception e){classificationFailed=true;log("Recipe filter data unavailable: "+e.Message);return false;}
        }
        internal bool DisableFilters()
        {
            bool active=Filters.Active;
            filtersEnabled=false;Filters.Clear();Options=new CraftFilterOptions();facets.Clear();
            return active;
        }
        internal NativeCraftSearch(Action<string> log,CraftFavoritePreferences favorites){this.log=log;this.favorites=favorites;}
        internal static CraftingStation Station()=>Player.m_localPlayer!=null?Player.m_localPlayer.GetCurrentCraftingStation():null;
        internal void Install()
        {
            try
            {
                var list=typeof(InventoryGui).GetMethod("UpdateRecipeList",Flags,null,new[]{typeof(List<Recipe>)},null);
                refresh=typeof(InventoryGui).GetMethod("UpdateCraftingPanel",Flags,null,new[]{typeof(bool)},null);
                if(list==null || list.ReturnType!=typeof(void) || refresh==null || refresh.ReturnType!=typeof(void))
                {log("Recipe search unavailable: unsupported native recipe list/refresh signatures.");return;}
                harmony=new Harmony(InventoryPlugin.Guid+".craftsearch");
                current=this;
                var prefix=new HarmonyMethod(typeof(NativeCraftSearch).GetMethod(nameof(FilterPrefix),BindingFlags.Static|BindingFlags.NonPublic));
                prefix.priority=Priority.Low;
                harmony.Patch(list,prefix:prefix);
                Available=true;
                log("Recipe search installed: scoped native UpdateRecipeList(List<Recipe>) input.");
            }
            catch(Exception e){log("Recipe search installation failed: "+e.Message);Dispose();}
        }
        internal void Context(InventoryGui owner,CraftingStation currentStation)
        {gui=owner;station=currentStation;terms=Array.Empty<string>();FavoritesOnly=false;Filters.Clear();Options=new CraftFilterOptions();facets.Clear();}
        internal bool Apply(string query)
        {
            var next=CraftSearchText.Terms(query);
            if(CraftSearchText.Same(terms,next))return false;
            terms=next;return true;
        }
        internal void Clear(){gui=null;station=null;terms=Array.Empty<string>();FavoritesOnly=false;Filters.Clear();Options=new CraftFilterOptions();facets.Clear();}
        internal void Refresh(InventoryGui owner)
        {
            if(owner!=null && refresh!=null)refresh.Invoke(owner,new object[]{false});
        }
        private static string Name(Recipe recipe)
        {
            string token=recipe!=null && recipe.m_item!=null ? recipe.m_item.m_itemData?.m_shared?.m_name : null;
            if(string.IsNullOrEmpty(token))return null;
            if(Localization.instance==null)return null;
            string name=Localization.instance.Localize(token);
            return string.IsNullOrEmpty(name) || name.StartsWith("$",StringComparison.Ordinal)?null:name;
        }
        private static void FilterPrefix(InventoryGui __instance,ref List<Recipe> __0)
        {
            var s=current;
            if(s==null || !s.Available || (!s.Active && !s.FiltersAvailable) || s.gui!=__instance || __instance!=InventoryGui.instance ||
                __0==null)return;
            try
            {
                if(!InventoryGui.IsVisible() || s.station!=Station())return;
                if(s.FiltersAvailable)
                {
                    try
                    {
                        var mode=s.classification.Mode(s.station);
                        var options=new CraftFilterOptions();
                        List<Recipe> filtered=s.Filters.Active?new List<Recipe>(__0.Count):null;
                        // Collect options from the complete native input,
                        // before filtering or searching, including upgrade mode.
                        foreach(var recipe in __0)
                        {
                            CraftFilterFacet facet;
                            if(recipe==null)facet=new CraftFilterFacet(CraftFilterBiome.Unknown,CraftFilterGroup.Misc);
                            else if(!s.facets.TryGetValue(recipe,out facet))
                            {facet=s.classification.Classify(recipe,mode);s.facets[recipe]=facet;}
                            options.Add(facet);
                            if(filtered!=null && s.Filters.Matches(facet))filtered.Add(recipe);
                        }
                        s.Options=options;
                        if(filtered!=null)__0=filtered;
                    }
                    catch(Exception failure)
                    {
                        s.classificationFailed=true;s.DisableFilters();
                        s.log("Recipe filters disabled; retaining native list and search: "+failure.Message);
                    }
                }
                __0=CraftSearchText.Filter(__0,s.terms,Name);
                __0=CraftFavorites.Filter(__0,s.FavoritesOnly,s.favorites.Favorites,CraftFavoritePreferences.Key);
            }
            catch(Exception e)
            {
                s.Available=false;s.Clear();
                s.log("Recipe search disabled; native list retained: "+e.Message);
            }
        }
        public void Dispose()
        {
            Clear();Available=false;
            if(current==this)current=null;
            harmony?.UnpatchSelf();harmony=null;
        }
    }
}
