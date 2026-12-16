using System;
using BladeForgeButcherResearch;
int n=0;
void C(bool v){if(!v)throw new Exception("Bleed check "+n);n++;}
var r=new ButcherBleedRules();
r.Hit(0);r.Hit(2500);C(r.Tick(0,2501,true)==0);C(r.Tick(4,2502,true)==6);C(r.Tick(4,2503,true)==4);
r.Hit(3000);r.Hit(3100);C(r.Tick(18,3200,true)==18);
r.Hit(6600);r.Hit(6900);C(r.Tick(18,7000,true)==24);
r.Hit(12000);r.Hit(14501);C(r.Tick(18,14502,true)==18);
r.Hit(16000);r.Hit(16100);C(r.Tick(18,16101,false)==18);C(r.Tick(18,16102,true)==18);
r.Hit(20000);r.Hit(20100);r.ResetEpisode();C(r.Tick(18,20200,true)==18);
C(ButcherBleedRules.OwnsStock(.25f,.25f,4,4,true));
C(!ButcherBleedRules.OwnsStock(.25f,.25f,4,4,false));
C(ButcherBleedRules.OwnsStock(0f,.5f,4.5f,4,false));
C(!ButcherBleedRules.OwnsStock(0f,.51f,4.5f,4,false));
C(!ButcherBleedRules.OwnsStock(float.NaN,0f,4,4,true));
C(ButcherBleedRules.ObserveAdd(false,false,true,false,false,false)==ButcherBleedRules.AddDecision.None);
C(ButcherBleedRules.ObserveAdd(false,true,true,false,false,false)==ButcherBleedRules.AddDecision.Begin);
C(ButcherBleedRules.ObserveAdd(false,true,false,false,true,false)==ButcherBleedRules.AddDecision.None);
C(ButcherBleedRules.ObserveAdd(true,false,false,true,true,true)==ButcherBleedRules.AddDecision.Invalidate);
C(ButcherBleedRules.ObserveAdd(true,true,false,true,true,true)==ButcherBleedRules.AddDecision.None);
C(ButcherBleedRules.ObserveAdd(true,true,false,true,false,true)==ButcherBleedRules.AddDecision.Invalidate);
C(ButcherBleedRules.ObserveAdd(true,true,false,true,true,false)==ButcherBleedRules.AddDecision.Invalidate);
C(ButcherBleedRules.ObserveAdd(true,true,true,false,false,true)==ButcherBleedRules.AddDecision.Begin);
C(ButcherBleedRules.ObserveAdd(true,false,true,false,false,true)==ButcherBleedRules.AddDecision.Invalidate);
for(int stock=1;stock<=5000;stock++){
    var a=new ButcherBleedRules();a.Hit(100);a.Hit(200);
    C(a.Tick(stock,201,true)==stock+Math.Min(6,stock/2));
    C(a.Tick(stock,202,true)==stock);
}
Console.WriteLine($"{n} bleed episode, fractional provenance and damage cap checks passed.");
