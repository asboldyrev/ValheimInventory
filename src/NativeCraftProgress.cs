using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ValheimInventory
{
    // Observe actual creation delivery and successful quality upgrades inside native crafting only. No
    // inventory mutation, recipe selection changes or craft method override.
    internal sealed class NativeCraftProgress : IDisposable
    {
        private static NativeCraftProgress current;
        private readonly CraftPinPreferences preferences;
        private readonly Func<bool> enabled;
        private readonly Action<string> log;
        private Harmony harmony;
        private FieldInfo craftRecipe,upgradeItem;
        private CraftScope active;
        private bool failed;
        private sealed class CraftScope
        {
            internal CraftScope Previous;
            internal Inventory Inventory;
            internal string Key,Prefab,SharedName;
            internal int AddDepth;
            internal ItemDrop.ItemData Upgrade;
            internal Recipe Recipe;
            internal int FromQuality,MaxQuality;
            internal Dictionary<int,long> BeforeQualities;
            internal long Before,Delivered;
            internal bool Valid;
        }
        private sealed class AddScope
        {
            internal CraftScope Craft;
            internal bool Outermost;
            internal long Before;
        }
        internal NativeCraftProgress(CraftPinPreferences preferences,Func<bool> enabled,Action<string> log)
        {this.preferences=preferences;this.enabled=enabled;this.log=log;}
        internal void Install()
        {
            try
            {
                var craft=AccessTools.Method(typeof(InventoryGui),"DoCrafting",new[]{typeof(Player)});
                craftRecipe=AccessTools.Field(typeof(InventoryGui),"m_craftRecipe");
                upgradeItem=AccessTools.Field(typeof(InventoryGui),"m_craftUpgradeItem");
                var adds=typeof(Inventory).GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
                    .Where(m=>m.DeclaringType==typeof(Inventory)&&m.Name=="AddItem"&&!m.IsAbstract&&!m.ContainsGenericParameters&&m.GetMethodBody()!=null).ToArray();
                if(craft==null||craft.IsStatic||craftRecipe==null||craftRecipe.FieldType!=typeof(Recipe)||
                    upgradeItem==null||upgradeItem.FieldType!=typeof(ItemDrop.ItemData)||adds.Length==0)
                {log("Recipe pin progress unavailable: native crafting signatures not recognized.");return;}
                harmony=new Harmony(InventoryPlugin.Guid+".recipeprogress");
                current=this;
                harmony.Patch(craft,prefix:Patch(nameof(CraftBegin)),finalizer:Patch(nameof(CraftEnd)));
                foreach(var add in adds)harmony.Patch(add,prefix:Patch(nameof(AddBegin)),finalizer:Patch(nameof(AddEnd)));
                log("Recipe pin progress observes native DoCrafting and "+adds.Length+" inventory delivery overloads.");
            }
            catch(Exception e){log("Recipe pin progress disabled: "+e.Message);Dispose();}
        }
        private static HarmonyMethod Patch(string name)=>new HarmonyMethod(typeof(NativeCraftProgress).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic));
        private void Fail(Exception e)
        {
            if(failed)return;
            failed=true;if(active!=null)active.Valid=false;
            log("Recipe pin progress observation disabled: "+e.Message);
        }
        private static string PrefabName(string name)
        {
            const string clone="(Clone)";
            return name!=null&&name.EndsWith(clone,StringComparison.Ordinal)?name.Substring(0,name.Length-clone.Length):name;
        }
        private static long OutputCount(CraftScope scope)
        {
            long count=0;
            foreach(var item in scope.Inventory.GetAllItems())
            {
                if(item==null||item.m_stack<=0||item.m_shared?.m_name!=scope.SharedName)continue;
                // Prefer native prefab identity. Old or modded instances
                // without a prefab reference fall back to the native token.
                if(item.m_dropPrefab!=null&&PrefabName(item.m_dropPrefab.name)!=scope.Prefab)continue;
                count+=item.m_stack;
            }
            return count;
        }
        private static void CraftBegin(InventoryGui __instance,Player __0,out CraftScope __state)
        {
            __state=null;
            var tracker=current;
            if(tracker==null||tracker.failed)return;
            try
            {
                if(tracker.active!=null)
                {
                    // Unexpected recursive craft: do not attribute its
                    // deliveries to the outer operation.
                    tracker.active.Valid=false;
                    __state=new CraftScope{Previous=tracker.active};
                    tracker.active=__state;
                    return;
                }
                if(!tracker.enabled()||__instance!=InventoryGui.instance||__0==null||__0!=Player.m_localPlayer)return;
                var recipe=tracker.craftRecipe.GetValue(__instance) as Recipe;
                var key=CraftFavoritePreferences.Key(recipe);
                var inventory=__0.GetInventory();
                if(key==null||inventory==null)return;
                var upgrade=tracker.upgradeItem.GetValue(__instance) as ItemDrop.ItemData;
                if(upgrade!=null)
                {
                    key=CraftPins.UpgradeKey(key);
                    var pin=tracker.preferences.Pins.Find(key);
                    if(pin==null||!NativeUpgradePlans.Pinnable(recipe,upgrade)||upgrade.m_quality!=pin.CurrentQuality||
                        !inventory.GetAllItems().Any(i=>ReferenceEquals(i,upgrade)))return;
                    __state=new CraftScope{Inventory=inventory,Key=key,Recipe=recipe,Upgrade=upgrade,
                        FromQuality=upgrade.m_quality,MaxQuality=Math.Min(pin.MaxQuality,upgrade.m_shared.m_maxQuality),
                        BeforeQualities=NativeUpgradePlans.Counts(inventory,recipe),Valid=true};
                    tracker.active=__state;
                    return;
                }
                if(tracker.preferences.Pins.Find(key)==null)return;
                var shared=recipe.m_item.m_itemData?.m_shared?.m_name;
                if(string.IsNullOrEmpty(shared)||recipe.m_amount<=0)return;
                __state=new CraftScope{Inventory=inventory,Key=key,Prefab=PrefabName(recipe.m_item.gameObject.name),
                    SharedName=shared,Valid=true};
                __state.Before=OutputCount(__state);
                tracker.active=__state;
            }
            catch(Exception e){tracker.Fail(e);}
        }
        private static Exception CraftEnd(Exception __exception,CraftScope __state)
        {
            var tracker=current;
            if(tracker==null||__state==null)return __exception;
            try
            {
                if(ReferenceEquals(tracker.active,__state))tracker.active=__state.Previous;
                if(!tracker.failed&&__state.Valid&&__state.AddDepth==0&&tracker.enabled())
                {
                    if(__exception==null)
                    {
                        if(__state.Upgrade!=null)
                        {
                            bool present=__state.Inventory.GetAllItems().Any(i=>ReferenceEquals(i,__state.Upgrade));
                            int quality=UpgradeDeliveryPolicy.ConfirmedQuality(__state.FromQuality,__state.MaxQuality,true,present,
                                __state.Upgrade.m_quality,__state.BeforeQualities,NativeUpgradePlans.Counts(__state.Inventory,__state.Recipe));
                            if(quality>0)tracker.preferences.AdvanceUpgrade(__state.Key,__state.FromQuality,quality);
                        }
                        else
                        {
                            long received=CraftDeliveryPolicy.DeliveredQuantity(__state.Delivered,__state.Before,OutputCount(__state),true,true);
                            if(received>0)tracker.preferences.CompleteQuantity(__state.Key,received);
                        }
                    }
                }
            }
            catch(Exception e){tracker.Fail(e);}
            return __exception;
        }
        private static void AddBegin(Inventory __instance,out AddScope __state)
        {
            __state=null;
            var tracker=current;
            var craft=tracker?.active;
            if(tracker==null||tracker.failed||craft==null||!craft.Valid||craft.Upgrade!=null||!ReferenceEquals(__instance,craft.Inventory))return;
            try
            {
                __state=new AddScope{Craft=craft,Outermost=craft.AddDepth==0};
                craft.AddDepth++;
                if(__state.Outermost)__state.Before=OutputCount(craft);
            }
            catch(Exception e){tracker.Fail(e);}
        }
        private static Exception AddEnd(Exception __exception,AddScope __state)
        {
            var tracker=current;
            if(tracker==null||__state==null)return __exception;
            try
            {
                var craft=__state.Craft;
                craft.AddDepth--;
                if(!tracker.failed&&craft.Valid&&__state.Outermost&&ReferenceEquals(craft,tracker.active)&&__exception==null)
                    craft.Delivered+=Math.Max(0,OutputCount(craft)-__state.Before);
                if(__exception!=null)craft.Valid=false;
            }
            catch(Exception e){tracker.Fail(e);}
            return __exception;
        }
        public void Dispose()
        {
            if(current==this)current=null;
            active=null;harmony?.UnpatchSelf();harmony=null;
        }
    }
}
