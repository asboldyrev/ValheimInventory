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
    internal sealed class CraftPinPanel : IDisposable
    {
        private const float Pad=7,Head=29,RowHeight=42,Foot=27,MaterialRowHeight=30,MaterialHead=17,NoteHeight=22;
        private readonly RectTransform root;
        private readonly CraftSearchBar toolbar;
        private readonly CraftSearchInputGuard guard;
        private readonly CraftPinPreferences preferences;
        private readonly Func<bool> canEdit;
        private RectTransform panel;
        private TMP_Text recipeTabText,materialTabText,pageLabel;
        private Button previous,next,recipeTab,materialTab;
        private bool resourceView;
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
        {this.root=root;this.toolbar=toolbar;this.guard=guard;this.preferences=preferences;this.canEdit=canEdit;}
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
            }
            if(hint!=null)b.gameObject.AddComponent<SortButtonHover>().Changed=on=>toolbar.FilterHover(rect,()=>hint,on);
            return b;
        }
        private bool Geometry(out float w,out int count)
        {
            w=root!=null?Mathf.Min(324,root.rect.width-12):0;
            count=root!=null?Mathf.Clamp(Mathf.FloorToInt((root.rect.height-100-Head-Foot-2*Pad)/RowHeight),0,5):0;
            return w>=240&&count>=1;
        }
        internal void Toggle()
        {
            if(Opened){Close();return;}
            if(!canEdit()||!Geometry(out width,out capacity))return;
            toolbar.ClearFilterHover();toolbar.Blur();page=0;Build();
        }
        private void Build()
        {
            panel=InventoryCellSkin.OpaqueWindow(root,"ValheimInventory.RecipePins");
            panel.SetAsLastSibling();panel.GetComponent<Image>().raycastTarget=true;
            var parentCanvas=root.GetComponentInParent<Canvas>();
            if(parentCanvas!=null)
            {
                var baseCanvas=parentCanvas.rootCanvas;
                var layer=panel.gameObject.AddComponent<Canvas>();layer.overrideSorting=true;layer.sortingLayerID=baseCanvas.sortingLayerID;
                int order=baseCanvas.sortingOrder;
                foreach(var c in root.GetComponentsInChildren<Canvas>(true))
                    if(c!=layer&&c.isActiveAndEnabled&&c.sortingLayerID==layer.sortingLayerID)order=Mathf.Max(order,c.sortingOrder);
                layer.sortingOrder=Mathf.Min(32767,order+1);
                panel.gameObject.AddComponent<GraphicRaycaster>();
            }
            float tabWidth=(width-2*Pad-24-9)/2;
            recipeTab=Tab(Pad,tabWidth,()=>SwitchView(false),out recipeTabText);
            materialTab=Tab(Pad+tabWidth+3,tabWidth,()=>SwitchView(true),out materialTabText);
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
            recipeTabText.text=T("Recipes","Рецепты","Rezepte")+" ("+keys.Length+")";
            materialTabText.text=T("Materials","Ресурсы","Material");
            TintTab(recipeTab,recipeTabText,!resourceView);
            TintTab(materialTab,materialTabText,resourceView);
        }
        private static void TintTab(Button button,TMP_Text label,bool selected)
        {
            var colors=button.colors;
            colors.normalColor=selected?Color.Lerp(Color.white,ModCore.UI.C(Tone.Accent),.55f):Color.white;
            colors.selectedColor=colors.normalColor;
            button.colors=colors;label.color=ModCore.UI.C(selected?Tone.Accent:Tone.Ink);
        }
        private void SwitchView(bool resources)
        {
            if(!Opened||resourceView==resources)return;
            foreach(var row in rows)if(row.Field!=null&&row.Field.isFocused)row.Field.DeactivateInputField();
            resourceView=resources;page=0;Rebuild();
        }
        private void Move(int delta)
        {
            if(!Opened||!resourceView&&!canEdit())return;
            page=Mathf.Clamp(page+delta,0,PageCount-1);Rebuild();
        }
        private int ResourceCapacity=>Math.Max(1,Math.Min(6,Mathf.FloorToInt((capacity*RowHeight-MaterialHead-(materials?.Omitted.Count>0?NoteHeight:0))/MaterialRowHeight)));
        private int PageCount
        {
            get
            {
                int count=resourceView?materials?.Items.Count??0:preferences.Pins.Items.Count;
                int perPage=resourceView?ResourceCapacity:Math.Max(1,capacity);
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
        }
        private static string LocalName(string name)
            =>Localization.instance!=null?Localization.instance.Localize(name??""):name??"";
        private void Rebuild(NativeCraftMaterials snapshot=null)
        {
            if(!Opened)return;
            closing=true;toolbar.ClearFilterHover();ClearRows();closing=false;
            keys=preferences.Pins.Items.Select(p=>p.Key).ToArray();
            language=ModCore.CurrentLanguage;
            if(resourceView)
            {
                materials=snapshot??NativeCraftMaterials.Calculate(preferences.Pins,Player.m_localPlayer?.GetInventory());
                nextMaterialCheck=Time.realtimeSinceStartup+.25f;
            }
            else materials=null;
            page=Mathf.Clamp(page,0,PageCount-1);
            UpdateTabs();
            if(resourceView){BuildResources();return;}
            var recipes=NativeCraftMaterials.Recipes();
            var visible=preferences.Pins.Items.Skip(page*capacity).Take(capacity).ToArray();
            float footer=Pad+Head+Math.Max(1,visible.Length)*RowHeight;
            float height=footer+Foot+Pad;
            // Keep the title/recipe list available; this explicit overlay
            // occupies the right-hand details only while being managed.
            Place(panel,root.rect.width-width-6,root.rect.height-height-6,width,height);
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
                recipes.TryGetValue(key,out var recipe);
                var art=Ui.Node(row.Root,"Item").gameObject.AddComponent<Image>();
                art.sprite=recipe!=null&&recipe.m_item!=null?recipe.m_item.m_itemData.GetIcon():null;
                art.enabled=art.sprite!=null;art.preserveAspect=true;art.raycastTarget=false;Place(art.rectTransform,0,4,30,30);
                float right=w-24;
                row.Remove=IconButton(row.Root,"Remove pin",SortIcons.ClearIndex,right,7,24,()=>{if(canEdit())preferences.Remove(key);});
                float plus=right-27;
                row.Plus=IconButton(row.Root,"One more batch",SortIcons.PlusIndex,plus,7,24,()=>{if(canEdit())preferences.Adjust(key,1);});
                float inputX=plus-61;
                row.Field=ModCore.UI.TextInput(row.Root,pin.Quantity.ToString(CultureInfo.InvariantCulture),null,"",58,24);
                Place((RectTransform)row.Field.transform,inputX,7,58,24);
                row.Field.contentType=TMP_InputField.ContentType.IntegerNumber;
                row.Field.characterLimit=10;
                row.Field.textComponent.alignment=TextAlignmentOptions.Center;
                row.Field.textComponent.fontSize=13;
                guard.Bind(row.Field);
                row.Field.onEndEdit.AddListener(value=>
                {
                    if(!closing&&Opened&&canEdit()&&long.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out long quantity))
                        preferences.Quantity(key,quantity);
                    var current=preferences.Pins.Find(key);
                    if(row.Field!=null&&current!=null)row.Field.SetTextWithoutNotify(current.Quantity.ToString(CultureInfo.InvariantCulture));
                });
                float minus=inputX-27;
                row.Minus=IconButton(row.Root,"One less batch",SortIcons.MinusIndex,minus,7,24,()=>{if(canEdit())preferences.Adjust(key,-1);});
                float nameX=art.enabled?34:0;
                float nameWidth=Mathf.Max(22,minus-nameX-4);
                string name=LocalName(recipe!=null&&recipe.m_item!=null?recipe.m_item.m_itemData.m_shared.m_name:pin.Name);
                if(string.IsNullOrEmpty(name))name=Uri.UnescapeDataString(key.Split('|')[1]);
                row.Name=Label(row.Root,name,nameX,0,nameWidth,21,TextAlignmentOptions.MidlineLeft);
                // When a long title is clipped, retain its full localized name in the shared tooltip.
                var area=Ui.Node(row.Root,"Recipe label hover");
                Place(area,nameX,0,nameWidth,21);var hit=area.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,0);hit.raycastTarget=true;
                area.gameObject.AddComponent<SortButtonHover>().Changed=on=>toolbar.FilterHover(area,()=>name,on);
                row.Batch=Label(row.Root,"",nameX,20,nameWidth,15,TextAlignmentOptions.MidlineLeft);
                row.Batch.color=ModCore.UI.C(Tone.Muted);
                rows.Add(row);
            }
            PlaceFooter(footer);
            Update(true);
        }
        private void PlaceFooter(float footer)
        {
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
            Place(panel,root.rect.width-width-6,root.rect.height-height-6,width,height);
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
            previous.interactable=(resourceView||enabled)&&page>0;
            next.interactable=(resourceView||enabled)&&page<PageCount-1;
            pageLabel.text=(page+1)+" / "+PageCount;
        }
        internal void Update(bool enabled)
        {
            if(!Opened)return;
            if(!root.gameObject.activeInHierarchy||!Geometry(out float w,out int count)){Close();return;}
            if(Mathf.Abs(w-width)>.5f||count!=capacity)
            {Close();width=w;capacity=count;if(enabled)Build();return;}
            if(!keys.SequenceEqual(preferences.Pins.Items.Select(p=>p.Key))||language!=ModCore.CurrentLanguage){Rebuild();return;}
            UpdatePageButtons(enabled);
            if(resourceView)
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
                string quantity=pin.Quantity.ToString(CultureInfo.InvariantCulture);
                if(!row.Field.isFocused&&row.Field.text!=quantity)row.Field.SetTextWithoutNotify(quantity);
                row.Field.interactable=enabled;row.Minus.interactable=enabled&&pin.Operations>1;
                row.Plus.interactable=enabled&&pin.Operations<pin.MaxOperations;row.Remove.interactable=enabled;
                row.Batch.text=pin.Batch>1?pin.Operations+" × "+pin.Batch:"";
            }
        }
        internal void Close()
        {
            if(!Opened)return;
            // End an explicit edit before destroying the TMP control.
            foreach(var row in rows)if(row.Field!=null&&row.Field.isFocused)row.Field.DeactivateInputField();
            closing=true;toolbar.ClearFilterHover();ClearRows();
            EquipmentPreview.DestroyNode(panel);panel=null;materials=null;closing=false;
        }
        public void Dispose()=>Close();
    }
}
