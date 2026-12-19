using System;
using BladeForgeButcherResearch;
int checks=0;
void Same(float expected, float actual) {
    if (!expected.Equals(actual) && (!float.IsFinite(expected) || !float.IsFinite(actual) || Math.Abs(expected-actual)>0.000001f))
        throw new Exception($"Expected {expected}, got {actual}");
    checks++;
}
Same(0f, ButcherLootRules.AdjustBagRoll(0f,true));
Same(0.026f, ButcherLootRules.AdjustBagRoll(0.02f,true));
Same(0.02f, ButcherLootRules.AdjustBagRoll(0.02f,false));
Same(0.65f, ButcherLootRules.AdjustBagRoll(0.50f,true));
Same(0.975f, ButcherLootRules.AdjustBagRoll(0.75f,true));
Same(1f, ButcherLootRules.AdjustBagRoll(0.77f,true));
Same(1f, ButcherLootRules.AdjustBagRoll(0.99f,true));
Same(1.5f, ButcherLootRules.AdjustBagRoll(1.5f,true));
Same(-1f, ButcherLootRules.AdjustBagRoll(-1f,true));
// Preserve stock sentinel values and clamp only boosted probabilities in (0,1).
foreach (float stock in new[] {0f,1f,float.NaN,float.PositiveInfinity,float.NegativeInfinity,float.MinValue,float.MaxValue}) {
    Same(stock, ButcherLootRules.AdjustBagRoll(stock,true));
    Same(stock, ButcherLootRules.AdjustBagRoll(stock,false));
}
Same(1f, ButcherLootRules.AdjustBagRoll(MathF.BitDecrement(1f),true));
Same(MathF.BitDecrement(1f), ButcherLootRules.AdjustBagRoll(MathF.BitDecrement(1f),false));
Console.WriteLine($"{checks} Butcher volume IV loot probability checks passed.");
