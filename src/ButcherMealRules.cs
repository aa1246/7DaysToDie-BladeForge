using System;
using System.Collections.Generic;

namespace BladeForgeButcherResearch
{
    internal static class ButcherMealRules
    {
        // V3.5 stock item IDs and direct on-consumption food queue additions.
        static readonly Dictionary<string,int> Cooked = new Dictionary<string,int>(StringComparer.Ordinal) {
            {"foodCharredMeat", 10}, {"foodGrilledMeat", 10}, {"foodBoiledMeat", 10},
            {"foodBaconAndEggs", 36}, {"foodMeatStew", 50}, {"foodSteakAndPotato", 50},
            {"foodShamChowder", 53}, {"foodHoboStew", 64}, {"foodAshChickenStew", 75},
            {"foodShepardsPie", 104}, {"foodGumboStew", 112}, {"foodSpaghetti", 122}
        };
        internal static readonly string[] Books = {
            "perkMaryBladeButcher01", "perkMaryBladeButcher02", "perkMaryBladeButcher03",
            "perkMaryBladeButcher04", "perkMaryBladeButcher05", "perkMaryBladeButcher06",
            "perkMaryBladeButcher07"
        };
        internal static int StockNutrition(string item) =>
            item != null && Cooked.TryGetValue(item,out var points) ? points : 0;
        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        internal static float Bonus(int stock, float before, float after, float current, float max)
        {
            if (stock <= 0 || !Finite(before) || !Finite(after) || !Finite(current) || !Finite(max) ||
                before < 0 || after < 0 || current < 0 || max <= 0 ||
                Math.Abs(after-before-stock) > .002f) return 0;
            // Count food already digesting as reserved room. Never alter that native amount.
            var add = Math.Min(Math.Min(.2f * stock, 8f), max-current-after);
            return add >= .1f ? add : 0; // the stock digester does not process a residual below .1
        }
        internal static bool ConsumedOne(int count, int type, int after, int afterType) =>
            count > 0 && type > 0 && after == count-1 && (after == 0 || afterType == type);
    }
}
