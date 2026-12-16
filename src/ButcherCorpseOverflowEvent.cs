using System;
using System.Threading;

namespace BladeForgeButcherResearch
{
    // Owned by the one verified native terminal harvest action, not a save
    // or player cache. Create it within that event, and discard when it exits.
    internal sealed class CorpseOverflowEvent
    {
        int consumed;

        internal bool TrySettle(RewardSlot[] current,HarvestReward extra,
            Func<RewardMaterial,int> cap,
            Func<RewardSlot[],BundlePlacement.Split,bool> commitOnce)
        {
            if(commitOnce==null||Interlocked.Exchange(ref consumed,1)!=0)return false;
            var plan=BundlePlacement.PlanOverflow(current,extra,cap);
            // The native host must consume both outputs as one settlement.
            // No asynchronous retry or second spawn after an uncertain result.
            return plan.HasValue&&commitOnce(current,plan.Value);
        }
    }
}
