namespace ValheimInventory
{
    // Do not leak the key that ends text editing into gameplay if Unity's
    // input-field callback runs before the game's Update in the same frame.
    internal sealed class TextEntryFocus
    {
        private bool focused;
        private int lastFrame=-1;
        internal void Enter(int frame){focused=true;lastFrame=frame;}
        internal void Leave(int frame)
        {
            if(focused)lastFrame=frame;
            focused=false;
        }
        internal bool Blocks(bool eligible,bool hasFocus,int frame)
        {
            if(!eligible){Reset();return false;}
            if(hasFocus)Enter(frame);
            else Leave(frame);
            return focused || lastFrame==frame;
        }
        internal void Reset(){focused=false;lastFrame=-1;}
    }
}
