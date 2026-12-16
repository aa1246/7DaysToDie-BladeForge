namespace BladeForgeButcherResearch
{
    // One boundary for the native remainder store. It observes *all* writers and
    // returns the argument for the original DamageEntity call, if that call runs.
    internal sealed class BleedStoreAdapter
    {
        readonly BleedCarryLedger ledger=new();
        readonly BleedDamageBoundary damage;
        internal BleedStoreAdapter(BleedFollowUp policy) => damage=new BleedDamageBoundary(policy);

        internal int ArgumentAtNativeStore(object stats,long storeSequence,CutKey? provenSameEpisode,
            long time,int vanillaStrength,float remainderBefore,float remainderAfter,float ownMagnitude,
            bool authoritative)
        {
            if(!authoritative)return vanillaStrength;
            bool? known=ledger.Observe(stats,storeSequence,remainderBefore,remainderAfter,ownMagnitude,
                vanillaStrength,provenSameEpisode);
            if(!known.HasValue||!provenSameEpisode.HasValue||vanillaStrength<=0)return vanillaStrength;
            // Prevent authorizing a zero incoming carry if the outgoing field or stamp
            // was itself invalid. Still consume the exact original tick normally.
            return damage.ComputeNativeStrength(provenSameEpisode.Value,time,storeSequence,
                vanillaStrength,true,true,known.Value?remainderBefore:float.NaN,ownMagnitude,known.Value);
        }
    }
}
