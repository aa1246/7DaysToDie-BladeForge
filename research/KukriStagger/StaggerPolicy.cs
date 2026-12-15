namespace MaryBladeForge.Research {
    // Standalone design test. Not part of the mod DLL, no runtime hook.
    internal sealed class StaggerPolicy {
        private long greatestSeen, nextEligible;
        // Separate instance per living NPC generation, reset on despawn; accepted events must come from host.
        internal int ConfirmedNpcHit(long hostSequence, long nowTick, bool acceptedPrimaryHeavy,
            bool activeHostileNpc, bool canBeInterrupted, bool bossOrScripted, int previousStaggerTicks) {
            if(hostSequence<=greatestSeen || nowTick<0 || nowTick>long.MaxValue-100) return 0;
            greatestSeen=hostSequence;
            if(!acceptedPrimaryHeavy || !activeHostileNpc || !canBeInterrupted ||
               bossOrScripted || previousStaggerTicks!=0 || nowTick<nextEligible) return 0;
            nextEligible=nowTick+100; // prototype 20Hz clock; re-validate target on the host before any live use.
            return 5;
        }
    }
}
