using System;
using BladeForgeButcherResearch;
int n=0;
void Check(bool v){if(!v)throw new Exception("Blood Surge case "+n);n++;}
for(int before=0;before<=105;before++)
 for(int after=0;after<=105;after++)
  Check(ButcherRetreatRules.Triggers(before,after,100)==(before>after&&after>0&&after<=40));
Check(ButcherRetreatRules.Triggers(81,80,200));
Check(!ButcherRetreatRules.Triggers(81,80,199));
Check(!ButcherRetreatRules.Triggers(float.NaN,30,100));
Check(!ButcherRetreatRules.Triggers(45,30,float.PositiveInfinity));
Check(!ButcherRetreatRules.Triggers(45,0,100));
Console.WriteLine($"{n} Blood Surge health threshold checks passed.");
