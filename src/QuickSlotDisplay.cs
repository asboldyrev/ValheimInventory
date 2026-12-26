using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // A separate view of inventory coordinates; never clone the native grid
    // controls or attach a second functional HotkeyBar.
    internal sealed class QuickSlotDisplay : IDisposable
    {
        private sealed class Cell
        {
            internal Image Background, Icon;
            internal TextMeshProUGUI Key, Stack, Label;
        }
        private sealed class Strip
        {
            internal RectTransform Root;
            internal TextMeshProUGUI Hint;
            internal Image Panel, Skin;
            internal readonly List<Cell> Cells = new List<Cell>();
            internal float Size, Step, RowStep;
            internal bool Integrated;
            internal void Remove()
            {
                if (Root != null) { Root.gameObject.SetActive(false); UnityEngine.Object.Destroy(Root.gameObject); }
                Root = null; Hint = null; Panel = null; Skin = null; Cells.Clear();
            }
        }
        private readonly QuickSlots owner;
        private readonly Strip hud = new Strip(), inventory = new Strip();
        internal QuickSlotDisplay(QuickSlots owner) { this.owner = owner; }
        private static RectTransform Rect(object element)
        {
            if (element is Component c) return c.transform as RectTransform;
            if (element is GameObject go) return go.transform as RectTransform;
            var nested=EquipmentPreview.Read(element,"m_go");
            if (nested is GameObject obj) return obj.transform as RectTransform;
            if (nested is Component comp) return comp.transform as RectTransform;
            return null;
        }
        private static Image InventorySkin(InventoryGui gui)
        {
            var value=EquipmentPreview.Read(gui,"m_player");
            var playerRoot=value is GameObject go ? go.transform : value is Component c ? c.transform : null;
            return playerRoot!=null ? playerRoot.Find("Bkg")?.GetComponent<Image>() : null;
        }
        private readonly Vector3[] corners = new Vector3[4];
        private bool BoundsIn(RectTransform rect, RectTransform parent, out UnityEngine.Rect bounds)
        {
            bounds=default;
            if (rect==null || parent==null || !rect.gameObject.activeInHierarchy) return false;
            rect.GetWorldCorners(corners);
            var first=parent.InverseTransformPoint(corners[0]);
            float left=first.x,right=first.x,bottom=first.y,top=first.y;
            for (int i=1;i<4;i++)
            {
                var point=parent.InverseTransformPoint(corners[i]);
                left=Mathf.Min(left,point.x); right=Mathf.Max(right,point.x);
                bottom=Mathf.Min(bottom,point.y); top=Mathf.Max(top,point.y);
            }
            if (float.IsNaN(left) || float.IsNaN(top) || float.IsInfinity(left) || float.IsInfinity(top) ||
                right-left<1f || top-bottom<1f) return false;
            bounds=UnityEngine.Rect.MinMaxRect(left,bottom,right,top);
            return true;
        }
        private static RectTransform RectObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.anchorMin = rect.anchorMax = new Vector2(0,1);
            rect.pivot = new Vector2(0,1);
            return rect;
        }
        private static Image ImageObject(string name, Transform parent, Color color, bool input)
        {
            var rect = RectObject(name,parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = input;
            return image;
        }
        private static TextMeshProUGUI TextObject(string name, Transform parent, TMP_Text template, float size, TextAlignmentOptions alignment)
        {
            var rect = RectObject(name,parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (template != null && template.font != null) text.font = template.font;
            text.fontSize = size; text.alignment = alignment;
            text.enableWordWrapping = false; text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false; text.color = new Color(.96f,.86f,.69f,1);
            return text;
        }
        private static void Place(RectTransform rect,float x,float y,float width,float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0,1);
            rect.pivot = new Vector2(0,1);
            rect.anchoredPosition = new Vector2(x,y);
            rect.sizeDelta = new Vector2(width,height);
        }
        private void Ensure(Strip strip, RectTransform parent, float size, float step, TMP_Text template, bool interactive, Image skin = null, bool integrated = false, float rowStep = 0)
        {
            if (strip.Root != null && strip.Root.parent == parent && strip.Cells.Count == owner.Count && strip.Skin==skin && strip.Integrated==integrated && (!integrated || Mathf.Abs(strip.Root.rect.width-parent.rect.width)<.1f) &&
                Mathf.Abs(strip.Size-size)<.1f && Mathf.Abs(strip.Step-step)<.1f && Mathf.Abs(strip.RowStep-rowStep)<.1f) return;
            strip.Remove();
            strip.Size = size; strip.Step = step; strip.RowStep=rowStep; strip.Skin=skin; strip.Integrated=integrated;
            strip.Root = RectObject(interactive ? "ValheimInventory.QuickSlots.Inventory" : "ValheimInventory.QuickSlots.Hud",parent);
            float padding=interactive && !integrated ? Mathf.Max(8f,size*.12f) : 0f;
            float width=interactive && !integrated ? QuickSlotLayout.PanelWidth(owner.Count,size,step,padding) :
                QuickSlotLayout.RowWidth(owner.Count,size,step);
            if (integrated) width=parent.rect.width;
            int rowCount=integrated?(owner.Count+InventoryWindowLayout.QuickColumns-1)/InventoryWindowLayout.QuickColumns:1;
            float tilesHeight=size+(rowCount-1)*rowStep;
            float height=integrated?parent.rect.height:interactive?size+padding*2f+32f:size;
            strip.Root.sizeDelta=new Vector2(width,height);
            if (interactive && !integrated)
            {
                strip.Panel=ImageObject("Panel",strip.Root,new Color(.16f,.12f,.09f,.95f),false);
                Place(strip.Panel.rectTransform,0,0,width,height);
                // Reuse the game's live inventory background style; do not
                // clone controls or distribute any game asset.
                if (skin!=null && skin.sprite!=null)
                {
                    strip.Panel.sprite=skin.sprite; strip.Panel.type=skin.type;
                    strip.Panel.color=skin.color; strip.Panel.preserveAspect=false;
                }
                else
                {
                    var border=strip.Panel.gameObject.AddComponent<Outline>();
                    border.effectColor=new Color(.58f,.44f,.24f,.75f);
                    border.effectDistance=new Vector2(1f,-1f);
                }
            }
            for (int i=0;i<owner.Count;i++)
            {
                int slot=i;
                var bg=ImageObject("QuickSlot."+i,strip.Root,new Color(.08f,.08f,.08f,.66f),interactive);
                if (integrated) ModCore.UI.Paint(bg.rectTransform,Surface.Card,1,true);
                int col=integrated?i%InventoryWindowLayout.QuickColumns:i;
                int row=integrated?i/InventoryWindowLayout.QuickColumns:0;
                Place(bg.rectTransform,padding+col*step,-padding-row*rowStep,size,size);
                var border=bg.gameObject.AddComponent<Outline>();
                border.effectColor=interactive ? new Color(.73f,.57f,.34f,.38f) : new Color(.78f,.82f,.83f,.20f);
                border.effectDistance=new Vector2(1f,-1f);
                var icon=ImageObject("Item",bg.transform,Color.white,false);
                icon.preserveAspect=true;
                float inset=size*.13f;
                Place(icon.rectTransform,inset,-inset,size-2f*inset,size-2f*inset);
                var key=TextObject("Key",bg.transform,template,Mathf.Max(11f,size*.24f),TextAlignmentOptions.TopLeft);
                key.fontStyle=FontStyles.Bold; key.color=new Color(.96f,.96f,.91f,1);
                key.enableAutoSizing=true; key.fontSizeMin=9f; key.fontSizeMax=Mathf.Max(11f,size*.24f);
                Place(key.rectTransform,4,-1,size-8,Mathf.Max(16f,size*.29f));
                var stack=TextObject("Stack",bg.transform,template,Mathf.Max(10f,size*.22f),TextAlignmentOptions.BottomRight);
                stack.fontStyle=FontStyles.Bold; stack.color=new Color(.99f,.98f,.95f,1);
                float footer=Mathf.Max(15f,size*.25f);
                Place(stack.rectTransform,4,-size+footer+2,size-8,footer);
                var label=TextObject("Cell",bg.transform,template,Mathf.Max(10f,size*.18f),TextAlignmentOptions.BottomLeft);
                label.color=new Color(.93f,.81f,.59f,1);
                Place(label.rectTransform,4,-size+footer+2,size*.5f,footer);
                if (interactive)
                {
                    var trigger=bg.gameObject.AddComponent<EventTrigger>();
                    var click=new EventTrigger.Entry { eventID=EventTriggerType.PointerClick };
                    click.callback.AddListener(e => {
                        if (e is PointerEventData pointer)
                        {
                            if (pointer.button==PointerEventData.InputButton.Left) owner.BindSelected(slot);
                            else if (pointer.button==PointerEventData.InputButton.Right) owner.Clear(slot);
                        }
                    });
                    var drop=new EventTrigger.Entry { eventID=EventTriggerType.Drop };
                    drop.callback.AddListener(e=>owner.BindSelected(slot));
                    trigger.triggers.Add(click); trigger.triggers.Add(drop);
                }
                strip.Cells.Add(new Cell { Background=bg,Icon=icon,Key=key,Stack=stack,Label=label });
            }
            if (interactive)
            {
                strip.Hint=TextObject("Hint",strip.Root,template,12f,TextAlignmentOptions.TopLeft);
                strip.Hint.enableWordWrapping=true;
                if (integrated) { strip.Hint.color=ModCore.UI.C(Tone.Muted); var font=ModCore.UI.Theme.Font(TextRole.Caption); if (font!=null) strip.Hint.font=font; }
                Place(strip.Hint.rectTransform,padding,-padding-tilesHeight-3,width-2f*padding,integrated?Mathf.Max(12,height-tilesHeight-3):30);
            }
        }
        private void Update(Strip strip, Inventory inv, bool interactive)
        {
            for (int i=0;i<strip.Cells.Count;i++)
            {
                var cell=strip.Cells[i];
                var item=owner.Item(i,inv);
                cell.Key.text=owner.KeyLabel(i);
                cell.Icon.sprite=item?.GetIcon();
                cell.Icon.enabled=cell.Icon.sprite!=null;
                cell.Stack.text=item!=null && item.m_shared!=null && item.m_shared.m_maxStackSize>1 ? item.m_stack.ToString() : "";
                cell.Label.text=interactive ? owner.CellLabel(i,inv) : (!owner.HasBinding(i) ? "—" : "");
                if (strip.Integrated)
                    cell.Background.color = Color.white;
                else if (interactive)
                    cell.Background.color=item!=null ? new Color(.13f,.10f,.07f,.67f) :
                        owner.HasBinding(i) ? new Color(.10f,.08f,.06f,.55f) : new Color(.09f,.07f,.05f,.43f);
                else
                    cell.Background.color=item!=null ? new Color(.055f,.075f,.085f,.62f) :
                        owner.HasBinding(i) ? new Color(.055f,.075f,.085f,.50f) : new Color(.055f,.075f,.085f,.37f);
            }
            if (strip.Hint!=null) strip.Hint.text=strip.Integrated ? ModCore.Translate("Item → slot / key · RMB clear","Предмет → слот / клавиша · ПКМ очистить","Gegenstand → Platz / Taste · RMB leeren") : ModCore.Translate(
                "Select item → slot / key\nRMB — clear",
                "Предмет → слот / хоткей\nПКМ — очистить",
                "Gegenstand → Platz / Taste\nRechtsklick — löschen");
        }
        private bool NativeHotbarBounds(HotkeyBar bar, RectTransform parent, out UnityEngine.Rect bounds)
        {
            bounds=default;
            if (!(EquipmentPreview.Read(bar,"m_elements") is IList elements)) return false;
            bool found=false;
            foreach (var element in elements)
            {
                if (!BoundsIn(Rect(element),parent,out var cell)) continue;
                bounds=found ? UnityEngine.Rect.MinMaxRect(Mathf.Min(bounds.xMin,cell.xMin),
                    Mathf.Min(bounds.yMin,cell.yMin),Mathf.Max(bounds.xMax,cell.xMax),Mathf.Max(bounds.yMax,cell.yMax)) : cell;
                found=true;
            }
            return found;
        }

        private bool WidgetBounds(Hud root, string field, RectTransform parent, float pitch, float maxWidth, out UnityEngine.Rect bounds)
        {
            if (BoundsIn(Rect(EquipmentPreview.Read(root,field)),parent,out bounds) &&
                bounds.width<=pitch*maxWidth && bounds.height<=pitch*9f) return true;
            bounds=default; return false;
        }

        private bool BottomAnchor(Hud root, RectTransform parent, float pitch, out float right, out float center, out string anchor)
        {
            right=center=0f; anchor=null;
            // Keep the strip beside the guardian-power display, not on top of
            // health, food or the power itself. Use actual transformed bounds.
            bool icon=WidgetBounds(root,"m_gpIcon",parent,pitch,3f,out var gpIcon);
            bool group=WidgetBounds(root,"m_gpRoot",parent,pitch,4f,out var gpRoot);
            if (icon || group)
            {
                var main=icon ? gpIcon : gpRoot;
                right=main.xMax; center=main.center.y; anchor=icon ? "guardian power icon" : "guardian power root";
                // An oversized presentation root can contain empty padding.
                // Prefer the actual icon; include a tightly fitting power root.
                if (group && (!icon || gpRoot.xMax<=gpIcon.xMax+pitch*.50f)) right=Mathf.Max(right,gpRoot.xMax);
                if (WidgetBounds(root,"m_healthBarRoot",parent,pitch,8f,out var healthGroup))
                    right=Mathf.Max(right,healthGroup.xMax);
                if (WidgetBounds(root,"m_foodBarRoot",parent,pitch,6f,out var foodGroup))
                    right=Mathf.Max(right,foodGroup.xMax);
                return true;
            }
            // No current power (or different HUD layout): use visible health
            // and food widgets as the safe bottom-left reference.
            bool health=WidgetBounds(root,"m_healthBarRoot",parent,pitch,8f,out var hp);
            bool panel=WidgetBounds(root,"m_healthPanel",parent,pitch,8f,out var hpPanel);
            bool food=WidgetBounds(root,"m_foodBarRoot",parent,pitch,6f,out var foods);
            if (!health && !panel && !food) return false;
            var reference=health ? hp : panel ? hpPanel : foods;
            right=reference.xMax;
            if (panel) right=Mathf.Max(right,hpPanel.xMax);
            if (food) right=Mathf.Max(right,foods.xMax);
            center=reference.yMin+pitch*.45f;
            anchor="health / food";
            return true;
        }

        private void TickHud(Inventory inv)
        {
            var root=Hud.instance;
            if (root==null) { hud.Remove(); return; }
            var bars=root.GetComponentsInChildren<HotkeyBar>(true);
            var bar=bars.FirstOrDefault(b=>string.Equals(b.name,"HotKeyBar",StringComparison.OrdinalIgnoreCase));
            if (bar==null && bars.Length==1) bar=bars[0];
            var barRect=bar==null ? null : bar.transform as RectTransform;
            var parent=barRect==null ? null : barRect.parent as RectTransform;
            if (barRect==null || parent==null || !barRect.gameObject.activeInHierarchy) { hud.Remove(); return; }
            float nativePitch=EquipmentPreview.Read(bar,"m_elementSpace") is float f ? f :
                EquipmentPreview.Read(bar,"m_elementSpace") is int n ? n : 64f;
            if (nativePitch<24f || nativePitch>180f) nativePitch=64f;
            // Slot dimensions must be in the shared parent space even when a
            // custom HUD changes the hotbar's local scale.
            float pitch=Mathf.Abs(parent.InverseTransformVector(barRect.TransformVector(Vector3.right*nativePitch)).x);
            if (pitch<4f || pitch>500f) pitch=nativePitch;
            float size=pitch*.86f,step=pitch*.94f,gap=pitch*.12f;
            bool bottom=owner.HudPosition==QuickSlotHudPosition.Bottom;
            float x=0f,y=0f,center=0f;
            string anchor=null;
            if (bottom && BottomAnchor(root,parent,pitch,out float right,out center,out anchor))
            {
                x=QuickSlotLayout.Beside(right,gap);
                float available=parent.rect.xMax-x-gap;
                if (parent.rect.width>pitch*4f)
                {
                    if (x<parent.rect.xMin || x>=parent.rect.xMax) bottom=false;
                    else
                    {
                        float scale=QuickSlotLayout.FitScale(QuickSlotLayout.RowWidth(owner.Count,size,step),available);
                        if (scale>=.55f) { size*=scale; step*=scale; }
                        else bottom=false;
                    }
                }
                if (bottom)
                {
                    y=QuickSlotLayout.CenteredTop(center,size);
                    if (parent.rect.height>pitch*4f)
                        y=Mathf.Clamp(y,parent.rect.yMin+size+gap,parent.rect.yMax-gap);
                }
            }
            else bottom=false;

            if (!bottom)
            {
                size=pitch*.86f; step=pitch*.94f;
                if (NativeHotbarBounds(bar,parent,out var hotbarBounds))
                {
                    x=hotbarBounds.xMin;
                    y=QuickSlotLayout.Below(hotbarBounds.yMin,gap);
                    anchor="measured hotbar";
                }
                else
                {
                    // Older HUD versions may hide native element metadata.
                    // Leave a generous full-cell clearance from the bar origin.
                    var origin=parent.InverseTransformPoint(barRect.position);
                    x=origin.x-pitch*.42f;
                    y=origin.y-pitch*1.08f;
                    anchor="hotbar fallback";
                }
                if (owner.HudPosition==QuickSlotHudPosition.Bottom) anchor="bottom unavailable; "+anchor;
            }
            Ensure(hud,parent,size,step,barRect.GetComponentInChildren<TMP_Text>(true),false);
            hud.Root.pivot=new Vector2(0,1);
            hud.Root.localPosition=new Vector3(x,y,0);
            hud.Root.gameObject.SetActive(true);
            owner.ReportLayout(anchor);
            Update(hud,inv,false);
        }
        private void TickInventory(Inventory inv, RectTransform host)
        {
            var gui=InventoryGui.instance;
            var grid=gui==null ? null : EquipmentPreview.Read(gui,"m_playerGrid");
            if (!(EquipmentPreview.Read(grid,"m_elements") is IList elements) || inv.GetWidth()<2 ||
                inv.GetHeight()<3 || elements.Count!=inv.GetWidth()*inv.GetHeight())
            { inventory.Remove(); return; }
            var first=Rect(elements[0]); var second=Rect(elements[1]); var next=Rect(elements[inv.GetWidth()]);
            if (first==null || second==null || next==null || !(first.parent is RectTransform parent))
            { inventory.Remove(); return; }
            var p=first.anchoredPosition;
            float dx=second.anchoredPosition.x-p.x, dy=p.y-next.anchoredPosition.y;
            if (dx<20 || dx>200 || dy<20 || dy>200) { inventory.Remove(); return; }
            var skin=InventorySkin(gui);
            if (host != null && host.gameObject.activeInHierarchy)
            {
                Ensure(inventory,host,Mathf.Min(first.rect.width,first.rect.height),dx,first.GetComponentInChildren<TMP_Text>(true),true,null,true,dy);
                inventory.Root.anchoredPosition=Vector2.zero;
                inventory.Root.gameObject.SetActive(true);
                Update(inventory,inv,true);
                return;
            }
            Ensure(inventory,parent,Mathf.Min(dx,dy)*.84f,dx*.95f,first.GetComponentInChildren<TMP_Text>(true),true,skin);
            inventory.Root.pivot=new Vector2(0,1);
            // Align with the native inventory panel, so the complete background
            // sits below it instead of leaving free-floating cells and text.
            if (skin!=null && BoundsIn(skin.rectTransform,parent,out var bag) &&
                bag.width>=dx*3f && bag.width<=dx*(inv.GetWidth()+4f))
                inventory.Root.localPosition=new Vector3(bag.xMin,QuickSlotLayout.Below(bag.yMin,dy*.15f),0);
            else
            {
                var local=parent.InverseTransformPoint(first.position);
                inventory.Root.localPosition=new Vector3(local.x+first.rect.xMin-dx*.12f,
                    local.y-(inv.GetHeight()-1)*dy+first.rect.yMin-dy*.45f,0);
            }
            inventory.Root.SetAsLastSibling();
            inventory.Root.gameObject.SetActive(true);
            Update(inventory,inv,true);
        }
        internal void Tick(Player player, RectTransform host)
        {
            var inv=player.GetInventory();
            if (inv==null) { Hide(); return; }
            if (InventoryGui.IsVisible()) { hud.Remove(); TickInventory(inv,host); }
            else if (host != null && host.gameObject.activeInHierarchy) { hud.Remove(); } // retain strip during closing
            else { inventory.Remove(); TickHud(inv); }
        }
        internal void Hide() { hud.Remove(); inventory.Remove(); }
        public void Dispose() => Hide();
    }
}
