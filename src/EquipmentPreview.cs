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
        private static readonly string[] En = { "Head", "Chest", "Legs", "Cape", "Utility", "Trinket" };
        private static readonly string[] Ru = { "Голова", "Тело", "Ноги", "Плащ", "Аксессуар", "Безделушка" };
        private static readonly string[] De = { "Kopf", "Brust", "Beine", "Umhang", "Zubehör", "Schmuck" };
        private static readonly Vector2 TopLeft = new Vector2(0,1);
        private static readonly MethodInfo Armor = NumberMethod(typeof(Player), "GetBodyArmor");
        private static readonly MethodInfo MaxWeight = NumberMethod(typeof(Player), "GetMaxCarryWeight");
        private static readonly MethodInfo TotalWeight = NumberMethod(typeof(Inventory), "GetTotalWeight");
        private static readonly MethodInfo Gamepad = typeof(ZInput).GetMethod("IsGamepadActive",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
        private sealed class Cell
        {
            internal RectTransform Rect;
            internal InventoryCellSkin Skin;
            internal Vector2 Original, Target;
            internal TextMeshProUGUI Label, Quality;
            internal Graphic NativeQuality;
            internal bool QualityEnabled;
            internal CanvasGroup Group;
            internal bool OwnGroup, GroupHidden, Interactable, Blocks;
            internal float Alpha;
        }
        private readonly List<Cell> cells = new List<Cell>();
        private readonly Dictionary<Graphic,bool> hiddenStats = new Dictionary<Graphic,bool>();
        private readonly Action<string> log;
        private readonly ContainerPreview container;
        private bool containerFailed;
        private RectTransform first, panel, equipmentHeading, quickHost, weightTrack, weightFill, armorCard, weightCard;
        private TextMeshProUGUI title, occupancy, armorLabel, armorText, weightLabel, weightText, foldText, quickHeading, equipTitle;
        private RectTransform parent;
        private Button fold;
        private Image nativeBackground;
        private Color originalBackground;
        private Vector2 pitch;
        private int width, rows, regular;
        private object activeGrid;
        private string revision;
        private bool collapseRequested, reported;
        internal bool Active => cells.Count > SlotLayout.EquipmentCount && panel != null &&
            first != null && first.gameObject.activeInHierarchy;
        internal RectTransform QuickHost => Active && quickHost != null && quickHost.gameObject.activeInHierarchy ? quickHost : null;
        internal EquipmentPreview(Action<string> log) { this.log = log; container=new ContainerPreview(log); }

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

        private static bool GamepadActive()
        {
            try { return Gamepad != null && Gamepad.Invoke(null,null) is bool active && active; }
            catch { return false; }
        }

        internal static Transform TransformOf(object value)
            => value is GameObject go ? go.transform : value is Component c ? c.transform : null;

        internal static Graphic GraphicOf(object value)
            => value is Graphic g ? g : TransformOf(value)?.GetComponent<Graphic>();

        private static void Put(RectTransform r, float x, float y, float w, float h)
            => Ui.Place(r,TopLeft,TopLeft,x,-y,w,h);

        private static TextMeshProUGUI Text(Transform parent, TextRole role, Tone tone,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool strong = false)
        {
            var t = ModCore.UI.Text(parent,"",role,tone,alignment,false,strong);
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Min(10,t.fontSize);
            t.fontSizeMax = t.fontSize;
            return t;
        }

        private static void FontSize(TextMeshProUGUI text,float size)
        {
            text.fontSize=size; text.fontSizeMax=size; text.fontSizeMin=Mathf.Min(10,size);
        }

        private void CreateCell(Cell cell, object element, int index)
        {
            var rect=cell.Rect;
            cell.Skin=new InventoryCellSkin(rect,element);
            if (index >= regular)
            {
                // Place captions in the window, not inside the native cell's
                // potentially clipped visual hierarchy.
                cell.Label=Text(panel,TextRole.Caption,Tone.Muted,TextAlignmentOptions.Center);
                FontSize(cell.Label,pitch.y*.15f);
                cell.Group=rect.GetComponent<CanvasGroup>();
                if (cell.Group==null) { cell.Group=rect.gameObject.AddComponent<CanvasGroup>(); cell.OwnGroup=true; }
            }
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
            occupancy=Text(panel,TextRole.Caption,Tone.Muted,TextAlignmentOptions.Center);
            fold=u.Button(panel,"",()=>collapseRequested=!collapseRequested);
            foldText=fold.GetComponentInChildren<TextMeshProUGUI>(true);
            if (foldText!=null) { foldText.enableAutoSizing=true; foldText.fontSizeMin=10; foldText.fontSizeMax=foldText.fontSize; }
            armorCard=u.Panel(panel,"Armor metric",Surface.Card,1,false);
            armorLabel=Text(armorCard,TextRole.Caption,Tone.Muted);
            armorText=Text(armorCard,TextRole.Body,Tone.Accent,TextAlignmentOptions.MidlineRight,true);
            weightCard=u.Panel(panel,"Weight metric",Surface.Card,1,false);
            weightLabel=Text(weightCard,TextRole.Caption,Tone.Muted);
            weightText=Text(weightCard,TextRole.Body,Tone.Ink,TextAlignmentOptions.MidlineRight,true);
            weightTrack=u.Panel(weightCard,"WeightTrack",Surface.Track,1,false);
            equipTitle=Text(panel,TextRole.Caption,Tone.Muted,TextAlignmentOptions.Center,true);
            weightFill=u.Panel(weightTrack,"WeightFill",Surface.Fill,1,false);
            equipmentHeading=Ui.Node(panel,"EquipmentHeading");
            var rule=u.Rule(equipmentHeading);
            Ui.Stretch(rule,0,0,0,0);
            quickHeading=Text(panel,TextRole.Caption,Tone.Muted,TextAlignmentOptions.MidlineLeft,true);
            quickHost=Ui.Node(panel,"QuickSlots");
            for (int i=0;i<cells.Count;i++) CreateCell(cells[i],elements[i],i);
            var playerRoot=TransformOf(Read(gui,"m_player"));
            nativeBackground=playerRoot?.Find("Bkg")?.GetComponent<Image>();
            if (nativeBackground!=null)
            {
                originalBackground=nativeBackground.color;
                var color=originalBackground; color.a=0; nativeBackground.color=color;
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

        private void SetHidden(Cell cell, bool hidden)
        {
            if (cell.Group==null) return;
            if (hidden && !cell.GroupHidden)
            {
                cell.Alpha=cell.Group.alpha; cell.Interactable=cell.Group.interactable; cell.Blocks=cell.Group.blocksRaycasts;
                cell.GroupHidden=true;
            }
            if (hidden)
            {
                cell.Group.alpha=0; cell.Group.interactable=false; cell.Group.blocksRaycasts=false;
            }
            else if (cell.GroupHidden)
            {
                cell.Group.alpha=cell.Alpha; cell.Group.interactable=cell.Interactable; cell.Group.blocksRaycasts=cell.Blocks;
                cell.GroupHidden=false;
            }
        }

        internal void Tick(Player player, QuickSlots quickSlots)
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
                regular=new SlotLayout(w,h).RegularCapacity;
                revision=ModCore.Revision;
                for (int i=0;i<elements.Count;i++)
                {
                    var r=Rect(elements[i]);
                    cells.Add(new Cell { Rect=r, Original=r.anchoredPosition, Target=r.anchoredPosition });
                }
                CreateWindow(gui,elements);
                log($"Unified inventory: {w}x{h}; {regular} regular + 6 equipment cells; native controls retained.");
            }
            int used=0; bool overflow=false;
            var boundKeys=quickSlots?.BoundKeys(inv);
            for (int i=0;i<cells.Count;i++)
            {
                var cell=cells[i]; var item=inv.GetItemAt(i%w,i/w);
                if (i<regular && item!=null) used++;
                if (i>=regular && item!=null &&
                    (EquipmentArrange.EquipmentKind(item)!=i-regular || (!player.IsItemEquiped(item) && !item.m_equipped)))
                    overflow=true;
                if (cell.Quality!=null && cell.NativeQuality!=null)
                {
                    cell.NativeQuality.enabled=false;
                    Ui.Set(cell.Quality,item!=null && item.m_shared!=null && (item.m_shared.m_maxQuality>1 || item.m_quality>1)
                        ? item.m_quality.ToString() : "");
                }
                cell.Skin.Set(i<regular && boundKeys!=null && boundKeys.ContainsKey(i),
                    item!=null && (player.IsItemEquiped(item) || item.m_equipped));
            }
            bool dragging=Read(gui,"m_dragGo") is UnityEngine.Object drag && drag!=null;
            bool collapsed=InventoryWindowLayout.MayCollapse(collapseRequested,dragging,GamepadActive(),overflow);
            int quickCount=quickSlots?.Count??0;
            var geometry=new InventoryWindowLayout(w,h,step.x,step.y,a.rect.width,a.rect.height,collapsed,quickCount);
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
            // Titles are intentionally larger than metric labels, and metric cards
            // have fixed pitch-relative widths regardless of equipment visibility.
            float foldWidth=Mathf.Min(geometry.ContentWidth*.40f,dx*2.48f);
            float countWidth=Mathf.Min(geometry.ContentWidth*.23f,dx*1.65f);
            FontSize(title,dy*.34f); FontSize(occupancy,dy*.17f);
            if (foldText!=null) FontSize(foldText,dy*.17f);
            Put(title.rectTransform,pad,pad,geometry.ContentWidth-foldWidth-countWidth-dx*.20f,dy*.36f);
            Put(occupancy.rectTransform,pad+geometry.ContentWidth-foldWidth-countWidth-dx*.10f,pad,countWidth,dy*.36f);
            Put((RectTransform)fold.transform,pad+geometry.ContentWidth-foldWidth,pad,foldWidth,dy*.36f);
            Ui.Set(title,ModCore.Translate("Inventory","Инвентарь","Inventar"));
            Ui.Set(occupancy,ModCore.Translate("Cells","Ячейки","Plätze")+" "+used+"/"+regular);
            Ui.Set(foldText,collapsed?ModCore.Translate("Show equipment","Показать экипировку","Ausrüstung zeigen"):
                collapseRequested?ModCore.Translate("Equipment (in use)","Экипировка (занята)","Ausrüstung (belegt)"):
                ModCore.Translate("Hide equipment","Скрыть экипировку","Ausrüstung ausblenden"));
            float rowY=pad+dy*.45f;
            float armorWidth=geometry.ArmorWidth, weightWidth=geometry.WeightWidth;
            Put(armorCard,pad,rowY,armorWidth,dy*.48f);
            Put(weightCard,pad+armorWidth+dx*.12f,rowY,weightWidth,dy*.48f);
            FontSize(armorLabel,dy*.16f); FontSize(armorText,dy*.25f);
            FontSize(weightLabel,dy*.16f); FontSize(weightText,dy*.22f);
            Put(armorLabel.rectTransform,dx*.12f,dy*.04f,armorWidth*.51f,dy*.40f);
            Put(armorText.rectTransform,armorWidth*.52f,dy*.04f,armorWidth*.40f,dy*.40f);
            Put(weightLabel.rectTransform,dx*.12f,dy*.02f,weightWidth*.33f,dy*.28f);
            Put(weightText.rectTransform,weightWidth*.34f,dy*.02f,weightWidth*.60f,dy*.28f);
            Put(weightTrack,dx*.12f,dy*.32f,weightWidth-dx*.24f,dy*.085f);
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
                weightFill.GetComponent<Image>().color=weight>maxWeight?ModCore.UI.C(Tone.Warning):Color.white;
                HideStat(gui,"Weight","m_weight");
            }
            else weightCard.gameObject.SetActive(false);
            equipTitle.gameObject.SetActive(!collapsed);
            if (!collapsed)
            {
                FontSize(equipTitle,dy*.18f);
                Put(equipTitle.rectTransform,pad+geometry.EquipmentLeft,rowY,dx+a.rect.width,dy*.48f);
                Ui.Set(equipTitle,ModCore.Translate("Equipment","Экипировка","Ausrüstung"));
            }
            equipmentHeading.gameObject.SetActive(!collapsed);
            Put(equipmentHeading,pad+geometry.GridWidth+dx*.20f,geometry.HeaderHeight+pad,
                1,geometry.BodyHeight);
            for (int i=0;i<cells.Count;i++)
            {
                var cell=cells[i];
                if (i<regular) cell.Target=cell.Original+new Vector2(0,shift);
                else
                {
                    int slot=i-regular;
                    cell.Target=cells[0].Original+new Vector2(geometry.EquipmentLeft+(slot%2)*dx,shift-(slot/2)*geometry.EquipmentStep);
                    SetHidden(cell,collapsed);
                    cell.Label.gameObject.SetActive(!collapsed);
                    Put(cell.Label.rectTransform,pad+geometry.EquipmentLeft+(slot%2)*dx,
                        pad+geometry.HeaderHeight+(slot/2)*geometry.EquipmentStep+a.rect.height+1,
                        a.rect.width,dy*.19f);
                    Ui.Set(cell.Label,ModCore.Translate(En[slot],Ru[slot],De[slot]));
                }
                cell.Rect.anchoredPosition=cell.Target;
            }
            quickHost.gameObject.SetActive(quickCount>0);
            quickHeading.gameObject.SetActive(quickCount>0);
            if (quickCount>0)
            {
                Put(quickHeading.rectTransform,pad,geometry.HeaderHeight+geometry.BodyHeight+pad,
                    geometry.ContentWidth,dy*.26f);
                FontSize(quickHeading,dy*.19f);
                Ui.Set(quickHeading,ModCore.Translate("Quick slots","Быстрые слоты","Schnellplätze"));
                Put(quickHost,pad,geometry.QuickTop,geometry.ContentWidth,geometry.QuickSize+dy*.5f);
            }
            if (!containerFailed)
            {
                try { container.Tick(gui,panel); }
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

        internal void Restore()
        {
            container.Restore();
            foreach (var cell in cells)
            {
                if (cell.Rect!=null && Vector2.Distance(cell.Rect.anchoredPosition,cell.Target)<.1f)
                    cell.Rect.anchoredPosition=cell.Original;
                SetHidden(cell,false);
                if (cell.Group!=null && cell.OwnGroup) UnityEngine.Object.Destroy(cell.Group);
                if (cell.NativeQuality!=null) cell.NativeQuality.enabled=cell.QualityEnabled;
                cell.Skin?.Restore(); DestroyNode(cell.Label); DestroyNode(cell.Quality);
            }
            foreach (var entry in hiddenStats) if (entry.Key!=null) entry.Key.enabled=entry.Value;
            hiddenStats.Clear();
            if (nativeBackground!=null) nativeBackground.color=originalBackground;
            nativeBackground=null;
            DestroyNode(panel);
            panel=null; quickHost=null; first=null; activeGrid=null; cells.Clear();
        }
    }
}
