using System;

namespace BladeForgeButcherResearch
{
    // No global damage event, fake bonus hit or field write. Called only from a
    // proven native per-BuffValue site. If the site is ambiguous, keep the
    // original damage even though the actual bleed tick used up the proc.
    internal sealed class BleedDamageBoundary
    {
        readonly BleedFollowUp policy;
        internal BleedDamageBoundary(BleedFollowUp policy) =>
            this.policy=policy??throw new ArgumentNullException(nameof(policy));

        internal int ComputeNativeStrength(CutKey cut,long time,long eventId,int originalStrength,
            bool authoritative,bool exactSameEpisode,float incomingRemainder,float ownContribution,
            bool lastWriterKnownToBeSameEpisode)
        {
            if(originalStrength<=0||!authoritative||!exactSameEpisode)return originalStrength;
            bool validCarry=float.IsFinite(incomingRemainder)&&incomingRemainder>=0f&&incomingRemainder<1f&&
                (incomingRemainder==0f||lastWriterKnownToBeSameEpisode);
            // This addition intentionally uses float as does the original method.
            var combined=ownContribution+incomingRemainder;
            bool exactStrength=validCarry&&float.IsFinite(ownContribution)&&ownContribution>0f&&
                float.IsFinite(combined)&&Math.Truncate(combined)==(double)originalStrength;
            var bump=policy.BonusOnNativeTick(cut,time,eventId,originalStrength,true,true,
                exactStrength&&originalStrength<=int.MaxValue-6);
            return originalStrength+bump;
        }
    }
}
