using System;
using System.Linq;
using UnityEngine;

namespace ValheimInventory
{
    // The vanilla open handshake owns access and the in-use flag. Never
    // claim ownership, send custom RPCs or edit any unopened inventory.
    internal sealed class ContainerActions
    {
        private readonly InventorySorter sorter;
        private readonly InventoryStackMerger merger;
        private readonly Action<string> warn;
        internal ContainerActions(Action<string> log,Action<string> warn)
        {
            this.warn=warn;
            sorter=new InventorySorter(log,warn);
            merger=new InventoryStackMerger(log,warn);
        }

        private static bool Active(object value)
        {
            var t=EquipmentPreview.TransformOf(value);
            return t!=null && t.gameObject.activeInHierarchy;
        }

        internal static bool TryGetEditable(Player player,Container source,out Inventory inventory)
        {
            inventory=null;
            if(player==null || player!=Player.m_localPlayer || source==null ||
                !InventorySorter.CanEditInventory(player) || Menu.IsVisible()) return false;
            var gui=InventoryGui.instance;
            if(gui==null || EquipmentPreview.Read(gui,"m_dragItem")!=null ||
                Active(EquipmentPreview.Read(gui,"m_splitPanel"))) return false;
            var current=EquipmentPreview.Read(gui,"m_currentContainer") as Container;
            if(current!=source || !Active(EquipmentPreview.Read(gui,"m_container"))) return false;
            var inv=source.GetInventory();
            if(inv==null || !ContainerActionPolicy.TryCapacity(inv.GetWidth(),inv.GetHeight(),out _)) return false;
            var view=EquipmentPreview.Read(source,"m_nview") as ZNetView;
            bool valid=view!=null && view.IsValid() && view.GetZDO()!=null;
            bool owner=valid && view.IsOwner();
            bool inUse=EquipmentPreview.Read(source,"m_inUse") is bool used && used;
            bool loading=!(EquipmentPreview.Read(source,"m_loading") is bool load) || load;
            bool grave=source.GetComponentInParent<TombStone>()!=null;
            bool callback=EquipmentPreview.Read(inv,"m_onChanged") is Delegate changed &&
                changed.GetInvocationList().Any(d=>ReferenceEquals(d.Target,source));
            if(!ContainerActionPolicy.CanEdit(true,true,true,valid,owner,inUse,loading,grave,
                !ReferenceEquals(inv,player.GetInventory()),callback)) return false;
            inventory=inv;
            return true;
        }

        // Expensive check only immediately before a click commits. Ownership
        // alone does not prove a local copy is up to date (e.g. moving ships).
        private bool CanCommit(Player player,Container source,Inventory expected)
        {
            if(!TryGetEditable(player,source,out var inventory) || !ReferenceEquals(inventory,expected))
            {
                warn("Container action skipped: open container or ownership changed.");
                return false;
            }
            var view=EquipmentPreview.Read(source,"m_nview") as ZNetView;
            var saved=view.GetZDO().GetByteArray(ZDOVars.s_items);
            var pkg=new ZPackage();
            inventory.Save(pkg);
            if(!ContainerActionPolicy.CurrentCopy(saved,pkg.GetArray(),inventory.GetAllItems().Count==0))
            {
                warn("Container action skipped: local inventory differs from the saved container; reopen it or make a normal transfer before retrying.");
                player.Message(MessageHud.MessageType.Center,
                    ValheimModCore.ModCore.Translate("Container changed. Reopen it and try again.",
                        "Содержимое сундука изменилось. Откройте его заново.","Behälter geändert. Erneut öffnen."));
                return false;
            }
            return true;
        }

        internal bool CanSort(Player player,Container source)
            => sorter.Available && TryGetEditable(player,source,out _);
        internal bool CanMerge(Player player,Container source)
            => merger.Available && TryGetEditable(player,source,out _);

        internal void Sort(Container source,InventorySortMode mode)
        {
            var player=Player.m_localPlayer;
            if(!sorter.Available || !TryGetEditable(player,source,out var inv)) return;
            sorter.SortContainer(inv,mode,()=>CanCommit(player,source,inv));
        }
        internal void Merge(Container source)
        {
            var player=Player.m_localPlayer;
            if(!merger.Available || !TryGetEditable(player,source,out var inv)) return;
            merger.MergeContainer(inv,()=>CanCommit(player,source,inv));
        }
    }
}
