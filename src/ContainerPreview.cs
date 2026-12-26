using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // Restyle and translate the native container as a unit. The original grid,
    // native button listeners, gamepad groups and transfer calls remain in place.
    internal sealed class ContainerPreview
    {
        private sealed class ImageState
        {
            internal readonly Image Image;
            private readonly Sprite sprite, overrideSprite;
            private readonly Image.Type type;
            private readonly Color color;
            private readonly bool aspect;
            internal ImageState(Image image)
            {
                Image=image; sprite=image.sprite; overrideSprite=image.overrideSprite;
                type=image.type; color=image.color; aspect=image.preserveAspect;
            }
            internal void Paint(Surface surface)
            {
                if (Image==null) return;
                Image.sprite=ModCore.UI.Theme.Art(surface); Image.overrideSprite=null;
                Image.type=Image.Type.Sliced; Image.preserveAspect=false; Image.color=Color.white;
            }
            internal void Restore()
            {
                if (Image==null) return;
                Image.sprite=sprite; Image.overrideSprite=overrideSprite==sprite?null:overrideSprite;
                Image.type=type; Image.color=color; Image.preserveAspect=aspect;
            }
        }
        private sealed class TextState
        {
            private readonly TMP_Text text;
            private readonly TMP_FontAsset font;
            private readonly Material material;
            private readonly float size,min,max;
            private readonly FontStyles style;
            private readonly Color color;
            private readonly bool auto;
            internal TextState(TMP_Text t,TextRole role,float targetSize,bool strong)
            {
                text=t; font=t.font; material=t.fontSharedMaterial; size=t.fontSize; min=t.fontSizeMin; max=t.fontSizeMax;
                style=t.fontStyle; color=t.color; auto=t.enableAutoSizing;
                var coreFont=ModCore.UI.Theme.Font(role); if (coreFont!=null) t.font=coreFont;
                t.fontStyle=strong?FontStyles.Bold:FontStyles.Normal;
                t.color=ModCore.UI.C(Tone.Ink); t.enableAutoSizing=true;
                t.fontSize=targetSize; t.fontSizeMin=Mathf.Min(10,targetSize); t.fontSizeMax=targetSize;
            }
            internal void Restore()
            {
                if (text==null) return;
                text.font=font; if (material!=null) text.fontSharedMaterial=material;
                text.fontSize=size; text.fontSizeMin=min; text.fontSizeMax=max;
                text.fontStyle=style; text.color=color; text.enableAutoSizing=auto;
            }
        }
        private sealed class ButtonState
        {
            private readonly Button button;
            private readonly Selectable.Transition transition;
            private readonly ColorBlock colors;
            private readonly ImageState image;
            private readonly TextState[] labels;
            internal ButtonState(Button item,float size)
            {
                button=item; transition=item.transition; colors=item.colors;
                if (item.targetGraphic is Image bg) { image=new ImageState(bg); image.Paint(Surface.Button); }
                item.transition=Selectable.Transition.ColorTint;
                var c=colors; c.normalColor=Color.white;
                c.highlightedColor=ModCore.UI.C(Tone.Hover); c.pressedColor=ModCore.UI.C(Tone.Pressed);
                c.selectedColor=Color.white; c.disabledColor=new Color(.65f,.65f,.65f,1); item.colors=c;
                var children=item.GetComponentsInChildren<TMP_Text>(true);
                labels=new TextState[children.Length];
                for(int i=0;i<children.Length;i++) labels[i]=new TextState(children[i],TextRole.Body,size,true);
            }
            internal void Restore()
            {
                if (button!=null) { button.transition=transition; button.colors=colors; }
                image?.Restore(); foreach(var label in labels) label.Restore();
            }
        }

        private readonly Action<string> log;
        private string lastWarning;
        internal ContainerPreview(Action<string> log) { this.log=log; }
        private void Report(string message) { if(lastWarning!=message) { lastWarning=message; log(message); } }
        private RectTransform root, background, solid;
        private ImageState backgroundState, weightBackground;
        private TextState nameState, weightState;
        private ButtonState takeState, stackState;
        private RectTransform weightRect;
        private readonly List<RectTransform> slotRects=new List<RectTransform>();
        private readonly List<InventoryCellSkin> slots=new List<InventoryCellSkin>();
        private readonly Vector3[] corners=new Vector3[4];
        private Vector2 originalPosition, appliedPosition;
        private Vector3 originalScale, appliedScale;
        private bool placed;

        private static TMP_Text TextField(InventoryGui gui,string field)
        {
            var value=EquipmentPreview.Read(gui,field);
            return value as TMP_Text ?? EquipmentPreview.TransformOf(value)?.GetComponent<TMP_Text>();
        }
        private static Button ButtonField(InventoryGui gui,string field)
        {
            var value=EquipmentPreview.Read(gui,field);
            return value as Button ?? EquipmentPreview.TransformOf(value)?.GetComponent<Button>();
        }

        private bool Bounds(RectTransform rect,RectTransform space,out Rect result)
        {
            result=default;
            if (rect==null || !rect.gameObject.activeInHierarchy) return false;
            rect.GetWorldCorners(corners);
            var point=space.InverseTransformPoint(corners[0]);
            float l=point.x,r=point.x,b=point.y,t=point.y;
            for(int i=1;i<4;i++)
            {
                point=space.InverseTransformPoint(corners[i]);
                l=Mathf.Min(l,point.x); r=Mathf.Max(r,point.x); b=Mathf.Min(b,point.y); t=Mathf.Max(t,point.y);
            }
            if (float.IsNaN(l)||float.IsNaN(t)||float.IsInfinity(l)||float.IsInfinity(t)||r-l<.1f||t-b<.1f) return false;
            result=Rect.MinMaxRect(l,b,r,t); return true;
        }
        private static Rect Union(Rect a,Rect b)
            => Rect.MinMaxRect(Mathf.Min(a.xMin,b.xMin),Mathf.Min(a.yMin,b.yMin),
                Mathf.Max(a.xMax,b.xMax),Mathf.Max(a.yMax,b.yMax));

        private void Create(InventoryGui gui,RectTransform panel,Image bg,IList elements)
        {
            root=panel; background=bg.rectTransform;
            originalPosition=root.anchoredPosition; originalScale=root.localScale;
            backgroundState=new ImageState(bg);
            backgroundState.Paint(Surface.Window);
            // A solid underlay makes the window opaque even if a future Core
            // theme's decorative sprite uses translucent interior pixels.
            solid=Ui.Node(background.parent,"ValheimInventory.ContainerSolid");
            var image=solid.gameObject.AddComponent<Image>(); var color=ModCore.UI.C(Tone.Surface);
            color.a=1; image.color=color; image.raycastTarget=false;
            solid.SetSiblingIndex(background.GetSiblingIndex());
            CopyRect();
            float size=equipmentSlotSize(elements);
            var name=TextField(gui,"m_containerName");
            if(name!=null) nameState=new TextState(name,TextRole.Title,size*.29f,true);
            var take=ButtonField(gui,"m_takeAllButton");
            if(take!=null) takeState=new ButtonState(take,size*.19f);
            var stack=ButtonField(gui,"m_stackAllButton");
            if(stack!=null) stackState=new ButtonState(stack,size*.19f);
            var weight=TextField(gui,"m_containerWeight");
            if(weight!=null)
            {
                weightState=new TextState(weight,TextRole.Body,size*.20f,true);
                weightRect=weight.rectTransform;
                var weightParent=weight.transform.parent as RectTransform;
                if(weightParent!=null && weightParent!=root && weightParent!=background &&
                    weightParent.name.IndexOf("weight",StringComparison.OrdinalIgnoreCase)>=0)
                {
                    weightRect=weightParent;
                    var weightImage=weightParent.GetComponent<Image>();
                    if(weightImage!=null) { weightBackground=new ImageState(weightImage); weightBackground.Paint(Surface.Card); }
                }
            }
        }

        private static float equipmentSlotSize(IList elements)
        {
            var slot=EquipmentPreview.Rect(elements[0]);
            return slot!=null?Mathf.Max(40,slot.rect.height):72f;
        }

        private void CopyRect()
        {
            if(solid==null||background==null) return;
            solid.anchorMin=background.anchorMin; solid.anchorMax=background.anchorMax;
            solid.pivot=background.pivot; solid.sizeDelta=background.sizeDelta;
            solid.anchoredPosition3D=background.anchoredPosition3D;
            solid.localRotation=background.localRotation; solid.localScale=background.localScale;
        }
        private void UpdateSlots(IList elements)
        {
            bool same=slotRects.Count==elements.Count;
            if(same) for(int i=0;i<elements.Count;i++)
                if(slotRects[i]!=EquipmentPreview.Rect(elements[i])) { same=false; break; }
            if(!same)
            {
                foreach(var skin in slots) skin.Restore();
                slots.Clear(); slotRects.Clear();
                for(int i=0;i<elements.Count;i++)
                {
                    var r=EquipmentPreview.Rect(elements[i]);
                    if(r==null || !r.IsChildOf(root)) continue;
                    slotRects.Add(r); slots.Add(new InventoryCellSkin(r,elements[i]));
                }
            }
            foreach(var skin in slots) skin.Set(false,false);
        }

        internal void Tick(InventoryGui gui,RectTransform playerWindow)
        {
            var panel=EquipmentPreview.TransformOf(EquipmentPreview.Read(gui,"m_container")) as RectTransform;
            var grid=EquipmentPreview.Read(gui,"m_containerGrid");
            if(panel==null || playerWindow==null || !panel.gameObject.activeInHierarchy ||
                playerWindow.IsChildOf(panel) || !(EquipmentPreview.Read(grid,"m_elements") is IList elements) || elements.Count==0)
            { Restore(); return; }
            var bg=panel.Find("Bkg")?.GetComponent<Image>() ?? panel.Find("Background")?.GetComponent<Image>();
            if(bg==null) { Restore(); Report("Container window: native background not found; left native."); return; }
            var canvas=playerWindow.GetComponentInParent<Canvas>();
            if(canvas==null || !(canvas.rootCanvas.transform is RectTransform space) || !panel.IsChildOf(space))
            { Restore(); return; }
            if(root!=panel || background!=bg.rectTransform)
            {
                Restore();
                if(!Bounds(bg.rectTransform,space,out _)) return;
                Create(gui,panel,bg,elements);
                Report("Container window: native grid and controls skinned.");
            }
            // Respect a new native anchor/scale if inventory dimensions, animation
            // or another UI mod rewrote them since our previous LateUpdate.
            if(placed)
            {
                if(Vector2.Distance(root.anchoredPosition,appliedPosition)>.2f) originalPosition=root.anchoredPosition;
                if(Vector3.Distance(root.localScale,appliedScale)>.002f) originalScale=root.localScale;
            }
            root.anchoredPosition=originalPosition; root.localScale=originalScale;
            backgroundState.Paint(Surface.Window); CopyRect(); UpdateSlots(elements);
            if(!Bounds(playerWindow,space,out var bag) || !Bounds(background,space,out var native))
            { placed=false; return; }
            Rect extent=native;
            foreach(var slot in slotRects) if(Bounds(slot,space,out var r)) extent=Union(extent,r);
            if(Bounds(weightRect,space,out var weight)) extent=Union(extent,weight);
            // Keep the entire chest (including its original weight badge) clear
            // of the player window and visible within the game canvas.
            const float gap=12f, bottomMargin=46f;
            float canvasRight=space.rect.xMax-gap;
            var craft=EquipmentPreview.TransformOf(EquipmentPreview.Read(gui,"m_crafting")) as RectTransform;
            if(Bounds(craft,space,out var crafting) && crafting.xMin>bag.xMax)
                canvasRight=Mathf.Min(canvasRight,crafting.xMin-gap);
            float left=Mathf.Max(bag.xMin,space.rect.xMin+gap);
            float belowTop=bag.yMin-gap;
            float rightLeft=bag.xMax+gap;
            float rightTop=Mathf.Min(bag.yMax,space.rect.yMax-gap);
            var placement=ContainerWindowLayout.Choose(extent.width,extent.height,
                canvasRight-left,belowTop-(space.rect.yMin+bottomMargin),
                canvasRight-rightLeft,rightTop-(space.rect.yMin+bottomMargin));
            if(placement.Scale<.12f) { placed=false; Report("Container window: not enough canvas space for safe placement."); return; }
            root.localScale=originalScale*placement.Scale;
            // Recompute measured bounds after scaling about the root's native pivot.
            if(!Bounds(background,space,out var resized)) { root.localScale=originalScale; placed=false; return; }
            Rect resizedExtent=resized;
            foreach(var slot in slotRects) if(Bounds(slot,space,out var slotBounds)) resizedExtent=Union(resizedExtent,slotBounds);
            if(Bounds(weightRect,space,out var weightBounds)) resizedExtent=Union(resizedExtent,weightBounds);
            float targetLeft=placement.Beside?rightLeft:left;
            float targetTop=placement.Beside?rightTop:belowTop;
            root.position+=space.TransformVector(new Vector3(targetLeft-resizedExtent.xMin,targetTop-resizedExtent.yMax,0));
            appliedPosition=root.anchoredPosition; appliedScale=root.localScale; placed=true;
        }

        internal void Restore()
        {
            if(root!=null && placed)
            {
                if(Vector2.Distance(root.anchoredPosition,appliedPosition)<.2f) root.anchoredPosition=originalPosition;
                if(Vector3.Distance(root.localScale,appliedScale)<.002f) root.localScale=originalScale;
            }
            foreach(var skin in slots) skin.Restore(); slots.Clear(); slotRects.Clear();
            takeState?.Restore(); stackState?.Restore(); nameState?.Restore(); weightState?.Restore();
            backgroundState?.Restore(); weightBackground?.Restore(); EquipmentPreview.DestroyNode(solid);
            takeState=null; stackState=null; nameState=null; weightState=null; backgroundState=null; weightBackground=null;
            root=null; background=null; solid=null; weightRect=null; placed=false;
        }
    }
}
