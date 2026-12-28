using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // One fixed header above the native recipe scroll column. Future sorting
    // and filter controls belong here, not in the recipe rows or details.
    internal sealed class CraftSearchBar : IDisposable
    {
        private readonly List<Action> undo=new List<Action>();
        private readonly SortIcons icons=new SortIcons();
        private readonly ScrollRect scroll;
        private readonly CraftSearchInputGuard inputGuard;
        private RectTransform outer,host,header;
        private TMP_InputField input;
        private Button clear;
        private TextMeshProUGUI hint,empty;
        private const float BarHeight=26,Gap=3;
        private string language;
        internal string Text=>input!=null?input.text:"";
        internal bool Focused=>input!=null && input.isFocused;
        private CraftSearchBar(ScrollRect scroll,CraftSearchInputGuard inputGuard){this.scroll=scroll;this.inputGuard=inputGuard;}
        private static Rect Bounds(RectTransform r,RectTransform host)
        {
            var corners=new Vector3[4];r.GetWorldCorners(corners);
            var first=host.InverseTransformPoint(corners[0]);
            var last=host.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(first.x,first.y,last.x,last.y);
        }
        private static bool Managed(RectTransform r)
        {
            var group=r.parent!=null?r.parent.GetComponent<LayoutGroup>():null;
            return group!=null && group.isActiveAndEnabled;
        }
        private bool Trim(RectTransform r,float amount)
        {
            if(amount<=.25f)return true;
            if(r==null || Managed(r))return false;
            var bounds=Bounds(r,host);
            if(bounds.height<=amount+50 || r.rect.height<=0)return false;
            var min=r.anchorMin;var max=r.anchorMax;var pivot=r.pivot;
            var size=r.sizeDelta;var pos=r.anchoredPosition3D;
            undo.Add(()=>{if(r!=null){r.anchorMin=min;r.anchorMax=max;r.pivot=pivot;r.sizeDelta=size;r.anchoredPosition3D=pos;}});
            // Resize in its own units, preserving the original bottom edge.
            var before=r.TransformPoint(new Vector3(0,r.rect.yMin,0));
            r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,r.rect.height*(bounds.height-amount)/bounds.height);
            r.position+=before-r.TransformPoint(new Vector3(0,r.rect.yMin,0));
            return true;
        }
        internal static CraftSearchBar TryCreate(ScrollRect scroll,CraftSearchInputGuard inputGuard,Action<string> log)
        {
            if(scroll==null || scroll.content==null || inputGuard==null || !inputGuard.Available)return null;
            var bar=new CraftSearchBar(scroll,inputGuard);
            try
            {
                if(bar.Build()){inputGuard.Bind(bar.input);return bar;}
                log("Recipe search header skipped: unsupported scroll geometry.");
            }
            catch(Exception e){log("Recipe search header unavailable: "+e.Message);}
            bar.Dispose();return null;
        }
        private bool Build()
        {
            outer=scroll.transform as RectTransform;
            host=outer!=null?outer.parent as RectTransform:null;
            if(host==null || Managed(outer))return false;
            var original=Bounds(outer,host);
            if(original.width<100 || original.height<BarHeight+Gap+60)return false;
            if(!Trim(outer,BarHeight+Gap))return false;
            Canvas.ForceUpdateCanvases();
            var view=scroll.viewport??outer;
            var newBounds=Bounds(outer,host);
            // Handle a fixed-size nested viewport or scrollbar, but never
            // modify a separate/unrelated native panel.
            foreach(var child in new[]{view,scroll.verticalScrollbar!=null?scroll.verticalScrollbar.transform as RectTransform:null})
            {
                if(child==null || child==outer)continue;
                float overlap=Bounds(child,host).yMax-newBounds.yMax;
                if(overlap>.5f && (!child.IsChildOf(outer) && child.parent!=host || !Trim(child,overlap)))return false;
            }
            Canvas.ForceUpdateCanvases();
            if(Bounds(view,host).yMax>Bounds(outer,host).yMax+.8f)return false;
            header=Ui.Node(host,"ValheimInventory.RecipeTools");
            header.SetAsLastSibling();
            // The row spans the whole scroll column including the scrollbar
            // gutter. Leave the right-hand recipe information untouched.
            input=ModCore.UI.TextInput(header,"",null,"",80,BarHeight);
            input.restoreOriginalTextOnEscape=false;
            var inputRect=(RectTransform)input.transform;
            Ui.Stretch(inputRect);
            var viewport=input.textViewport;
            Ui.Stretch(viewport,25,3,25,3);
            input.textComponent.fontSize=14;
            hint=input.placeholder as TextMeshProUGUI;
            if(hint!=null)hint.fontSize=14;
            var searchGlyph=Glyph(inputRect,SortIcons.SearchIndex);
            Ui.Place(searchGlyph.rectTransform,new Vector2(0,.5f),new Vector2(0,.5f),5,0,15,15);
            searchGlyph.color=ModCore.UI.C(Tone.Muted);
            clear=ModCore.UI.Button(inputRect,"",()=>{input.text="";input.Select();input.ActivateInputField();});
            clear.gameObject.name="Clear recipe search";
            var clearRect=(RectTransform)clear.transform;
            Ui.Place(clearRect,new Vector2(1,.5f),new Vector2(1,.5f),-2,0,21,21);
            var clearGlyph=Glyph(clearRect,SortIcons.ClearIndex);
            Ui.Place(clearGlyph.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),0,0,13,13);
            clearGlyph.color=ModCore.UI.C(Tone.Ink);
            // Exclude the clear action from native gamepad traversal while
            // retaining normal mouse and text input interaction.
            var nav=clear.navigation;nav.mode=UnityEngine.UI.Navigation.Mode.None;clear.navigation=nav;
            empty=ModCore.UI.Text(view,"",TextRole.Caption,Tone.Muted,TextAlignmentOptions.Center,true);
            var label=empty.rectTransform;
            label.anchorMin=new Vector2(0,1);label.anchorMax=new Vector2(1,1);label.pivot=new Vector2(.5f,1);
            label.offsetMin=new Vector2(4,-58);label.offsetMax=new Vector2(-4,-6);
            empty.gameObject.SetActive(false);
            Update(true,false);
            return true;
        }
        private Image Glyph(Transform parent,int index)
        {
            var img=Ui.Node(parent,"Lucide").gameObject.AddComponent<Image>();
            img.sprite=icons.Get(index);img.preserveAspect=true;img.raycastTarget=false;return img;
        }
        internal bool Valid()
        {
            if(header==null || outer==null || host==null)return false;
            var b=Bounds(outer,host);
            var view=scroll.viewport??outer;
            return b.width>=100 && b.height>=50 && Bounds(view,host).yMax<=b.yMax+.8f;
        }
        internal void Update(bool enabled,bool noResults)
        {
            var b=Bounds(outer,host);
            Ui.Place(header,new Vector2(0,1),new Vector2(0,1),b.xMin-host.rect.xMin,
                b.yMax-host.rect.yMax+BarHeight+Gap,b.width,BarHeight);
            if(input.interactable!=enabled)
            {
                if(!enabled)Blur();
                input.interactable=enabled;
            }
            bool showClear=Text.Length!=0;
            clear.gameObject.SetActive(showClear);clear.interactable=enabled;
            Ui.Stretch(input.textViewport,25,3,showClear?25:7,3);
            if(empty!=null)empty.gameObject.SetActive(noResults);
            if(language!=ModCore.CurrentLanguage)
            {
                language=ModCore.CurrentLanguage;
                if(hint!=null)hint.text=ModCore.Translate("Search…","Поиск…","Suchen…");
                if(empty!=null)empty.text=ModCore.Translate("No matching recipes","Рецепты не найдены","Keine passenden Rezepte");
            }
        }
        internal void Reset(){if(input!=null)input.SetTextWithoutNotify("");}
        internal void Refocus()
        {
            if(input!=null && input.interactable && !input.isFocused)
            {input.Select();input.ActivateInputField();}
        }
        internal void Blur()
        {
            if(input==null)return;
            if(input.isFocused)input.DeactivateInputField();
            if(EventSystem.current!=null && EventSystem.current.currentSelectedGameObject==input.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
            inputGuard.Release(input);
        }
        public void Dispose()
        {
            Blur();inputGuard.Unbind(input);
            if(empty!=null)EquipmentPreview.DestroyNode(empty.rectTransform);
            if(header!=null)EquipmentPreview.DestroyNode(header);
            for(int i=undo.Count-1;i>=0;i--)undo[i]();
            undo.Clear();icons.Dispose();
        }
    }
}
