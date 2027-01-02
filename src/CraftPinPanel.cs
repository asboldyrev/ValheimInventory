using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // An explicitly opened compact recipe editor and material summary.
    // The future always-on tracker will use the same material calculation.
    internal sealed partial class CraftPinPanel : IDisposable
    {
        private const float Pad=CraftPinDock.Pad,Head=CraftPinDock.Head,RowHeight=CraftPinDock.RowHeight,Foot=CraftPinDock.Foot,MaterialRowHeight=CraftPinDock.MaterialRowHeight,MaterialHead=CraftPinDock.MaterialHead,NoteHeight=CraftPinDock.NoteHeight;
        private readonly RectTransform root;
        private readonly CraftSearchBar toolbar;
        private readonly CraftSearchInputGuard guard;
        private readonly CraftPinPreferences preferences;
        private readonly Func<bool> canEdit;
        private RectTransform panel;
        private readonly CraftPinDockGeometry dock;
        private CraftPinDock.Placement placement;
        private float panelHeight;
        private TMP_Text recipeTabText,materialTabText,setTabText,pageLabel;
        private Button previous,next,recipeTab,materialTab,setTab;
        private enum View { Recipes,Materials,Sets }
        private View view;
        private bool ResourceView=>view==View.Materials;
        private bool SetsView=>view==View.Sets;
        private NativeCraftMaterials materials;
        private float nextMaterialCheck;
        private readonly List<Row> rows=new List<Row>();
        private string[] keys=new string[0];
        private int page,capacity;
        private float width;
        private string language;
        private bool closing;
        private sealed class Row
        {
            internal string Key;
            internal RectTransform Root;
            internal TMP_InputField Field;
            internal TMP_Text Name,Batch,Count;
            internal NativeCraftMaterials.Material Material;
            internal Button Minus,Plus,Remove;
        }
        internal CraftPinPanel(RectTransform root,CraftSearchBar toolbar,CraftSearchInputGuard guard,CraftPinPreferences preferences,Func<bool> canEdit)
        {this.root=root;this.toolbar=toolbar;this.guard=guard;this.preferences=preferences;this.canEdit=canEdit;dock=new CraftPinDockGeometry(root,toolbar.OverlayHost);}
        internal bool Opened=>panel!=null;
        internal bool Focused=>rows.Any(r=>r.Field!=null&&r.Field.isFocused);
        private static string T(string en,string ru,string de)=>ModCore.Translate(en,ru,de);
        private static void Place(RectTransform rect,float x,float y,float w,float h)
            =>Ui.Place(rect,new Vector2(0,1),new Vector2(0,1),x,-y,w,h);
        private TMP_Text Label(Transform parent,string value,float x,float y,float w,float h,TextAlignmentOptions alignment)
        {
            var label=ModCore.UI.Text(parent,value,TextRole.Caption,Tone.Ink,alignment,true);
            label.raycastTarget=false;label.enableWordWrapping=false;label.overflowMode=TextOverflowModes.Ellipsis;
            Place(label.rectTransform,x,y,w,h);return label;
        }
        private Button IconButton(Transform parent,string name,int index,float x,float y,float size,Action action)
        {
            var b=ModCore.UI.Button(parent,"",()=>action());
            b.gameObject.name=name;
            var nav=b.navigation;nav.mode=Navigation.Mode.None;b.navigation=nav;
            var rect=(RectTransform)b.transform;Place(rect,x,y,size,size);
            var icon=Ui.Node(rect,"Lucide").gameObject.AddComponent<Image>();
            icon.sprite=toolbar.IconSprite(index);icon.color=ModCore.UI.C(Tone.Ink);icon.preserveAspect=true;icon.raycastTarget=false;
            Ui.Place(icon.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),0,0,size-7,size-7);
            string hint=null;
            switch(name)
            {
                case "Close pins":hint=T("Close","Закрыть","Schließen");break;
                case "Remove pin":hint=T("Unpin recipe","Открепить рецепт","Rezept lösen");break;
                case "One more batch":hint=T("Add one craft batch","Добавить одну партию","Eine Herstellung hinzufügen");break;
                case "One less batch":hint=T("Subtract one craft batch","Убрать одну партию","Eine Herstellung abziehen");break;
                case "Raise target level":hint=T("Raise target upgrade level","Увеличить целевой уровень","Zielstufe erhöhen");break;
                case "Lower target level":hint=T("Lower target upgrade level","Уменьшить целевой уровень","Zielstufe senken");break;
                case "Activate set":hint=T("Activate set","Активировать набор","Satz aktivieren");break;
                case "Rename set":hint=T("Rename set","Переименовать набор","Satz umbenennen");break;
                case "Delete set":hint=T("Delete set","Удалить набор","Satz löschen");break;
            }
            if(hint!=null)b.gameObject.AddComponent<SortButtonHover>().Changed=on=>toolbar.FilterHover(rect,()=>hint,on);
            return b;
        }
        internal void Toggle()
        {
            if(Opened){Close();return;}
            if(!canEdit())return;
            toolbar.ClearFilterHover();toolbar.Blur();
            if(!dock.TryGet(out placement,true)){toolbar.SetPinSpaceUnavailable(true);return;}
            toolbar.SetPinSpaceUnavailable(false);
            width=placement.Bounds.Width;capacity=placement.Capacity;page=0;Build();
        }
        private void Build()
        {
            // No competing Canvas on the editor: its tooltip is a later
            // sibling in the shared interactive crafting overlay.
            panel=InventoryCellSkin.OpaqueWindow(toolbar.PopupHost,"ValheimInventory.RecipePins");
            panel.SetAsLastSibling();panel.GetComponent<Image>().raycastTarget=true;
            toolbar.RaiseOverlay();
            float tabWidth=(width-2*Pad-24-9)/3;
            recipeTab=Tab(Pad,tabWidth,()=>SwitchView(View.Recipes),out recipeTabText);
            materialTab=Tab(Pad+tabWidth+3,tabWidth,()=>SwitchView(View.Materials),out materialTabText);
            setTab=Tab(Pad+2*(tabWidth+3),tabWidth,()=>SwitchView(View.Sets),out setTabText);
            IconButton(panel,"Close pins",SortIcons.ClearIndex,width-Pad-24,Pad,24,Close);
            pageLabel=Label(panel,"",Pad+28,0,width-2*Pad-56,24,TextAlignmentOptions.Center);
            previous=IconButton(panel,"Previous page",SortIcons.PreviousIndex,Pad,0,24,()=>Move(-1));
            next=IconButton(panel,"Next page",SortIcons.NextIndex,width-Pad-24,0,24,()=>Move(1));
            Rebuild();
        }
        private Button Tab(float x,float w,Action action,out TMP_Text label)
        {
            var b=ModCore.UI.Button(panel,"",()=>action());
            var nav=b.navigation;nav.mode=Navigation.Mode.None;b.navigation=nav;
            Place((RectTransform)b.transform,x,Pad,w,24);
            label=Label(b.transform,"",2,0,w-4,24,TextAlignmentOptions.Center);
            label.enableAutoSizing=true;label.fontSizeMin=9;label.fontSizeMax=13;
            return b;
        }
        private void UpdateTabs()
        {
            recipeTabText.text=T("Recipes","Рецепты","Rezepte")+(width>=285?" ("+keys.Length+")":"");
            materialTabText.text=T("Materials","Ресурсы","Material");
            setTabText.text=T("Sets","Наборы","Sätze");
            TintTab(recipeTab,recipeTabText,view==View.Recipes);
            TintTab(materialTab,materialTabText,ResourceView);
            TintTab(setTab,setTabText,SetsView);
        }
        private static void TintTab(Button button,TMP_Text label,bool selected)
        {
            var colors=button.colors;
            colors.normalColor=selected?Color.Lerp(Color.white,ModCore.UI.C(Tone.Accent),.55f):Color.white;
            colors.selectedColor=colors.normalColor;
            button.colors=colors;label.color=ModCore.UI.C(selected?Tone.Accent:Tone.Ink);
        }
        private void SwitchView(View nextView)
        {
            if(!Opened||view==nextView)return;
            foreach(var row in rows)if(row.Field!=null&&row.Field.isFocused)row.Field.DeactivateInputField();
            ResetSetDialog();view=nextView;page=0;Rebuild();
        }
        private void Move(int delta)
        {
            if(!Opened||SetsView&&setDialog!=SetDialog.None||view==View.Recipes&&!canEdit())return;
            page=Mathf.Clamp(page+delta,0,PageCount-1);Rebuild();
        }
        private int ResourceCapacity=>CraftPinDock.MaterialCapacity(capacity,materials?.Omitted.Count>0);
        private int PageCount
        {
            get
            {
                int count=SetsView?preferences.Sets.Items.Count:ResourceView?materials?.Items.Count??0:preferences.Pins.Items.Count;
                int perPage=ResourceView?ResourceCapacity:Math.Max(1,capacity);
                return Math.Max(1,(count+perPage-1)/perPage);
            }
        }
        private void ClearRows()
        {
            foreach(var row in rows)
            {
                if(row.Field!=null)
                {
                    if(row.Field.isFocused)row.Field.DeactivateInputField();
                    if(EventSystem.current!=null&&EventSystem.current.currentSelectedGameObject==row.Field.gameObject)
                        EventSystem.current.SetSelectedGameObject(null);
                    guard.Unbind(row.Field);
                }
                EquipmentPreview.DestroyNode(row.Root);
            }
            rows.Clear();
            ClearSetControls();
        }
        private static string LocalName(string name)
            =>Localization.instance!=null?Localization.instance.Localize(name??""):name??"";
        private void Rebuild(NativeCraftMaterials snapshot=null)
        {
            if(!Opened)return;
            CaptureSetDraft();
            closing=true;toolbar.ClearFilterHover();ClearRows();closing=false;
            keys=preferences.Pins.Items.Select(p=>p.Key).ToArray();
            language=ModCore.CurrentLanguage;
            if(ResourceView)
            {
                materials=snapshot??NativeCraftMaterials.Calculate(preferences.Pins,Player.m_localPlayer?.GetInventory());
                nextMaterialCheck=Time.realtimeSinceStartup+.25f;
            }
            else materials=null;
            page=Mathf.Clamp(page,0,PageCount-1);
            UpdateTabs();
            if(SetsView){BuildSets();return;}
            if(ResourceView){BuildResources();return;}
            var recipes=NativeCraftMaterials.Recipes();
            var buildings=NativeBuildPieces.Resolve(preferences.Pins);
            var visible=preferences.Pins.Items.Skip(page*capacity).Take(capacity).ToArray();
            float footer=Pad+Head+Math.Max(1,visible.Length)*RowHeight;
            float height=footer+Foot+Pad;
            panelHeight=height;dock.Place(panel,placement,panelHeight);
            if(visible.Length==0)
            {
                var empty=Ui.Node(panel,"Empty");Place(empty,Pad,Pad+Head,width-2*Pad,RowHeight);
                Label(empty,T("No pinned recipes","Нет закреплённых рецептов","Keine angehefteten Rezepte"),0,0,width-2*Pad,RowHeight,TextAlignmentOptions.Center);
                rows.Add(new Row{Root=empty});
            }
            for(int i=0;i<visible.Length;i++)
            {
                var pin=visible[i];string key=pin.Key;
                var row=new Row{Key=key,Root=Ui.Node(panel,"Recipe pin")};
                float w=width-2*Pad;Place(row.Root,Pad,Pad+Head+i*RowHeight,w,RowHeight-3);
                recipes.TryGetValue(pin.RecipeKey,out var recipe);
                buildings.TryGetValue(key,out var piece);
                var art=Ui.Node(row.Root,"Item").gameObject.AddComponent<Image>();
                art.sprite=pin.IsBuilding?piece?.m_icon:recipe!=null&&recipe.m_item!=null?recipe.m_item.m_itemData.GetIcon():null;
                art.enabled=art.sprite!=null;art.preserveAspect=true;art.raycastTarget=false;Place(art.rectTransform,0,4,30,30);
                float right=w-24;
                row.Remove=IconButton(row.Root,"Remove pin",SortIcons.ClearIndex,right,7,24,()=>{if(canEdit())preferences.Remove(key);});
                float plus=right-27;
                row.Plus=IconButton(row.Root,pin.IsUpgrade?"Raise target level":"One more batch",SortIcons.PlusIndex,plus,7,24,()=>{if(canEdit())preferences.Adjust(key,1);});
                float inputX=plus-61;
                row.Field=ModCore.UI.TextInput(row.Root,pin.EditValue.ToString(CultureInfo.InvariantCulture),null,"",58,24);
                Place((RectTransform)row.Field.transform,inputX,7,58,24);
                row.Field.contentType=TMP_InputField.ContentType.IntegerNumber;
                row.Field.characterLimit=pin.IsUpgrade?4:10;
                if(pin.IsUpgrade)
                {
                    var editRect=(RectTransform)row.Field.transform;
                    editRect.gameObject.AddComponent<SortButtonHover>().Changed=on=>toolbar.FilterHover(editRect,()=>T("Target upgrade level","Целевой уровень улучшения","Zielstufe der Verbesserung"),on);
                }
                row.Field.textComponent.alignment=TextAlignmentOptions.Center;
                row.Field.textComponent.fontSize=13;
                guard.Bind(row.Field);
                row.Field.onEndEdit.AddListener(value=>
                {
                    if(!closing&&Opened&&canEdit()&&long.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out long quantity))
                        preferences.Quantity(key,quantity);
                    var current=preferences.Pins.Find(key);
                    if(row.Field!=null&&current!=null)row.Field.SetTextWithoutNotify(current.EditValue.ToString(CultureInfo.InvariantCulture));
                });
                float minus=inputX-27;
                row.Minus=IconButton(row.Root,pin.IsUpgrade?"Lower target level":"One less batch",SortIcons.MinusIndex,minus,7,24,()=>{if(canEdit())preferences.Adjust(key,-1);});
                float nameX=art.enabled?34:0;
                float nameWidth=Mathf.Max(22,minus-nameX-4);
                string name=LocalName(piece?.m_name??recipe?.m_item?.m_itemData?.m_shared?.m_name??pin.Name);
                if(string.IsNullOrEmpty(name))name=pin.FallbackName;
                row.Name=Label(row.Root,name,nameX,0,nameWidth,21,TextAlignmentOptions.MidlineLeft);
                // The icon, truncated title and batch line share the complete
                // localized name; the hover region stops before the controls.
                var area=Ui.Node(row.Root,"Recipe label hover");
                Place(area,0,0,Mathf.Max(1,minus-4),RowHeight-3);
                var hit=area.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
                area.gameObject.AddComponent<SortButtonHover>().Changed=on=>toolbar.FilterHover(area,
                    ()=>
                    {
                        var live=preferences.Pins.Find(key);
                        if(live?.IsUpgrade==true)return name+Environment.NewLine+T("Upgrade level: ","Уровень улучшения: ","Verbesserungsstufe: ")+live.QualityRange;
                        return pin.IsBuilding?name+Environment.NewLine+T("Building","Постройка","Bauwerk"):name;
                    },on);
                row.Batch=Label(row.Root,"",nameX,20,nameWidth,15,TextAlignmentOptions.MidlineLeft);
                row.Batch.color=ModCore.UI.C(Tone.Muted);
                if(pin.IsUpgrade){row.Batch.enableAutoSizing=true;row.Batch.fontSizeMin=9;row.Batch.fontSizeMax=13;}
                rows.Add(row);
            }
            PlaceFooter(footer);
            Update(canEdit());
        }
        private void PlaceFooter(float footer)
        {
            pageLabel.gameObject.SetActive(true);previous.gameObject.SetActive(true);next.gameObject.SetActive(true);
            Place(pageLabel.rectTransform,Pad+28,footer,width-2*Pad-56,24);
            Place((RectTransform)previous.transform,Pad,footer,24,24);
            Place((RectTransform)next.transform,width-Pad-24,footer,24,24);
        }
        private void BuildResources()
        {
            float inner=width-2*Pad;
            float countWidth=Mathf.Min(125,inner*.47f);
            var visible=materials.Items.Skip(page*ResourceCapacity).Take(ResourceCapacity).ToArray();
            float footer=Pad+Head+MaterialHead+Math.Max(1,visible.Length)*MaterialRowHeight;
            if(materials.Omitted.Count>0)footer+=NoteHeight;
            float height=footer+Foot+Pad;
            panelHeight=height;dock.Place(panel,placement,panelHeight);
            var heading=Ui.Node(panel,"Material amounts");
            Place(heading,Pad,Pad+Head,inner,MaterialHead);
            var caption=Label(heading,T("On hand / Needed","В инв. / Нужно","Inventar / Bedarf"),inner-countWidth,0,countWidth,MaterialHead,TextAlignmentOptions.MidlineRight);
            caption.enableAutoSizing=true;caption.fontSizeMin=9;caption.fontSizeMax=12;caption.color=ModCore.UI.C(Tone.Muted);
            rows.Add(new Row{Root=heading});
            if(visible.Length==0)
            {
                var empty=Ui.Node(panel,"Empty");Place(empty,Pad,Pad+Head+MaterialHead,inner,MaterialRowHeight);
                Label(empty,materials.Omitted.Count>0?T("No fixed materials","Нет точного списка","Keine festen Materialien"):T("No required materials","Нет необходимых ресурсов","Keine benötigten Materialien"),0,0,inner,MaterialRowHeight,TextAlignmentOptions.Center);
                rows.Add(new Row{Root=empty});
            }
            for(int i=0;i<visible.Length;i++)
            {
                var material=visible[i];
                var row=new Row{Key=material.Key,Material=material,Root=Ui.Node(panel,"Required material")};
                Place(row.Root,Pad,Pad+Head+MaterialHead+i*MaterialRowHeight,inner,MaterialRowHeight-2);
                var art=Ui.Node(row.Root,"Item").gameObject.AddComponent<Image>();
                art.sprite=material.Icon;art.enabled=art.sprite!=null;art.preserveAspect=true;art.raycastTarget=false;
                Place(art.rectTransform,0,1,25,25);
                float nameX=art.enabled?30:0;
                row.Name=Label(row.Root,material.Name,nameX,0,inner-countWidth-nameX-5,28,TextAlignmentOptions.MidlineLeft);
                row.Count=Label(row.Root,"",inner-countWidth,0,countWidth,28,TextAlignmentOptions.MidlineRight);
                row.Count.enableAutoSizing=true;row.Count.fontSizeMin=9;row.Count.fontSizeMax=15;
                var hit=Ui.Node(row.Root,"Material hover");Place(hit,0,0,inner,28);
                hit.gameObject.AddComponent<Image>().color=new Color(0,0,0,0);
                hit.gameObject.AddComponent<SortButtonHover>().Changed=on=>toolbar.FilterHover(hit,()=>MaterialHelp(row.Material),on);
                rows.Add(row);
            }
            if(materials.Omitted.Count>0)
            {
                var note=Ui.Node(panel,"Unresolved recipes");
                Place(note,Pad,footer-NoteHeight,inner,NoteHeight);
                var label=Label(note,T("Not included: ","Не учтено: ","Nicht enthalten: ")+materials.Omitted.Count,0,0,inner,NoteHeight,TextAlignmentOptions.MidlineLeft);
                label.color=new Color32(238,175,104,255);
                note.gameObject.AddComponent<Image>().color=new Color(0,0,0,0);
                note.gameObject.AddComponent<SortButtonHover>().Changed=on=>toolbar.FilterHover(note,()=>T("Alternative ingredients or unavailable recipe: ","Альтернативные ингредиенты или недоступный рецепт: ","Alternative Zutaten oder nicht verfügbares Rezept: ")+string.Join(", ",materials.Omitted),on);
                rows.Add(new Row{Root=note});
            }
            PlaceFooter(footer);
            UpdateResourceLabels();
            UpdatePageButtons(true);
        }
        private static string MaterialHelp(NativeCraftMaterials.Material material)
            =>material.Name+Environment.NewLine+T("On hand: ","В инвентаре: ","Im Inventar: ")+material.Available+
                Environment.NewLine+T("Needed: ","Нужно: ","Benötigt: ")+material.Required+
                Environment.NewLine+T("Missing: ","Не хватает: ","Fehlt: ")+CraftMaterialTotals.Missing(material.Required,material.Available);
        private void UpdateResourceLabels()
        {
            var byKey=materials.Items.ToDictionary(m=>m.Key,StringComparer.Ordinal);
            foreach(var row in rows)
            {
                if(row.Material==null||!byKey.TryGetValue(row.Key,out var material))continue;
                row.Material=material;
                row.Count.text=material.Available+" / "+material.Required;
                row.Count.color=material.Available>=material.Required?new Color32(174,217,154,255):new Color32(238,155,105,255);
            }
        }
        private void UpdatePageButtons(bool enabled)
        {
            if(SetsView&&setDialog!=SetDialog.None)return;
            previous.interactable=(view!=View.Recipes||enabled)&&page>0;
            next.interactable=(view!=View.Recipes||enabled)&&page<PageCount-1;
            pageLabel.text=(page+1)+" / "+PageCount;
        }
        internal void Update(bool enabled)
        {
            if(!Opened)return;
            if(!root.gameObject.activeInHierarchy){Close();return;}
            if(!dock.TryGet(out var nextPlacement)){Close();toolbar.SetPinSpaceUnavailable(true);return;}
            placement=nextPlacement;
            float w=placement.Bounds.Width;int count=placement.Capacity;
            if(Mathf.Abs(w-width)>.5f||count!=capacity)
            {CaptureSetDraft();CloseInternal(true);width=w;capacity=count;Build();return;}
            dock.Place(panel,placement,panelHeight);
            if(language!=ModCore.CurrentLanguage){Rebuild();return;}
            if(SetsView)
            {
                if(!keys.SequenceEqual(preferences.Pins.Items.Select(p=>p.Key)))
                {keys=preferences.Pins.Items.Select(p=>p.Key).ToArray();UpdateTabs();}
                UpdatePageButtons(enabled);UpdateSetControls(enabled);return;
            }
            if(!keys.SequenceEqual(preferences.Pins.Items.Select(p=>p.Key))){Rebuild();return;}
            UpdatePageButtons(enabled);
            if(ResourceView)
            {
                if(Time.realtimeSinceStartup>=nextMaterialCheck)
                {
                    var refreshed=NativeCraftMaterials.Calculate(preferences.Pins,Player.m_localPlayer?.GetInventory());
                    nextMaterialCheck=Time.realtimeSinceStartup+.25f;
                    if(!materials.Items.Select(m=>m.Key).SequenceEqual(refreshed.Items.Select(m=>m.Key))||
                        !materials.Omitted.SequenceEqual(refreshed.Omitted))
                    {Rebuild(refreshed);return;}
                    materials=refreshed;UpdateResourceLabels();
                }
                return;
            }
            foreach(var row in rows)
            {
                if(row.Key==null)continue;
                var pin=preferences.Pins.Find(row.Key);if(pin==null)continue;
                string quantity=pin.EditValue.ToString(CultureInfo.InvariantCulture);
                if(!row.Field.isFocused&&row.Field.text!=quantity)row.Field.SetTextWithoutNotify(quantity);
                row.Field.interactable=enabled;row.Minus.interactable=enabled&&pin.Operations>1;
                row.Plus.interactable=enabled&&pin.Quantity<pin.MaxQuantity;row.Remove.interactable=enabled;
                row.Batch.text=pin.IsUpgrade?T("Lvl. ","Ур. ","St. ")+pin.QualityRange:pin.IsBuilding?T("Building","Постройка","Bauwerk"):pin.Batch>1?pin.Operations+" × "+pin.Batch:"";
            }
        }
        internal void Close()=>CloseInternal(false);
        private void CloseInternal(bool preserveDialog)
        {
            if(!Opened){if(!preserveDialog)ResetSetDialog();return;}
            // End an explicit edit before destroying the TMP control.
            foreach(var row in rows)if(row.Field!=null&&row.Field.isFocused)row.Field.DeactivateInputField();
            closing=true;toolbar.ClearFilterHover();ClearRows();
            EquipmentPreview.DestroyNode(panel);panel=null;materials=null;closing=false;
            if(!preserveDialog)ResetSetDialog();
        }
        public void Dispose()=>Close();
    }
}
