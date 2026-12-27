using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // One implementation for the bag and detached container toolbar.
    // Shares the same Lucide sprite cache and size calibration.
    internal sealed class InventoryActionToolbar
    {
        private readonly SortIcons sortIcons;
        private readonly Action<string> log;
        private readonly RectTransform sortHost,sortBackground,sortHintFrame;
        private readonly Image sortDivider;
        private readonly TextMeshProUGUI sortHint;
        private readonly List<Button> sortButtons=new List<Button>();
        private readonly List<Image> sortGlyphs=new List<Image>();
        private int hoveredSort=-1;
        private static readonly Vector2 TopLeft=new Vector2(0,1);
        internal RectTransform Root=>sortHost;
        internal InventoryActionToolbar(Transform parent,SortIcons icons,Action<string> log,Action<InventorySortMode> sort,Action merge)
        {
            this.sortIcons=icons; this.log=log;
            sortHost=Ui.Node(parent,"Sort toolbar");
            sortBackground=InventoryCellSkin.OpaqueWindow(sortHost,"Detached sort frame");
            Ui.Stretch(sortBackground);
            CreateSortButton("Name",()=>sort(InventorySortMode.Name),"A-Z");
            CreateSortButton("Weight",()=>sort(InventorySortMode.Weight),"kg");
            CreateSortButton("Category",()=>sort(InventorySortMode.Category),"≡");
            sortDivider=Ui.Node(sortHost,"Inventory action divider").gameObject.AddComponent<Image>();
            sortDivider.raycastTarget=false;
            CreateSortButton("Combine stacks",merge,"+");
            sortHintFrame=InventoryCellSkin.OpaqueWindow(sortHost,"Sort tooltip");
            sortHint=EquipmentPreview.Text(sortHintFrame,TextRole.Caption,Tone.Ink,TextAlignmentOptions.Center,true);
            Ui.Stretch(sortHint.rectTransform,3,1,3,1);
            sortHintFrame.gameObject.SetActive(false);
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


        private static void Put(RectTransform rect,float x,float y,float width,float height)
            => Ui.Place(rect,TopLeft,TopLeft,x,-y,width,height);

        internal void LayoutPlayer(InventoryWindowLayout geometry,float dx,float dy,bool canSort,bool canMerge)
        {
            Put(sortHost,geometry.SortX,geometry.SortY,geometry.SortWidth,geometry.SortHeight);
            LayoutContents(geometry,dx,dy,geometry.ShowEquipment,1,1,canSort,canMerge);
        }

        // Host has already been placed in canvas coordinates by ContainerPreview.
        // Convert child geometry to its native local units, including any differing scale.
        internal void LayoutContainer(InventoryWindowLayout geometry,float dx,float dy,bool canSort,bool canMerge)
        {
            sortHost.gameObject.SetActive(true);
            float sx=sortHost.rect.width/geometry.DetachedSortWidth,sy=sortHost.rect.height/geometry.DetachedSortHeight;
            LayoutContents(geometry,dx,dy,false,sx,sy,canSort,canMerge);
        }

        private void LayoutContents(InventoryWindowLayout geometry,float dx,float dy,bool inline,float sx,float sy,bool canSort,bool canMerge)
        {
            float toolbarWidth=inline?geometry.SortWidth:geometry.DetachedSortWidth;
            float buttonX=inline?geometry.SortButtonX:geometry.DetachedSortPadding;
            float buttonY=inline?geometry.SortButtonY:geometry.DetachedSortPadding;
            sortBackground.gameObject.SetActive(!inline);
            void Place(RectTransform r,float x,float y,float w,float h)=>Put(r,x*sx,y*sy,w*sx,h*sy);
            sortDivider.color=ModCore.UI.C(Tone.Border);
            float cross=(geometry.SortSize-geometry.SortDividerLength)*.5f;
            if(inline) Place(sortDivider.rectTransform,buttonX+geometry.SortDividerOffset,buttonY+cross,
                geometry.SortDividerThickness,geometry.SortDividerLength);
            else Place(sortDivider.rectTransform,buttonX+cross,buttonY+geometry.SortDividerOffset,
                geometry.SortDividerLength,geometry.SortDividerThickness);
            var center=new Vector2(.5f,.5f);
            for(int i=0;i<sortButtons.Count;i++)
            {
                var button=sortButtons[i];
                float offset=geometry.SortButtonOffset(i);
                Place((RectTransform)button.transform,buttonX+(inline?offset:0),buttonY+(inline?0:offset),geometry.SortSize,geometry.SortSize);
                bool enabled=i==InventoryWindowLayout.MergeButtonIndex?canMerge:canSort;
                button.interactable=enabled;
                var icon=sortGlyphs[i];
                if(icon!=null)
                {
                    float size=geometry.SortSize*.68f;
                    Ui.Place(icon.rectTransform,center,center,0,0,size*sx,size*sy);
                    icon.color=ModCore.UI.C(enabled?Tone.Ink:Tone.Muted);
                }
                else
                {
                    var label=button.GetComponentInChildren<TextMeshProUGUI>();
                    if(label!=null) EquipmentPreview.FontSize(label,Mathf.Min(dy*.20f,geometry.SortSize*.36f)*sy);
                }
            }
            bool hint=hoveredSort>=0 && hoveredSort<sortButtons.Count &&
                (hoveredSort==InventoryWindowLayout.MergeButtonIndex?canMerge:canSort);
            sortHintFrame.gameObject.SetActive(hint);
            if(!hint) return;
            Ui.Set(sortHint,SortDescription(hoveredSort));
            EquipmentPreview.FontSize(sortHint,dy*.17f*sy);
            if(inline)
            {
                float width=Mathf.Min(toolbarWidth,dx*2.9f);
                float hintHeight=Mathf.Min(dy*.24f,buttonY-dy*.02f);
                Place(sortHintFrame,toolbarWidth-width,buttonY-hintHeight-dy*.02f,width,hintHeight);
            }
            else
            {
                float y=buttonY+geometry.SortButtonOffset(hoveredSort);
                Place(sortHintFrame,toolbarWidth+dx*.06f,y+(geometry.SortSize-dy*.36f)*.5f,dx*2.9f,dy*.36f);
            }
        }

        internal void Hide() { if(sortHost!=null) sortHost.gameObject.SetActive(false); }
    }
}
