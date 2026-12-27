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
    // One Core-themed window around real native cells. No cloned grid, reparented
    // controls, changed inventory coordinates, additional storage or save writes.
    internal sealed class EquipmentPreview
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Vector2 TopLeft = new Vector2(0,1);
        private static readonly MethodInfo Armor = NumberMethod(typeof(Player), "GetBodyArmor");
        private static readonly MethodInfo MaxWeight = NumberMethod(typeof(Player), "GetMaxCarryWeight");
        private static readonly MethodInfo TotalWeight = NumberMethod(typeof(Inventory), "GetTotalWeight");
        private sealed class Cell
        {
            internal RectTransform Rect;
            internal InventoryCellSkin Skin;
            internal Vector2 Original, Target;
            internal TextMeshProUGUI Quality;
            internal Graphic NativeQuality;
            internal bool QualityEnabled;
            internal Image LockIcon;
            internal SortButtonHover LockHover;
        }
        private readonly List<Cell> cells = new List<Cell>();
        private readonly Dictionary<Graphic,bool> hiddenStats = new Dictionary<Graphic,bool>();
        private readonly Action<string> log;
        private readonly Action<InventorySortMode> sort;
        private readonly Action merge;
        private readonly SortIcons sortIcons=new SortIcons();
        private RectTransform sortHost, sortBackground, sortHintFrame;
        private Image sortDivider;
        private TextMeshProUGUI sortHint;
        private int hoveredSort=-1, hoveredLock=-1;
        private readonly List<Button> sortButtons=new List<Button>();
        private readonly List<Image> sortGlyphs=new List<Image>();
        private readonly ContainerPreview container;
        private bool containerFailed;
        private RectTransform first, panel, equipmentHeading, quickHost, weightTrack, weightFill, armorCard, weightCard;
        private TextMeshProUGUI title, occupancy, armorLabel, armorText, weightLabel, weightText, quickHeading, equipTitle;
        private RectTransform parent;
        private Image nativeBackground;
        private Color originalBackground;
        private Vector2 pitch;
        private int width, rows, regular;
        private object activeGrid;
        private string revision;
        private bool reported;
        internal bool Active => cells.Count > SlotLayout.EquipmentCount && panel != null &&
            first != null && first.gameObject.activeInHierarchy;
        // The themed panel lives inside the native animated grid hierarchy.
        // Its lifetime, rather than the first item's visibility, determines
        // when it is safe to restore the graphics after closing.
        internal bool VisualsVisible => panel != null && panel.gameObject.activeInHierarchy;
        internal RectTransform QuickHost => VisualsVisible && quickHost != null && quickHost.gameObject.activeInHierarchy ? quickHost : null;
        internal EquipmentPreview(Action<string> log, Action<InventorySortMode> sort,Action merge) { this.log = log; this.sort=sort; this.merge=merge; container=new ContainerPreview(log); }

        internal static object Read(object obj, string name)
        {
            if (obj == null) return null;
            for (Type t = obj.GetType(); t != null; t = t.BaseType)
            {
                var field = t.GetField(name, Flags | BindingFlags.DeclaredOnly);
                if (field != null) return field.GetValue(obj);
            }
            return null;
        }
        internal static RectTransform Rect(object element)
        {
            if (element is Component c) return c.transform as RectTransform;
            if (element is GameObject go) return go.transform as RectTransform;
            var nested = Read(element, "m_go");
            if (nested is GameObject obj) return obj.transform as RectTransform;
            if (nested is Component comp) return comp.transform as RectTransform;
            return null;
        }


        private static MethodInfo NumberMethod(Type type, string name)
            => type.GetMethod(name, Flags, null, Type.EmptyTypes, null);

        private static bool TryNumber(MethodInfo method, object target, out float value)
        {
            value = 0;
            if (method == null) return false;
            try
            {
                value = Convert.ToSingle(method.Invoke(target,null));
                return !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0;
            }
            catch { return false; }
        }

        internal static Transform TransformOf(object value)
            => value is GameObject go ? go.transform : value is Component c ? c.transform : null;

        internal static Graphic GraphicOf(object value)
            => value is Graphic g ? g : TransformOf(value)?.GetComponent<Graphic>();

        private static void Put(RectTransform r, float x, float y, float w, float h)
            => Ui.Place(r,TopLeft,TopLeft,x,-y,w,h);

        internal static TextMeshProUGUI Text(Transform parent, TextRole role, Tone tone,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool strong = false)
        {
            var t = ModCore.UI.Text(parent,"",role,tone,alignment,false,strong);
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Min(10,t.fontSize);
            t.fontSizeMax = t.fontSize;
            return t;
        }

        internal static void FontSize(TextMeshProUGUI text,float size)
        {
            text.fontSize=size; text.fontSizeMax=size; text.fontSizeMin=Mathf.Min(10,size);
        }

        private void CreateCell(Cell cell, object element, int index)
        {
            var rect=cell.Rect;
            cell.Skin=new InventoryCellSkin(rect,element);
            // Native quality is already real item quality; replace only the known
            // native quality graphic, leaving durability, stack and hotbar indexes alone.
            cell.NativeQuality=GraphicOf(Read(element,"m_quality"));
            if (cell.NativeQuality!=null)
            {
                cell.QualityEnabled=cell.NativeQuality.enabled;
                cell.Quality=Text(rect,TextRole.Caption,Tone.Accent,TextAlignmentOptions.MidlineRight,true);
                Ui.Place(cell.Quality.rectTransform,Vector2.one,Vector2.one,-3,-2,
                    rect.rect.width*.38f,pitch.y*.24f);
            }
        }

        private void CreateWindow(InventoryGui gui, IList elements)
        {
            var u=ModCore.UI;
            panel=InventoryCellSkin.OpaqueWindow(parent,"ValheimInventory.Window");
            panel.SetAsFirstSibling();
            panel.anchorMin=panel.anchorMax=TopLeft; panel.pivot=TopLeft;
            title=Text(panel,TextRole.Title,Tone.Ink,TextAlignmentOptions.MidlineLeft,true);
            occupancy=Text(panel,TextRole.Caption,Tone.Muted,TextAlignmentOptions.MidlineLeft);
            armorCard=u.Panel(panel,"Armor metric",Surface.Card,1,false);
            armorLabel=Text(armorCard,TextRole.Caption,Tone.Muted);
            armorText=Text(armorCard,TextRole.Body,Tone.Accent,TextAlignmentOptions.MidlineRight,true);
            weightCard=u.Panel(panel,"Weight metric",Surface.Card,1,false);
            weightLabel=Text(weightCard,TextRole.Caption,Tone.Muted);
            weightText=Text(weightCard,TextRole.Body,Tone.Ink,TextAlignmentOptions.MidlineRight,true);
            weightTrack=u.Panel(weightCard,"WeightTrack",Surface.Track,1,false);
            equipTitle=Text(panel,TextRole.Caption,Tone.Muted,TextAlignmentOptions.Center,true);
            weightFill=u.Panel(weightTrack,"WeightFill",Surface.Fill,1,false);
            weightFill.GetComponent<Image>().sprite=null; // solid tint, not gold texture multiplied by red
            equipmentHeading=Ui.Node(panel,"EquipmentHeading");
            var rule=u.Rule(equipmentHeading);
            Ui.Stretch(rule,0,0,0,0);
            quickHeading=Text(panel,TextRole.Caption,Tone.Muted,TextAlignmentOptions.MidlineLeft,true);
            quickHost=Ui.Node(panel,"QuickSlots");
            sortHost=Ui.Node(panel,"Sort toolbar");
            sortBackground=InventoryCellSkin.OpaqueWindow(sortHost,"Detached sort frame");
            Ui.Stretch(sortBackground);
            CreateSortButton("Name",()=>sort(InventorySortMode.Name),"A-Z");
            CreateSortButton("Weight",()=>sort(InventorySortMode.Weight),"kg");
            CreateSortButton("Category",()=>sort(InventorySortMode.Category),"≡");
            sortDivider=Ui.Node(sortHost,"Inventory action divider").gameObject.AddComponent<Image>();
            sortDivider.raycastTarget=false;
            CreateSortButton("Combine stacks",merge,"+");
            sortHintFrame=InventoryCellSkin.OpaqueWindow(sortHost,"Sort tooltip");
            sortHint=Text(sortHintFrame,TextRole.Caption,Tone.Ink,TextAlignmentOptions.Center,true);
            Ui.Stretch(sortHint.rectTransform,3,1,3,1);
            sortHintFrame.gameObject.SetActive(false);
            for (int i=0;i<cells.Count;i++) CreateCell(cells[i],elements[i],i);
            var playerRoot=TransformOf(Read(gui,"m_player"));
            nativeBackground=playerRoot?.Find("Bkg")?.GetComponent<Image>();
            if (nativeBackground!=null)
            {
                originalBackground=nativeBackground.color;
                var color=originalBackground; color.a=0; nativeBackground.color=color;
            }
        }

        private void CreateSortButton(string name,Action action,string fallback)
        {
            Sprite icon=null;
            try { icon=sortIcons.Get(sortButtons.Count); }
            catch(Exception e) { log("Lucide icon unavailable: "+e.Message); }
            // The same Core button surface in either layout. Only the glyph
            // changes, and its tint is supplied by the active Core theme.
            var button=ModCore.UI.Button(sortHost,icon!=null?"":fallback,action);
            var index=sortButtons.Count;
            button.gameObject.name=name;
            sortButtons.Add(button);
            Image glyph=null;
            if(icon!=null)
            {
                glyph=Ui.Node(button.transform,"Lucide glyph").gameObject.AddComponent<Image>();
                glyph.sprite=icon;
                glyph.raycastTarget=false;
                glyph.preserveAspect=true;
            }
            sortGlyphs.Add(glyph);
            var hover=button.gameObject.AddComponent<SortButtonHover>();
            hover.Changed=inside=>
            {
                if(inside) hoveredSort=index;
                else if(hoveredSort==index) hoveredSort=-1;
            };
        }

        private string SortDescription(int index)
        {
            switch(index)
            {
                case 0: return ModCore.Translate("Sort by name","По имени","Nach Name");
                case 1: return ModCore.Translate("Heaviest first","Сначала тяжёлые","Schwerste zuerst");
                case 2: return ModCore.Translate("Sort by item type","По типу предмета","Nach Gegenstandstyp");
                default: return ModCore.Translate("Combine stacks","Объединить стаки","Stapel zusammenführen");
            }
        }

        private void LayoutSort(InventoryWindowLayout geometry,float dx,float dy,bool canSort,bool canMerge)
        {
            Put(sortHost,geometry.SortX,geometry.SortY,geometry.SortWidth,geometry.SortHeight);
            sortBackground.gameObject.SetActive(!geometry.ShowEquipment);
            // Draw the same subtle Core-themed line between functional groups
            // in either orientation, without intercepting drag, hover or clicks.
            var dividerColor=ModCore.UI.C(Tone.Border);
            sortDivider.color=dividerColor;
            float dividerCross=(geometry.SortSize-geometry.SortDividerLength)*.5f;
            if(geometry.ShowEquipment)
                Put(sortDivider.rectTransform,geometry.SortButtonX+geometry.SortDividerOffset,
                    geometry.SortButtonY+dividerCross,geometry.SortDividerThickness,geometry.SortDividerLength);
            else
                Put(sortDivider.rectTransform,geometry.SortButtonX+dividerCross,
                    geometry.SortButtonY+geometry.SortDividerOffset,geometry.SortDividerLength,geometry.SortDividerThickness);
            var center=new Vector2(.5f,.5f);
            for(int i=0;i<sortButtons.Count;i++)
            {
                var button=sortButtons[i];
                float offset=geometry.SortButtonOffset(i);
                float x=geometry.SortButtonX+(geometry.ShowEquipment?offset:0);
                float y=geometry.SortButtonY+(geometry.ShowEquipment?0:offset);
                Put((RectTransform)button.transform,x,y,geometry.SortSize,geometry.SortSize);
                bool enabled=i==InventoryWindowLayout.MergeButtonIndex?canMerge:canSort;
                button.interactable=enabled;
                var icon=sortGlyphs[i];
                if(icon!=null)
                {
                    float size=geometry.SortSize*.68f;
                    Ui.Place(icon.rectTransform,center,center,0,0,size,size);
                    icon.color=ModCore.UI.C(enabled?Tone.Ink:Tone.Muted);
                }
                else
                {
                    var label=button.GetComponentInChildren<TextMeshProUGUI>();
                    if(label!=null) FontSize(label,Mathf.Min(dy*.20f,geometry.SortSize*.36f));
                }
            }
            bool hint=hoveredSort>=0 && hoveredSort<sortButtons.Count &&
                (hoveredSort==InventoryWindowLayout.MergeButtonIndex?canMerge:canSort);
            sortHintFrame.gameObject.SetActive(hint);
            if(!hint) return;
            Ui.Set(sortHint,SortDescription(hoveredSort));
            FontSize(sortHint,dy*.17f);
            if(geometry.ShowEquipment)
            {
                float width=Mathf.Min(geometry.SortWidth,dx*2.9f);
                float hintHeight=Mathf.Min(dy*.24f,geometry.SortButtonY-dy*.02f);
                Put(sortHintFrame,geometry.SortWidth-width,geometry.SortButtonY-hintHeight-dy*.02f,width,hintHeight);
            }
            else
            {
                float y=geometry.SortButtonY+geometry.SortButtonOffset(hoveredSort);
                Put(sortHintFrame,geometry.SortWidth+dx*.06f,y+(geometry.SortSize-dy*.36f)*.5f,
                    dx*2.9f,dy*.36f);
            }
        }

        private void HideStat(InventoryGui gui,string name,string field)
        {
            var root=TransformOf(Read(gui,"m_player"));
            var group=root?.Find(name);
            if (group!=null)
                foreach (var graphic in group.GetComponentsInChildren<Graphic>(true)) HideGraphic(graphic);
            else HideGraphic(GraphicOf(Read(gui,field)));
        }

        private void HideGraphic(Graphic graphic)
        {
            if (graphic==null) return;
            if (!hiddenStats.ContainsKey(graphic)) hiddenStats.Add(graphic,graphic.enabled);
            graphic.enabled=false;
        }

        private void ClearLockVisual(Cell cell)
        {
            if(cell.LockHover!=null)
            {
                cell.LockHover.Changed=null;
                UnityEngine.Object.Destroy(cell.LockHover);
                cell.LockHover=null;
            }
            if(cell.LockIcon!=null)
            {
                DestroyNode(cell.LockIcon.rectTransform);
                cell.LockIcon=null;
            }
        }

        private void UpdateLockVisual(Cell cell,int index,bool enabled,bool locked)
        {
            if(!enabled)
            {
                if(hoveredLock==index) hoveredLock=-1;
                ClearLockVisual(cell);
                return;
            }
            if(cell.LockHover==null)
            {
                cell.LockHover=cell.Rect.gameObject.AddComponent<SortButtonHover>();
                cell.LockHover.Changed=inside=>
                {
                    if(inside) hoveredLock=index;
                    else if(hoveredLock==index) hoveredLock=-1;
                };
            }
            if(locked && cell.LockIcon==null)
            {
                var icon=Ui.Node(cell.Rect,"Manually locked cell").gameObject.AddComponent<Image>();
                icon.sprite=sortIcons.Get(SortIcons.LockIndex);
                icon.raycastTarget=false; icon.preserveAspect=true;
                var shadow=icon.gameObject.AddComponent<Outline>();
                shadow.effectColor=new Color(0,0,0,.8f);
                shadow.effectDistance=new Vector2(1,-1);
                cell.LockIcon=icon;
            }
            if(cell.LockIcon==null) return;
            cell.LockIcon.gameObject.SetActive(locked);
            if(!locked) return;
            float size=Mathf.Min(cell.Rect.rect.width,cell.Rect.rect.height)*.22f;
            // Right-hand corner, lifted above the native bottom stack count.
            // Avoid the top-right quality number and bottom durability bar.
            var lowerRight=new Vector2(1f,0f);
            Ui.Place(cell.LockIcon.rectTransform,lowerRight,lowerRight,
                -cell.Rect.rect.width*.05f,cell.Rect.rect.height*.24f,size,size);
            cell.LockIcon.color=ModCore.UI.C(Tone.Accent);
            cell.LockIcon.rectTransform.SetAsLastSibling();
        }

        internal void ToggleHoveredLock(Player player,ManualSlotLocks locks,bool showEquipment)
        {
            if(!Active || hoveredLock<0 || hoveredLock>=cells.Count || player==null || locks==null || !locks.Enabled) return;
            var inv=player.GetInventory();
            if(inv==null || inv.GetWidth()!=width || inv.GetHeight()!=rows ||
                !ReferenceEquals(activeGrid,Read(InventoryGui.instance,"m_playerGrid"))) return;
            if(locks.Toggle(inv,hoveredLock,showEquipment))
                log("Manual slot lock toggled at ("+(hoveredLock%width+1)+","+(hoveredLock/width+1)+").");
        }

        internal void Tick(Player player, QuickSlots quickSlots,bool canSort,bool canMerge,bool showEquipment,int sortSize,ManualSlotLocks locks)
        {
            var inv=player.GetInventory(); var gui=InventoryGui.instance;
            if (inv==null || gui==null) { Restore(); return; }
            object grid=Read(gui,"m_playerGrid");
            if (!(Read(grid,"m_elements") is IList elements))
            {
                Restore();
                if (!reported) { reported=true; log("Native player grid not available; unified window skipped."); }
                return;
            }
            int w=inv.GetWidth(), h=inv.GetHeight();
            if (w<4 || h<3 || elements.Count!=w*h) { Restore(); return; }
            var a=Rect(elements[0]); var b=Rect(elements[1]); var c=Rect(elements[w]);
            if (a==null || b==null || c==null || !a.gameObject.activeInHierarchy || !(a.parent is RectTransform p))
            { Restore(); return; }
            var step=new Vector2(b.anchoredPosition.x-a.anchoredPosition.x,a.anchoredPosition.y-c.anchoredPosition.y);
            // At least the first two cells and first cell of row 2 must still be ordinary.
            if (step.x<20 || step.y<20 || step.x>200 || step.y>200 || w*h-SlotLayout.EquipmentCount<=w)
            { Restore(); return; }
            bool same=ReferenceEquals(activeGrid,grid) && first==a && width==w && rows==h &&
                Vector2.Distance(step,pitch)<.1f && revision==ModCore.Revision && cells.Count==elements.Count;
            if (same)
                for (int i=0;i<cells.Count;i++) if (cells[i].Rect!=Rect(elements[i])) { same=false; break; }
            if (!same)
            {
                bool wasActive=cells.Count>0;
                Restore();
                // Destroyed UI objects are removed at the end of the frame. Rebuild
                // on the next tick rather than reusing a pending-destruction CanvasGroup.
                if (wasActive) return;
                var origin=a.anchoredPosition;
                for (int i=0;i<elements.Count;i++)
                {
                    var r=Rect(elements[i]);
                    if (r==null || r.parent!=p || r.anchorMin!=a.anchorMin || r.anchorMax!=a.anchorMax ||
                        Vector2.Distance(r.anchoredPosition,origin+new Vector2(i%w*step.x,-(i/w)*step.y))>3f) return;
                }
                activeGrid=grid; first=a; parent=p; width=w; rows=h; pitch=step;
                revision=ModCore.Revision;
                for (int i=0;i<elements.Count;i++)
                {
                    var r=Rect(elements[i]);
                    cells.Add(new Cell { Rect=r, Original=r.anchoredPosition, Target=r.anchoredPosition });
                }
                CreateWindow(gui,elements);
                log($"Unified inventory: {w}x{h}; native controls retained; equipment sidebar {(showEquipment?"visible":"hidden")}.");
            }
            int quickCount=showEquipment?(quickSlots?.Count??0):0;
            var geometry=new InventoryWindowLayout(w,h,step.x,step.y,a.rect.width,a.rect.height,quickCount,showEquipment,sortSize);
            regular=geometry.RegularCapacity;
            int used=0;
            var boundKeys=quickSlots?.BoundKeys(inv);
            var lockedCells=locks!=null && locks.Enabled?new HashSet<int>(locks.Cells(inv,showEquipment)):null;
            for (int i=0;i<cells.Count;i++)
            {
                var cell=cells[i]; var item=inv.GetItemAt(i%w,i/w);
                if (i<regular && item!=null) used++;
                if (cell.Quality!=null && cell.NativeQuality!=null)
                {
                    cell.NativeQuality.enabled=false;
                    Ui.Set(cell.Quality,item!=null && item.m_shared!=null && (item.m_shared.m_maxQuality>1 || item.m_quality>1)
                        ? item.m_quality.ToString() : "");
                }
                UpdateLockVisual(cell,i,lockedCells!=null && i<regular,lockedCells!=null && lockedCells.Contains(i));
                cell.Skin.Set(i<regular && boundKeys!=null && boundKeys.ContainsKey(i),
                    item!=null && (player.IsItemEquiped(item) || item.m_equipped));
            }
            // Start from the original ordinary grid. Only move down when the new
            // header would otherwise extend above the root canvas.
            var local=a.localPosition;
            var appliedOffset=a.anchoredPosition-cells[0].Original;
            var originalLocal=new Vector2(local.x-appliedOffset.x,local.y-appliedOffset.y);
            float left=originalLocal.x+a.rect.xMin-geometry.Padding;
            float top=originalLocal.y+a.rect.yMax+geometry.HeaderHeight+geometry.Padding;
            float shift=0;
            var canvas=a.GetComponentInParent<Canvas>();
            if (canvas!=null && canvas.rootCanvas.transform is RectTransform canvasRect)
            {
                var upper=parent.InverseTransformPoint(canvasRect.TransformPoint(new Vector3(0,canvasRect.rect.yMax,0))).y;
                shift=Mathf.Min(0,upper-top-geometry.Padding);
            }
            panel.localPosition=new Vector3(left,top+shift,0);
            panel.sizeDelta=new Vector2(geometry.Width,geometry.Height);
            float pad=geometry.Padding, dy=step.y, dx=step.x;
            // Single compact header: title, count, weight, armor and equipment.
            float armorWidth=geometry.ArmorWidth, weightWidth=geometry.WeightWidth;
            float weightX=pad+geometry.GridWidth-armorWidth-weightWidth-dx*.12f;
            float armorX=weightX+weightWidth+dx*.12f;
            float countW=Mathf.Min(dx*.94f,Mathf.Max(dx*.54f,(weightX-pad)*.30f));
            float titleMax=Mathf.Max(dx*.50f,weightX-pad-countW-dx*.20f);
            FontSize(title,dy*.32f); FontSize(occupancy,dy*.18f);
            Ui.Set(title,ModCore.Translate("Inventory","Инвентарь","Inventar"));
            Ui.Set(occupancy,used+"/"+regular);
            float titleW=Mathf.Min(titleMax,title.GetPreferredValues(title.text).x+dx*.06f);
            Put(title.rectTransform,pad,pad,titleW,dy*.42f);
            Put(occupancy.rectTransform,pad+titleW+dx*.10f,pad,countW,dy*.42f);
            Put(weightCard,weightX,pad,weightWidth,dy*.43f);
            Put(armorCard,armorX,pad,armorWidth,dy*.43f);
            FontSize(armorLabel,dy*.16f); FontSize(armorText,dy*.25f);
            FontSize(weightLabel,dy*.16f); FontSize(weightText,dy*.22f);
            Put(armorLabel.rectTransform,dx*.10f,0,armorWidth*.50f,dy*.43f);
            Put(armorText.rectTransform,armorWidth*.52f,0,armorWidth*.40f,dy*.43f);
            Put(weightLabel.rectTransform,dx*.10f,0,weightWidth*.33f,dy*.27f);
            Put(weightText.rectTransform,weightWidth*.34f,0,weightWidth*.60f,dy*.27f);
            Put(weightTrack,dx*.10f,dy*.30f,weightWidth-dx*.20f,dy*.08f);
            Ui.Set(armorLabel,ModCore.Translate("Armor","Защита","Rüstung"));
            Ui.Set(weightLabel,ModCore.Translate("Weight","Вес","Gewicht"));
            if (TryNumber(Armor,player,out float armor))
            {
                Ui.Set(armorText,armor.ToString("0.#"));
                armorCard.gameObject.SetActive(true);
                HideStat(gui,"Armor","m_armor");
            }
            else armorCard.gameObject.SetActive(false);
            if (TryNumber(TotalWeight,inv,out float weight) && TryNumber(MaxWeight,player,out float maxWeight) && maxWeight>0)
            {
                Ui.Set(weightText,weight.ToString("0.#")+"/"+maxWeight.ToString("0.#"));
                weightCard.gameObject.SetActive(true);
                float fraction=InventoryWindowLayout.WeightFraction(weight,maxWeight);
                Put(weightFill,0,0,weightTrack.rect.width*fraction,weightTrack.rect.height);
                weightFill.gameObject.SetActive(fraction>0);
                bool overloaded=InventoryWindowLayout.Overweight(weight,maxWeight);
                var red=new Color(.94f,.16f,.12f,1f);
                weightFill.GetComponent<Image>().color=overloaded?red:ModCore.UI.C(Tone.Accent);
                weightText.color=overloaded?(Mathf.Repeat(Time.unscaledTime,1f)<.5f?red:new Color(.65f,.14f,.10f,1f)):ModCore.UI.C(Tone.Ink);
                HideStat(gui,"Weight","m_weight");
            }
            else weightCard.gameObject.SetActive(false);
            equipTitle.gameObject.SetActive(showEquipment);
            equipmentHeading.gameObject.SetActive(showEquipment);
            if(showEquipment)
            {
                FontSize(equipTitle,dy*.19f);
                Put(equipTitle.rectTransform,pad+geometry.SidebarLeft,pad,geometry.SidebarWidth,dy*.42f);
                Ui.Set(equipTitle,ModCore.Translate("Equipment","Экипировка","Ausrüstung"));
                Put(equipmentHeading,pad+geometry.GridWidth+dx*.20f,geometry.HeaderHeight+pad,1,geometry.BodyHeight);
            }
            for (int i=0;i<cells.Count;i++)
            {
                var cell=cells[i];
                if (i<regular) cell.Target=cell.Original+new Vector2(0,shift);
                else
                {
                    int slot=i-regular;
                    cell.Target=cells[0].Original+new Vector2(geometry.EquipmentLeft+(slot%2)*dx,shift-(slot/2)*geometry.EquipmentStep);
                }
                cell.Rect.anchoredPosition=cell.Target;
            }
            quickHost.gameObject.SetActive(quickCount>0);
            quickHeading.gameObject.SetActive(quickCount>0);
            if (quickCount>0)
            {
                Put(quickHeading.rectTransform,pad+geometry.SidebarLeft,geometry.QuickTop-dy*.27f,
                    geometry.SidebarWidth,dy*.25f);
                FontSize(quickHeading,dy*.19f);
                Ui.Set(quickHeading,ModCore.Translate("Quick slots","Быстрые слоты","Schnellplätze"));
                Put(quickHost,pad+geometry.SidebarLeft,geometry.QuickTop,geometry.SidebarWidth,geometry.QuickHeight);
            }
            LayoutSort(geometry,dx,dy,canSort,canMerge);
            if (!containerFailed)
            {
                try { container.Tick(gui,panel,geometry,dx,dy); }
                catch (Exception e)
                {
                    container.Restore(); containerFailed=true;
                    log("Container UI skipped; restored native container: "+e.Message);
                }
            }
        }

        internal static void DestroyNode(Component node)
        {
            if (node==null) return;
            node.gameObject.SetActive(false); UnityEngine.Object.Destroy(node.gameObject);
        }

        internal void Dispose() { Restore(); sortIcons.Dispose(); }

        internal void Restore()
        {
            container.Restore();
            foreach (var cell in cells)
            {
                if (cell.Rect!=null && Vector2.Distance(cell.Rect.anchoredPosition,cell.Target)<.1f)
                    cell.Rect.anchoredPosition=cell.Original;
                if (cell.NativeQuality!=null) cell.NativeQuality.enabled=cell.QualityEnabled;
                ClearLockVisual(cell);
                cell.Skin?.Restore(); DestroyNode(cell.Quality);
            }
            foreach (var entry in hiddenStats) if (entry.Key!=null) entry.Key.enabled=entry.Value;
            hiddenStats.Clear();
            if (nativeBackground!=null) nativeBackground.color=originalBackground;
            nativeBackground=null;
            DestroyNode(panel);
            panel=null; quickHost=null; first=null; activeGrid=null; cells.Clear();
            sortButtons.Clear(); sortGlyphs.Clear(); hoveredSort=-1; hoveredLock=-1;
            sortHost=null; sortBackground=null; sortHintFrame=null; sortHint=null; sortDivider=null;
        }
    }
}
