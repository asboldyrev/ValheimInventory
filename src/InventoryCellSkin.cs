using UnityEngine;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // All decoration is noninteractive. Native slot objects, buttons and icon layers
    // are untouched; only the original blue equipped graphic is visually replaced.
    internal sealed class InventoryCellSkin
    {
        private readonly RectTransform surface, border;
        private readonly Image[] edges = new Image[4];
        private readonly Graphic nativeEquipped;
        private readonly bool originalEnabled;
        private readonly Color neutral, bound, worn;
        private int lastState = -1;
        internal InventoryCellSkin(RectTransform slot, object element)
        {
            var ui=ModCore.UI;
            surface=ui.Panel(slot,"ValheimInventory.CellSurface",Surface.Card,1,false);
            Ui.Stretch(surface,1,1,1,1); surface.SetAsFirstSibling();
            border=Ui.Node(slot,"ValheimInventory.CellOutline");
            Ui.Stretch(border,1,1,1,1);
            neutral=Color.Lerp(ui.C(Tone.Well),ui.C(Tone.Border),.70f);
            neutral.a=.86f;
            bound=Color.Lerp(ui.C(Tone.Border),ui.C(Tone.Accent),.64f); bound.a=1;
            worn=Color.Lerp(ui.C(Tone.Border),ui.C(Tone.Accent),.33f); worn.a=1;
            edges[0]=Edge(new Vector2(0,0),new Vector2(0,1),new Vector2(1,0));
            edges[1]=Edge(new Vector2(1,0),new Vector2(1,1),new Vector2(1,0));
            edges[2]=Edge(new Vector2(0,0),new Vector2(1,0),new Vector2(0,1));
            edges[3]=Edge(new Vector2(0,1),new Vector2(1,1),new Vector2(0,1));
            var graphic=EquipmentPreview.GraphicOf(EquipmentPreview.Read(element,"m_equiped"));
            if (graphic!=null && graphic.transform!=slot && graphic.transform.IsChildOf(slot))
            {
                nativeEquipped=graphic; originalEnabled=graphic.enabled;
            }
            Set(false,false);
        }

        private Image Edge(Vector2 min,Vector2 max,Vector2 size)
        {
            var r=Ui.Node(border,"Edge");
            r.anchorMin=min; r.anchorMax=max; r.pivot=new Vector2(.5f,.5f);
            r.anchoredPosition=Vector2.zero; r.sizeDelta=size;
            var img=r.gameObject.AddComponent<Image>(); img.raycastTarget=false;
            return img;
        }

        internal void Set(bool assigned,bool equipped)
        {
            if (nativeEquipped!=null) nativeEquipped.enabled=false;
            int state=assigned?2:equipped?1:0;
            if (lastState==state) return;
            lastState=state;
            var color=assigned?bound:equipped?worn:neutral;
            float thickness=assigned?2f:1f;
            for (int i=0;i<edges.Length;i++)
                if (edges[i]!=null)
                {
                    edges[i].color=color;
                    edges[i].rectTransform.sizeDelta=i<2?new Vector2(thickness,0):new Vector2(0,thickness);
                }
        }
        internal void Restore()
        {
            if (nativeEquipped!=null) nativeEquipped.enabled=originalEnabled;
            EquipmentPreview.DestroyNode(surface); EquipmentPreview.DestroyNode(border);
        }

        internal static RectTransform OpaqueWindow(Transform parent,string name)
        {
            var ui=ModCore.UI;
            var root=Ui.Node(parent,name);
            var solid=root.gameObject.AddComponent<Image>();
            var color=ui.C(Tone.Surface); color.a=1;
            solid.color=color; solid.raycastTarget=false;
            var art=ui.Panel(root,"Core frame",Surface.Window,1,false); Ui.Stretch(art);
            return root;
        }
    }
}
