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
    // Use the real native scroll view, container grid and action buttons. Only
    // fixed chrome is docked; scrolled content never determines the panel bounds.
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
            private readonly TextAlignmentOptions alignment;
            internal TextState(TMP_Text t,TextRole role,float targetSize,bool strong)
            {
                text=t; font=t.font; material=t.fontSharedMaterial; size=t.fontSize; min=t.fontSizeMin; max=t.fontSizeMax;
                style=t.fontStyle; color=t.color; auto=t.enableAutoSizing; alignment=t.alignment;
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
                text.fontStyle=style; text.color=color; text.enableAutoSizing=auto; text.alignment=alignment;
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


        private sealed class RectState
        {
            internal readonly RectTransform Rect;
            private readonly Vector2 min,max,pivot,size;
            private readonly Vector3 pos,scale;
            internal RectState(RectTransform rect)
            {
                Rect=rect; min=rect.anchorMin; max=rect.anchorMax; pivot=rect.pivot;
                size=rect.sizeDelta; pos=rect.anchoredPosition3D; scale=rect.localScale;
            }
            internal void Restore()
            {
                if(Rect==null) return;
                Rect.anchorMin=min; Rect.anchorMax=max; Rect.pivot=pivot; Rect.sizeDelta=size; 
                Rect.anchoredPosition3D=pos; Rect.localScale=scale;
            }
        }

        private readonly Action<string> log;
        private string lastWarning;
        internal ContainerPreview(Action<string> log) { this.log=log; }
        private void Report(string message) { if(lastWarning!=message) { lastWarning=message; log(message); } }

        private Container current, blockedSource;
        private float blockedWidth, blockedHeight, blockedCanvasHeight;
        private RectTransform root, background, frame, weightCard;
        private Color oldBackground;
        private TextMeshProUGUI title, count, weightLabel, weightValue;
        private TMP_Text nativeName, nativeWeight;
        private ButtonState takeState, stackState;
        private RectState takeRect, stackRect, areaState, viewportState, scrollbarState;
        private RectTransform scrollArea, viewport, scrollbar;
        private ScrollRect scroll;
        private readonly Dictionary<Graphic,bool> hidden=new Dictionary<Graphic,bool>();
        private readonly List<RectTransform> slotRects=new List<RectTransform>();
        private readonly List<InventoryCellSkin> slots=new List<InventoryCellSkin>();
        private readonly Vector3[] corners=new Vector3[4];
        private Vector2 originalPosition, appliedPosition;
        private bool placed;
        private float originalAreaHeight, originalViewportHeight, originalScrollbarHeight;
        private float lastReduction=-1f;
        private static readonly Vector2 TopLeft=new Vector2(0,1);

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

        // RectTransforms remain in their native parents. Move only fixed panel
        // controls, not scroll content or native cell positions.
        private void PutCanvas(RectTransform r,RectTransform space,float x,float top,float width,float height)
        {
            if(r==null || width<=0 || height<=0) return;
            if(Bounds(r,space,out var old) && Mathf.Abs(old.xMin-x)<.05f && Mathf.Abs(old.yMax-top)<.05f &&
                Mathf.Abs(old.width-width)<.05f && Mathf.Abs(old.height-height)<.05f) return;
            var size=r.InverseTransformVector(space.TransformVector(new Vector3(width,height,0)));
            r.anchorMin=r.anchorMax=TopLeft; r.pivot=TopLeft;
            r.sizeDelta=new Vector2(Mathf.Abs(size.x),Mathf.Abs(size.y));
            float plane=space.InverseTransformPoint(r.position).z;
            r.position=space.TransformPoint(new Vector3(x,top,plane));
        }

        private void HideGraphic(Graphic g)
        {
            if(g==null) return;
            if(!hidden.ContainsKey(g)) hidden.Add(g,g.enabled);
            g.enabled=false;
        }

        private void HideNativeWeight()
        {
            if(nativeWeight==null) return;
            HideGraphic(nativeWeight);
            // The original badge is a separate header/weight group. Only hide
            // that group when it contains no unrelated text or button.
            var group=nativeWeight.transform.parent;
            if(group==null || group==root || group==background || !group.IsChildOf(root)) return;
            var texts=group.GetComponentsInChildren<TMP_Text>(true);
            if(texts.Length!=1 || texts[0]!=nativeWeight || group.GetComponentsInChildren<Button>(true).Length!=0) return;
            foreach(var graphic in group.GetComponentsInChildren<Graphic>(true)) HideGraphic(graphic);
        }

        private void Create(InventoryGui gui,Container source,RectTransform panel,Image bg,IList elements,float dy)
        {
            current=source; root=panel; background=bg.rectTransform;
            originalPosition=root.anchoredPosition;
            oldBackground=bg.color;
            var transparent=oldBackground; transparent.a=0; bg.color=transparent;
            frame=InventoryCellSkin.OpaqueWindow(root,"ValheimInventory.ContainerWindow");
            frame.SetAsFirstSibling();
            title=EquipmentPreview.Text(frame,TextRole.Title,Tone.Ink,TextAlignmentOptions.MidlineLeft,true);
            count=EquipmentPreview.Text(frame,TextRole.Caption,Tone.Muted);
            weightCard=ModCore.UI.Panel(frame,"Weight metric",Surface.Card,1,false);
            weightLabel=EquipmentPreview.Text(weightCard,TextRole.Caption,Tone.Muted);
            weightValue=EquipmentPreview.Text(weightCard,TextRole.Body,Tone.Ink,TextAlignmentOptions.MidlineRight,true);
            EquipmentPreview.FontSize(title,dy*.32f); EquipmentPreview.FontSize(count,dy*.18f);
            EquipmentPreview.FontSize(weightLabel,dy*.16f); EquipmentPreview.FontSize(weightValue,dy*.22f);
            nativeName=TextField(gui,"m_containerName"); nativeWeight=TextField(gui,"m_containerWeight");
            HideGraphic(nativeName); HideNativeWeight();
            var take=ButtonField(gui,"m_takeAllButton");
            if(take!=null) { takeRect=new RectState((RectTransform)take.transform); takeState=new ButtonState(take,dy*.17f); }
            var stack=ButtonField(gui,"m_stackAllButton");
            if(stack!=null) { stackRect=new RectState((RectTransform)stack.transform); stackState=new ButtonState(stack,dy*.17f); }
            var first=EquipmentPreview.Rect(elements[0]);
            if(first!=null)
                foreach(var candidate in root.GetComponentsInChildren<ScrollRect>(true))
                    if(candidate.content!=null && (first==candidate.content || first.IsChildOf(candidate.content)))
                    {
                        scroll=candidate;
                        scrollArea=candidate.transform as RectTransform;
                        viewport=candidate.viewport!=null?candidate.viewport:scrollArea;
                        scrollbar=candidate.verticalScrollbar!=null?candidate.verticalScrollbar.transform as RectTransform:null;
                        break;
                    }
            if(scrollArea!=null && scrollArea!=root && scrollArea!=scroll.content)
            {
                areaState=new RectState(scrollArea); originalAreaHeight=scrollArea.rect.height;
                if(viewport!=null && viewport!=scrollArea && viewport!=scroll.content)
                { viewportState=new RectState(viewport); originalViewportHeight=viewport.rect.height; }
                if(scrollbar!=null && scrollbar!=scrollArea)
                { scrollbarState=new RectState(scrollbar); originalScrollbarHeight=scrollbar.rect.height; }
            }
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

        private void ResizeKeepingTop(RectTransform rect,float height,RectTransform space)
        {
            if(rect==null || height<=1 || Mathf.Abs(rect.rect.height-height)<.05f) return;
            bool measured=Bounds(rect,space,out var before);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
            if(measured && Bounds(rect,space,out var after))
                rect.position+=space.TransformVector(new Vector3(0,before.yMax-after.yMax,0));
        }

        // Only used on a genuinely cramped screen. Keep the viewport, scrollbar
        // and native ScrollRect; never resize/translate content or alter its
        // normalized position. No geometry changes during an ordinary scroll.
        private bool FitViewport(float reduction,RectTransform space)
        {
            if(Mathf.Abs(lastReduction-reduction)<.1f) return true;
            if(reduction<.1f)
            {
                if(lastReduction>0) { areaState?.Restore(); viewportState?.Restore(); scrollbarState?.Restore(); }
                lastReduction=0; return true;
            }
            if(scroll==null || areaState==null || viewport==null || !scroll.vertical) return false;
            // Restore the fixed geometry before calculating the new clipped
            // viewport. This happens only when available screen space changes.
            areaState.Restore(); viewportState?.Restore(); scrollbarState?.Restore();
            if(!Bounds(scrollArea,space,out var a) || !Bounds(viewport,space,out var v)) return false;
            float areaTarget=originalAreaHeight-reduction*originalAreaHeight/a.height;
            float viewTarget=viewportState!=null?originalViewportHeight-reduction*originalViewportHeight/v.height:areaTarget;
            if(areaTarget<40 || viewTarget<40) return false;
            ResizeKeepingTop(scrollArea,areaTarget,space);
            if(viewportState!=null) ResizeKeepingTop(viewport,viewTarget,space);
            if(scrollbarState!=null && scrollbar!=null && Bounds(scrollbar,space,out var sb) && sb.height>1)
            {
                // A stretched track may already have resized with the area.
                float worldPerUnit=sb.height/Mathf.Max(1,scrollbar.rect.height);
                float desired=originalScrollbarHeight-reduction/worldPerUnit;
                if(desired>20) ResizeKeepingTop(scrollbar,desired,space);
            }
            lastReduction=reduction;
            return true;
        }

        internal void Tick(InventoryGui gui,RectTransform playerWindow,InventoryWindowLayout layout,float dx,float dy)
        {
            var source=EquipmentPreview.Read(gui,"m_currentContainer") as Container;
            var panel=EquipmentPreview.TransformOf(EquipmentPreview.Read(gui,"m_container")) as RectTransform;
            var grid=EquipmentPreview.Read(gui,"m_containerGrid");
            if(source==null || panel==null || playerWindow==null || !panel.gameObject.activeInHierarchy ||
                playerWindow.IsChildOf(panel) || !(EquipmentPreview.Read(grid,"m_elements") is IList elements) || elements.Count==0)
            { Restore(); return; }
            var bg=panel.Find("Bkg")?.GetComponent<Image>() ?? panel.Find("Background")?.GetComponent<Image>();
            if(bg==null) { Restore(); Report("Container window: native background not found; left native."); return; }
            var canvas=playerWindow.GetComponentInParent<Canvas>();
            if(canvas==null || !(canvas.rootCanvas.transform is RectTransform space) || !panel.IsChildOf(space))
            { Restore(); return; }
            if(!Bounds(playerWindow,space,out var initialBag)) return;
            if(blockedSource==source && Mathf.Abs(initialBag.width-blockedWidth)<.1f &&
                Mathf.Abs(initialBag.height-blockedHeight)<.1f && Mathf.Abs(space.rect.height-blockedCanvasHeight)<.1f) return;
            blockedSource=null;
            if(root!=panel || background!=bg.rectTransform || current!=source)
            {
                Restore();
                if(!Bounds(bg.rectTransform,space,out _)) return;
                Create(gui,source,panel,bg,elements,dy);
                Report("Container window: fixed docking with native scroll viewport.");
            }
            if(placed && Vector2.Distance(root.anchoredPosition,appliedPosition)>.2f)
                originalPosition=root.anchoredPosition;
            if(!Bounds(playerWindow,space,out var bag) || !Bounds(background,space,out var native)) return;
            float sx=bag.width/layout.Width, sy=bag.height/layout.Height;
            float px=dx*sx, py=dy*sy;
            // The native background does not move with scrolling: this is the
            // sole placement reference. The clipped viewport can be shortened,
            // but hidden native cells never influence height, width or scale.
            var dock=ContainerWindowLayout.Below(bag.xMin,bag.yMin,bag.width,native.height,space.rect.yMin,46f,py*1.35f);
            if(dock.Height<=0 || !FitViewport(dock.ViewportReduction,space))
            {
                blockedSource=source; blockedWidth=bag.width; blockedHeight=bag.height; blockedCanvasHeight=space.rect.height;
                Restore();
                Report("Container window: native viewport cannot fit below player window at this UI scale.");
                return;
            }
            var delta=new Vector3(dock.Left-native.xMin,dock.Top-native.yMax,0);
            if(delta.sqrMagnitude>.0025f) root.position+=space.TransformVector(delta);
            appliedPosition=root.anchoredPosition; placed=true;
            var transparent=oldBackground; transparent.a=0; bg.color=transparent;
            PutCanvas(frame,space,dock.Left,dock.Top,dock.Width,dock.Height);
            UpdateSlots(elements);
            HideGraphic(nativeName); HideNativeWeight();

            var inv=source.GetInventory();
            int used=inv!=null?inv.GetAllItems().Count:0;
            int capacity=inv!=null?inv.GetWidth()*inv.GetHeight():elements.Count;
            Ui.Set(title,nativeName!=null?nativeName.text:ModCore.Translate("Container","Хранилище","Behälter"));
            Ui.Set(count,used+"/"+capacity);
            Ui.Set(weightLabel,ModCore.Translate("Weight","Вес","Gewicht"));
            Ui.Set(weightValue,inv!=null?inv.GetTotalWeight().ToString("0.#"):(nativeWeight!=null?nativeWeight.text:"—"));

            float pad=layout.Padding*sx, rowTop=dock.Top-layout.Padding*sy;
            float inner=dock.Width-2*pad, actionGap=px*.12f;
            float takeWidth=Mathf.Min(px*1.75f,inner*.18f), stackWidth=Mathf.Min(px*2.35f,inner*.23f);
            float weightWidth=Mathf.Min(px*1.95f,inner*.19f);
            float right=dock.Left+dock.Width-pad;
            float stackX=right-stackWidth, takeX=stackX-actionGap-takeWidth;
            float weightX=takeX-actionGap-weightWidth;
            float left=dock.Left+pad, countWidth=Mathf.Min(px*.96f,(weightX-left)*.26f);
            float titleMax=Mathf.Max(px*.50f,weightX-left-countWidth-px*.20f);
            float titleW=Mathf.Min(titleMax,(title.GetPreferredValues(title.text).x+dx*.06f)*sx);
            float rowHeight=py*.43f;
            PutCanvas(title.rectTransform,space,left,rowTop,titleW,rowHeight);
            PutCanvas(count.rectTransform,space,left+titleW+px*.10f,rowTop,countWidth,rowHeight);
            PutCanvas(weightCard,space,weightX,rowTop,weightWidth,rowHeight);
            PutCanvas(weightLabel.rectTransform,space,weightX+px*.10f,rowTop,weightWidth*.45f,rowHeight);
            PutCanvas(weightValue.rectTransform,space,weightX+weightWidth*.47f,rowTop,weightWidth*.46f,rowHeight);
            if(takeRect!=null) PutCanvas(takeRect.Rect,space,takeX,rowTop,takeWidth,rowHeight);
            if(stackRect!=null) PutCanvas(stackRect.Rect,space,stackX,rowTop,stackWidth,rowHeight);
        }

        internal void Restore()
        {
            if(root!=null && placed && Vector2.Distance(root.anchoredPosition,appliedPosition)<.2f)
                root.anchoredPosition=originalPosition;
            foreach(var skin in slots) skin.Restore(); slots.Clear(); slotRects.Clear();
            takeState?.Restore(); stackState?.Restore(); takeRect?.Restore(); stackRect?.Restore();
            if(lastReduction>0f) { areaState?.Restore(); viewportState?.Restore(); scrollbarState?.Restore(); }
            foreach(var entry in hidden) if(entry.Key!=null) entry.Key.enabled=entry.Value;
            hidden.Clear();
            if(background!=null && background.GetComponent<Image>() is Image bg) bg.color=oldBackground;
            EquipmentPreview.DestroyNode(frame);
            current=null; root=null; background=null; frame=null; nativeName=null; nativeWeight=null;
            takeState=null; stackState=null; takeRect=null; stackRect=null;
            scroll=null; scrollArea=null; viewport=null; scrollbar=null;
            areaState=null; viewportState=null; scrollbarState=null; lastReduction=-1; placed=false;
        }
    }
}
