namespace ValheimInventory
{
    // Recipe rows are initially built by the game before the custom header
    // reserves viewport space. Request a single native refresh on the next
    // available frame, even when the query is empty. Query refreshes use the
    // same queue but can run immediately once initialization has completed.
    internal sealed class CraftRefreshState
    {
        private bool open,openingPending,queryPending;
        private int openingFrame;

        internal bool Initializing=>openingPending;
        internal bool NeedsNativeRestore=>queryPending;

        internal bool Enter(bool stationChanged,int frame,bool activeQuery)
        {
            if(open && !stationChanged)return false;
            open=true;
            openingPending=true;
            openingFrame=frame;
            queryPending|=activeQuery;
            return true;
        }

        internal void QueryChanged(bool changed){queryPending|=changed;}

        internal bool Ready(bool canEdit,int frame)
        {
            return open && canEdit && (openingPending || queryPending) &&
                (!openingPending || frame!=openingFrame);
        }

        internal void Complete(){openingPending=false;queryPending=false;}

        internal bool Close(bool activeQuery)
        {
            if(!open)return false;
            open=false;
            openingPending=false;
            queryPending|=activeQuery;
            return true;
        }

        internal void Reset(){open=false;Complete();}
    }
}
