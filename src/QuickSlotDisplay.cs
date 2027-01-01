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
            internal Image DurabilityTrack, DurabilityFill;
        }
        private sealed class Strip
        {
            internal RectTransform Root;
            internal TextMeshProUGUI Hint;
            internal Image Panel, Skin;
            internal NativeHudSkin HudSkin;
            internal readonly List<Cell> Cells = new List<Cell>();
            internal float Size, Step, RowStep;
            internal int Columns;
            internal bool Integrated;
            internal void Remove()
            {
                if (Root != null) { Root.gameObject.SetActive(false); UnityEngine.Object.Destroy(Root.gameObject); }
                Root = null; Hint = null; Panel = null; Skin = null; HudSkin=null; Cells.Clear();
            }
        }
        // Read appearance from the running game's existing hotbar. No copied
        // asset files, cloned HotkeyBar behaviours, or changes to its controls.
        private sealed class NativeHudSkin
        {
            internal RectTransform Reference;
            internal Image Background, Icon, DurabilityTrack, DurabilityFill;
            internal Color NeutralBackground;
            internal TMP_Text Key, Amount;
        }
        private NativeHudSkin nativeHudSkin;
        private RectTransform customHudRoot;
        private float nextFoodSearch;
        private bool amountWithMaximum=true;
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
        private static T NativePart<T>(RectTransform reference, object element, string[] fields, params string[] names) where T:Component
        {
            if(reference==null) return null;
            foreach(string field in fields)
            {
                object value=EquipmentPreview.Read(element,field);
                var part=value as T ?? EquipmentPreview.TransformOf(value)?.GetComponent<T>();
                if(part!=null && (part.transform==reference || part.transform.IsChildOf(reference))) return part;
            }
            foreach(var part in reference.GetComponentsInChildren<T>(true))
                if(names.Any(name=>string.Equals(name,part.name,StringComparison.OrdinalIgnoreCase))) return part;
            return null;
        }

        private static Image NamedHudBackground(RectTransform slot,object element)
            => NativePart<Image>(slot,element,new[]{"m_bkg","m_background","m_backgroundImage"},
                "bkg","bg","background","slotbackground","slotbkg");

        private static Color RenderedTint(Image image)
        {
            if(image==null) return Color.clear;
            return image.color*image.canvasRenderer.GetColor();
        }
        private static bool VisibleImage(Image image)
            => image!=null && image.enabled && image.gameObject.activeInHierarchy && RenderedTint(image).a>.05f;
        private static bool NeutralImage(Image image)
        {
            var c=RenderedTint(image);
            return VisibleImage(image) && QuickSlotLayout.IsNeutralHudTint(c.r,c.g,c.b,c.a);
        }
        private static Color HudTint(Color source,bool equipped)
        {
            var c=QuickSlotLayout.HudTileTint(source.r,source.g,source.b,source.a,equipped);
            return new Color(c.R,c.G,c.B,c.A);
        }
        private static void PaintHudBackground(Image target,NativeHudSkin skin)
        {
            var source=skin?.Background;
            if(source!=null)
            {
                target.sprite=source.overrideSprite!=null?source.overrideSprite:source.sprite;
                target.type=source.type;
                target.preserveAspect=source.preserveAspect;
            }
            // The prefab/root may be an opaque UI input graphic, and the
            // original Selectable may tint it through CanvasRenderer.
            // Never copy an uncontrolled material or opaque white tint.
            target.material=null;
            target.color=skin?.NeutralBackground??HudTint(Color.clear,false);
        }

        private NativeHudSkin ReadHudSkin(HotkeyBar bar)
        {
            var prefab=Rect(EquipmentPreview.Read(bar,"m_elementPrefab"));
            var elements=EquipmentPreview.Read(bar,"m_elements") as IList;
            object element=null;
            RectTransform reference=null;
            if(elements!=null)
            {
                foreach(var e in elements)
                {
                    if(reference==null && Rect(e)!=null) { reference=Rect(e); element=e; }
                    var amount=NativePart<TMP_Text>(Rect(e),e,new[]{"m_amount","m_stack"},"amount","stack","stacksize","count");
                    if(amount!=null && !string.IsNullOrEmpty(amount.text))
                    {
                        string[] parts=amount.text.Split('/');
                        if(int.TryParse(parts[0],out _) && (parts.Length==1 || parts.Length==2 && int.TryParse(parts[1],out _)))
                            amountWithMaximum=parts.Length==2;
                    }
                }
            }
            if(reference==null) reference=prefab;
            if(reference==null) { nativeHudSkin=null; return null; }
            if(nativeHudSkin!=null && nativeHudSkin.Reference==reference) return nativeHudSkin;
            // Prefer a visible, non-highlighted background from the actual
            // running bar, not the first (possibly equipped) slot or prefab.
            Image background=null, visibleNamed=null;
            if(elements!=null)
                foreach(var e in elements)
                {
                    var slot=Rect(e);
                    var candidate=NamedHudBackground(slot,e);
                    if(VisibleImage(candidate) && visibleNamed==null) visibleNamed=candidate;
                    if(NeutralImage(candidate)) { background=candidate; break; }
                    // A root image is only useful if actually rendered as a
                    // neutral background with a sprite, not a click target.
                    var root=slot?.GetComponent<Image>();
                    if(root!=null && root.sprite!=null && NeutralImage(root)) { background=root; break; }
                }
            background=background??visibleNamed??NamedHudBackground(prefab,null);
            var neutralBackground=HudTint(RenderedTint(background),false);
            var icon=NativePart<Image>(reference,element,new[]{"m_icon"},"icon","item");
            var key=NativePart<TMP_Text>(reference,element,new[]{"m_binding","m_key","m_keyText"},"binding","key","keytext","hotkey");
            var stack=NativePart<TMP_Text>(reference,element,new[]{"m_amount","m_stack"},"amount","stack","stacksize","count");
            // Optional durability appearance, also taken from the live slot.
            var durability=EquipmentPreview.TransformOf(EquipmentPreview.Read(element,"m_durability")) as RectTransform;
            if(durability==null)
                durability=reference.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r=>string.Equals(r.name,"durability",StringComparison.OrdinalIgnoreCase));
            Image track=durability?.GetComponent<Image>();
            if(track==null) track=NativePart<Image>(durability,null,new string[0],"bkg","background","bg");
            var fill=NativePart<Image>(durability,null,new string[0],"bar","fill");
            nativeHudSkin=new NativeHudSkin { Reference=reference,Background=background,NeutralBackground=neutralBackground,Icon=icon,Key=key,Amount=stack,
                DurabilityTrack=track,DurabilityFill=fill };
            return nativeHudSkin;
        }

        private static void CopyImage(Image target,Image source)
        {
            if(target==null || source==null) return;
            target.sprite=source.overrideSprite!=null?source.overrideSprite:source.sprite;
            target.type=source.type; target.color=source.color; target.material=source.material;
            target.preserveAspect=source.preserveAspect;
        }

        private bool NativeRect(RectTransform target,RectTransform reference,RectTransform source,float size)
        {
            if(source==null || reference==null || reference.rect.width<1 || reference.rect.height<1) return false;
            source.GetWorldCorners(corners);
            var min=reference.InverseTransformPoint(corners[0]); var max=reference.InverseTransformPoint(corners[2]);
            float l=Mathf.Clamp01((min.x-reference.rect.xMin)/reference.rect.width);
            float r=Mathf.Clamp01((max.x-reference.rect.xMin)/reference.rect.width);
            float t=Mathf.Clamp01((reference.rect.yMax-max.y)/reference.rect.height);
            float b=Mathf.Clamp01((reference.rect.yMax-min.y)/reference.rect.height);
            if(r-l<.03f || b-t<.02f) return false;
            Place(target,l*size,-t*size,(r-l)*size,(b-t)*size);
            return true;
        }

        private void NativeText(TextMeshProUGUI target,TMP_Text source,RectTransform reference,float size)
        {
            if(source==null) return;
            if(source.font!=null) target.font=source.font;
            if(source.fontSharedMaterial!=null) target.fontSharedMaterial=source.fontSharedMaterial;
            target.fontStyle=source.fontStyle; target.color=source.color.a>.05f?source.color:Color.white;
            target.alignment=source.alignment;
            float referenceHeight=Mathf.Max(1,reference.rect.height);
            float scaled=Mathf.Clamp(source.fontSize/referenceHeight*size,9f,Mathf.Max(9f,size*.36f));
            target.fontSize=scaled; target.enableAutoSizing=true;
            target.fontSizeMin=Mathf.Min(9f,scaled); target.fontSizeMax=scaled;
            NativeRect(target.rectTransform,reference,source.rectTransform,size);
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
        private void Ensure(Strip strip, RectTransform parent, float size, float step, TMP_Text template, bool interactive, Image skin = null, bool integrated = false, float rowStep = 0, NativeHudSkin hudSkin = null)
        {
            int columns=integrated?InventoryWindowLayout.QuickColumns:interactive?owner.Count:QuickSlotLayout.HudColumns(owner.Count,owner.HudRows);
            columns=Mathf.Max(1,columns);
            if (strip.Root != null && strip.Root.parent == parent && strip.Cells.Count == owner.Count && strip.Columns==columns && strip.Skin==skin && strip.HudSkin==hudSkin && strip.Integrated==integrated && (!integrated || Mathf.Abs(strip.Root.rect.width-parent.rect.width)<.1f) &&
                Mathf.Abs(strip.Size-size)<.1f && Mathf.Abs(strip.Step-step)<.1f && Mathf.Abs(strip.RowStep-rowStep)<.1f) return;
            strip.Remove();
            strip.Size = size; strip.Step = step; strip.RowStep=rowStep; strip.Skin=skin; strip.HudSkin=hudSkin; strip.Integrated=integrated; strip.Columns=columns;
            strip.Root = RectObject(interactive ? "ValheimInventory.QuickSlots.Inventory" : "ValheimInventory.QuickSlots.Hud",parent);
            float padding=interactive && !integrated ? Mathf.Max(8f,size*.12f) : 0f;
            float width=interactive && !integrated ? QuickSlotLayout.PanelWidth(owner.Count,size,step,padding) :
                QuickSlotLayout.RowWidth(Mathf.Min(columns,owner.Count),size,step);
            if (integrated) width=parent.rect.width;
            int rowCount=QuickSlotLayout.RowCount(owner.Count,columns);
            float tilesHeight=QuickSlotLayout.StripHeight(rowCount,size,rowStep);
            float height=integrated?parent.rect.height:interactive?size+padding*2f+32f:tilesHeight;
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
                int col=i%columns;
                int row=i/columns;
                Place(bg.rectTransform,padding+col*step,-padding-row*rowStep,size,size);
                if(!interactive)
                    PaintHudBackground(bg,hudSkin);
                else
                {
                    var border=bg.gameObject.AddComponent<Outline>();
                    border.effectColor=interactive ? new Color(.73f,.57f,.34f,.38f) : new Color(.78f,.82f,.83f,.20f);
                    border.effectDistance=new Vector2(1f,-1f);
                }
                var icon=ImageObject("Item",bg.transform,Color.white,false);
                icon.preserveAspect=true;
                float inset=size*.13f;
                Place(icon.rectTransform,inset,-inset,size-2f*inset,size-2f*inset);
                // A larger fallback icon and native HUD geometry where available.
                if(!interactive)
                {
                    Place(icon.rectTransform,size*.05f,-size*.05f,size*.90f,size*.90f);
                    if(hudSkin?.Icon!=null)
                        NativeRect(icon.rectTransform,hudSkin.Reference,hudSkin.Icon.rectTransform,size);
                }
                Image durabilityTrack=null,durabilityFill=null;
                if(!interactive)
                {
                    durabilityTrack=ImageObject("Durability",bg.transform,new Color(0,0,0,.60f),false);
                    Place(durabilityTrack.rectTransform,size*.09f,-size*.90f,size*.82f,size*.055f);
                    if(hudSkin?.DurabilityTrack!=null)
                    {
                        CopyImage(durabilityTrack,hudSkin.DurabilityTrack);
                        NativeRect(durabilityTrack.rectTransform,hudSkin.Reference,hudSkin.DurabilityTrack.rectTransform,size);
                    }
                    durabilityFill=ImageObject("Fill",durabilityTrack.transform,Color.white,false);
                    if(hudSkin?.DurabilityFill!=null) CopyImage(durabilityFill,hudSkin.DurabilityFill);
                    if(durabilityFill.color.a<.05f) durabilityFill.color=Color.white;
                }
                var key=TextObject("Key",bg.transform,template,Mathf.Max(11f,size*.24f),TextAlignmentOptions.TopLeft);
                key.fontStyle=FontStyles.Bold; key.color=new Color(.96f,.96f,.91f,1);
                key.enableAutoSizing=true; key.fontSizeMin=9f; key.fontSizeMax=Mathf.Max(11f,size*.24f);
                Place(key.rectTransform,4,-1,size-8,Mathf.Max(16f,size*.29f));
                var stack=TextObject("Stack",bg.transform,template,Mathf.Max(10f,size*.22f),TextAlignmentOptions.BottomRight);
                stack.fontStyle=FontStyles.Bold; stack.color=new Color(.99f,.98f,.95f,1);
                float footer=Mathf.Max(15f,size*.27f);
                Place(stack.rectTransform,2,-size+footer+2,size-4,footer);
                stack.enableAutoSizing=true; stack.fontSizeMin=9f; stack.fontSizeMax=Mathf.Max(10f,size*.24f);
                if(!interactive)
                {
                    if(hudSkin!=null)
                    {
                        NativeText(key,hudSkin.Key,hudSkin.Reference,size);
                        NativeText(stack,hudSkin.Amount,hudSkin.Reference,size);
                    }
                    // Native numerical labels have a small rectangle; our
                    // longer arbitrary bindings need the entire top edge.
                    key.alignment=TextAlignmentOptions.TopLeft;
                    stack.alignment=TextAlignmentOptions.Bottom;
                    if(hudSkin?.Key==null) key.color=new Color(.73f,.87f,.98f,1);
                    Place(key.rectTransform,size*.06f,-size*.025f,size*.88f,Mathf.Max(16f,size*.31f));
                    Place(stack.rectTransform,2,-size+footer+2,size-4,footer);
                }
                if(interactive) Place(stack.rectTransform,size*.30f,-size+footer+2,size*.68f,footer);
                var label=TextObject("Cell",bg.transform,template,Mathf.Max(10f,size*.18f),TextAlignmentOptions.BottomLeft);
                label.color=new Color(.93f,.81f,.59f,1);
                Place(label.rectTransform,3,-size+footer+2,interactive?size*.27f:size*.5f,footer);
                if(interactive) { label.enableAutoSizing=true; label.fontSizeMin=8f; label.fontSizeMax=Mathf.Max(10f,size*.18f); }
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
                stack.rectTransform.SetAsLastSibling();
                strip.Cells.Add(new Cell { Background=bg,Icon=icon,Key=key,Stack=stack,Label=label,
                    DurabilityTrack=durabilityTrack,DurabilityFill=durabilityFill });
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
                int maximum=item?.m_shared?.m_maxStackSize??0;
                cell.Stack.text=item!=null?QuickSlotLayout.StackLabel(item.m_stack,maximum,interactive||amountWithMaximum,!interactive):"";
                cell.Stack.enabled=!string.IsNullOrEmpty(cell.Stack.text);
                if(cell.DurabilityTrack!=null)
                {
                    bool durable=item!=null && item.m_shared!=null && item.m_shared.m_useDurability;
                    float fraction=durable?Mathf.Clamp01(item.GetDurabilityPercentage()):1f;
                    bool showDurability=QuickSlotLayout.ShowDurability(durable,fraction);
                    cell.DurabilityTrack.gameObject.SetActive(showDurability);
                    if(showDurability)
                    {
                        Place(cell.DurabilityFill.rectTransform,0,0,cell.DurabilityTrack.rectTransform.rect.width*fraction,
                            cell.DurabilityTrack.rectTransform.rect.height);
                    }
                }
                cell.Label.text=interactive ? owner.CellLabel(i,inv) : (!owner.HasBinding(i) ? "—" : "");
                if (strip.Integrated)
                    cell.Background.color = Color.white;
                else if (interactive)
                    cell.Background.color=item!=null ? new Color(.13f,.10f,.07f,.67f) :
                        owner.HasBinding(i) ? new Color(.10f,.08f,.06f,.55f) : new Color(.09f,.07f,.05f,.43f);
                else
                {
                    // Re-evaluate the actual item state, independent of the
                    // sample hotbar element used for the neutral tile skin.
                    var neutral=strip.HudSkin?.NeutralBackground??HudTint(Color.clear,false);
                    cell.Background.color=item!=null && item.m_equipped ? HudTint(neutral,true):neutral;
                }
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

        private static QuickSlotLayout.DockBounds DockBounds(UnityEngine.Rect rect)
            =>new QuickSlotLayout.DockBounds(rect.xMin,rect.yMin,rect.xMax,rect.yMax);

        // Soft integration with ValheimHUD's existing Core canvas. No assembly
        // reference, no patch of its player HUD and no requirement to install
        // it. Keep the strip in the same canvas to inherit live scale/offsets
        // and avoid a circular obstacle negotiation with the native HUD.
        private bool TryFoodDock(RectTransform nativeBar,float nativePitch,int columns,int rows,
            out RectTransform parent,out QuickSlotLayout.FoodDock dock)
        {
            parent=null;dock=default;
            if(!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("asboldyrev.valheim.hud",out var info) ||
                info.Instance==null || !info.Instance.isActiveAndEnabled)return false;
            if(customHudRoot==null && Time.unscaledTime>=nextFoodSearch)
            {
                nextFoodSearch=Time.unscaledTime+.25f;
                customHudRoot=GameObject.Find("ValheimHUD player")?.transform as RectTransform;
            }
            if(customHudRoot==null || !customHudRoot.gameObject.activeInHierarchy)return false;
            var canvas=customHudRoot.GetComponent<Canvas>();
            if(canvas==null || !canvas.isActiveAndEnabled)return false;
            parent=customHudRoot; // active even if geometry is temporarily unavailable
            var food=customHudRoot.Find("Food column") as RectTransform;
            var resources=customHudRoot.Find("Player resources") as RectTransform;
            if(!BoundsIn(food,customHudRoot,out var foods) || !BoundsIn(resources,customHudRoot,out var meters))return false;
            // External icon plates may extend outside their meter parent.
            foreach(var rect in resources.GetComponentsInChildren<RectTransform>(false))
            {
                if(!BoundsIn(rect,customHudRoot,out var element))continue;
                meters=UnityEngine.Rect.MinMaxRect(Mathf.Min(meters.xMin,element.xMin),Mathf.Min(meters.yMin,element.yMin),
                    Mathf.Max(meters.xMax,element.xMax),Mathf.Max(meters.yMax,element.yMax));
            }
            // The native hotbar and the Core HUD can use different
            // Canvas scales. Project the original cell pitch through screen
            // space, then convert it to the destination canvas. Changing
            // food icon size only changes the anchor, not our cell size.
            var sourceCanvas=nativeBar.GetComponentInParent<Canvas>()?.rootCanvas;
            if(sourceCanvas==null)return false;
            var targetCanvas=canvas.rootCanvas;
            var sourceCamera=sourceCanvas.renderMode==RenderMode.ScreenSpaceOverlay?null:sourceCanvas.worldCamera;
            var targetCamera=targetCanvas.renderMode==RenderMode.ScreenSpaceOverlay?null:targetCanvas.worldCamera;
            var start=RectTransformUtility.WorldToScreenPoint(sourceCamera,nativeBar.TransformPoint(Vector3.zero));
            var end=RectTransformUtility.WorldToScreenPoint(sourceCamera,nativeBar.TransformPoint(Vector3.right*nativePitch));
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(customHudRoot,start,targetCamera,out var first) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(customHudRoot,end,targetCamera,out var second))return false;
            float pitch=Mathf.Abs(second.x-first.x);
            if(!(pitch>1f) || float.IsInfinity(pitch))return false;
            if(!QuickSlotLayout.TryFoodDock(DockBounds(customHudRoot.rect),DockBounds(foods),DockBounds(meters),
                columns,rows,pitch*.86f,pitch*.94f,pitch*.12f,out dock))return false;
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
            int columns=QuickSlotLayout.HudColumns(owner.Count,owner.HudRows);
            int rows=QuickSlotLayout.RowCount(owner.Count,columns);
            if(TryFoodDock(barRect,nativePitch,columns,rows,out var foodParent,out var dock))
            {
                var foodSkin=ReadHudSkin(bar);
                Ensure(hud,foodParent,dock.Size,dock.Step,foodSkin?.Key??barRect.GetComponentInChildren<TMP_Text>(true),
                    false,rowStep:dock.Step,hudSkin:foodSkin);
                hud.Root.pivot=new Vector2(0,1);
                hud.Root.localPosition=new Vector3(dock.X,dock.Y,0);
                hud.Root.gameObject.SetActive(true);
                owner.ReportLayout("ValheimHUD food ("+dock.Side+"); "+rows+" row(s), "+columns+" column(s)");
                Update(hud,inv,false);
                return;
            }
            // If docking is impossible while the custom HUD is active, use
            // the top strip instead of feeding a bottom obstacle back into
            // the HUD's own avoidance logic and creating a layout loop.
            bool bottom=foodParent==null && owner.HudPosition==QuickSlotHudPosition.Bottom;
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
                        float scale=QuickSlotLayout.FitScale(QuickSlotLayout.RowWidth(columns,size,step),available);
                        if (scale>=.55f) { size*=scale; step*=scale; }
                        else bottom=false;
                    }
                }
                if (bottom)
                {
                    y=QuickSlotLayout.BottomTop(center,size,step,rows);
                    if (parent.rect.height>pitch*4f)
                        y=Mathf.Clamp(y,parent.rect.yMin+QuickSlotLayout.StripHeight(rows,size,step)+gap,parent.rect.yMax-gap);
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
                if(foodParent!=null) anchor="ValheimHUD dock unavailable; "+anchor;
                else if (owner.HudPosition==QuickSlotHudPosition.Bottom) anchor="bottom unavailable; "+anchor;
            }
            var skin=ReadHudSkin(bar);
            Ensure(hud,parent,size,step,skin?.Key??barRect.GetComponentInChildren<TMP_Text>(true),false,rowStep:step,hudSkin:skin);
            hud.Root.pivot=new Vector2(0,1);
            hud.Root.localPosition=new Vector3(x,y,0);
            hud.Root.gameObject.SetActive(true);
            owner.ReportLayout(anchor+"; "+rows+" row(s), "+columns+" column(s); native HUD background="+(skin?.Background!=null)+", key="+(skin?.Key!=null)+", amount="+(skin?.Amount!=null));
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
        internal void Tick(Player player, RectTransform host,bool showInventory,bool windowVisible)
        {
            var inv=player.GetInventory();
            if (inv==null) { Hide(); return; }
            if (InventoryGui.IsVisible())
            {
                hud.Remove();
                if (showInventory) TickInventory(inv,host);
                else inventory.Remove(); // hidden sidebar must not spawn the standalone fallback
            }
            else if (windowVisible || (host != null && host.gameObject.activeInHierarchy))
            {
                hud.Remove(); // retain the integrated strip during closing, never show gameplay HUD over it
                if (!showInventory) inventory.Remove();
            }
            else { inventory.Remove(); TickHud(inv); }
        }
        internal void Hide() { hud.Remove(); inventory.Remove(); }
        public void Dispose() => Hide();
    }
}

