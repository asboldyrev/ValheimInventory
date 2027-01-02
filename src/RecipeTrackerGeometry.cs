using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ValheimInventory
{
    // Observe live game and companion-mod rectangles; never resize or move
    // them. Project different canvas scales/cameras through screen space.
    internal sealed class RecipeTrackerGeometry
    {
        private readonly Vector3[] corners=new Vector3[4];
        private readonly List<CraftPinDock.Area> occupied=new List<CraftPinDock.Area>();
        private readonly Dictionary<string,RectTransform> companion=new Dictionary<string,RectTransform>();
        private static readonly string[] Companions={"ValheimHUD player","ValheimHUD summons","Navigation compass",
            "Navigation minimap legend","ValheimInventory.QuickSlots.Hud"};
        private static readonly string[] HudFields={"m_healthBarRoot","m_healthPanel","m_foodBarRoot","m_gpRoot",
            "m_gpIcon","m_staminaBarRoot","m_eitrBarRoot","m_adrenalineBarRoot","m_pieceHud","m_buildHud",
            "m_pieceName","m_pieceDescription","m_pieceRequirementList","m_pieceSelectionWindow"};
        private readonly Type buildButtonType=AccessTools.TypeByName("BuildUiPieceButton");
        private float scale,nextSearch;
        private CraftPinDock.Area screen;
        private static RectTransform Rect(object value)=>EquipmentPreview.TransformOf(value) as RectTransform;
        private static RectTransform Field(object owner,string name)=>Rect(EquipmentPreview.Read(owner,name));
        private static bool Active(RectTransform rect)
        {
            if(rect==null||!rect.gameObject.activeInHierarchy)return false;
            for(var t=rect.transform;t!=null;t=t.parent)
            {
                var group=t.GetComponent<CanvasGroup>();
                if(group==null||!group.isActiveAndEnabled)continue;
                if(group.alpha<.015f)return false;
                if(group.ignoreParentGroups)break;
            }
            return true;
        }
        private bool Bounds(RectTransform rect,out CraftPinDock.Area area)
        {
            area=default;
            if(!Active(rect))return false;
            var canvas=rect.GetComponentInParent<Canvas>()?.rootCanvas;
            if(canvas==null||!canvas.isActiveAndEnabled)return false;
            var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            rect.GetWorldCorners(corners);
            float left=float.MaxValue,right=float.MinValue,top=float.MaxValue,bottom=float.MinValue;
            foreach(var corner in corners)
            {
                var p=RectTransformUtility.WorldToScreenPoint(camera,corner);
                float x=p.x/scale,y=(Screen.height-p.y)/scale;
                left=Mathf.Min(left,x);right=Mathf.Max(right,x);top=Mathf.Min(top,y);bottom=Mathf.Max(bottom,y);
            }
            if(float.IsNaN(left)||float.IsNaN(top)||float.IsInfinity(right)||float.IsInfinity(bottom)||
                right-left<1||bottom-top<1)return false;
            area=new CraftPinDock.Area(left,top,right-left,bottom-top).Intersect(screen);
            return area.Valid;
        }
        private bool Normal(CraftPinDock.Area a)=>a.Valid&&a.Width<screen.Width*.92f&&a.Height<screen.Height*.87f;
        private void AddArea(CraftPinDock.Area area)
        {
            if(!area.Valid||occupied.Any(a=>a.Nearly(area)||a.Contains(area)))return;
            occupied.RemoveAll(a=>area.Contains(a));occupied.Add(area);
        }
        private void Add(RectTransform rect,bool allowLarge=false)
        {
            if(Bounds(rect,out var area)&&(allowLarge||Normal(area)))AddArea(area);
        }
        private static CraftPinDock.Area Union(CraftPinDock.Area a,CraftPinDock.Area b)
        {
            if(!a.Valid)return b;if(!b.Valid)return a;
            float x=Mathf.Min(a.X,b.X),y=Mathf.Min(a.Y,b.Y);
            return new CraftPinDock.Area(x,y,Mathf.Max(a.Right,b.Right)-x,Mathf.Max(a.Bottom,b.Bottom)-y);
        }
        private CraftPinDock.Area VisibleGraphics(RectTransform scope)
        {
            CraftPinDock.Area area=default;
            if(!Active(scope))return area;
            foreach(var g in scope.GetComponentsInChildren<Graphic>(false))
            {
                if(g==null||!g.isActiveAndEnabled||g.color.a<.02f||g.canvasRenderer.cull)continue;
                if(Bounds(g.rectTransform,out var rect)&&Normal(rect))area=Union(area,rect);
            }
            return area;
        }
        private CraftPinDock.Area Window(InventoryGui gui,string field,string frame)
        {
            var root=Field(gui,field);
            if(!Active(root))return default;
            var themed=root.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r=>r.name==frame&&Active(r));
            if(themed!=null&&Bounds(themed,out var bounds)){AddArea(bounds);return bounds;}
            foreach(string fallback in new[]{"Bkg","bkg","Background","background"})
                if(root.Find(fallback) is RectTransform rect&&Bounds(rect,out bounds)&&Normal(bounds))
                {AddArea(bounds);return bounds;}
            if(Bounds(root,out bounds)&&Normal(bounds)){AddArea(bounds);return bounds;}
            bounds=VisibleGraphics(root);
            if(bounds.Valid)AddArea(bounds);
            return bounds;
        }
        private void AddCompanions()
        {
            if(Time.realtimeSinceStartup>=nextSearch)
            {
                nextSearch=Time.realtimeSinceStartup+.4f;
                foreach(string name in Companions)
                {
                    if(!companion.TryGetValue(name,out var old)||old==null||!old.gameObject.activeInHierarchy)
                        companion[name]=GameObject.Find(name)?.transform as RectTransform;
                }
            }
            foreach(string name in Companions)
            {
                if(!companion.TryGetValue(name,out var root)||!Active(root))continue;
                if(name=="ValheimInventory.QuickSlots.Hud"){Add(root);continue;}
                for(int i=0;i<root.childCount;i++)
                {
                    if(!(root.GetChild(i) is RectTransform child)||!Active(child))continue;
                    if(Bounds(child,out var area)&&Normal(area))AddArea(area);
                    else
                    {
                        area=VisibleGraphics(child);if(area.Valid)AddArea(area);
                    }
                }
            }
        }
        internal bool Measure(float factor,bool inventoryVisible,out CraftPinDock.Area bounds,
            out IReadOnlyList<CraftPinDock.Area> blockers,out CraftPinDock.Area anchor,out RecipeTrackerLayout.Context context)
        {
            scale=factor;screen=bounds=new CraftPinDock.Area(0,0,Screen.width/scale,Screen.height/scale);
            occupied.Clear();blockers=occupied;anchor=default;context=RecipeTrackerLayout.Context.Gameplay;
            var hud=Hud.instance;
            if(hud==null||!screen.Valid)return false;
            var mini=Minimap.instance;
            var map=Field(mini,"m_mapImageSmall");
            if(Bounds(map,out var mapBounds)&&Normal(mapBounds)){anchor=mapBounds;AddArea(mapBounds);}
            Add(Field(mini,"m_smallRoot"));
            foreach(string field in HudFields)Add(Field(hud,field));
            var status=Field(hud,"m_statusEffectListRoot");
            if(Active(status))
            {
                CraftPinDock.Area effects=default;
                for(int i=0;i<status.childCount;i++)
                    if(status.GetChild(i) is RectTransform child&&Bounds(child,out var b)&&Normal(b))effects=Union(effects,b);
                AddArea(effects);
            }
            foreach(var bar in hud.GetComponentsInChildren<HotkeyBar>(false))Add(bar.transform as RectTransform);
            AddCompanions();

            if(inventoryVisible&&InventoryGui.instance!=null)
            {
                var gui=InventoryGui.instance;
                var bag=Window(gui,"m_player","ValheimInventory.Window");
                var chest=Window(gui,"m_container","ValheimInventory.ContainerWindow");
                var station=Window(gui,"m_crafting","ValheimInventory.CraftingWindow");
                Window(gui,"m_info","ValheimInventory.CharacterWindow");
                foreach(string field in new[]{"m_repairButton","m_splitPanel","m_variantDialog"})Add(Field(gui,field));
                foreach(var rect in gui.GetComponentsInChildren<RectTransform>(false))
                    if(rect.name=="Sort toolbar"||rect.name=="ValheimInventory.RecipeSubcategories")Add(rect);
                if(station.Valid){anchor=station;context=RecipeTrackerLayout.Context.Station;}
                else if(bag.Valid||chest.Valid){anchor=bag.Valid?bag:chest;context=RecipeTrackerLayout.Context.Inventory;}
                // On an unrecognized open inventory hierarchy hide instead of
                // placing over a window whose real bounds we could not read.
                else return false;
                return true;
            }

            // The native build panel may use the old selection window or
            // the newer BuildUi component. Use its rendered control bounds
            // when the outer transform spans the entire screen.
            var modern=Field(hud,"m_buildUi");
            var legacy=Field(hud,"m_pieceSelectionWindow");
            bool build=Hud.IsPieceSelectionVisible();
            CraftPinDock.Area buildArea=default;
            if(Active(modern))
            {
                // A live BuildUi may stay active after closing the menu.
                // Only actual visible piece buttons can establish a modern
                // build context independently of the native visibility flag.
                if(buildButtonType!=null)
                {
                    var property=AccessTools.Property(buildButtonType,"Piece");
                    if(property?.PropertyType==typeof(Piece))
                        foreach(var button in modern.GetComponentsInChildren(buildButtonType,false))
                            if(button!=null&&property.GetValue(button,null) is Piece piece&&piece!=null&&
                                Bounds(button.transform as RectTransform,out var tile)&&Normal(tile))
                            {build=true;buildArea=Union(buildArea,tile);}
                }
                if(build)buildArea=Union(buildArea,VisibleGraphics(modern));
            }
            if(build)
            {
                if(Bounds(legacy,out var b)&&Normal(b))buildArea=Union(buildArea,b);
                else buildArea=Union(buildArea,VisibleGraphics(legacy));
                if(!buildArea.Valid)return false;
                AddArea(buildArea);anchor=buildArea;context=RecipeTrackerLayout.Context.Building;
            }
            else
            {
                // Game notifications often animate without useful rects.
                AddArea(new CraftPinDock.Area(screen.X,screen.Y,Mathf.Min(screen.Width*.30f,390),Mathf.Min(screen.Height*.18f,150)));
            }
            // Never obstruct the aim point or the contextual world interaction.
            float centerWidth=Mathf.Min(230,screen.Width*.18f),centerHeight=Mathf.Min(130,screen.Height*.16f);
            AddArea(new CraftPinDock.Area((screen.Width-centerWidth)*.5f,(screen.Height-centerHeight)*.5f,centerWidth,centerHeight));
            return true;
        }
    }
}
