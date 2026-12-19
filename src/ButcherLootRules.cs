namespace BladeForgeButcherResearch
{
    internal static class ButcherLootRules
    {
        internal static float AdjustBagRoll(float stock, bool eligible)
        {
            if (!eligible || stock <= 0f || stock >= 1f || float.IsNaN(stock))
                return stock;
            return System.Math.Min(1f, stock * 1.30f);
        }
    }
}
