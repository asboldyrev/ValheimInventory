using System.Linq;

namespace ValheimInventory
{
    // Container grids are not player bags (a gift may have just one cell).
    internal static class ContainerActionPolicy
    {
        internal static bool TryCapacity(int width,int height,out int capacity)
        {
            capacity=0;
            if(width<1||width>32||height<1||height>32) return false;
            capacity=width*height;
            return true;
        }

        internal static bool CanEdit(bool playerReady,bool panelOpen,bool sameContainer,bool validView,
            bool owner,bool inUse,bool loading,bool grave,bool separateInventory,bool saveCallback)
            => playerReady && panelOpen && sameContainer && validView && owner && inUse &&
               !loading && !grave && separateInventory && saveCallback;

        // A missing save is only safe for an empty container. Refuse a stale
        // or differently serialized copy rather than overwrite network data.
        internal static bool CurrentCopy(byte[] saved,byte[] local,bool empty)
            => saved==null||saved.Length==0?empty:local!=null&&saved.SequenceEqual(local);
    }
}
