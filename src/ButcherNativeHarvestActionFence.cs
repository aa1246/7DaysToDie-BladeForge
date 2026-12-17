using System;

namespace BladeForgeButcherResearch
{
    internal sealed class NativeHarvestActionFence
    {
        // Native damage progress is monotonic for this exact corpse instance.
        // A duplicate callback or an unobserved interval never enters the real meat total.
        internal int Last { get; private set; }
        internal long Ordinal { get; private set; }
        internal bool Exact { get; private set; }=true;
        internal bool Closed { get; private set; }

        internal bool Observe(int before,int after,int limit,bool terminal)
        {
            if(Closed||limit<=0||before<0||after<=before||after>limit||terminal!=(after==limit)||
                after<=Last||before<Last||Ordinal==long.MaxValue)
                return false;
            if(before!=Last)Exact=false;
            Last=after;Ordinal++;
            if(terminal)Closed=true;
            return true;
        }
    }
}
