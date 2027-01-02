using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ValheimInventory
{
    // Resolve only actual game-owned Piece definitions. Never persist icons,
    // localized names as identities, or mutable placement ghosts.
    internal static class NativeBuildPieces
    {
        internal static string Key(Piece piece)
            =>piece!=null?CraftPins.BuildingKey(piece.gameObject.name):null;

        internal static bool Pinnable(Piece piece)
        {
            if(piece==null||string.IsNullOrEmpty(Key(piece))||piece.m_resources==null||
                EquipmentPreview.Read(piece,"m_repairPiece") is bool repair&&repair)return false;
            return piece.m_resources.Any(r=>r!=null&&r.m_resItem!=null&&r.GetAmount(1)>0);
        }

        internal static Dictionary<string,Piece> Resolve(CraftPins pins)
        {
            var result=new Dictionary<string,Piece>(StringComparer.Ordinal);
            var missing=new HashSet<string>(StringComparer.Ordinal);
            foreach(var pin in pins.Items)
            {
                string prefab=CraftPins.BuildingPrefab(pin.Key);
                if(prefab==null)continue;
                var go=ZNetScene.instance!=null?ZNetScene.instance.GetPrefab(prefab):null;
                var piece=go!=null?go.GetComponent<Piece>():null;
                if(piece!=null&&Key(piece)==pin.Key)result.Add(pin.Key,piece);
                else missing.Add(pin.Key);
            }
            // Some tool-specific/modded pieces are not registered in the network
            // scene. Consult the current ObjectDB tool catalogs as a fallback.
            if(missing.Count==0||ObjectDB.instance==null||
                !(EquipmentPreview.Read(ObjectDB.instance,"m_items") is IEnumerable items))return result;
            foreach(var value in items)
            {
                if(!(value is GameObject item)||item==null)continue;
                var drop=item.GetComponent<ItemDrop>();
                var shared=drop?.m_itemData?.m_shared;
                if(shared==null)continue;
                var table=EquipmentPreview.Read(shared,"m_buildPieces");
                if(table==null||!(EquipmentPreview.Read(table,"m_pieces") is IEnumerable pieces))continue;
                foreach(var entry in pieces)
                {
                    if(!(entry is GameObject pieceObject)||pieceObject==null)continue;
                    var piece=pieceObject.GetComponent<Piece>();string key=Key(piece);
                    if(key!=null&&missing.Remove(key))result.Add(key,piece);
                    if(missing.Count==0)return result;
                }
            }
            return result;
        }
    }
}
