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
        private readonly SortIcons sortIcons;
        private readonly ContainerActions actions;
        private InventoryActionToolbar toolbar;
        private string lastWarning;
        internal ContainerPreview(Action<string> log,SortIcons icons,ContainerActions actions)
        { this.log=log; sortIcons=icons; this.actions=actions; }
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
        private ScrollRect.ScrollbarVisibility originalScrollbarVisibility;
        private RectTransform content;
        private float originalContentX, appliedContentX, originalContentHeight;
        private bool contentShifted;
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
            if (rect==null) return false;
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
        // controls; native cell positions and the vertical scroll offset are retained.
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
            // Capture the exact native container represented by this toolbar.
            toolbar=new InventoryActionToolbar(frame,sortIcons,log,mode=>actions.Sort(source,mode),()=>actions.Merge(source));
            title=EquipmentPreview.Text(frame,TextRole.Title,Tone.Ink,TextAlignmentOptions.MidlineLeft,true);
            count=EquipmentPreview.Text(frame,TextRole.Caption,Tone.Muted);
            weightCard=ModCore.UI.Panel(frame,"Weight metric",Surface.Card,1,false);
            weightLabel=EquipmentPreview.Text(weightCard,TextRole.Caption,Tone.Muted);
            weightValue=EquipmentPreview.Text(weightCard,TextRole.Body,Tone.Ink,TextAlignmentOptions.MidlineRight,true);
            EquipmentPreview.FontSize(title,dy*.32f); EquipmentPreview.FontSize(count,dy*.18f);
            title.enableWordWrapping=false; title.overflowMode=TextOverflowModes.Ellipsis;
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
                areaState=new RectState(scrollArea);
                if(viewport!=null && viewport!=scrollArea && viewport!=scroll.content)
                    viewportState=new RectState(viewport);
                if(scrollbar!=null && scrollbar!=scrollArea && scrollbar!=viewport)
                    scrollbarState=new RectState(scrollbar);
                originalScrollbarVisibility=scroll.verticalScrollbarVisibility;
                // AutoHideAndExpandViewport drives the viewport's width each
                // time the track becomes visible. Reserve our gutter instead.
                if(originalScrollbarVisibility==ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport)
                    scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
                content=scroll.content;
                originalContentX=content.anchoredPosition.x;
                originalContentHeight=content.rect.height;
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

        // Layout the fixed viewport and scrollbar independently. The content
        // remains full-size; only its horizontal alignment is corrected, never
        // its vertical coordinate, scroll value, scale or individual cells.
        private bool FitViewport(ContainerWindowLayout.Dock dock,ContainerWindowLayout.GridArea area,
            RectTransform space,float bodyTop,float bodyBottom,IList elements,int columns)
        {
            if(bodyTop-bodyBottom<40 || columns<1 || elements.Count<columns) return false;
            var first=EquipmentPreview.Rect(elements[0]);
            var last=EquipmentPreview.Rect(elements[columns-1]);
            if(!Bounds(first,space,out var firstBounds) || !Bounds(last,space,out var lastBounds)) return false;
            if(lastBounds.xMax-firstBounds.xMin>area.GridWidth+(area.Width-area.GridWidth)*.50f) return false;
            if(scroll==null || areaState==null || viewport==null || content==null || !scroll.vertical)
                return dock.ViewportReduction<.1f && firstBounds.yMax<=bodyTop+.2f &&
                    firstBounds.xMin>=area.Left-.2f && lastBounds.xMax<=area.Left+area.Width+.2f;

            // Reserve real space for the handle, even while hidden. The
            // ScrollRect still owns drag/wheel input, clipping and its thumb.
            PutCanvas(scrollArea,space,area.Left,bodyTop,
                dock.Left+dock.Width-area.Left,bodyTop-bodyBottom);
            if(viewportState!=null)
                PutCanvas(viewport,space,area.Left,bodyTop,area.Width,bodyTop-bodyBottom);
            if(scrollbarState!=null)
                PutCanvas(scrollbar,space,area.TrackLeft,bodyTop,area.TrackWidth,bodyTop-bodyBottom);

            // The native grid may be centred or inset inside its viewport.
            // Align just its X coordinate to the same grid region; the first
            // row can be entirely offscreen vertically without affecting this.
            if(!Bounds(first,space,out firstBounds) || !Bounds(last,space,out lastBounds)) return false;
            float rowWidth=lastBounds.xMax-firstBounds.xMin;
            float targetLeft=area.GridLeft+(area.GridWidth-rowWidth)*.5f;
            float delta=targetLeft-firstBounds.xMin;
            if(Mathf.Abs(delta)>.05f)
            {
                if(!contentShifted || Mathf.Abs(content.anchoredPosition.x-appliedContentX)>.1f)
                    originalContentX=content.anchoredPosition.x;
                var parent=content.parent;
                float localDelta=parent.InverseTransformVector(space.TransformVector(new Vector3(delta,0,0))).x;
                var position=content.anchoredPosition;
                position.x+=localDelta;
                content.anchoredPosition=position;
                appliedContentX=position.x; contentShifted=true;
            }
            return true;
        }

        internal void Tick(InventoryGui gui,RectTransform playerWindow,InventoryWindowLayout layout,float dx,float dy)
        {
            var source=EquipmentPreview.Read(gui,"m_currentContainer") as Container;
            var panel=EquipmentPreview.TransformOf(EquipmentPreview.Read(gui,"m_container")) as RectTransform;
            var grid=EquipmentPreview.Read(gui,"m_containerGrid");
            if(panel==null || playerWindow==null || !panel.gameObject.activeInHierarchy || playerWindow.IsChildOf(panel))
            { Restore(); return; }
            // The game clears m_currentContainer before the closing animation
            // finishes. Keep the existing styled controls until actually hidden.
            if(source==null) { if(root!=panel) Restore(); else toolbar?.Hide(); return; }
            if(!(EquipmentPreview.Read(grid,"m_elements") is IList elements) || elements.Count==0)
            { if(root!=panel || current!=source) Restore(); else toolbar?.Hide(); return; }
            var bg=panel.Find("Bkg")?.GetComponent<Image>() ?? panel.Find("Background")?.GetComponent<Image>();
            if(bg==null) { Restore(); Report("Container window: native background not found; left native."); return; }
            var canvas=playerWindow.GetComponentInParent<Canvas>();
            if(canvas==null || !(canvas.rootCanvas.transform is RectTransform space) || !panel.IsChildOf(space))
            { Restore(); return; }
            if(!Bounds(playerWindow,space,out var initialBag)) { toolbar?.Hide(); return; }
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
            if(!Bounds(playerWindow,space,out var bag) || !Bounds(background,space,out var native)) { toolbar?.Hide(); return; }
            float sx=bag.width/layout.Width, sy=bag.height/layout.Height;
            float px=dx*sx, py=dy*sy;
            var inv=source.GetInventory();
            int used=inv!=null?inv.GetAllItems().Count:0;
            int capacity=inv!=null?inv.GetWidth()*inv.GetHeight():elements.Count;
            Ui.Set(title,nativeName!=null?nativeName.text:ModCore.Translate("Container","Хранилище","Behälter"));
            Ui.Set(count,used+"/"+capacity);
            Ui.Set(weightLabel,ModCore.Translate("Weight","Вес","Gewicht"));
            Ui.Set(weightValue,inv!=null?inv.GetTotalWeight().ToString("0.#"):(nativeWeight!=null?nativeWeight.text:"—"));

            float pad=layout.Padding*sx, padY=layout.Padding*sy;
            float dockWidth=ContainerWindowLayout.MainWidth(layout)*sx;
            float inner=dockWidth-2*pad;
            var header=ContainerWindowLayout.ArrangeHeader(inner,px,py,
                (title.GetPreferredValues(title.text,Mathf.Infinity,Mathf.Infinity).x+dx*.06f)*sx,
                (count.GetPreferredValues(count.text,Mathf.Infinity,Mathf.Infinity).x+dx*.06f)*sx,
                takeRect!=null,stackRect!=null);
            // The dock is based on the ordinary grid, not the equipment or
            // quick-slot sidebar. Native background bounds remain stable.
            // A wrapped header must not steal space from the original grid.
            // Use the native cell size and a fixed content height, not the
            // position of the currently scrolled first/last rows.
            float cellHeight=py*.90f, nativeContentHeight=0;
            if(Bounds(EquipmentPreview.Rect(elements[0]),space,out var cellBounds)) cellHeight=cellBounds.height;
            if(content!=null && originalContentHeight>0)
                nativeContentHeight=Mathf.Abs(space.InverseTransformVector(content.TransformVector(new Vector3(0,originalContentHeight,0))).y);
            float naturalHeight=ContainerWindowLayout.NaturalHeight(native.height,header,padY,py,cellHeight,
                inv!=null?inv.GetHeight():1,nativeContentHeight);
            var dock=ContainerWindowLayout.Below(bag.xMin,bag.yMin,dockWidth,naturalHeight,space.rect.yMin,46f,
                header.Height+2*padY+py*.80f);
            var delta=new Vector3(dock.Left-native.xMin,dock.Top-native.yMax,0);
            if(delta.sqrMagnitude>.0025f) root.position+=space.TransformVector(delta);
            appliedPosition=root.anchoredPosition; placed=true;
            var area=ContainerWindowLayout.ArrangeGrid(dock.Left,dock.Width,pad);
            float rowTop=dock.Top-padY;
            float bodyTop=rowTop-header.Height-py*.12f, bodyBottom=dock.Top-dock.Height+padY;
            if(dock.Height<=0 || inv==null || !FitViewport(dock,area,space,bodyTop,bodyBottom,elements,inv.GetWidth()))
            {
                blockedSource=source; blockedWidth=bag.width; blockedHeight=bag.height; blockedCanvasHeight=space.rect.height;
                Restore();
                Report("Container window: native viewport cannot fit below player grid at this UI scale.");
                return;
            }
            var transparent=oldBackground; transparent.a=0; bg.color=transparent;
            PutCanvas(frame,space,dock.Left,dock.Top,dock.Width,dock.Height);
            UpdateSlots(elements);
            var bar=ContainerWindowLayout.ArrangeToolbar(dock,layout,sx,sy);
            // Never draw over the container cells/scroll track or outside the canvas.
            if(bar.Fits(space.rect.xMax,space.rect.yMin) && source.GetComponentInParent<TombStone>()==null)
            {
                PutCanvas(toolbar.Root,space,bar.Left,bar.Top,bar.Width,bar.Height);
                var player=Player.m_localPlayer;
                toolbar.LayoutContainer(layout,dx,dy,actions.CanSort(player,source),actions.CanMerge(player,source));
            }
            else toolbar?.Hide();
            HideGraphic(nativeName); HideNativeWeight();

            float left=dock.Left+pad, rowHeight=py*.43f;
            float weightX=left+header.WeightX, weightWidth=header.WeightWidth;
            PutCanvas(title.rectTransform,space,left,rowTop,header.TitleWidth,rowHeight);
            PutCanvas(count.rectTransform,space,left+header.CountX,rowTop,header.CountWidth,rowHeight);
            PutCanvas(weightCard,space,weightX,rowTop,weightWidth,rowHeight);
            PutCanvas(weightLabel.rectTransform,space,weightX+px*.10f,rowTop,weightWidth*.45f,rowHeight);
            PutCanvas(weightValue.rectTransform,space,weightX+weightWidth*.47f,rowTop,weightWidth*.46f,rowHeight);
            if(takeRect!=null) PutCanvas(takeRect.Rect,space,left+header.TakeX,rowTop-header.ActionOffset,header.TakeWidth,rowHeight);
            if(stackRect!=null) PutCanvas(stackRect.Rect,space,left+header.StackX,rowTop-header.ActionOffset,header.StackWidth,rowHeight);
        }

        internal void Restore()
        {
            if(root!=null && placed && Vector2.Distance(root.anchoredPosition,appliedPosition)<.2f)
                root.anchoredPosition=originalPosition;
            foreach(var skin in slots) skin.Restore(); slots.Clear(); slotRects.Clear();
            takeState?.Restore(); stackState?.Restore(); takeRect?.Restore(); stackRect?.Restore();
            if(areaState!=null)
            {
                bool restoreX=content!=null && contentShifted && Mathf.Abs(content.anchoredPosition.x-appliedContentX)<.1f;
                areaState.Restore(); viewportState?.Restore(); scrollbarState?.Restore();
                if(scroll!=null) scroll.verticalScrollbarVisibility=originalScrollbarVisibility;
                if(restoreX && content!=null)
                {
                    var position=content.anchoredPosition; position.x=originalContentX;
                    content.anchoredPosition=position;
                }
            }
            foreach(var entry in hidden) if(entry.Key!=null) entry.Key.enabled=entry.Value;
            hidden.Clear();
            if(background!=null && background.GetComponent<Image>() is Image bg) bg.color=oldBackground;
            toolbar?.Hide(); toolbar=null;
            EquipmentPreview.DestroyNode(frame);
            current=null; root=null; background=null; frame=null; nativeName=null; nativeWeight=null;
            takeState=null; stackState=null; takeRect=null; stackRect=null;
            scroll=null; scrollArea=null; viewport=null; scrollbar=null;
            areaState=null; viewportState=null; scrollbarState=null; content=null; originalContentHeight=0; contentShifted=false; placed=false;
        }
    }
}
