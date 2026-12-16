namespace BladeForgeButcherResearch
{
    // Do not open a capture or allocate a corpse lane unless this action may
    // contribute to a learned effect. Never alter the original harvest.
    internal static class ButcherHarvestInterest
    {
        internal const string Book3 = "perkMaryBladeButcher03";
        internal const string Book4 = "perkMaryBladeButcher04";

        internal static bool ObserveEntity(bool book3, bool book4, bool vanillaAnimalHarvest, bool terminal)
            => (book3 && vanillaAnimalHarvest) || (book4 && terminal);

        internal static bool ObserveBlock(bool book4) => book4;
    }
}
