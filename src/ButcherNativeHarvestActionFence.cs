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

        internal static bool TryNativeInterval(int deathHealth,float damageTotal,int damageGiven,
            int classLimit,float reportedLimit,bool terminal,out int before,out int after)
        {
            before=after=0;
            // Native Hit stores the unclamped accumulated damage and clamps
            // the delivered increment to corpse HP, not the displayed overkill.
            if(classLimit<=0||reportedLimit!=classLimit||deathHealth>=0||deathHealth==int.MinValue||
                !float.IsFinite(damageTotal)||damageTotal!=(float)(-deathHealth)||damageGiven<=0)return false;
            int applied=Math.Min(classLimit,-deathHealth);
            if(damageGiven>applied||terminal!=(applied==classLimit))return false;
            before=applied-damageGiven;
            after=applied;
            return true;
        }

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
