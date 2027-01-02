using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ValheimInventory
{
    // All participating windows share the inventory root canvas. Measure
    // actual themed frames (not stale native panel widths) and convert their
    // world corners into the crafting panel's logical UI units.
    internal sealed class CraftPinDockGeometry
    {
        private readonly RectTransform root,host;
        private readonly Vector3[] corners=new Vector3[4];
        private readonly List<RectTransform> blockers=new List<RectTransform>(),bodyBlockers=new List<RectTransform>();
        private readonly List<CraftPinDock.Area> lastOccupied=new List<CraftPinDock.Area>(),lastBody=new List<CraftPinDock.Area>();
        private RectTransform stationFrame,description;
        private CraftPinDock.Area lastScreen,lastStation,lastDescription;
        private CraftPinDock.Placement cached;
        private float scaleX,scaleY,nextScan;
        private bool measured,found,containerWasVisible;
        internal CraftPinDockGeometry(RectTransform root,RectTransform host){this.root=root;this.host=host;}
        private static RectTransform Rect(object value)=>EquipmentPreview.TransformOf(value) as RectTransform;
        private static RectTransform Native(InventoryGui gui,string field)=>Rect(EquipmentPreview.Read(gui,field));
        private static RectTransform FindFrame(RectTransform root,string name)
        {
            if(root==null||!root.gameObject.activeInHierarchy)return null;
            if(root.Find(name) is RectTransform direct&&direct.gameObject.activeInHierarchy)return direct;
            foreach(var r in root.GetComponentsInChildren<RectTransform>(false))if(r.name==name)return r;
            foreach(string fallback in new[]{"Bkg","bkg","Background","background"})
                if(root.Find(fallback) is RectTransform rect&&rect.gameObject.activeInHierarchy)return rect;
            return root;
        }
        private static void Add(List<RectTransform> values,RectTransform r){if(r!=null&&!values.Contains(r))values.Add(r);}
        private void Scan()
        {
            blockers.Clear();bodyBlockers.Clear();
            var gui=InventoryGui.instance;
            if(gui==null)return;
            stationFrame=FindFrame(root,"ValheimInventory.CraftingWindow");
            Add(blockers,stationFrame);
            Add(blockers,FindFrame(Native(gui,"m_info"),"ValheimInventory.CharacterWindow"));
            Add(blockers,FindFrame(Native(gui,"m_player"),"ValheimInventory.Window"));
            Add(blockers,FindFrame(Native(gui,"m_container"),"ValheimInventory.ContainerWindow"));
            Add(blockers,Native(gui,"m_repairButton"));
            // These controls may extend outside their parent frame.
            foreach(var r in host.GetComponentsInChildren<RectTransform>(false))
            {
                if(r.name=="Sort toolbar"||r.name=="ValheimInventory.Window"||r.name=="ValheimInventory.ContainerWindow")
                    Add(blockers,r);
            }
            // Only a known description viewport is a legal internal fallback.
            // Exclude the full station from this special candidate, but preserve
            // all other active UI windows and every native crafting control.
            foreach(var r in blockers)if(r!=stationFrame)Add(bodyBlockers,r);
            description=Native(gui,"m_recipeDecription")??Native(gui,"m_recipeDescription");
            for(var p=description;p!=null&&p!=root;p=p.parent as RectTransform)
                if(p.GetComponent<ScrollRect>() is ScrollRect scroll){description=scroll.viewport??p;break;}
            foreach(string field in new[]{"m_recipeName","m_recipeIcon","m_recipeListRoot","m_craftButton","m_variantButton","m_repairButton"})
                Add(bodyBlockers,Native(gui,field));
            for(int i=0;i<root.childCount;i++)
            {
                var child=root.GetChild(i) as RectTransform;
                if(child!=null&&child.name.StartsWith("res_bkg",StringComparison.OrdinalIgnoreCase))Add(bodyBlockers,child);
            }
        }
        private bool Bounds(RectTransform r,out CraftPinDock.Area area)
        {
            area=default;
            if(r==null||!r.gameObject.activeInHierarchy||r==host)return false;
            r.GetWorldCorners(corners);
            float left=float.MaxValue,top=float.MaxValue,right=float.MinValue,bottom=float.MinValue;
            foreach(var corner in corners)
            {
                var p=host.InverseTransformPoint(corner);
                float x=(p.x-host.rect.xMin)/scaleX,y=(host.rect.yMax-p.y)/scaleY;
                left=Mathf.Min(left,x);right=Mathf.Max(right,x);top=Mathf.Min(top,y);bottom=Mathf.Max(bottom,y);
            }
            if(float.IsNaN(left)||float.IsNaN(top)||float.IsInfinity(right)||float.IsInfinity(bottom)||right-left<1||bottom-top<1)return false;
            area=new CraftPinDock.Area(left,top,right-left,bottom-top);return true;
        }
        private List<CraftPinDock.Area> Areas(List<RectTransform> values)
        {
            var result=new List<CraftPinDock.Area>();
            foreach(var r in values)if(Bounds(r,out var bounds))result.Add(bounds);
            return result;
        }
        private static bool Same(List<CraftPinDock.Area> a,List<CraftPinDock.Area> b)
        {
            if(a.Count!=b.Count)return false;
            for(int i=0;i<a.Count;i++)if(!a[i].Nearly(b[i]))return false;
            return true;
        }
        internal bool TryGet(out CraftPinDock.Placement placement,bool force=false)
        {
            placement=default;
            if(root==null||host==null||!root.gameObject.activeInHierarchy)return false;
            scaleX=Mathf.Abs(host.InverseTransformVector(root.TransformVector(Vector3.right)).x);
            scaleY=Mathf.Abs(host.InverseTransformVector(root.TransformVector(Vector3.up)).y);
            if(scaleX<.001f||scaleY<.001f)return false;
            var current=InventoryGui.instance;
            var container=current!=null?Native(current,"m_container"):null;
            bool containerVisible=container!=null&&container.gameObject.activeInHierarchy;
            if(force||!measured||containerWasVisible!=containerVisible||Time.realtimeSinceStartup>=nextScan)
            {Scan();nextScan=Time.realtimeSinceStartup+.2f;containerWasVisible=containerVisible;}
            var screen=new CraftPinDock.Area(0,0,host.rect.width/scaleX,host.rect.height/scaleY);
            if(!Bounds(stationFrame??root,out var station))return false;
            Bounds(description,out var body);
            body=body.Intersect(station);
            // Ensure the lower fallback boundary stays above all native
            // material wells and creation controls, even if a text rect
            // stretches downward or the recipe details scroll.
            var gui=InventoryGui.instance;
            var craft=gui!=null?Native(gui,"m_craftButton"):null;
            if(Bounds(craft,out var button))
                body=body.Intersect(new CraftPinDock.Area(station.X,station.Y,station.Width,Mathf.Max(0,button.Y-station.Y-CraftPinDock.Gap)));
            else body=default; // never guess where the native craft action is
            foreach(var r in bodyBlockers)
                if(r!=null&&r.name.StartsWith("res_bkg",StringComparison.OrdinalIgnoreCase)&&Bounds(r,out var material))
                    body=body.Intersect(new CraftPinDock.Area(station.X,station.Y,station.Width,Mathf.Max(0,material.Y-station.Y-CraftPinDock.Gap)));
            var occupied=Areas(blockers);var protectedBody=Areas(bodyBlockers);
            if(force||!measured||!screen.Nearly(lastScreen)||!station.Nearly(lastStation)||!body.Nearly(lastDescription)||
                !Same(occupied,lastOccupied)||!Same(protectedBody,lastBody))
            {
                found=CraftPinDock.TryPlace(screen,station,occupied,body,protectedBody,out cached);
                lastScreen=screen;lastStation=station;lastDescription=body;
                lastOccupied.Clear();lastOccupied.AddRange(occupied);lastBody.Clear();lastBody.AddRange(protectedBody);measured=true;
            }
            placement=cached;return found;
        }
        internal void Place(RectTransform panel,CraftPinDock.Placement placement,float height)
        {
            if(panel==null)return;
            var b=placement.Bounds;
            panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(0,1);
            panel.anchoredPosition3D=new Vector3(b.X*scaleX,-b.Y*scaleY,0);
            panel.sizeDelta=new Vector2(b.Width,height);
            panel.localScale=new Vector3(scaleX,scaleY,1);
        }
    }
}
