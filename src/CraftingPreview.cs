using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // One skin for hand crafting and every crafting station. The game's actual
    // controls and recipe entries remain in place, with their own listeners,
    // visibility, selection, resource checks and crafting/upgrade progress.
    internal sealed class CraftingPreview
    {
        private static readonly Vector2 TopLeft=new Vector2(0,1);
        private readonly Action<string> log;
        private InventoryGui gui;
        private RectTransform root,info,list;
        private ScrollRect scroll;
        private readonly List<Action> chromeUndo=new List<Action>();
        private readonly List<Row> rows=new List<Row>();
        private CraftRecipeView applied;
        private float width=-1, viewportWidth=-1;
        private float oldListHeight,oldContentHeight,appliedListHeight,appliedContentHeight;
        private bool gridApplied;
        private RectTransform scrollContent;
        private readonly NativeCraftSearch search;
        private readonly CraftSearchInputGuard inputGuard;
        private CraftSearchBar searchBar;
        private CraftFilterBar filterBar;
        private CraftFavoriteButton favoriteButton;
        private CraftPinPanel pinPanel;
        private readonly CraftPinPreferences pinPreferences;
        private bool filterAttempted,favoriteAttempted;
        private readonly CraftFavoritePreferences favoritePreferences;
        private bool searchInstalled,searchAttempted;
        private readonly CraftRefreshState refreshState=new CraftRefreshState();
        private CraftingStation searchStation;
        private string lastSearchText="";
        private CraftRecipeSort sortFlags, cachedFlags, appliedFlags;
        private readonly CraftSortPreferences sortPreferences;
        private readonly CraftFilterPreferences filterPreferences;
        private string sortStationKey;
        private static string StationKey(CraftingStation station)
        {
            if(station==null)return "Hand";
            var name=Read(station,"m_name") as string;
            if(string.IsNullOrEmpty(name))return null;
            return "Station-"+BitConverter.ToString(System.Text.Encoding.UTF8.GetBytes(name));
        }
        private void ToggleSortMode()
        {
            if(!InventorySorter.CanEditInventory(Player.m_localPlayer))return;
            sortPreferences.ToggleMode(sortStationKey);
            nextSortCheck=0;
        }
        private List<RectTransform> nativeOrder=new List<RectTransform>(),visualOrder=new List<RectTransform>();
        private float nextSortCheck;
        private bool sortMetadataWarning;
        private static readonly MethodInfo RequiredLevel=typeof(Recipe).GetMethod("GetRequiredStationLevel",
            BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new[]{typeof(int)},null);
        private void ToggleSort(CraftRecipeSort flag)
        {
            if(!InventorySorter.CanEditInventory(Player.m_localPlayer))return;
            sortPreferences.Toggle(sortStationKey,flag);
            nextSortCheck=0;
        }
        private void FilterChanged()
        {
            refreshState.QueryChanged(true);
            if(search.FiltersAvailable && searchStation==NativeCraftSearch.Station() && InventoryGui.IsVisible())
                filterPreferences.Save(sortStationKey,search.Filters);
        }
        private bool FavoriteContext()=>searchBar!=null && search.Available &&
            gui!=null && gui==InventoryGui.instance && InventoryGui.IsVisible() &&
            searchStation==NativeCraftSearch.Station();
        private bool CanChangeFavorites()=>FavoriteContext()&&InventorySorter.CanEditInventory(Player.m_localPlayer);
        private void ToggleFavoriteFilter()
        {
            if(!CanChangeFavorites())return;
            search.FavoritesOnly=!search.FavoritesOnly;
            favoritePreferences.SaveOnly(sortStationKey,search.FavoritesOnly);
            refreshState.QueryChanged(true);
        }
        private void FavoriteChanged()
        {
            // Leave selection and scroll untouched when the favorite filter
            // is off. When active, let vanilla rebuild its filtered rows.
            if(search.FavoritesOnly)refreshState.QueryChanged(true);
        }
        private static Recipe EntryRecipe(object entry)
            =>entry as Recipe??(Read(entry,"Recipe")??Read(entry,"m_recipe")??Read(entry,"Key")??Read(entry,"Item1")) as Recipe;
        private object SelectedEntry()
        {
            if(!FavoriteContext()||!(Read(gui,"m_availableRecipes") is IList data))return null;
            var selected=Read(gui,"m_selectedRecipe")??Read(gui,"m_selectedRecipeIndex");
            if(selected is int index)return index>=0&&index<data.Count?data[index]:null;
            var recipe=EntryRecipe(selected);
            if(recipe==null)return null;
            foreach(var entry in data)if(ReferenceEquals(entry,selected)||Equals(entry,selected))return entry;
            // A recipe object alone cannot disambiguate upgrades. Accept
            // only a unique matching native entry.
            object match=null;
            foreach(var entry in data)if(EntryRecipe(entry)==recipe)
            {if(match!=null)return null;match=entry;}
            return match;
        }
        private Recipe SelectedRecipe()=>EntryRecipe(SelectedEntry());
        private Recipe SelectedCreationRecipe()
        {
            var entry=SelectedEntry();if(entry==null||entry is Recipe)return null;
            var item=Read(entry,"ItemData")??Read(entry,"m_itemData")??Read(entry,"Item")??Read(entry,"m_item")??Read(entry,"Item2")??Read(entry,"Value");
            // Native upgrade entries carry the instance being upgraded.
            // Fail closed on unknown entry shapes rather than pinning an upgrade.
            var type=entry.GetType();
            bool known=false;
            foreach(var name in new[]{"ItemData","m_itemData","Item","m_item","Item2","Value"})
                if(type.GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!=null||
                   type.GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!=null)known=true;
            return known&&item==null?EntryRecipe(entry):null;
        }
        private ItemDrop.ItemData SelectedUpgradeItem()
        {
            var entry=SelectedEntry();if(entry==null||entry is Recipe)return null;
            return (Read(entry,"ItemData")??Read(entry,"m_itemData")??Read(entry,"Item")??Read(entry,"m_item")??Read(entry,"Item2")??Read(entry,"Value")) as ItemDrop.ItemData;
        }
        private void TogglePins()
        {
            if(!CanChangeFavorites())return;
            filterBar?.ClosePopup();
            if(pinPanel==null)pinPanel=new CraftPinPanel(root,searchBar,inputGuard,pinPreferences,CanChangeFavorites);
            try{pinPanel.Toggle();}catch(Exception e){log("Recipe pin panel unavailable: "+e.Message);pinPanel.Dispose();pinPanel=null;}
        }
        internal bool PinEditorOpen=>pinPanel?.Opened==true;
        internal bool SearchFocused=>searchBar!=null&&(searchBar.Focused||pinPanel?.Focused==true||inputGuard.Blocks);

        internal CraftingPreview(Action<string> log,CraftSortPreferences sortPreferences,CraftFilterPreferences filterPreferences,CraftFavoritePreferences favoritePreferences,CraftPinPreferences pinPreferences) { this.pinPreferences=pinPreferences;this.filterPreferences=filterPreferences;this.favoritePreferences=favoritePreferences;this.sortPreferences=sortPreferences;this.log=log;search=new NativeCraftSearch(log,favoritePreferences);inputGuard=new CraftSearchInputGuard(log); }
        internal bool VisualsVisible => (root!=null && root.gameObject.activeInHierarchy) || (info!=null && info.gameObject.activeInHierarchy);
        private static RectTransform Rect(object value)=>EquipmentPreview.TransformOf(value) as RectTransform;
        private static RectTransform Child(Transform parent,string name)=>parent!=null?parent.Find(name) as RectTransform:null;
        private static object Read(object value,string name)
        {
            var field=EquipmentPreview.Read(value,name);
            if(field!=null || value==null) return field;
            var property=value.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
            return property!=null && property.GetIndexParameters().Length==0?property.GetValue(value,null):null;
        }
        private static void Put(RectTransform r,float x,float y,float w,float h)
        {
            if(r==null) return;
            r.anchorMin=r.anchorMax=r.pivot=TopLeft;
            r.anchoredPosition=new Vector2(x,-y); r.sizeDelta=new Vector2(w,h);
        }
        private static Action SaveRect(RectTransform r)
        {
            var min=r.anchorMin; var max=r.anchorMax; var pivot=r.pivot;
            var size=r.sizeDelta; var pos=r.anchoredPosition3D;
            return ()=>{ if(r!=null){r.anchorMin=min;r.anchorMax=max;r.pivot=pivot;r.sizeDelta=size;r.anchoredPosition3D=pos;} };
        }
        private static Action Paint(Image image,Surface surface,Color? tint=null)
        {
            var sprite=image.sprite; var over=image.overrideSprite; var type=image.type;
            var color=image.color; var aspect=image.preserveAspect;
            image.sprite=ModCore.UI.Theme.Art(surface); image.overrideSprite=null;
            image.type=Image.Type.Sliced; image.preserveAspect=false; image.color=tint??Color.white;
            return ()=>{if(image!=null){image.sprite=sprite;image.overrideSprite=over==sprite?null:over;
                image.type=type;image.color=color;image.preserveAspect=aspect;}};
        }
        private static Action PaintText(TMP_Text t,TextRole role,bool strong,bool replaceColor,bool left=false)
        {
            var font=t.font;var material=t.fontSharedMaterial;var style=t.fontStyle;
            var color=t.color;var alignment=t.alignment;
            var size=t.fontSize;var min=t.fontSizeMin;var max=t.fontSizeMax;var auto=t.enableAutoSizing;
            var core=ModCore.UI.Theme.Font(role);if(core!=null)t.font=core;
            t.fontStyle=strong?FontStyles.Bold:FontStyles.Normal;
            if(replaceColor)t.color=ModCore.UI.C(Tone.Ink);
            if(left)t.alignment=TextAlignmentOptions.MidlineLeft;
            if(role==TextRole.Title){t.enableAutoSizing=true;t.fontSizeMax=Mathf.Min(25,size);
                t.fontSizeMin=Mathf.Min(12,t.fontSizeMax);}
            return ()=>{if(t!=null){t.font=font;if(material!=null)t.fontSharedMaterial=material;
                t.fontStyle=style;if(replaceColor)t.color=color;t.alignment=alignment;
                t.fontSize=size;t.fontSizeMin=min;t.fontSizeMax=max;t.enableAutoSizing=auto;}};
        }
        private static Action Hide(Graphic g)
        {
            var enabled=g.enabled;g.enabled=false;
            return ()=>{if(g!=null)g.enabled=enabled;};
        }
        // Only replace the known native background, never a parent CanvasGroup
        // or a child containing interactive controls. Preserve pointer blocking.
        private void Window(RectTransform parent,string name)
        {
            if(parent==null)return;
            var bg=Child(parent,"Bkg")??Child(parent,"bkg")??Child(parent,"Background")??Child(parent,"background");
            if(bg==null)
            {
                // Some character menu versions use an Image on the root.
                var direct=parent.GetComponent<Image>();
                if(direct!=null)chromeUndo.Add(Paint(direct,Surface.Window));
                return;
            }
            var old=bg.GetComponent<Graphic>();
            if(old==null)return;
            var frame=InventoryCellSkin.OpaqueWindow(parent,name);
            frame.anchorMin=bg.anchorMin;frame.anchorMax=bg.anchorMax;frame.pivot=bg.pivot;
            frame.anchoredPosition3D=bg.anchoredPosition3D;frame.sizeDelta=bg.sizeDelta;
            frame.localScale=bg.localScale;frame.localRotation=bg.localRotation;
            frame.SetSiblingIndex(bg.GetSiblingIndex());
            frame.GetComponent<Image>().raycastTarget=old.raycastTarget;
            chromeUndo.Add(()=>EquipmentPreview.DestroyNode(frame));
            chromeUndo.Add(Hide(old));
            foreach(string decor in new[]{"Darken","BraidLineHorisontalMedium","TitlePanel"})
            {
                var node=Child(parent,decor);
                var graphic=node!=null?node.GetComponent<Image>():null;
                if(graphic!=null && node.GetComponentInChildren<Selectable>(true)==null)
                    chromeUndo.Add(Hide(graphic));
            }
        }
        private bool SkinButton(Button button,bool textButton,bool forceColorTint=false)
        {
            if(button==null || !(button.targetGraphic is Image bg)) return false;
            // Do not turn standalone repair/character icons into solid squares.
            if(!textButton && button.GetComponentsInChildren<Image>(true).Length<2)return false;
            if(bg.transform!=button.transform && bg.name.IndexOf("bkg",StringComparison.OrdinalIgnoreCase)<0 &&
                bg.name.IndexOf("background",StringComparison.OrdinalIgnoreCase)<0) return false;
            chromeUndo.Add(Paint(bg,Surface.Button));
            var transition=button.transition;var colors=button.colors;
            var c=colors;c.normalColor=Color.white;c.highlightedColor=ModCore.UI.C(Tone.Hover);
            c.pressedColor=ModCore.UI.C(Tone.Pressed);c.selectedColor=Color.white;
            c.disabledColor=new Color(.65f,.65f,.65f,1);
            // Tabs may use their own sprite/animation to show the active tab.
            if(forceColorTint || (transition!=Selectable.Transition.Animation && transition!=Selectable.Transition.SpriteSwap))
            {
                button.transition=Selectable.Transition.ColorTint;button.colors=c;
                chromeUndo.Add(()=>{if(button!=null){button.transition=transition;button.colors=colors;}});
            }
            foreach(var label in button.GetComponentsInChildren<TMP_Text>(true))
                chromeUndo.Add(PaintText(label,TextRole.Body,true,true));
            return true;
        }
        private void SkinRepairButton()
        {
            var value=Read(gui,"m_repairButton");
            var button=value as Button??EquipmentPreview.TransformOf(value)?.GetComponent<Button>();
            // The repair button uses the same Core state colors in every state,
            // rather than swapping back to a native normal/disabled sprite.
            if(!SkinButton(button,false,true))return;
            // RepairSimple is the separate, oversized native backing plate.
            // Suppress only the decorative plate, never the button, icon, glow,
            // tooltip, navigation, or repair interaction.
            var backings=new HashSet<RectTransform>{
                Child(root,"RepairSimple"),Rect(Read(gui,"m_repairPanel"))
            };
            foreach(var backing in backings)
            {
                if(backing==null || backing==root || !backing.IsChildOf(root) ||
                    backing==button.transform || backing.IsChildOf(button.transform) ||
                    button.transform.IsChildOf(backing) ||
                    backing.GetComponentInChildren<Selectable>(true)!=null)continue;
                foreach(var graphic in backing.GetComponentsInChildren<Graphic>(true))
                    chromeUndo.Add(Hide(graphic));
            }
        }
        private void SkinButtonField(string field,bool textButton)
        {
            var value=Read(gui,field);
            SkinButton(value as Button??EquipmentPreview.TransformOf(value)?.GetComponent<Button>(),textButton);
        }
        private bool Attach(InventoryGui current)
        {
            gui=current;
            root=Rect(Read(gui,"m_crafting"));
            info=Rect(Read(gui,"m_info"));
            list=Rect(Read(gui,"m_recipeListRoot"));
            if(root==null || list==null || !list.IsChildOf(root))return false;
            for(var p=list.parent;p!=null && p!=root;p=p.parent)
            {
                var candidate=p.GetComponent<ScrollRect>();
                if(candidate!=null && candidate.content!=null &&
                    (candidate.content==list || list.IsChildOf(candidate.content)))
                {scroll=candidate;break;}
            }
            if(scroll==null)
            {
                foreach(var candidate in root.GetComponentsInChildren<ScrollRect>(true))
                    if(candidate.content!=null && (candidate.content==list || list.IsChildOf(candidate.content)))
                    {scroll=candidate;break;}
            }

            Window(root,"ValheimInventory.CraftingWindow");
            Window(info,"ValheimInventory.CharacterWindow");
            var topic=Child(root,"topic")?.GetComponent<TMP_Text>();
            if(topic!=null)chromeUndo.Add(PaintText(topic,TextRole.Title,true,true,true));
            // Frame material wells individually; never touch their icons/counts.
            for(int i=0;i<root.childCount;i++)
            {
                var node=root.GetChild(i);
                if(node.name.StartsWith("res_bkg",StringComparison.OrdinalIgnoreCase))
                {
                    var img=node.GetComponent<Image>();
                    if(img!=null)chromeUndo.Add(Paint(img,Surface.Card));
                }
            }
            var name=Read(gui,"m_recipeName") as TMP_Text;
            if(name!=null)chromeUndo.Add(PaintText(name,TextRole.Title,true,false));
            var description=Read(gui,"m_recipeDecription") as TMP_Text;
            if(description!=null)chromeUndo.Add(PaintText(description,TextRole.Body,false,false));
            SkinButtonField("m_craftButton",true);
            SkinButtonField("m_variantButton",true);
            SkinRepairButton();
            // Leave native tab selection and repair glow intact.
            var tabs=Child(root,"TabsButtons");
            if(tabs!=null)
            {
                foreach(var b in tabs.GetComponentsInChildren<Button>(true))
                    if(b.transition==Selectable.Transition.ColorTint || b.transition==Selectable.Transition.None)SkinButton(b,true);
                    else foreach(var t in b.GetComponentsInChildren<TMP_Text>(true))
                        chromeUndo.Add(PaintText(t,TextRole.Body,true,false));
            }
            log("Crafting preview attached (native recipe list and station controls).");
            return true;
        }

        // The native recipe array is the authoritative order. Search passes
        // a filtered recipe input to vanilla; native rows are never recreated here.
        private List<RectTransform> CurrentRows(out IList nativeData)
        {
            nativeData=null;
            var result=new List<RectTransform>();
            if(Read(gui,"m_availableRecipes") is IList data)
            {
                foreach(var entry in data)
                {
                    var r=Rect(Read(entry,"InterfaceElement")??Read(entry,"m_interfaceElement"));
                    if(r==null || r.parent!=list || Child(r,"icon")==null || Child(r,"name")==null)
                        {result.Clear();break;}
                    result.Add(r);
                }
                if(result.Count==data.Count){nativeData=data;return result;}
            }
            // For builds using a different recipe-pair member name, native
            // direct children in their actual visual order are a safe fallback.
            for(int i=0;i<list.childCount;i++)
            {
                var r=list.GetChild(i) as RectTransform;
                if(r!=null && r.gameObject.activeSelf && Child(r,"icon")!=null && Child(r,"name")!=null)
                    result.Add(r);
            }
            // Never read our own sorted geometry as the native order.
            if(nativeOrder.Count==result.Count && nativeOrder.TrueForAll(r=>result.Contains(r)))
                return new List<RectTransform>(nativeOrder);
            RestoreRows();
            result.Sort((a,b)=>b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));
            return result;
        }
        private static bool SameOrder(List<RectTransform> a,List<RectTransform> b)
        {
            if(a.Count!=b.Count)return false;
            for(int i=0;i<a.Count;i++)if(a[i]!=b[i])return false;
            return true;
        }
        private static CraftRecipeSortKey SortKey(object entry)
        {
            var recipe=(Read(entry,"Recipe")??Read(entry,"m_recipe")) as Recipe;
            var item=(Read(entry,"ItemData")??Read(entry,"m_itemData")??Read(entry,"Item")??Read(entry,"m_item")) as ItemDrop.ItemData;
            var shared=recipe!=null && recipe.m_item!=null?recipe.m_item.m_itemData?.m_shared:null;
            string name=shared?.m_name;
            if(!string.IsNullOrEmpty(name) && Localization.instance!=null)
            {
                name=Localization.instance.Localize(name);
                if(name.StartsWith("$",StringComparison.Ordinal))name=null;
            }
            else name=null;
            int? level=null;
            if(recipe!=null && RequiredLevel!=null && RequiredLevel.ReturnType==typeof(int))
                level=(int)RequiredLevel.Invoke(recipe,new object[]{item!=null?item.m_quality+1:1});
            var value=Read(entry,"CanCraft")??Read(entry,"m_canCraft");
            return new CraftRecipeSortKey(name,shared!=null?(int?)shared.m_itemType:null,level,value is bool b?(bool?)b:null);
        }
        private List<RectTransform> SortedRows(List<RectTransform> native,IList data,bool enabled)
        {
            bool changed=!SameOrder(native,nativeOrder);
            if(sortFlags==CraftRecipeSort.None || searchBar==null || data==null || data.Count!=native.Count ||
                list.GetComponent<LayoutGroup>()!=null)
            {
                nativeOrder=native;visualOrder=native;cachedFlags=CraftRecipeSort.None;nextSortCheck=0;
                return visualOrder;
            }
            if(!changed && cachedFlags==sortFlags && (!enabled || Time.unscaledTime<nextSortCheck))return visualOrder;
            nativeOrder=native;cachedFlags=sortFlags;nextSortCheck=Time.unscaledTime+.35f;
            try
            {
                var keys=new CraftRecipeSortKey[native.Count];
                for(int i=0;i<keys.Length;i++)keys[i]=SortKey(data[i]);
                var permutation=CraftRecipeOrder.Order(keys,sortFlags);
                visualOrder=new List<RectTransform>(native.Count);
                foreach(int i in permutation)visualOrder.Add(native[i]);
            }
            catch(Exception e)
            {
                if(!sortMetadataWarning){log("Recipe sort metadata unavailable; keeping native order: "+e.Message);sortMetadataWarning=true;}
                visualOrder=native;
            }
            return visualOrder;
        }
        private sealed class Row
        {
            internal readonly RectTransform Rect;
            private readonly List<Action> undo=new List<Action>(),geometry=new List<Action>();
            private Vector3? listPosition;
            internal bool PositionStillApplied=>!listPosition.HasValue || Rect==null || (Rect.anchoredPosition3D-listPosition.Value).sqrMagnitude<.01f;
            internal Row(RectTransform row)
            {
                Rect=row;
                var surface=ModCore.UI.Panel(row,"ValheimInventory.RecipeCard",Surface.Card,1,false);
                Ui.Stretch(surface);surface.SetAsFirstSibling();
                undo.Add(()=>EquipmentPreview.DestroyNode(surface));
                var label=Child(row,"name")?.GetComponent<TMP_Text>();
                if(label!=null)undo.Add(PaintText(label,TextRole.Body,false,false));
                var selected=Child(row,"selected")?.GetComponent<Image>();
                if(selected!=null)undo.Add(Paint(selected,Surface.Button,Color.Lerp(Color.white,ModCore.UI.C(Tone.Accent),.32f)));
            }
            internal void ListPosition(Vector3 position)
            {
                var original=Rect.anchoredPosition3D;
                Rect.anchoredPosition3D=position;listPosition=position;
                geometry.Add(()=>{if(Rect!=null && PositionStillApplied)Rect.anchoredPosition3D=original;});
            }
            internal void Grid(float x,float y,float cell)
            {
                geometry.Add(SaveRect(Rect));Put(Rect,x,y,cell,cell);
                void Place(string name,float l,float top,float w,float h)
                {
                    var r=Child(Rect,name);if(r==null)return;
                    geometry.Add(SaveRect(r));Put(r,l,top,w,h);
                }
                float caption=Mathf.Clamp(cell*.24f,10,15),pad=3;
                float iconSize=Mathf.Max(1,cell-caption-2*pad);
                Place("icon",(cell-iconSize)*.5f,pad,iconSize,iconSize);
                Place("name",pad,cell-caption-pad,Mathf.Max(1,cell-2*pad),caption);
                Place("Durability",pad,cell-caption-pad-4,Mathf.Max(1,cell-2*pad),3);
                Place("QualityLevel",cell-19,pad,16,14);
                Place("selected",0,0,cell,cell);
                var text=Child(Rect,"name")?.GetComponent<TMP_Text>();
                if(text!=null)
                {
                    var alignment=text.alignment;var min=text.fontSizeMin;var max=text.fontSizeMax;
                    var size=text.fontSize;var auto=text.enableAutoSizing;var wrap=text.enableWordWrapping;var overflow=text.overflowMode;
                    text.alignment=TextAlignmentOptions.Center;text.enableWordWrapping=false;
                    text.overflowMode=TextOverflowModes.Ellipsis;text.enableAutoSizing=true;
                    text.fontSize=caption-2;text.fontSizeMin=Mathf.Min(8,caption-2);text.fontSizeMax=caption-2;
                    geometry.Add(()=>{if(text!=null){text.alignment=alignment;text.enableWordWrapping=wrap;
                        text.overflowMode=overflow;text.enableAutoSizing=auto;text.fontSize=size;
                        text.fontSizeMin=min;text.fontSizeMax=max;}});
                }
            }
            internal void Restore()
            {
                for(int i=geometry.Count-1;i>=0;i--)geometry[i]();
                for(int i=undo.Count-1;i>=0;i--)undo[i]();
            }
        }
        private bool Same(List<RectTransform> current)
        {
            if(current.Count!=rows.Count)return false;
            for(int i=0;i<current.Count;i++)if(current[i]!=rows[i].Rect)return false;
            return true;
        }
        private float UsableWidth(List<RectTransform> current)
        {
            var viewport=scroll!=null?(scroll.viewport??scroll.transform as RectTransform):null;
            if(viewport==null || list==null)return 0;
            // The viewport already excludes the vanilla scrollbar gutter.
            // Convert its world width into the recipe content's local units.
            var corners=new Vector3[4];viewport.GetWorldCorners(corners);
            float w=Mathf.Abs(list.InverseTransformPoint(corners[3]).x-list.InverseTransformPoint(corners[0]).x)-4;
            
            return w;
        }
        private static void Height(RectTransform r,float height)
        {
            if(r==null)return;
            // Keep the content's top edge in the same position while resizing.
            var before=r.TransformPoint(new Vector3(0,r.rect.yMax,0));
            r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
            var after=r.TransformPoint(new Vector3(0,r.rect.yMax,0));
            r.position+=before-after;
        }
        private void RestoreRows()
        {
            foreach(var row in rows)row.Restore();
            rows.Clear();
            if(gridApplied)
            {
                // A native rebuild may already have written a new content
                // height. Never overwrite that new geometry with a stale one.
                bool restoreList=list!=null && Mathf.Abs(list.rect.height-appliedListHeight)<.1f;
                if(scrollContent!=null && scrollContent!=list && Mathf.Abs(scrollContent.rect.height-appliedContentHeight)<.1f)
                    Height(scrollContent,oldContentHeight);
                if(restoreList)Height(list,oldListHeight);
            }
            gridApplied=false;scrollContent=null;width=-1;viewportWidth=-1;
        }
        internal void BlurSearch(){pinPanel?.Close();filterBar?.ClosePopup();searchBar?.Blur();}
        internal void CloseSearch()
        {
            BlurSearch();
            if(!refreshState.Close(search.Active))return;
            search.Clear();
            lastSearchText="";
        }
        private void RemoveFilterBar()
        {
            filterBar?.Dispose();filterBar=null;
            refreshState.QueryChanged(search.DisableFilters());
        }
        // A failed search component must not disable the existing skin.
        private void RemoveSearchBar(bool refreshNative)
        {
            CloseSearch();
            pinPanel?.Dispose();pinPanel=null;
            favoriteButton?.Dispose();favoriteButton=null;
            RemoveFilterBar();
            searchBar?.Dispose();searchBar=null;
            if(refreshNative && refreshState.NeedsNativeRestore && gui!=null && gui==InventoryGui.instance && InventoryGui.IsVisible() && Player.m_localPlayer!=null)
            {
                RestoreRows();
                try{search.Refresh(gui);}catch(Exception e){log("Native recipe refresh after clearing search: "+e.Message);}
            }
            refreshState.Reset();
        }
        private bool TickSearch()
        {
            if(!searchInstalled)
            {
                searchInstalled=true;search.Install();
                if(search.Available)inputGuard.Install();
            }
            if(!search.Available || !inputGuard.Available)
            {
                if(searchBar!=null)RemoveSearchBar(true);
                return false;
            }
            if(!searchAttempted)
            {
                searchAttempted=true;
                searchBar=CraftSearchBar.TryCreate(scroll,inputGuard,ToggleSort,ToggleSortMode,ToggleFavoriteFilter,TogglePins,log);
            }
            if(searchBar==null)return false;
            if(!searchBar.Valid())
            {
                log("Recipe search header lost safe scroll bounds; restoring native list geometry.");
                RemoveSearchBar(true);return true;
            }
            if(!filterAttempted)
            {
                filterAttempted=true;
                if(search.EnableFilters())
                {
                    filterBar=CraftFilterBar.TryCreate(gui,root,searchBar,search,FilterChanged,log);
                    if(filterBar==null)search.DisableFilters();
                }
            }
            if(filterBar!=null && !search.FiltersAvailable)RemoveFilterBar();
            var station=NativeCraftSearch.Station();
            sortStationKey=StationKey(station);
            sortFlags=sortPreferences.Effective(sortStationKey);
            if(refreshState.Enter(searchStation!=station,Time.frameCount,search.Active))
            {
                search.Context(gui,station);searchStation=station;
                search.FavoritesOnly=favoritePreferences.Only(sortStationKey);
                if(filterBar!=null && search.FiltersAvailable)filterPreferences.Load(sortStationKey,search.Filters);
                lastSearchText="";pinPanel?.Close();filterBar?.ClosePopup();searchBar.Reset();
            }
            bool canRefresh=InventorySorter.CanEditInventory(Player.m_localPlayer);
            if(canRefresh && lastSearchText!=searchBar.Text)
            {
                lastSearchText=searchBar.Text;
                refreshState.QueryChanged(search.Apply(lastSearchText));
            }
            bool refreshed=false;
            if(refreshState.Ready(canRefresh,Time.frameCount))
            {
                bool opening=refreshState.Initializing;
                RestoreRows();
                // Rebuild using the final, trimmed viewport rather than the
                // opening frame's native geometry. This is the same native
                // rebuild as clearing a search. An empty query filters nothing.
                if(opening)Canvas.ForceUpdateCanvases();
                int before=opening && Read(gui,"m_availableRecipes") is IList previous?previous.Count:-1;
                float heightBefore=opening && scroll!=null && scroll.content!=null?scroll.content.rect.height:0;
                bool focused=searchBar.Focused;
                search.Refresh(gui);
                refreshState.Complete();
                Canvas.ForceUpdateCanvases();
                if(focused)searchBar.Refocus();
                if(scroll!=null){scroll.StopMovement();scroll.verticalNormalizedPosition=1;}
                if(opening && Read(gui,"m_availableRecipes") is IList current)
                {
                    float heightAfter=scroll!=null && scroll.content!=null?scroll.content.rect.height:0;
                    if(before!=current.Count || Mathf.Abs(heightBefore-heightAfter)>.5f)
                        log($"Recipe list refreshed after opening: {before} -> {current.Count} rows, content height {heightBefore:F1} -> {heightAfter:F1}.");
                }
                refreshed=true;
            }
            return refreshed;
        }
        internal void Tick(CraftRecipeView mode)
        {
            var current=InventoryGui.instance;
            if(current==null){Restore();return;}
            if(gui!=current || root==null || list==null)
            {
                Restore();
                if(!Attach(current)){Restore();return;}
            }
            if(!root.gameObject.activeInHierarchy){CloseSearch();return;}
            bool searched=TickSearch();
            var native=CurrentRows(out var data);
            bool enabled=InventorySorter.CanEditInventory(Player.m_localPlayer);
            if(filterBar!=null)
            {
                try
                {
                    if(!search.FiltersAvailable || !filterBar.Update(enabled))
                    {log("Recipe filter toolbar lost safe details geometry; restoring native details.");RemoveFilterBar();}
                }
                catch(Exception e){log("Recipe filter toolbar disabled: "+e.Message);RemoveFilterBar();}
            }
            if(!favoriteAttempted&&searchBar!=null)
            {
                favoriteAttempted=true;
                var title=Read(gui,"m_recipeName") as TMP_Text;
                try
                {
                    if(title!=null&&title.transform.IsChildOf(root))
                        favoriteButton=new CraftFavoriteButton(title,searchBar,favoritePreferences,pinPreferences,SelectedRecipe,SelectedCreationRecipe,SelectedUpgradeItem,FavoriteChanged);
                    else log("Recipe favorite action unavailable: native title missing.");
                }
                catch(Exception e){log("Recipe favorite action unavailable: "+e.Message);}
            }
            if(favoriteButton!=null)
            {
                try{favoriteButton.Update(enabled);}
                catch(Exception e){log("Recipe favorite action disabled: "+e.Message);favoriteButton.Dispose();favoriteButton=null;}
            }
            if(pinPanel!=null)
            {
                try{pinPanel.Update(enabled);}
                catch(Exception e){log("Recipe pin panel disabled: "+e.Message);pinPanel.Dispose();pinPanel=null;}
            }
            searchBar?.UpdatePins(pinPreferences.Pins.Items.Count,pinPanel?.Opened==true,enabled);
            searchBar?.Update(enabled,search.Active && native.Count==0,sortFlags,sortPreferences.Local(sortStationKey),sortStationKey!=null,search.FavoritesOnly);
            var recipeRows=SortedRows(native,data,enabled);
            bool manuallySorted=appliedFlags!=sortFlags;
            float available=UsableWidth(recipeRows);
            bool same=Same(recipeRows);
            bool unchangedGrid=!gridApplied || (list!=null && Mathf.Abs(list.rect.height-appliedListHeight)<.1f);
            bool unchangedPositions=rows.TrueForAll(row=>row.PositionStillApplied);
            if(!searched && !manuallySorted && same && applied==mode && unchangedPositions &&
                (mode==CraftRecipeView.List || (unchangedGrid && Mathf.Abs(viewportWidth-available)<.1f)))return;
            float normalized=searched || manuallySorted?1:scroll!=null?scroll.verticalNormalizedPosition:1;
            RestoreRows();
            applied=mode;appliedFlags=sortFlags;
            // Capture all native positions before moving any row: native
            // recipe indices, buttons and listeners are left untouched.
            var positions=new Vector3[native.Count];
            for(int i=0;i<native.Count;i++)positions[i]=native[i].anchoredPosition3D;
            foreach(var r in recipeRows)if(r!=null)rows.Add(new Row(r));
            viewportWidth=available;
            if(mode==CraftRecipeView.List)
            {
                if(!SameOrder(native,recipeRows))
                {
                    bool compatible=native.TrueForAll(r=>r.anchorMin==native[0].anchorMin &&
                        r.anchorMax==native[0].anchorMax && r.pivot==native[0].pivot);
                    if(compatible)for(int i=0;i<rows.Count;i++)rows[i].ListPosition(positions[i]);
                }
                if(scroll!=null && (searched || manuallySorted)){scroll.StopMovement();scroll.verticalNormalizedPosition=1;}
                return;
            }
            if(mode!=CraftRecipeView.Grid || scroll==null || rows.Count==0 || list.GetComponent<LayoutGroup>()!=null)return;
            available=UsableWidth(recipeRows);
            viewportWidth=available;
            if(rows[0].Rect.rect.width>=24)available=Mathf.Min(available,rows[0].Rect.rect.width-2);
            if(available<24 || float.IsNaN(available) || float.IsInfinity(available))return;
            width=available;
            var layout=new CraftRecipeLayout(rows.Count,width);
            oldListHeight=list.rect.height;scrollContent=scroll.content;
            oldContentHeight=scrollContent.rect.height;
            // ScrollRect centers content shorter than its viewport when the
            // native content pivot is centered. Retain at least a viewport's
            // worth of height, even for one recipe, without adding fake rows.
            // Compute in scroll-content units (the list may be nested/scaled).
            var viewport=scroll.viewport??scroll.transform as RectTransform;
            if(viewport==null || scrollContent==null)return;
            var corners=new Vector3[4];viewport.GetWorldCorners(corners);
            float viewHeight=Mathf.Abs(scrollContent.InverseTransformPoint(corners[1]).y-
                scrollContent.InverseTransformPoint(corners[0]).y);
            float listScale=Mathf.Abs(scrollContent.InverseTransformVector(list.TransformVector(Vector3.up)).y);
            if(viewHeight<=0 || listScale<=0 || float.IsNaN(viewHeight) || float.IsInfinity(viewHeight) ||
                float.IsNaN(listScale) || float.IsInfinity(listScale))return;
            var area=layout.ScrollArea(viewHeight,oldListHeight,oldContentHeight,listScale);
            appliedListHeight=area.ListHeight;
            appliedContentHeight=area.ContentHeight;
            gridApplied=true;
            if(scrollContent!=list)Height(scrollContent,appliedContentHeight);
            Height(list,appliedListHeight);
            for(int i=0;i<rows.Count;i++)rows[i].Grid(2+layout.X(i),2+layout.Y(i),layout.Cell);
            scroll.StopMovement();
            Canvas.ForceUpdateCanvases();
            // Short grids always start at the top. Overflowing grids retain
            // their native scroll position when rebuilt or resized.
            scroll.verticalNormalizedPosition=area.Fits?1:Mathf.Clamp01(normalized);
        }
        internal void Restore()
        {
            RestoreRows();
            RemoveSearchBar(true);searchAttempted=false;filterAttempted=false;favoriteAttempted=false;
            for(int i=chromeUndo.Count-1;i>=0;i--)chromeUndo[i]();
            chromeUndo.Clear();gui=null;root=null;info=null;list=null;scroll=null;
            nativeOrder=new List<RectTransform>();visualOrder=new List<RectTransform>();cachedFlags=CraftRecipeSort.None;nextSortCheck=0;
        }
        internal void Dispose(){try{Restore();}finally{try{inputGuard.Dispose();}finally{search.Dispose();}}}
    }
}
