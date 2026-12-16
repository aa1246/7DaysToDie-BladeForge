using System;
using BladeForgeButcherResearch;
static class CleanCutTests
{
 static void Main() {
    int n=0;
    for(int flags=0;flags<64;flags++)for(int amt=-3;amt<=24;amt++){
      bool bit(int i)=>(flags&(1<<i))!=0;
      int expected=flags==63&&amt>0?Math.Min(3,Math.Max(1,amt*2/5)):0;
      var actual=CleanCut.AdditionalRawMeat(amt,bit(0),bit(1),bit(2),bit(3),bit(4),bit(5));
      if(actual!=expected)throw new Exception($"flags {flags} amount {amt}: {actual} versus {expected}");
      n++;
    }
    if(CleanCut.AdditionalRawMeat(long.MaxValue,true,true,true,true,true,true)!=3)throw new Exception("unbounded reward");
    Console.WriteLine($"{n+1} proposed final-harvest amount assertions passed.");
 }
}
