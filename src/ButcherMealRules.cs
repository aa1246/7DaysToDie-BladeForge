using System;

namespace BladeForgeButcherResearch
{
    internal static class ButcherMealRules
    {
        internal static readonly string[] Books = {
            "perkMaryBladeButcher01", "perkMaryBladeButcher02", "perkMaryBladeButcher03",
            "perkMaryBladeButcher04", "perkMaryBladeButcher05", "perkMaryBladeButcher06",
            "perkMaryBladeButcher07"
        };
        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        internal static float Bonus(float before, float after, float current, float max)
        {
            if (!Finite(before) || !Finite(after) || !Finite(current) || !Finite(max) ||
                before < 0 || after <= before || current < 0 || max <= 0) return 0;
            float stock = after - before;
            // Count food already digesting as reserved room. Never alter that native amount.
            var add = Math.Min(.10f * stock, max-current-after);
            return add >= .1f ? add : 0; // the stock digester does not process a residual below .1
        }
        internal static bool ConsumedOne(int count, int type, int after, int afterType) =>
            count > 0 && type > 0 && after == count-1 && (after == 0 || afterType == type);
    }
}
