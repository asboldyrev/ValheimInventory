using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // A read-only badge on the live native cell, never on a prefab or in
    // the game's favorite list. The reconciliation input contains only tiles
    // whose current piece identity is actually pinned.
    internal sealed class BuildPinBadges : IDisposable
    {
        private const string NodeName="ValheimInventory.BuildPinBadge";
        private readonly SortIcons icons=new SortIcons();
        private readonly Dictionary<RectTransform,RectTransform> nodes=new Dictionary<RectTransform,RectTransform>();
        private readonly List<RectTransform> remove=new List<RectTransform>();
        private readonly Vector3[] corners=new Vector3[4];

        private RectTransform Create(RectTransform tile)
        {
            var badge=Ui.Node(tile,NodeName);
            badge.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
            var background=badge.gameObject.AddComponent<Image>();
            var surface=ModCore.UI.C(Tone.Surface);surface.a=.94f;
            background.color=surface;
            background.raycastTarget=false;
            var glyph=Ui.Node(badge,"Lucide").gameObject.AddComponent<Image>();
            glyph.sprite=icons.Get(SortIcons.PinIndex);
            glyph.color=ModCore.UI.C(Tone.Accent);glyph.preserveAspect=true;glyph.raycastTarget=false;
            Ui.Stretch(glyph.rectTransform,2,2,2,2);
            return badge;
        }
        // Prefer the lower-right corner. If the running game's visible
        // favorite/star marker uses that corner, move to the opposite one.
        private bool FavoriteOccupiesRight(RectTransform tile,float size,float pad)
        {
            Rect r=tile.rect;
            var wanted=new Rect(r.xMax-size-pad,r.yMin+pad,size,size);
            foreach(var child in tile.GetComponentsInChildren<RectTransform>(false))
            {
                if(child==tile||child.name==NodeName)continue;
                string name=child.name;
                if(name.IndexOf("favorite",StringComparison.OrdinalIgnoreCase)<0&&
                    name.IndexOf("favourite",StringComparison.OrdinalIgnoreCase)<0&&
                    name.IndexOf("star",StringComparison.OrdinalIgnoreCase)<0)continue;
                child.GetWorldCorners(corners);
                Vector2 min=new Vector2(float.MaxValue,float.MaxValue),max=new Vector2(float.MinValue,float.MinValue);
                foreach(var corner in corners)
                {
                    var p=tile.InverseTransformPoint(corner);
                    min=Vector2.Min(min,new Vector2(p.x,p.y));max=Vector2.Max(max,new Vector2(p.x,p.y));
                }
                var existing=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
                // Ignore full-cell favorite hit targets and large containers.
                if(existing.width>0&&existing.height>0&&existing.width<=r.width*.65f&&
                    existing.height<=r.height*.65f&&existing.Overlaps(wanted))return true;
            }
            return false;
        }
        internal void Refresh(HashSet<RectTransform> wanted)
        {
            remove.Clear();
            foreach(var pair in nodes)
                if(pair.Key==null||pair.Value==null||!wanted.Contains(pair.Key))
                {EquipmentPreview.DestroyNode(pair.Value);remove.Add(pair.Key);}
            foreach(var tile in remove)nodes.Remove(tile);
            foreach(var tile in wanted)
            {
                if(tile==null||!tile.gameObject.activeInHierarchy)continue;
                float shortSide=Mathf.Min(tile.rect.width,tile.rect.height),size=Mathf.Min(22,shortSide*.30f);
                if(size<7)
                {
                    if(nodes.TryGetValue(tile,out var old)){EquipmentPreview.DestroyNode(old);nodes.Remove(tile);}
                    continue;
                }
                if(!nodes.TryGetValue(tile,out var badge)||badge==null)
                    nodes[tile]=badge=Create(tile);
                const float pad=2;
                bool left=FavoriteOccupiesRight(tile,size,pad);
                var corner=new Vector2(left?0:1,0);
                Ui.Place(badge,corner,corner,left?pad:-pad,pad,size,size);
                if(badge.GetSiblingIndex()!=tile.childCount-1)badge.SetAsLastSibling();
            }
        }
        internal void Clear()
        {
            foreach(var badge in nodes.Values)EquipmentPreview.DestroyNode(badge);
            nodes.Clear();remove.Clear();
        }
        public void Dispose(){Clear();icons.Dispose();}
    }
}
