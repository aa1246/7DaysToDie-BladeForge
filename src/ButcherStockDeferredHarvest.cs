using System;

namespace BladeForgeButcherResearch
{
    internal static class ButcherStockDeferredHarvest
    {
        // The game owns the delay. A later call to the same delegate still
        // runs the original method, but cannot use the proof a second time.
        internal static Action Wrap<T>(Action original,T proof,Action<T,Action> callWithProof) where T:class
        {
            if(original==null||proof==null||callWithProof==null)return original;
            T held=proof;
            return () => {
                var once=System.Threading.Interlocked.Exchange(ref held,null);
                if(once==null)original();
                else callWithProof(once,original);
            };
        }

        internal static bool SameDeferredAction(object original,object current,float stamp,float currentStamp)
            =>original!=null&&ReferenceEquals(original,current)&&float.IsFinite(stamp)&&stamp==currentStamp;

        internal static bool CanUseCorpse(object registered,object expected,bool ownDeferredCallback,bool terminal)
            =>expected!=null&&(ReferenceEquals(registered,expected)||(registered==null&&ownDeferredCallback&&terminal));
    }
}
