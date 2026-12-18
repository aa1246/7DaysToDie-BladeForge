using System;
using BladeForgeButcherResearch;
static void Same(float expected, float actual) {
    if (Math.Abs(expected-actual)>0.000001f) throw new Exception($"Expected {expected}, got {actual}");
}
Same(0f, ButcherLootRules.AdjustBagRoll(0f,true));
Same(0.024f, ButcherLootRules.AdjustBagRoll(0.02f,true));
Same(0.02f, ButcherLootRules.AdjustBagRoll(0.02f,false));
Same(0.60f, ButcherLootRules.AdjustBagRoll(0.50f,true));
Same(1f, ButcherLootRules.AdjustBagRoll(0.99f,true));
Same(1.5f, ButcherLootRules.AdjustBagRoll(1.5f,true));
Same(-1f, ButcherLootRules.AdjustBagRoll(-1f,true));
if(!float.IsNaN(ButcherLootRules.AdjustBagRoll(float.NaN,true))) throw new Exception("NaN changed");
Console.WriteLine("8 Butcher volume IV loot probability checks passed.");
