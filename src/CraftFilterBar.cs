using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // Independent right-hand toolbar, aligned with the existing search and
    // sort rows. Only the vertical space of the native details is adjusted.
    internal sealed class CraftFilterBar : IDisposable
    {
        private readonly InventoryGui gui;
        private readonly RectTransform root;
        private readonly CraftSearchBar searchBar;
        private readonly NativeCraftSearch search;
        private readonly Action changed;
        private readonly Action<string> log;
        private readonly List<Action> undo=new List<Action>();
        private readonly CraftFilterIcons icons=new CraftFilterIcons();
        private readonly List<Control> groupControls=new List<Control>(),biomeControls=new List<Control>();
        private readonly List<Action<bool>> popupColors=new List<Action<bool>>();
        private RectTransform panel,groupRow,biomeRow,popup,popupAnchor;
        private TextMeshProUGUI groupLabel,biomeLabel;
        private RectTransform recipeName,recipeIcon,description;
        private string signature,language;
        private float width,barHeight,lastWidth=-1,lastHeight=-1;
        private CraftFilterGroup popupGroup;
        private const float Gap=3;
        private struct Control
        {
            internal Button Button;
            internal Image Icon;
            internal Func<bool> Active;
            internal bool Small;
        }
        private CraftFilterBar(InventoryGui gui,RectTransform root,CraftSearchBar searchBar,NativeCraftSearch search,Action changed,Action<string> log)
        {this.gui=gui;this.root=root;this.searchBar=searchBar;this.search=search;this.changed=changed;this.log=log;}
        private static Rect Bounds(RectTransform r,RectTransform host)
        {
            var corners=new Vector3[4];r.GetWorldCorners(corners);
            var first=host.InverseTransformPoint(corners[0]);var last=host.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(first.x,first.y,last.x,last.y);
        }
        private RectTransform Field(string name)=>EquipmentPreview.TransformOf(EquipmentPreview.Read(gui,name)) as RectTransform;
        private static bool Managed(RectTransform r)
        {
            var layout=r!=null && r.parent!=null?r.parent.GetComponent<LayoutGroup>():null;
            return layout!=null && layout.isActiveAndEnabled;
        }
        private void Save(RectTransform r)
        {
            var min=r.anchorMin;var max=r.anchorMax;var pivot=r.pivot;var size=r.sizeDelta;var pos=r.anchoredPosition3D;
            undo.Add(()=>{if(r!=null){r.anchorMin=min;r.anchorMax=max;r.pivot=pivot;r.sizeDelta=size;r.anchoredPosition3D=pos;}});
        }
        private bool Move(RectTransform r,float amount)
        {
            if(r==null || amount<=.1f)return true;
            if(Managed(r) || !r.IsChildOf(root))return false;
            Save(r);r.position-=root.TransformVector(Vector3.up*amount);return true;
        }
        private bool Trim(RectTransform r,float amount)
        {
            if(amount<=.1f)return true;
            if(r==null || Managed(r) || !r.IsChildOf(root))return false;
            var bounds=Bounds(r,root);
            if(bounds.height<amount+30 || r.rect.height<=0)return false;
            Save(r);
            var before=r.TransformPoint(new Vector3(0,r.rect.yMin,0));
            r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,r.rect.height*(bounds.height-amount)/bounds.height);
            r.position+=before-r.TransformPoint(new Vector3(0,r.rect.yMin,0));
            return true;
        }
        private RectTransform FindDescriptionScroll(RectTransform text)
        {
            for(var p=text;p!=null && p!=root;p=p.parent as RectTransform)
                if(p.GetComponent<ScrollRect>()!=null)return p;
            return text;
        }
        internal static CraftFilterBar TryCreate(InventoryGui gui,RectTransform root,CraftSearchBar searchBar,NativeCraftSearch search,Action changed,Action<string> log)
        {
            if(gui==null || root==null || searchBar?.Header==null)return null;
            var bar=new CraftFilterBar(gui,root,searchBar,search,changed,log);
            try
            {
                if(bar.Build())return bar;
                log("Recipe filters skipped: unsupported details geometry.");
            }
            catch(Exception e){log("Recipe filter toolbar unavailable: "+e.Message);}
            bar.Dispose();return null;
        }
        private bool Band(out Rect b)
        {
            b=default(Rect);
            if(searchBar.Header==null || recipeName==null || description==null)return false;
            var left=Bounds(searchBar.Header,root);
            var name=Bounds(recipeName,root);
            var detail=Bounds(description,root);
            float x=left.xMax+6;
            float right=Mathf.Min(root.rect.xMax-6,Mathf.Max(name.xMax,detail.xMax));
            if(recipeIcon!=null)right=Mathf.Max(right,Mathf.Min(root.rect.xMax-6,Bounds(recipeIcon,root).xMax));
            b=Rect.MinMaxRect(x,left.yMin,right,left.yMax);
            return b.width>=125 && b.height>=35 && b.height<=110 && detail.xMax>x+40;
        }
        private bool Build()
        {
            recipeName=Field("m_recipeName");
            recipeIcon=Field("m_recipeIcon");
            var desc=Field("m_recipeDecription")??Field("m_recipeDescription");
            if(recipeName==null || desc==null || !recipeName.IsChildOf(root) || !desc.IsChildOf(root))return false;
            description=FindDescriptionScroll(desc);
            if(description==root || recipeName.IsChildOf(description) || searchBar.Header.IsChildOf(description))return false;
            if(!Band(out var band))return false;
            if(recipeIcon==null)
            {
                // Older UI builds expose the recipe icon by hierarchy rather
                // than field. Limit the fallback to the upper details region.
                recipeIcon=root.GetComponentsInChildren<Image>(true).Select(i=>i.rectTransform)
                    .FirstOrDefault(r=>r!=null && r.name.Replace("_","").IndexOf("recipeicon",StringComparison.OrdinalIgnoreCase)>=0 &&
                       Bounds(r,root).xMax>band.xMin && Bounds(r,root).yMax>band.yMin);
            }
            if(recipeIcon==null)return false;
            var moves=new List<RectTransform>{recipeName};
            if(recipeIcon!=null && recipeIcon.IsChildOf(root))moves.Add(recipeIcon);
            foreach(string field in new[]{"m_variantButton","m_recipeQuality","m_recipeQualityText","m_recipeIconQuality"})
            {
                var r=Field(field);
                if(r!=null && r.IsChildOf(root) && r!=root && !r.IsChildOf(description))
                {
                    var rBounds=Bounds(r,root);
                    if(rBounds.xMax>band.xMin && rBounds.yMax>band.yMin && rBounds.yMin<band.yMax+20)moves.Add(r);
                }
            }
            moves=moves.Distinct().Where(r=>!moves.Any(other=>r!=other && r.IsChildOf(other))).ToList();
            if(moves.Any(r=>description.IsChildOf(r) || searchBar.Header.IsChildOf(r)))return false;
            float top=moves.Max(r=>Bounds(r,root).yMax);
            float amount=Mathf.Max(0,top-band.yMin+Gap);
            // Shift the recipe's identity, but preserve the bottom edge of
            // the description and all native resource/craft controls.
            if(amount>band.height+25)return false;
            if(!Trim(description,amount))return false;
            foreach(var r in moves)if(!Move(r,amount))return false;
            Canvas.ForceUpdateCanvases();
            var scroll=description.GetComponent<ScrollRect>();
            if(scroll!=null)
            {
                foreach(var child in new[]{scroll.viewport,scroll.verticalScrollbar!=null?scroll.verticalScrollbar.transform as RectTransform:null})
                {
                    if(child==null || child==description)continue;
                    float overlap=Bounds(child,root).yMax-Bounds(description,root).yMax;
                    if(overlap>.5f && (!child.IsChildOf(description) || !Trim(child,overlap)))return false;
                }
            }
            Canvas.ForceUpdateCanvases();
            if(moves.Any(r=>Bounds(r,root).yMax>band.yMin+1) || Bounds(description,root).yMax>band.yMin+1)return false;
            panel=Ui.Node(root,"ValheimInventory.RecipeFilters");
            panel.SetAsLastSibling();
            groupRow=Ui.Node(panel,"Recipe type filters");
            biomeRow=Ui.Node(panel,"Recipe biome filters");
            groupLabel=ModCore.UI.Text(groupRow,"",TextRole.Caption,Tone.Muted,TextAlignmentOptions.MidlineLeft,true);
            biomeLabel=ModCore.UI.Text(biomeRow,"",TextRole.Caption,Tone.Muted,TextAlignmentOptions.MidlineLeft,true);
            groupLabel.raycastTarget=biomeLabel.raycastTarget=false;
            PlaceBand(band);
            return true;
        }
        private void PlaceBand(Rect b)
        {
            width=b.width;barHeight=b.height;
            Ui.Place(panel,new Vector2(0,1),new Vector2(0,1),b.xMin-root.rect.xMin,b.yMax-root.rect.yMax,width,barHeight);
            float first=(barHeight-Gap)*26/48;
            Ui.Place(groupRow,new Vector2(0,1),new Vector2(0,1),0,0,width,first);
            Ui.Place(biomeRow,new Vector2(0,1),new Vector2(0,1),0,-first-Gap,width,barHeight-first-Gap);
        }
        private IEnumerable<string> Subs(CraftFilterGroup group)=>search.Options.Subs(group).Concat(search.Filters.SelectedSubs(group)).Distinct().OrderBy(s=>s,StringComparer.Ordinal);
        private void MakeControls()
        {
            ClosePopup();
            searchBar.ClearFilterHover();
            foreach(var c in groupControls.Concat(biomeControls))if(c.Button!=null)EquipmentPreview.DestroyNode(c.Button.transform as RectTransform);
            groupControls.Clear();biomeControls.Clear();
            foreach(var group in search.Options.Groups.Concat(search.Filters.SelectedGroups).Distinct().OrderBy(g=>g))
            {
                var g=group;
                groupControls.Add(Make(groupRow,CraftFilterLabels.Icon(g),()=>CraftFilterLabels.Group(g),()=>search.Filters.HasGroup(g),()=>
                    {ClosePopup();search.Filters.ToggleGroup(g);changed();}));
                if(Subs(g).Count()>1)
                {
                    Control arrow=default(Control);
                    arrow=Make(groupRow,21,()=>ModCore.Translate("Subcategories: ","Подкатегории: ","Unterkategorien: ")+CraftFilterLabels.Group(g),
                        ()=>search.Filters.HasGroup(g) && !search.Filters.WholeGroup(g),
                        ()=>OpenPopup(g,(RectTransform)arrow.Button.transform),true);
                    groupControls.Add(arrow);
                }
            }
            foreach(var biome in search.Options.Biomes.Concat(search.Filters.SelectedBiomes).Distinct().OrderBy(b=>b==CraftFilterBiome.Unknown?100:(int)b))
            {
                var b=biome;
                biomeControls.Add(Make(biomeRow,CraftFilterLabels.Icon(b),()=>CraftFilterLabels.Biome(b),()=>search.Filters.HasBiome(b),()=>
                    {ClosePopup();search.Filters.ToggleBiome(b);changed();}));
            }
            lastWidth=-1;
        }
        private Control Make(RectTransform parent,int icon,Func<string> help,Func<bool> active,Action click,bool small=false)
        {
            var button=ModCore.UI.Button(parent,"",()=>
            {
                if(InventorySorter.CanEditInventory(Player.m_localPlayer))click();
            });
            var rect=(RectTransform)button.transform;
            var navigation=button.navigation;navigation.mode=UnityEngine.UI.Navigation.Mode.None;button.navigation=navigation;
            var glyph=Ui.Node(rect,"Lucide").gameObject.AddComponent<Image>();glyph.raycastTarget=false;glyph.preserveAspect=true;glyph.sprite=icons.Get(icon);
            var hover=button.gameObject.AddComponent<SortButtonHover>();
            hover.Changed=on=>{if(popup==null || !on)searchBar.FilterHover(rect,help,on);};
            return new Control{Button=button,Icon=glyph,Active=active,Small=small};
        }
        private void PlaceRow(RectTransform row,TextMeshProUGUI label,List<Control> controls)
        {
            int main=controls.Count(c=>!c.Small),small=controls.Count-main;
            float height=row.rect.height;
            float labelWidth=width>=main*23+small*12+Mathf.Max(0,controls.Count-1)*Gap+42?36:0;
            label.gameObject.SetActive(controls.Count>0 && labelWidth>0);
            if(labelWidth>0)Ui.Place(label.rectTransform,new Vector2(0,1),new Vector2(0,1),0,0,labelWidth,height);
            float available=width-labelWidth-Mathf.Max(0,controls.Count-1)*Gap;
            float size=Mathf.Min(height,available/Mathf.Max(1,main+small*.55f));
            float x=labelWidth;
            foreach(var c in controls)
            {
                var rect=(RectTransform)c.Button.transform;
                float w=c.Small?size*.55f:size;
                Ui.Place(rect,new Vector2(0,1),new Vector2(0,1),x,0,w,height);
                float glyph=Mathf.Max(5,Mathf.Min(c.Small?9:15,w-3,height-4));
                Ui.Place(c.Icon.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),0,0,glyph,glyph);
                x+=w+Gap;
            }
        }
        private static void Tint(Button button,Image icon,bool active,bool enabled)
        {
            button.interactable=enabled;
            var c=button.colors;
            c.normalColor=active?Color.Lerp(Color.white,ModCore.UI.C(Tone.Accent),.55f):Color.white;
            c.selectedColor=c.normalColor;
            button.colors=c;
            if(icon!=null)icon.color=ModCore.UI.C(active?Tone.Accent:enabled?Tone.Ink:Tone.Muted);
        }
        private void OpenPopup(CraftFilterGroup group,RectTransform anchor)
        {
            if(popup!=null && popupGroup==group){ClosePopup();return;}
            ClosePopup();searchBar.ClearFilterHover();
            var subs=Subs(group).ToArray();
            if(subs.Length<2)return;
            popupGroup=group;popupAnchor=anchor;
            popup=InventoryCellSkin.OpaqueWindow(root,"ValheimInventory.RecipeSubcategories");
            popup.SetAsLastSibling();
            popup.GetComponent<Image>().raycastTarget=true;
            var parentCanvas=root.GetComponentInParent<Canvas>();
            if(parentCanvas!=null)
            {
                var baseCanvas=parentCanvas.rootCanvas;
                var layer=popup.gameObject.AddComponent<Canvas>();
                layer.overrideSorting=true;layer.sortingLayerID=baseCanvas.sortingLayerID;
                int order=baseCanvas.sortingOrder;
                foreach(var canvas in root.GetComponentsInChildren<Canvas>(true))
                    if(canvas!=layer && canvas.isActiveAndEnabled && canvas.sortingLayerID==layer.sortingLayerID)
                        order=Mathf.Max(order,canvas.sortingOrder);
                layer.sortingOrder=Mathf.Min(32767,order+1);
                popup.gameObject.AddComponent<GraphicRaycaster>();
            }
            const float pad=7,row=23,head=25;
            int columns=subs.Length>9?2:1,rows=(subs.Length+columns-1)/columns;
            float w=Mathf.Min(root.rect.width-12,columns*147+2*pad);
            float h=head+(rows+1)*row+2*pad;
            if(h>root.rect.height-12){ClosePopup();return;}
            var a=Bounds(anchor,root);
            float x=Mathf.Clamp(a.xMin,root.rect.xMin+6,root.rect.xMax-w-6);
            float y=a.yMin-3;
            if(y-h<root.rect.yMin+6)y=a.yMax+h+3;
            y=Mathf.Clamp(y,root.rect.yMin+h+6,root.rect.yMax-6);
            Ui.Place(popup,new Vector2(0,1),new Vector2(0,1),x-root.rect.xMin,y-root.rect.yMax,w,h);
            var title=ModCore.UI.Text(popup,CraftFilterLabels.Group(group),TextRole.Caption,Tone.Ink,TextAlignmentOptions.MidlineLeft,true);
            Ui.Place(title.rectTransform,new Vector2(0,1),new Vector2(0,1),pad,-pad,w-2*pad,head);
            title.raycastTarget=false;
            float cw=(w-2*pad-(columns-1)*Gap)/columns;
            for(int i=0;i<subs.Length;i++)
            {
                string sub=subs[i];int col=i/rows,r=i%rows;
                PopupButton(CraftFilterLabels.Sub(sub),pad+col*(cw+Gap),pad+head+r*row,cw,row-Gap,()=>search.Filters.HasSub(group,sub),
                    ()=>{search.Filters.ToggleSub(group,sub,Subs(group));changed();});
            }
            float half=(w-2*pad-Gap)/2;
            PopupButton(ModCore.Translate("All","Все","Alle"),pad,pad+head+rows*row,half,row-Gap,()=>search.Filters.WholeGroup(group),
                ()=>{search.Filters.SetGroup(group,true);changed();});
            PopupButton(ModCore.Translate("Reset","Сброс","Reset"),pad+half+Gap,pad+head+rows*row,half,row-Gap,()=>false,
                ()=>{search.Filters.SetGroup(group,false);changed();});
        }
        private void PopupButton(string text,float x,float y,float w,float h,Func<bool> active,Action click)
        {
            var button=ModCore.UI.Button(popup,"",()=>{if(InventorySorter.CanEditInventory(Player.m_localPlayer))click();});
            var label=ModCore.UI.Text(button.transform,text,TextRole.Caption,Tone.Ink,TextAlignmentOptions.MidlineLeft,false);
            var rect=(RectTransform)button.transform;
            Ui.Place(rect,new Vector2(0,1),new Vector2(0,1),x,-y,w,h);
            Ui.Stretch(label.rectTransform,4,0,4,0);label.raycastTarget=false;
            label.enableAutoSizing=true;label.fontSizeMin=9;label.fontSizeMax=13;
            label.enableWordWrapping=false;label.overflowMode=TextOverflowModes.Ellipsis;
            var nav=button.navigation;nav.mode=UnityEngine.UI.Navigation.Mode.None;button.navigation=nav;
            popupColors.Add(enabled=>{bool selected=active();Tint(button,null,selected,enabled);label.color=ModCore.UI.C(selected?Tone.Accent:Tone.Ink);});
        }
        internal void ClosePopup()
        {
            if(popup!=null)EquipmentPreview.DestroyNode(popup);
            popup=null;popupAnchor=null;popupColors.Clear();
        }
        internal bool Update(bool enabled)
        {
            if(panel==null || !Band(out var b))return false;
            if(Bounds(recipeName,root).yMax>b.yMin+2 || Bounds(description,root).yMax>b.yMin+2 ||
                (recipeIcon!=null && Bounds(recipeIcon,root).yMax>b.yMin+2))return false;
            PlaceBand(b);
            string next=search.Options.Signature()+"|"+string.Join(",",search.Filters.SelectedGroups.OrderBy(g=>g))+"|"+
                string.Join(",",search.Filters.SelectedBiomes.OrderBy(biome=>biome));
            // Selected facets absent from the current native tab remain
            // visible so they can be cleared; don't rebuild on ordinary clicks.
            string available=search.Options.Signature()+"|"+string.Join(",",search.Filters.SelectedGroups.Except(search.Options.Groups).OrderBy(g=>g))+"|"+
                string.Join(",",search.Filters.SelectedBiomes.Except(search.Options.Biomes).OrderBy(biome=>biome));
            if(signature!=available || language!=ModCore.CurrentLanguage)
            {
                signature=available;language=ModCore.CurrentLanguage;
                groupLabel.text=ModCore.Translate("Type","Тип","Typ");
                biomeLabel.text=ModCore.Translate("Biome","Биом","Biom");
                MakeControls();
            }
            if(Mathf.Abs(lastWidth-width)>.1f || Mathf.Abs(lastHeight-barHeight)>.1f)
            {
                lastWidth=width;lastHeight=barHeight;
                PlaceRow(groupRow,groupLabel,groupControls);PlaceRow(biomeRow,biomeLabel,biomeControls);
            }
            foreach(var c in groupControls.Concat(biomeControls))Tint(c.Button,c.Icon,c.Active(),enabled);
            if(!enabled)ClosePopup();
            if(popup!=null)
            {
                var canvas=popup.GetComponentInParent<Canvas>()?.rootCanvas;
                var camera=canvas!=null && canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
                // The native button listeners still work on input-system
                // builds; outside click dismissal is optional on those builds.
                bool outside=false;
                try
                {
                    outside=Input.GetMouseButtonDown(0) && !RectTransformUtility.RectangleContainsScreenPoint(popup,Input.mousePosition,camera) &&
                        (popupAnchor==null || !RectTransformUtility.RectangleContainsScreenPoint(popupAnchor,Input.mousePosition,camera));
                }
                catch(InvalidOperationException){}
                if(outside)ClosePopup();else foreach(var color in popupColors)color(enabled);
            }
            return true;
        }
        public void Dispose()
        {
            ClosePopup();searchBar.ClearFilterHover();
            if(panel!=null)EquipmentPreview.DestroyNode(panel);
            for(int i=undo.Count-1;i>=0;i--)undo[i]();
            undo.Clear();icons.Dispose();
        }
    }
}
