namespace MaryBladeForge.Research {
    // Pure bookkeeping sketch, excluded from production. Single native hit remains in the v0.6 client and server.
    internal sealed class SplitPolicy {
        private long lastHostPlan;
        internal (int first, int visualSecond, int nativeTriggers) TryPlan(long hostSequence,
            bool acceptedPrimaryNpcHit, bool sameLivingTarget, int acceptedTotal) {
            if(hostSequence<=lastHostPlan || acceptedTotal<0) return (0,0,0);
            lastHostPlan=hostSequence;
            if(!acceptedPrimaryNpcHit || !sameLivingTarget || acceptedTotal==0) return (0,0,0);
            var second=(int)((long)acceptedTotal*3/10);
            return (acceptedTotal-second,second,1);
        }
    }
}
