namespace BladeForgeButcherResearch
{
    internal static class ButcherRetreatRemote
    {
        internal const string Rules="buffMaryBladeButcherRetreatRemoteV2";
        // One original local response observes every damage source, including
        // hits accepted from the host. No separate packet rewrite.
        internal static bool TryInstall()=>ButcherRetreat.Enabled;
    }
}
