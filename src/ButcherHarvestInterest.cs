namespace BladeForgeButcherResearch
{
    // Do not open a capture or allocate a corpse lane unless this action may
    // contribute to a learned effect. Never alter the original harvest.
    internal static class ButcherHarvestInterest
    {
        internal const string Book3 = "perkMaryBladeButcher03";
        // The original III and IV harvest paths now check the same learned volume.
        internal const string Book4 = Book3;

        internal static bool ObserveEntity(bool book3, bool book4, bool vanillaAnimalHarvest, bool terminal)
            => (book3 && vanillaAnimalHarvest) || (book4 && terminal);

        // Only III needs a running native-receipt total. IV is already limited to
        // the original terminal action and must not open a per-corpse lane.
        internal static bool TrackMeat(bool natural,bool receiptRequested) => natural&&receiptRequested;

        internal static bool TryReportOnce(ref bool reported)
        {
            if(reported)return false;
            reported=true;
            return true;
        }

        internal static bool ObserveBlock(bool book4) => book4;
    }
}
