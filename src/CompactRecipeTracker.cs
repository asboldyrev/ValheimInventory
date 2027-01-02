using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // Passive HUD, independently scaled via Core. The explicit pin editor
    // remains the only place to change quantities, sets or inspect all rows.
    internal sealed class CompactRecipeTracker : IDisposable
    {
        private readonly CraftPinPreferences preferences;
        private readonly Action<string> log;
        private readonly RecipeTrackerGeometry geometry=new RecipeTrackerGeometry();
        private readonly List<CraftPinDock.Area> previousBlockers=new List<CraftPinDock.Area>();
        private readonly List<Row> rows=new List<Row>();
        private UiCanvas canvas;
        private RectTransform panel;
        private TMP_Text title,amountHeader,overflow,omitted;
        private NativeCraftMaterials snapshot;
        private List<NativeCraftMaterials.Material> ordered=new List<NativeCraftMaterials.Material>();
        private RecipeTrackerLayout.Placement placement;
        private CraftPinDock.Area previousScreen,previousAnchor;
        private RecipeTrackerLayout.Context previousContext;
        private bool failed,visible,geometryValid,placed,priorInventory,priorBuild;
        private int revision=-1,previousTotal=-1,previousOmitted=-1;
        private float nextMaterials,nextGeometry,scannedWidth,scannedHeight;
        private int scannedTotal=-1,scannedOmitted=-1;
        private string language;
        private sealed class Row {internal RectTransform Root;internal Image Icon;internal TMP_Text Name,Count;}

        internal CompactRecipeTracker(CraftPinPreferences preferences,Action<string> log)
        {this.preferences=preferences;this.log=log;}
        private static string T(string en,string ru,string de)=>ModCore.Translate(en,ru,de);
        private static TMP_Text Text(Transform parent,TextAlignmentOptions alignment,float max,float min=0)
        {
            var t=ModCore.UI.Text(parent,"",TextRole.Caption,Tone.Ink,alignment,true);
            t.raycastTarget=false;t.enableWordWrapping=false;t.overflowMode=TextOverflowModes.Ellipsis;
            t.fontSize=max;
            if(min>0){t.enableAutoSizing=true;t.fontSizeMax=max;t.fontSizeMin=min;}
            else t.enableAutoSizing=false;
            return t;
        }
        private static void Put(RectTransform r,float x,float y,float w,float h)
            =>Ui.Place(r,new Vector2(0,1),new Vector2(0,1),x,-y,w,h);
        private void Ensure()
        {
            if(canvas!=null)return;
            canvas=new UiCanvas("ValheimInventory recipe tracker",UiLayers.Hud+1,false);
            panel=InventoryCellSkin.OpaqueWindow(canvas.Root,"Pinned recipe materials");
            title=Text(panel,TextAlignmentOptions.MidlineLeft,15);
            amountHeader=Text(panel,TextAlignmentOptions.MidlineRight,12,9);
            amountHeader.color=ModCore.UI.C(Tone.Muted);
            overflow=Text(panel,TextAlignmentOptions.MidlineLeft,12,9);
            omitted=Text(panel,TextAlignmentOptions.MidlineLeft,12,9);
            omitted.color=new Color32(238,175,104,255);
            for(int i=0;i<RecipeTrackerLayout.MaxRows;i++)
            {
                var node=Ui.Node(panel,"Tracked ingredient "+i);
                var art=Ui.Node(node,"Native ingredient").gameObject.AddComponent<Image>();
                art.preserveAspect=true;art.raycastTarget=false;
                rows.Add(new Row{Root=node,Icon=art,Name=Text(node,TextAlignmentOptions.MidlineLeft,14,10),
                    Count=Text(node,TextAlignmentOptions.MidlineRight,14,9)});
            }
            foreach(var graphic in panel.GetComponentsInChildren<Graphic>(true))graphic.raycastTarget=false;
        }
        private static bool HudVisible(Player player)
        {
            var hud=Hud.instance;
            if(player==null||player.IsDead()||player.IsTeleporting()||player.InCutscene()||
                hud==null||!hud.isActiveAndEnabled||ModCore.SettingsOpen||Menu.IsVisible()||
                Minimap.IsOpen()||StoreGui.IsVisible()||global::Console.IsVisible()||TextInput.IsVisible()||
                Hud.InRadial()||!Application.isFocused)return false;
            var root=EquipmentPreview.TransformOf(EquipmentPreview.Read(hud,"m_rootObject"));
            if(root!=null&&!root.gameObject.activeInHierarchy)return false;
            var loading=EquipmentPreview.TransformOf(EquipmentPreview.Read(hud,"m_loadingScreen"));
            return loading==null||!loading.gameObject.activeInHierarchy;
        }
        private void Refresh(Player player)
        {
            snapshot=NativeCraftMaterials.Calculate(preferences.Pins,player.GetInventory());
            // Bring outstanding resources into view, retaining name order
            // within missing/complete groups. As one is collected, the next
            // missing material appears even in a short tracker.
            ordered=snapshot.Items.OrderBy(m=>m.Available>=m.Required?1:0).ToList();
            revision=preferences.Revision;language=ModCore.CurrentLanguage;
            nextMaterials=Time.realtimeSinceStartup+.35f;
        }
        private bool SameGeometry(CraftPinDock.Area screen,IReadOnlyList<CraftPinDock.Area> blockers,
            CraftPinDock.Area anchor,RecipeTrackerLayout.Context context,int total,int missing)
        {
            if(!geometryValid||!previousScreen.Nearly(screen)||!previousAnchor.Nearly(anchor)||
                previousContext!=context||total!=previousTotal||missing!=previousOmitted||previousBlockers.Count!=blockers.Count)return false;
            for(int i=0;i<blockers.Count;i++)if(!previousBlockers[i].Nearly(blockers[i]))return false;
            return true;
        }
        private bool Place(float scale,bool inventoryVisible,int total,int omittedCount)
        {
            if(!geometry.Measure(scale,inventoryVisible,out var bounds,out var blockers,out var anchor,out var context))
            {geometryValid=false;placed=false;return false;}
            if(!SameGeometry(bounds,blockers,anchor,context,total,omittedCount))
            {
                placed=RecipeTrackerLayout.TryPlace(bounds,blockers,anchor,context,total,omittedCount,out placement);
                previousScreen=bounds;previousAnchor=anchor;previousContext=context;previousTotal=total;previousOmitted=omittedCount;
                previousBlockers.Clear();previousBlockers.AddRange(blockers);geometryValid=true;
            }
            return placed;
        }
        private void Render()
        {
            float w=placement.Bounds.Width,p=RecipeTrackerLayout.Pad,inner=w-2*p;
            Put(panel,placement.Bounds.X,placement.Bounds.Y,w,placement.Bounds.Height);
            float countWidth=inner*.40f;
            title.text=T("Materials","Ресурсы","Material");
            amountHeader.text=T("Have / Need","В инв. / Нужно","Vorrat / Bedarf");
            Put(title.rectTransform,p,p,inner-countWidth-3,RecipeTrackerLayout.Header);
            Put(amountHeader.rectTransform,p+inner-countWidth,p,countWidth,RecipeTrackerLayout.Header);
            int shown=Math.Min(placement.Rows,ordered.Count);
            float y=p+RecipeTrackerLayout.Header;
            for(int i=0;i<rows.Count;i++)
            {
                var row=rows[i];bool empty=i==0&&ordered.Count==0;
                bool active=i<shown||empty;
                row.Root.gameObject.SetActive(active);
                if(!active)continue;
                Put(row.Root,p,y+i*RecipeTrackerLayout.Row,inner,RecipeTrackerLayout.Row);
                if(empty)
                {
                    row.Icon.enabled=false;row.Count.text="";
                    row.Name.text=snapshot.Omitted.Count>0?T("No fixed materials","Нет точного списка","Keine festen Materialien"):
                        T("No materials needed","Нет необходимых ресурсов","Kein Materialbedarf");
                    Put(row.Name.rectTransform,0,0,inner,RecipeTrackerLayout.Row);continue;
                }
                var item=ordered[i];row.Icon.sprite=item.Icon;row.Icon.enabled=item.Icon!=null;
                Put(row.Icon.rectTransform,0,2,21,21);
                float left=row.Icon.enabled?25:0;
                row.Name.text=item.Name;row.Count.text=item.Available.ToString(CultureInfo.InvariantCulture)+" / "+item.Required.ToString(CultureInfo.InvariantCulture);
                row.Count.color=item.Available>=item.Required?new Color32(174,217,154,255):new Color32(238,155,105,255);
                Put(row.Name.rectTransform,left,0,inner-countWidth-left-4,RecipeTrackerLayout.Row);
                Put(row.Count.rectTransform,inner-countWidth,0,countWidth,RecipeTrackerLayout.Row);
            }
            y+=Math.Max(1,shown)*RecipeTrackerLayout.Row;
            int extra=ordered.Count-shown;
            overflow.gameObject.SetActive(extra>0);
            if(extra>0)
            {
                overflow.text=T("More materials: ","Ещё ресурсов: ","Weitere Materialien: ")+extra;
                Put(overflow.rectTransform,p,y,inner,RecipeTrackerLayout.Note);y+=RecipeTrackerLayout.Note;
            }
            omitted.gameObject.SetActive(snapshot.Omitted.Count>0);
            if(snapshot.Omitted.Count>0)
            {
                omitted.text=T("Recipes not counted: ","Не учтено рецептов: ","Nicht berechnete Rezepte: ")+snapshot.Omitted.Count;
                Put(omitted.rectTransform,p,y,inner,RecipeTrackerLayout.Note);
            }
        }
        internal void Tick(bool allowed,bool editorOpen,bool inventoryVisible)
        {
            if(failed)return;
            try
            {
                var player=Player.m_localPlayer;
                if(!allowed||editorOpen||preferences.Pins.Items.Count==0||!HudVisible(player)){Hide();return;}
                Ensure();float scale=canvas.Scale(ModCore.InterfaceScale);
                bool update=revision!=preferences.Revision||language!=ModCore.CurrentLanguage||snapshot==null||
                    Time.realtimeSinceStartup>=nextMaterials;
                if(update)Refresh(player);
                int total=Math.Max(1,ordered.Count),omittedCount=snapshot.Omitted.Count;
                bool build=Hud.IsPieceSelectionVisible();
                float screenWidth=Screen.width/scale,screenHeight=Screen.height/scale;
                bool layout=priorInventory!=inventoryVisible||priorBuild!=build||
                    Time.realtimeSinceStartup>=nextGeometry||scannedTotal!=total||scannedOmitted!=omittedCount||
                    Math.Abs(scannedWidth-screenWidth)>.25f||Math.Abs(scannedHeight-screenHeight)>.25f;
                if(layout)
                {
                    priorInventory=inventoryVisible;priorBuild=build;nextGeometry=Time.realtimeSinceStartup+.13f;
                    scannedTotal=total;scannedOmitted=omittedCount;scannedWidth=screenWidth;scannedHeight=screenHeight;
                    if(!Place(scale,inventoryVisible,total,omittedCount)){canvas.Visible(false);visible=false;return;}
                }
                if(!placed){canvas.Visible(false);visible=false;return;}
                if(update||layout||!visible)Render();
                canvas.Visible(true);visible=true;
            }
            catch(Exception e){failed=true;Hide();log("Compact recipe tracker disabled: "+e);}
        }
        internal void Hide()
        {
            if(visible)canvas?.Visible(false);
            visible=false;geometryValid=false;placed=false;nextMaterials=0;nextGeometry=0;
        }
        public void Dispose(){canvas?.Dispose();canvas=null;rows.Clear();snapshot=null;ordered.Clear();}
    }
}
