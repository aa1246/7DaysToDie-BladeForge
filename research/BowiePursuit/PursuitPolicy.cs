namespace MaryBladeForge.Research {
    // Pure prototype outside src/. The game package does not include it.
    internal sealed class PursuitPolicy {
        internal const int CooldownTicks = 60; // Test clock: 20 Hz; live integration needs a validated host clock.
        private long greatestEvent, earliestNext;
        internal int ConfirmedHit(bool alreadyBleeding, bool isHostileNpc, bool isDirectPrimary, bool isHeavy,
                                  long hostEvent, long now, int appliedBaselineDamage) {
            if(hostEvent <= greatestEvent || now < 0 || now > long.MaxValue - CooldownTicks) return 0;
            greatestEvent = hostEvent;
            if(!isHeavy || !isDirectPrimary || !isHostileNpc || !alreadyBleeding || now < earliestNext ||
                appliedBaselineDamage < 10) return 0;
            earliestNext = now + CooldownTicks;
            return System.Math.Min(6, appliedBaselineDamage / 10);
        }
    }
}
