using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // One fixed header above the native recipe scroll column. Future sorting
    // and filter controls belong here, not in the recipe rows or details.
    internal sealed class CraftSearchBar : IDisposable
    {
        private readonly List<Action> undo=new List<Action>();
        private readonly SortIcons icons=new SortIcons();
        private readonly ScrollRect scroll;
        private readonly CraftSearchInputGuard inputGuard;
        private RectTransform outer,host,header;
        private TMP_InputField input;
        private Button clear;
        private TextMeshProUGUI hint,empty,sortHint;
        private RectTransform sortTip,tipHost,popupHost;
        private Canvas popupCanvas;
        private float nextLayerCheck;
        private CanvasGroup tipGroup;
        private string measuredHelp;
        private float measuredMaxWidth,measuredWidth,measuredHeight;
        private const float TipHorizontalPadding=7,TipVerticalPadding=5,TipGap=3,TipMeasureLimit=32767,TipWidthSafety=3;
        private readonly Action<CraftRecipeSort> toggle;
        private readonly Action toggleMode,toggleFavorites,togglePins;
        private Button modeButton,favoritesButton,pinsButton;
        private Image pinsGlyph;
        private int pinCount;
        private bool pinsOpen,pinSpaceUnavailable;
        private Image favoritesGlyph;
        private bool favoritesOnly;
        private TextMeshProUGUI modeLabel;
        private bool localMode;
        private readonly Button[] sortButtons=new Button[4];
        private readonly Image[] sortGlyphs=new Image[4];
        private static readonly CraftRecipeSort[] SortFlags={CraftRecipeSort.Name,CraftRecipeSort.Type,CraftRecipeSort.Level,CraftRecipeSort.CraftableFirst};
        private static readonly int[] SortGlyphIndices={0,2,SortIcons.LevelIndex,SortIcons.AvailableIndex};
        private const float BarHeight=26,Gap=3,SortHeight=22,HeaderHeight=BarHeight+Gap+SortHeight;
        private int hovered=-1;
        private RectTransform externalHover;
        private Func<string> externalHelp;
        private CraftRecipeSort displayedSort=(CraftRecipeSort)(-1);
        private bool displayedEnabled;
        private string language;
        internal RectTransform Header=>header;
        internal RectTransform OverlayHost=>tipHost;
        internal void SetPinSpaceUnavailable(bool unavailable){pinSpaceUnavailable=unavailable;}
        internal RectTransform PopupHost=>popupHost;
        internal void RaiseOverlay()
        {
            if(tipHost==null||popupCanvas==null)return;
            var baseCanvas=tipHost.GetComponent<Canvas>();
            popupCanvas.sortingLayerID=baseCanvas.sortingLayerID;
            int order=baseCanvas.sortingOrder;
            foreach(var canvas in tipHost.GetComponentsInChildren<Canvas>(false))
                if(canvas!=popupCanvas&&!canvas.transform.IsChildOf(popupHost)&&canvas.isActiveAndEnabled&&
                    canvas.sortingLayerID==popupCanvas.sortingLayerID)
                    order=Mathf.Max(order,canvas.sortingOrder);
            int next=Mathf.Min(32767,order+1);
            if(popupCanvas.sortingOrder!=next)popupCanvas.sortingOrder=next;
            if(popupHost.GetSiblingIndex()!=tipHost.childCount-1)popupHost.SetAsLastSibling();
            nextLayerCheck=Time.realtimeSinceStartup+.25f;
        }
        internal string Text=>input!=null?input.text:"";
        internal bool Focused=>input!=null && input.isFocused;
        private CraftSearchBar(ScrollRect scroll,CraftSearchInputGuard inputGuard,Action<CraftRecipeSort> toggle,Action toggleMode,Action toggleFavorites,Action togglePins){this.scroll=scroll;this.inputGuard=inputGuard;this.toggle=toggle;this.toggleMode=toggleMode;this.toggleFavorites=toggleFavorites;this.togglePins=togglePins;}
        private static Rect Bounds(RectTransform r,RectTransform host)
        {
            var corners=new Vector3[4];r.GetWorldCorners(corners);
            var first=host.InverseTransformPoint(corners[0]);
            var last=host.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(first.x,first.y,last.x,last.y);
        }
        private static bool Managed(RectTransform r)
        {
            var group=r.parent!=null?r.parent.GetComponent<LayoutGroup>():null;
            return group!=null && group.isActiveAndEnabled;
        }
        private bool Trim(RectTransform r,float amount)
        {
            if(amount<=.25f)return true;
            if(r==null || Managed(r))return false;
            var bounds=Bounds(r,host);
            if(bounds.height<=amount+50 || r.rect.height<=0)return false;
            var min=r.anchorMin;var max=r.anchorMax;var pivot=r.pivot;
            var size=r.sizeDelta;var pos=r.anchoredPosition3D;
            undo.Add(()=>{if(r!=null){r.anchorMin=min;r.anchorMax=max;r.pivot=pivot;r.sizeDelta=size;r.anchoredPosition3D=pos;}});
            // Resize in its own units, preserving the original bottom edge.
            var before=r.TransformPoint(new Vector3(0,r.rect.yMin,0));
            r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,r.rect.height*(bounds.height-amount)/bounds.height);
            r.position+=before-r.TransformPoint(new Vector3(0,r.rect.yMin,0));
            return true;
        }
        internal static CraftSearchBar TryCreate(ScrollRect scroll,CraftSearchInputGuard inputGuard,Action<CraftRecipeSort> toggle,Action toggleMode,Action toggleFavorites,Action togglePins,Action<string> log)
        {
            if(scroll==null || scroll.content==null || inputGuard==null || !inputGuard.Available)return null;
            var bar=new CraftSearchBar(scroll,inputGuard,toggle,toggleMode,toggleFavorites,togglePins);
            try
            {
                if(bar.Build()){inputGuard.Bind(bar.input);return bar;}
                log("Recipe search header skipped: unsupported scroll geometry.");
            }
            catch(Exception e){log("Recipe search header unavailable: "+e.Message);}
            bar.Dispose();return null;
        }
        private bool Build()
        {
            outer=scroll.transform as RectTransform;
            host=outer!=null?outer.parent as RectTransform:null;
            if(host==null || Managed(outer))return false;
            var original=Bounds(outer,host);
            if(original.width<130 || original.height<HeaderHeight+Gap+60)return false;
            if(!Trim(outer,HeaderHeight+Gap))return false;
            Canvas.ForceUpdateCanvases();
            var view=scroll.viewport??outer;
            var newBounds=Bounds(outer,host);
            // Handle a fixed-size nested viewport or scrollbar, but never
            // modify a separate/unrelated native panel.
            foreach(var child in new[]{view,scroll.verticalScrollbar!=null?scroll.verticalScrollbar.transform as RectTransform:null})
            {
                if(child==null || child==outer)continue;
                float overlap=Bounds(child,host).yMax-newBounds.yMax;
                if(overlap>.5f && (!child.IsChildOf(outer) && child.parent!=host || !Trim(child,overlap)))return false;
            }
            Canvas.ForceUpdateCanvases();
            if(Bounds(view,host).yMax>Bounds(outer,host).yMax+.8f)return false;
            header=Ui.Node(host,"ValheimInventory.RecipeTools");
            header.SetAsLastSibling();
            // The row spans the whole scroll column including the scrollbar
            // gutter. Leave the right-hand recipe information untouched.
            input=ModCore.UI.TextInput(header,"",null,"",80,BarHeight);
            input.restoreOriginalTextOnEscape=false;
            var inputRect=(RectTransform)input.transform;
            inputRect.anchorMin=new Vector2(0,1);inputRect.anchorMax=new Vector2(1,1);
            inputRect.pivot=new Vector2(.5f,1);inputRect.offsetMin=new Vector2(0,-BarHeight);inputRect.offsetMax=new Vector2(-29,0);
            var viewport=input.textViewport;
            Ui.Stretch(viewport,25,3,25,3);
            input.textComponent.fontSize=14;
            hint=input.placeholder as TextMeshProUGUI;
            if(hint!=null)hint.fontSize=14;
            var searchGlyph=Glyph(inputRect,SortIcons.SearchIndex);
            Ui.Place(searchGlyph.rectTransform,new Vector2(0,.5f),new Vector2(0,.5f),5,0,15,15);
            searchGlyph.color=ModCore.UI.C(Tone.Muted);
            clear=ModCore.UI.Button(inputRect,"",()=>{input.text="";input.Select();input.ActivateInputField();});
            clear.gameObject.name="Clear recipe search";
            var clearRect=(RectTransform)clear.transform;
            Ui.Place(clearRect,new Vector2(1,.5f),new Vector2(1,.5f),-2,0,21,21);
            var clearGlyph=Glyph(clearRect,SortIcons.ClearIndex);
            Ui.Place(clearGlyph.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),0,0,13,13);
            clearGlyph.color=ModCore.UI.C(Tone.Ink);
            // Exclude the clear action from native gamepad traversal while
            // retaining normal mouse and text input interaction.
            var nav=clear.navigation;nav.mode=UnityEngine.UI.Navigation.Mode.None;clear.navigation=nav;
            pinsButton=ModCore.UI.Button(header,"",()=>togglePins());
            pinsButton.gameObject.name="Active recipe pins";
            var pinsRect=(RectTransform)pinsButton.transform;
            Ui.Place(pinsRect,new Vector2(1,1),new Vector2(1,1),0,0,26,26);
            pinsGlyph=Glyph(pinsRect,SortIcons.PinListIndex);
            Ui.Place(pinsGlyph.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),0,0,16,16);
            var pinsNav=pinsButton.navigation;pinsNav.mode=UnityEngine.UI.Navigation.Mode.None;pinsButton.navigation=pinsNav;
            pinsButton.gameObject.AddComponent<SortButtonHover>().Changed=on=>FilterHover(pinsRect,PinsHelp,on);
            BuildSortTools();
            empty=ModCore.UI.Text(view,"",TextRole.Caption,Tone.Muted,TextAlignmentOptions.Center,true);
            var label=empty.rectTransform;
            label.anchorMin=new Vector2(0,1);label.anchorMax=new Vector2(1,1);label.pivot=new Vector2(.5f,1);
            label.offsetMin=new Vector2(4,-58);label.offsetMax=new Vector2(-4,-6);
            empty.gameObject.SetActive(false);
            Update(true,false,CraftRecipeSort.None);
            return true;
        }
        private void BuildSortTools()
        {
            for(int i=0;i<SortFlags.Length;i++)
            {
                int index=i;
                var button=ModCore.UI.Button(header,"",()=>toggle(SortFlags[index]));
                button.gameObject.name="Recipe sort "+SortFlags[index];
                var rect=(RectTransform)button.transform;
                Ui.Place(rect,new Vector2(0,1),new Vector2(0,1),i*(SortHeight+Gap)+(i==3?2:0),-(BarHeight+Gap),SortHeight,SortHeight);
                var nav=button.navigation;nav.mode=UnityEngine.UI.Navigation.Mode.None;button.navigation=nav;
                var glyph=Glyph(rect,SortGlyphIndices[i]);
                Ui.Place(glyph.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),0,0,15,15);
                var hover=button.gameObject.AddComponent<SortButtonHover>();
                hover.Changed=on=>{if(on)hovered=index;else if(hovered==index)hovered=-1;};
                sortButtons[i]=button;sortGlyphs[i]=glyph;
            }
            modeButton=ModCore.UI.Button(header,"",()=>toggleMode());
            var modeRect=(RectTransform)modeButton.transform;
            Ui.Place(modeRect,new Vector2(0,1),new Vector2(0,1),104,-(BarHeight+Gap),26,SortHeight);
            var modeNav=modeButton.navigation;modeNav.mode=UnityEngine.UI.Navigation.Mode.None;modeButton.navigation=modeNav;
            modeLabel=ModCore.UI.Text(modeRect,"G",TextRole.Caption,Tone.Ink,TextAlignmentOptions.Center,true);
            modeLabel.raycastTarget=false;Ui.Stretch(modeLabel.rectTransform,0,0,0,0);
            var modeHover=modeButton.gameObject.AddComponent<SortButtonHover>();
            modeHover.Changed=on=>{if(on)hovered=4;else if(hovered==4)hovered=-1;};
            favoritesButton=ModCore.UI.Button(header,"",()=>toggleFavorites());
            favoritesButton.gameObject.name="Recipe favorites filter";
            favoritesGlyph=Glyph(favoritesButton.transform,SortIcons.StarIndex);
            var favoritesNav=favoritesButton.navigation;
            favoritesNav.mode=UnityEngine.UI.Navigation.Mode.None;favoritesButton.navigation=favoritesNav;
            var favoritesHover=favoritesButton.gameObject.AddComponent<SortButtonHover>();
            favoritesHover.Changed=on=>FilterHover((RectTransform)favoritesButton.transform,FavoritesHelp,on);
            // A child of the header can be clipped or drawn under the native
            // recipe details. Put this non-interactive overlay at canvas level.
            var nativeCanvas=header.GetComponentInParent<Canvas>();
            var rootCanvas=nativeCanvas!=null?nativeCanvas.rootCanvas:null;
            tipHost=rootCanvas!=null?rootCanvas.transform as RectTransform:null;
            if(tipHost==null)return;
            // One sorting canvas for the interactive pin editor and its
            // non-interactive hints. Separate override-sorting canvases can
            // tie at Unity's order limit or be reordered by other UI. Within
            // a single canvas normal sibling order is authoritative.
            popupHost=Ui.Node(tipHost,"ValheimInventory.RecipeOverlay");
            popupHost.pivot=tipHost.pivot;
            Ui.Stretch(popupHost);
            popupCanvas=popupHost.gameObject.AddComponent<Canvas>();
            popupCanvas.overrideSorting=true;
            popupHost.gameObject.AddComponent<GraphicRaycaster>();
            sortTip=InventoryCellSkin.OpaqueWindow(popupHost,"ValheimInventory.RecipeSortTooltip");
            sortTip.gameObject.SetActive(false);
            RaiseOverlay();
            tipGroup=sortTip.gameObject.AddComponent<CanvasGroup>();
            tipGroup.interactable=false;tipGroup.blocksRaycasts=false;tipGroup.alpha=0;
            sortHint=ModCore.UI.Text(sortTip,"",TextRole.Caption,Tone.Ink,TextAlignmentOptions.Center,true);
            sortHint.enableAutoSizing=false;
            sortHint.enableWordWrapping=true;
            sortHint.overflowMode=TextOverflowModes.Overflow;
            sortHint.margin=Vector4.zero;
            Ui.Stretch(sortHint.rectTransform,TipHorizontalPadding,TipVerticalPadding,TipHorizontalPadding,TipVerticalPadding);
            foreach(var graphic in sortTip.GetComponentsInChildren<Graphic>(true))graphic.raycastTarget=false;
        }
        private string SortHelp(int index)
        {
            switch(index)
            {
                case 0:return ModCore.Translate("By name (A–Z)","По названию (А–Я)","Nach Name (A–Z)");
                case 1:return ModCore.Translate("By item type","По типу предмета","Nach Gegenstandstyp");
                case 2:return ModCore.Translate("By required station level","По требуемому уровню станции","Nach benötigter Stationsstufe");
                case 3:return ModCore.Translate("Craftable first","Доступные для создания сначала","Herstellbare zuerst");
                case 4:return localMode?ModCore.Translate("Local sorting; click for global","Локальная сортировка; переключить на глобальную","Lokal; zu global wechseln"):ModCore.Translate("Global sorting; click for local","Глобальная сортировка; переключить на локальную","Global; zu lokal wechseln");
                default:return "";
            }
        }
        internal Sprite IconSprite(int index)=>icons.Get(index);
        private string PinsHelp()=>ModCore.Translate("Pinned recipes","Закреплённые рецепты","Angeheftete Rezepte")+" ("+pinCount+")"+
            (pinSpaceUnavailable?Environment.NewLine+ModCore.Translate("Not enough free space","Недостаточно свободного места","Nicht genug freier Platz"):"");
        internal void UpdatePins(int count,bool opened,bool enabled)
        {
            pinCount=count;pinsOpen=opened;
            FavoriteTint(pinsButton,pinsGlyph,pinsOpen||pinCount>0,enabled);
        }
        internal Sprite StarSprite(bool active)=>icons.Get(active?SortIcons.StarFilledIndex:SortIcons.StarIndex);
        internal static void FavoriteTint(Button button,Image glyph,bool active,bool enabled)
        {
            button.interactable=enabled;
            var c=button.colors;
            c.normalColor=active?Color.Lerp(Color.white,ModCore.UI.C(Tone.Accent),.55f):Color.white;
            c.selectedColor=c.normalColor;
            button.colors=c;glyph.color=ModCore.UI.C(!enabled?Tone.Muted:active?Tone.Accent:Tone.Ink);
        }
        private string FavoritesHelp()=>favoritesOnly
            ?ModCore.Translate("Show all (other filters retained)","Показывать все (остальные фильтры сохранены)","Alle anzeigen (weitere Filter bleiben)")
            :ModCore.Translate("Favorites only","Только избранное","Nur Favoriten");
        private void PlaceTools(float width)
        {
            // Reserve a distinct gap after sorting; retain the entire row
            // inside the existing search column at narrow UI scales.
            float scale=Mathf.Min(1,width/159f);
            for(int i=0;i<sortButtons.Length;i++)
                Ui.Place((RectTransform)sortButtons[i].transform,new Vector2(0,1),new Vector2(0,1),
                    (i*(SortHeight+Gap)+(i==3?2:0))*scale,-(BarHeight+Gap),SortHeight*scale,SortHeight);
            Ui.Place((RectTransform)modeButton.transform,new Vector2(0,1),new Vector2(0,1),104*scale,-(BarHeight+Gap),26*scale,SortHeight);
            Ui.Place((RectTransform)favoritesButton.transform,new Vector2(0,1),new Vector2(0,1),137*scale,-(BarHeight+Gap),22*scale,SortHeight);
            Ui.Place(favoritesGlyph.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),0,0,15*scale,15*scale);
        }
        private void UpdateSortTools(bool enabled,CraftRecipeSort flags,bool local,bool known)
        {
            modeButton.interactable=enabled && known;
            modeLabel.text=local?"L":"G";
            modeLabel.color=ModCore.UI.C(local?Tone.Accent:Tone.Ink);
            localMode=local;
            bool editable=enabled && local;
            if(displayedSort!=flags || displayedEnabled!=editable)
            {
                displayedSort=flags;displayedEnabled=editable;
                for(int i=0;i<SortFlags.Length;i++)
                {
                    bool active=(flags&SortFlags[i])!=0;
                    var button=sortButtons[i];button.interactable=editable;
                    var c=button.colors;
                    c.normalColor=active?Color.Lerp(Color.white,ModCore.UI.C(Tone.Accent),.55f):Color.white;
                    c.selectedColor=c.normalColor;
                    button.colors=c;
                    sortGlyphs[i].color=ModCore.UI.C(active?Tone.Accent:editable?Tone.Ink:Tone.Muted);
                }
            }
            if(enabled && header.gameObject.activeInHierarchy)
            {
                if(externalHover!=null && externalHover.gameObject.activeInHierarchy && externalHelp!=null)
                    ShowTooltip(externalHover,externalHelp());
                else if(hovered>=0)
                    ShowTooltip((RectTransform)(hovered==SortFlags.Length?modeButton:sortButtons[hovered]).transform,SortHelp(hovered));
                else HideTooltip();
            }
            else HideTooltip();
        }
        private void HideTooltip()
        {
            if(sortTip!=null && sortTip.gameObject.activeSelf)
            {
                if(tipGroup!=null)tipGroup.alpha=0;
                sortTip.gameObject.SetActive(false);
            }
            measuredHelp=null;
        }
        internal void FilterHover(RectTransform target,Func<string> help,bool on)
        {
            if(on){externalHover=target;externalHelp=help;}
            else if(externalHover==target){externalHover=null;externalHelp=null;HideTooltip();}
        }
        internal void ClearFilterHover(){externalHover=null;externalHelp=null;HideTooltip();}
        private void ShowTooltip(RectTransform target,string help)
        {
            if(sortTip==null || tipHost==null || sortHint==null)return;
            var bounds=tipHost.rect;
            // Keep the text and padding at the same effective UI scale as the
            // toolbar even if the native panel uses a scaled parent.
            float scale=Mathf.Abs(tipHost.InverseTransformVector(header.TransformVector(Vector3.up)).y);
            if(scale<.001f || bounds.width<20 || bounds.height<20){HideTooltip();return;}
            if(string.IsNullOrEmpty(help)){HideTooltip();return;}
            float maxWidth=Mathf.Min(270,(bounds.width-2*TipGap)/scale);
            if(maxWidth<=2*TipHorizontalPadding+TipWidthSafety){HideTooltip();return;}
            bool opening=!sortTip.gameObject.activeSelf;
            if(opening || measuredHelp!=help || Mathf.Abs(measuredMaxWidth-maxWidth)>.01f)
            {
                // TMP can retain the previous text's rect, font/glyph cache
                // and wrapping width when queried while inactive. Render an
                // invisible, active unwrapped pass first, then measure the
                // real wrapped mesh at its final content width.
                tipGroup.alpha=0;
                sortTip.anchorMin=sortTip.anchorMax=new Vector2(0,1);
                sortTip.pivot=new Vector2(0,1);
                sortTip.localScale=new Vector3(scale,scale,1);
                sortTip.sizeDelta=new Vector2(maxWidth,80);
                if(opening)
                {
                    RaiseOverlay();
                    sortTip.SetAsLastSibling();
                    sortTip.gameObject.SetActive(true);
                }
                sortHint.enableWordWrapping=false;
                sortHint.text=help;
                Canvas.ForceUpdateCanvases();
                sortHint.ForceMeshUpdate(true,true);
                float natural=Mathf.Max(sortHint.GetPreferredValues(help,TipMeasureLimit,TipMeasureLimit).x,
                    sortHint.GetRenderedValues(false).x);
                measuredWidth=Mathf.Clamp(Mathf.Ceil(natural)+2*TipHorizontalPadding+TipWidthSafety,
                    Mathf.Min(100,maxWidth),maxWidth);
                float contentWidth=measuredWidth-2*TipHorizontalPadding;
                sortHint.enableWordWrapping=natural+TipWidthSafety>contentWidth;
                sortTip.sizeDelta=new Vector2(measuredWidth,80);
                Canvas.ForceUpdateCanvases();
                sortHint.ForceMeshUpdate(true,true);
                // Recover if the font atlas/fallback expanded a glyph during
                // the first pass at the actual width.
                float actualWidth=sortHint.GetRenderedValues(false).x;
                if(!sortHint.enableWordWrapping && actualWidth+TipWidthSafety>contentWidth)
                {
                    measuredWidth=Mathf.Min(maxWidth,Mathf.Ceil(actualWidth)+2*TipHorizontalPadding+TipWidthSafety);
                    contentWidth=measuredWidth-2*TipHorizontalPadding;
                    sortHint.enableWordWrapping=actualWidth+TipWidthSafety>contentWidth;
                    sortTip.sizeDelta=new Vector2(measuredWidth,80);
                    Canvas.ForceUpdateCanvases();
                    sortHint.ForceMeshUpdate(true,true);
                }
                // The freshly rendered line geometry is authoritative even
                // if preferred values were cached by a previous TMP pass.
                float preferred=sortHint.GetPreferredValues(help,contentWidth,TipMeasureLimit).y;
                float rendered=sortHint.GetRenderedValues(false).y;
                measuredHeight=Mathf.Max(23,Mathf.Ceil(Mathf.Max(preferred,rendered))+2*TipVerticalPadding+2);
                sortTip.sizeDelta=new Vector2(measuredWidth,measuredHeight);
                Canvas.ForceUpdateCanvases();
                sortHint.ForceMeshUpdate(true,true);
                // Verify again at final dimensions. No visible intermediate
                // frame and no overflowing line outside an old background.
                float finalHeight=Mathf.Ceil(sortHint.GetRenderedValues(false).y)+2*TipVerticalPadding+2;
                measuredHeight=Mathf.Max(measuredHeight,finalHeight);
                measuredHelp=help;measuredMaxWidth=maxWidth;
            }
            // The editor and tooltip are siblings on the same sorting canvas.
            // Reassert last-sibling order even after rebuilding a pin page or
            // switching tabs, with no competing nested tooltip canvas.
            if(sortTip.GetSiblingIndex()!=popupHost.childCount-1)sortTip.SetAsLastSibling();
            float w=measuredWidth,h=measuredHeight;
            var anchor=Bounds(target,tipHost);
            float scaledW=w*scale,scaledH=h*scale;
            if(scaledH>bounds.height-2*TipGap){HideTooltip();return;}
            float left=Mathf.Clamp(anchor.xMin,bounds.xMin+TipGap,bounds.xMax-TipGap-scaledW);
            float top=anchor.yMin-TipGap*scale;
            if(top-scaledH<bounds.yMin+TipGap)top=anchor.yMax+TipGap*scale+scaledH;
            top=Mathf.Clamp(top,bounds.yMin+TipGap+scaledH,bounds.yMax-TipGap);
            sortTip.anchorMin=sortTip.anchorMax=new Vector2(0,1);
            sortTip.pivot=new Vector2(0,1);
            sortTip.sizeDelta=new Vector2(w,h);
            sortTip.anchoredPosition3D=new Vector3(left-bounds.xMin,top-bounds.yMax,0);
            sortTip.localScale=new Vector3(scale,scale,1);
            tipGroup.alpha=1;
        }
        private Image Glyph(Transform parent,int index)
        {
            var img=Ui.Node(parent,"Lucide").gameObject.AddComponent<Image>();
            img.sprite=icons.Get(index);img.preserveAspect=true;img.raycastTarget=false;return img;
        }
        internal bool Valid()
        {
            if(header==null || outer==null || host==null)return false;
            var b=Bounds(outer,host);
            var view=scroll.viewport??outer;
            return b.width>=130 && b.height>=50 && Bounds(view,host).yMax<=b.yMax+.8f;
        }
        internal void Update(bool enabled,bool noResults,CraftRecipeSort flags,bool local=false,bool known=true,bool onlyFavorites=false)
        {
            var b=Bounds(outer,host);
            Ui.Place(header,new Vector2(0,1),new Vector2(0,1),b.xMin-host.rect.xMin,
                b.yMax-host.rect.yMax+HeaderHeight+Gap,b.width,HeaderHeight);
            PlaceTools(b.width);
            favoritesOnly=onlyFavorites;
            favoritesGlyph.sprite=StarSprite(favoritesOnly);
            FavoriteTint(favoritesButton,favoritesGlyph,favoritesOnly,enabled);
            if(popupHost!=null&&(pinsOpen||sortTip.gameObject.activeSelf)&&Time.realtimeSinceStartup>=nextLayerCheck)
                RaiseOverlay();
            UpdateSortTools(enabled,flags,local,known);
            if(input.interactable!=enabled)
            {
                if(!enabled)Blur();
                input.interactable=enabled;
            }
            bool showClear=Text.Length!=0;
            clear.gameObject.SetActive(showClear);clear.interactable=enabled;
            Ui.Stretch(input.textViewport,25,3,showClear?25:7,3);
            if(empty!=null)empty.gameObject.SetActive(noResults);
            if(language!=ModCore.CurrentLanguage)
            {
                language=ModCore.CurrentLanguage;
                if(hint!=null)hint.text=ModCore.Translate("Search…","Поиск…","Suchen…");
                if(empty!=null)empty.text=ModCore.Translate("No matching recipes","Рецепты не найдены","Keine passenden Rezepte");
            }
        }
        internal void Reset(){hovered=-1;ClearFilterHover();if(input!=null)input.SetTextWithoutNotify("");}
        internal void Refocus()
        {
            if(input!=null && input.interactable && !input.isFocused)
            {input.Select();input.ActivateInputField();}
        }
        internal void Blur()
        {
            hovered=-1;ClearFilterHover();
            if(input==null)return;
            if(input.isFocused)input.DeactivateInputField();
            if(EventSystem.current!=null && EventSystem.current.currentSelectedGameObject==input.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
            inputGuard.Release(input);
        }
        public void Dispose()
        {
            Blur();inputGuard.Unbind(input);
            if(empty!=null)EquipmentPreview.DestroyNode(empty.rectTransform);
            if(popupHost!=null)EquipmentPreview.DestroyNode(popupHost);
            if(header!=null)EquipmentPreview.DestroyNode(header);
            for(int i=undo.Count-1;i>=0;i--)undo[i]();
            undo.Clear();icons.Dispose();
        }
    }
}
