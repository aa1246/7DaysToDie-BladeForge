namespace BladeForgeButcherResearch
{
    // Evidence from one original collectHarvestedItem invocation. The stock
    // inventory stack and the stock overflow stack can be different items.
    internal struct ButcherStockHarvestReceipt
    {
        int remaining,meat;
        bool added,needsDrop,dropped,invalid;

        internal void Add(int sent,int left,bool acceptedAll,bool raw)
        {
            if(added||sent<=0||left<0||left>sent||acceptedAll!=(left==0))
            {invalid=true;return;}
            added=true;
            remaining=left;
            needsDrop=!acceptedAll;
            meat=raw?sent-left:0;
        }

        internal void Drop(int amount,bool raw)
        {
            if(!added||!needsDrop||dropped||amount!=remaining)
            {invalid=true;return;}
            dropped=true;
            if(raw)meat+=amount;
        }

        internal bool TryRead(bool nativeCollected,out int actualMeat)
        {
            actualMeat=0;
            if(invalid||nativeCollected!=added||needsDrop!=dropped)return false;
            actualMeat=meat;
            return true;
        }
    }
}
