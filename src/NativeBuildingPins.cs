using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using ValheimModCore;

namespace ValheimInventory
{
    // A keyboard shortcut on a genuinely hovered native build-menu cell.
    // No click interception, selection changes, or edits to native favorites.
    internal sealed class NativeBuildingPins : IDisposable
    {
        private readonly CraftPinPreferences preferences;
        private readonly Func<bool> enabled;
        private readonly Func<bool> textFocused;
        private readonly Action<string> log;
        private readonly FieldInfo buildUi=AccessTools.Field(typeof(Hud),"m_buildUi");
        private readonly Type buttonType=AccessTools.TypeByName("BuildUiPieceButton");
        private readonly FieldInfo icons=AccessTools.Field(typeof(Hud),"m_pieceIcons");
        private readonly Type inputType=AccessTools.TypeByName("UIInputHandler");
        private readonly MethodInfo getPiece=AccessTools.Method(typeof(Player),"GetPiece",new[]{typeof(Vector2Int)});
        private readonly List<RaycastResult> hits=new List<RaycastResult>();
        private Harmony harmony;
        private bool inputFailed,progressFailed,noticeFailed;
        private static NativeBuildingPins current;
        internal NativeBuildingPins(CraftPinPreferences preferences,Func<bool> enabled,Func<bool> textFocused,Action<string> log)
        {this.preferences=preferences;this.enabled=enabled;this.textFocused=textFocused;this.log=log;}

        private static string T(string en,string ru,string de)=>ModCore.Translate(en,ru,de);
        private static bool Blocked(Player player)
            =>player==null||player.IsDead()||player.IsTeleporting()||player.InCutscene()||
                !Application.isFocused||Menu.IsVisible()||global::Console.IsVisible()||TextInput.IsVisible()||
                (Chat.instance!=null&&Chat.instance.HasFocus())||ModCore.SettingsOpen||
                InventoryGui.IsVisible()||Minimap.IsOpen()||StoreGui.IsVisible()||Hud.InRadial();

        private Piece Hovered(Player player)
        {
            var hud=Hud.instance;
            if(hud==null||EventSystem.current==null)return null;
            var modern=buildUi?.GetValue(hud) as Component;
            bool modernVisible=modern!=null&&modern.gameObject.activeInHierarchy;
            bool nativeVisible=Hud.IsPieceSelectionVisible();
            if(!nativeVisible&&!modernVisible)return null;
            var pointer=new PointerEventData(EventSystem.current){position=Input.mousePosition};
            hits.Clear();EventSystem.current.RaycastAll(pointer,hits);
            // The first raycast is authoritative. Never pin a piece through
            // a modal window, an obstruction, a tab or an empty menu cell.
            var target=hits.Count>0?hits[0].gameObject:null;
            if(target==null)return null;
            if(buttonType!=null&&(modernVisible||nativeVisible))
            {
                var button=target.GetComponentInParent(buttonType);
                if(button!=null&&(modern==null||button.transform.IsChildOf(modern.transform))&&
                    (!(button is Behaviour behaviour)||behaviour.isActiveAndEnabled))
                {
                    var property=AccessTools.Property(buttonType,"Piece");
                    if(property?.PropertyType==typeof(Piece))return property.GetValue(button,null) as Piece;
                    return null;
                }
            }
            // Older native building UI: identify the actual hit icon and ask
            // the game for its grid-coordinate recipe, not the selected ghost
            // or a possibly stale Hud.m_hoveredPiece.
            if(!nativeVisible||inputType==null||getPiece==null||getPiece.ReturnType!=typeof(Piece)||
                !(icons?.GetValue(hud) is IList list))return null;
            var grid=AccessTools.Method(typeof(Hud),"GetSelectedGrid",new[]{inputType});
            if(grid==null||grid.ReturnType!=typeof(Vector2Int))return null;
            foreach(var entry in list)
            {
                if(entry==null)continue;
                var go=EquipmentPreview.Read(entry,"m_go") as GameObject;
                if(go==null||!go.activeInHierarchy||
                    (target!=go&&!target.transform.IsChildOf(go.transform)))continue;
                var handler=target.GetComponentInParent(inputType)??go.GetComponent(inputType);
                if(handler==null||!handler.transform.IsChildOf(go.transform)&&handler.gameObject!=go)return null;
                if(!(grid.Invoke(hud,new object[]{handler}) is Vector2Int coordinate)||coordinate.x<0||coordinate.y<0)return null;
                return getPiece.Invoke(player,new object[]{coordinate}) as Piece;
            }
            return null;
        }

        internal void ToggleHovered()
        {
            if(inputFailed||!enabled()||textFocused())return;
            try
            {
                var player=Player.m_localPlayer;
                if(Blocked(player))return;
                var piece=Hovered(player);
                if(!NativeBuildPieces.Pinnable(piece))return;
                string key=NativeBuildPieces.Key(piece);
                bool remove=preferences.Pins.Find(key)!=null;
                if(!preferences.ToggleBuilding(piece))return;
                if(!noticeFailed)
                {
                    try
                    {
                        string name=NativeCraftMaterials.Name(piece.m_name);
                        player.Message(MessageHud.MessageType.TopLeft,
                            (remove?T("Unpinned: ","Откреплено: ","Gelöst: "):T("Pinned: ","Закреплено: ","Angeheftet: "))+name,0,piece.m_icon);
                    }
                    catch(Exception e){noticeFailed=true;log("Building pin notification unavailable: "+e.Message);}
                }
            }
            catch(Exception e){inputFailed=true;log("Building pin shortcut unavailable: "+e.Message);}
        }

        internal void Install()
        {
            try
            {
                // Patch exactly one authoritative bool-returning placement
                // operation. New versions use TryPlacePiece; older versions
                // may expose the successful PlacePiece call directly.
                var methods=typeof(Player).GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
                    .Where(m=>m.DeclaringType==typeof(Player)&&!m.ContainsGenericParameters&&m.ReturnType==typeof(bool)&&
                        m.GetParameters().Length>0&&m.GetParameters()[0].ParameterType==typeof(Piece)&&m.GetMethodBody()!=null).ToArray();
                var candidates=methods.Where(m=>m.Name=="TryPlacePiece").ToArray();
                if(candidates.Length==0)candidates=methods.Where(m=>m.Name=="PlacePiece").ToArray();
                if(candidates.Length!=1){log("Building pin progress unavailable: native placement signature not recognized.");return;}
                harmony=new Harmony(InventoryPlugin.Guid+".buildingpins");current=this;
                var patch=new HarmonyMethod(typeof(NativeBuildingPins).GetMethod(nameof(Placed),BindingFlags.Static|BindingFlags.NonPublic));
                patch.priority=Priority.Last;
                harmony.Patch(candidates[0],postfix:patch);
                log("Building pin progress observes "+candidates[0].Name+".");
            }
            catch(Exception e){log("Building pin progress unavailable: "+e.Message);Dispose();}
        }
        private static void Placed(Player __instance,Piece __0,bool __result)
        {
            var tracker=current;
            if(tracker==null||tracker.progressFailed||!__result||__instance==null||
                __instance!=Player.m_localPlayer||__0==null)return;
            try
            {
                if(!tracker.enabled())return;
                string key=NativeBuildPieces.Key(__0);
                if(key!=null&&tracker.preferences.Pins.Find(key)!=null)tracker.preferences.Complete(key,1);
            }
            catch(Exception e){tracker.progressFailed=true;tracker.log("Building pin progress disabled: "+e.Message);}
        }
        public void Dispose()
        {
            if(current==this)current=null;
            harmony?.UnpatchSelf();harmony=null;
        }
    }
}
