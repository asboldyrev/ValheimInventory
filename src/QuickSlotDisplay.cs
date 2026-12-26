using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ValheimModCore;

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
            internal readonly List<Cell> Cells = new List<Cell>();
            internal float Size, Step;
            internal void Remove()
            {
                if (Root != null) { Root.gameObject.SetActive(false); UnityEngine.Object.Destroy(Root.gameObject); }
                Root = null; Hint = null; Cells.Clear();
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
        private void Ensure(Strip strip, RectTransform parent, float size, float step, TMP_Text template, bool interactive)
        {
            if (strip.Root != null && strip.Root.parent == parent && strip.Cells.Count == owner.Count &&
                Mathf.Abs(strip.Size-size)<.1f && Mathf.Abs(strip.Step-step)<.1f) return;
            strip.Remove();
            strip.Size = size; strip.Step = step;
            strip.Root = RectObject(interactive ? "ValheimInventory.QuickSlots.Inventory" : "ValheimInventory.QuickSlots.Hud",parent);
            strip.Root.sizeDelta = new Vector2(owner.Count*step, size+(interactive ? 32f:0f));
            for (int i=0;i<owner.Count;i++)
            {
                int slot=i;
                var bg = ImageObject("QuickSlot."+i,strip.Root,new Color(.15f,.12f,.09f,.93f), interactive);
                Place(bg.rectTransform,i*step,0,size,size);
                var icon=ImageObject("Item",bg.transform,Color.white,false);
                icon.preserveAspect=true;
                Place(icon.rectTransform,4,-14,size-8,size-23);
                var key=TextObject("Key",bg.transform,template,Mathf.Max(11f,size*.23f),TextAlignmentOptions.TopLeft);
                Place(key.rectTransform,4,-1,size-8,20);
                var stack=TextObject("Stack",bg.transform,template,Mathf.Max(10f,size*.21f),TextAlignmentOptions.BottomRight);
                Place(stack.rectTransform,5,-size+18,size-9,16);
                var label=TextObject("Cell",bg.transform,template,Mathf.Max(10f,size*.19f),TextAlignmentOptions.BottomLeft);
                Place(label.rectTransform,4,-size+17,size-8,15);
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
                strip.Hint=TextObject("Hint",strip.Root,template,13f,TextAlignmentOptions.Left);
                Place(strip.Hint.rectTransform,0,-size-4,Mathf.Max(owner.Count*step,500f),21);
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
                cell.Background.color=item!=null ? new Color(.23f,.18f,.12f,.96f) :
                    owner.HasBinding(i) ? new Color(.16f,.12f,.09f,.9f) : new Color(.11f,.09f,.07f,.8f);
            }
            if (strip.Hint!=null) strip.Hint.text=ModCore.Translate(
                "Select an item, then press a slot key or click a slot. RMB clears.",
                "Выберите предмет, нажмите хоткей или слот. ПКМ — очистить.",
                "Gegenstand wählen, dann Taste oder Platz anklicken. Rechtsklick löscht.");
        }
        private void TickHud(Inventory inv)
        {
            var root=Hud.instance;
            if (root==null) { hud.Remove(); return; }
            var bars=root.GetComponentsInChildren<HotkeyBar>(true);
            var bar=bars.FirstOrDefault(b=>string.Equals(b.name,"HotKeyBar",StringComparison.OrdinalIgnoreCase));
            if (bar==null && bars.Length==1) bar=bars[0];
            var parent=bar==null ? null : bar.transform as RectTransform;
            if (parent==null || !parent.gameObject.activeInHierarchy) { hud.Remove(); return; }
            float pitch=EquipmentPreview.Read(bar,"m_elementSpace") is float f ? f :
                EquipmentPreview.Read(bar,"m_elementSpace") is int n ? n : 64f;
            if (pitch<24f || pitch>180f) pitch=64f;
            Ensure(hud,parent,pitch*.78f,pitch*.86f,parent.GetComponentInChildren<TMP_Text>(true),false);
            hud.Root.anchorMin=hud.Root.anchorMax=new Vector2(.5f,.5f);
            hud.Root.pivot=new Vector2(0,1);
            hud.Root.localPosition=new Vector3(-pitch*.42f,-pitch*.60f,0);
            hud.Root.gameObject.SetActive(true);
            Update(hud,inv,false);
        }
        private void TickInventory(Inventory inv)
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
            Ensure(inventory,parent,Mathf.Min(dx,dy)*.82f,dx,first.GetComponentInChildren<TMP_Text>(true),true);
            inventory.Root.anchorMin=first.anchorMin; inventory.Root.anchorMax=first.anchorMax;
            inventory.Root.pivot=new Vector2(0,1);
            inventory.Root.anchoredPosition=p+new Vector2(first.rect.xMin,
                -(inv.GetHeight()-1)*dy+first.rect.yMin-dy*.48f);
            inventory.Root.SetAsLastSibling();
            inventory.Root.gameObject.SetActive(true);
            Update(inventory,inv,true);
        }
        internal void Tick(Player player)
        {
            var inv=player.GetInventory();
            if (inv==null) { Hide(); return; }
            if (InventoryGui.IsVisible()) { hud.Remove(); TickInventory(inv); }
            else { inventory.Remove(); TickHud(inv); }
        }
        internal void Hide() { hud.Remove(); inventory.Remove(); }
        public void Dispose() => Hide();
    }
}
