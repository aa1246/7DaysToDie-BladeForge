using System;

namespace MaryBladeForge.Gameplay
{
    internal static class Rules
    {
        internal const string ItemName = "maryBladeSeax";
        internal const float HarvestWearScale = .85f;
        internal static float ApplyWear(float original, bool itemIsSeax, bool nativeHarvest, bool actualButcherTarget)
            => itemIsSeax && nativeHarvest && actualButcherTarget && original > 0f &&
                !float.IsInfinity(original) ? original * HarvestWearScale : original;
    }

}
