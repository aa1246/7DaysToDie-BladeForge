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


int localChecks=n;
var w=new object();var p=new object();var z=new object();var episode=new object();
var key=new ButcherBleedConfirmation.Hit(7,15,3,123456);
var pair=new ButcherBleedConfirmation();
bool Take(ButcherBleedConfirmation.Hit k,long now,long tick=12,object world=null,object player=null,object target=null,object buff=null)
    =>pair.Take(k,now,tick,world??w,player??p,target??z,buff??episode,out _);
C(!Take(key,1));
foreach(long delay in new long[]{-1,0,1,100,899,900,901,10000})
{
    pair.Set(key,3500,12,w,p,z,episode);
    C(Take(key,3500+delay)==(delay>=0&&delay<=900));
    C(!Take(key,3500+delay));
}
foreach(var wrong in new[]{key with{Target=8},key with{Item=16},key with{Strength=4},key with{Random=1}})
{
    pair.Set(key,3500,12,w,p,z,episode);
    C(!Take(wrong,3510));C(Take(key,3510));C(!Take(key,3510));
}
foreach(int axis in new[]{0,1,2,3,4})
{
    pair.Set(key,3500,12,w,p,z,episode);
    C(!Take(key,3501,axis==4?13:12,axis==0?new object():w,axis==1?new object():p,
        axis==2?new object():z,axis==3?new object():episode));
    C(!Take(key,3501));
}
foreach(int interval in new[]{2000,2500,2501,2600})
{
    var rules=new ButcherBleedRules();
    pair.Set(key,0,12,w,p,z,episode);
    C(pair.Take(key,20,12,w,p,z,episode,out long first));rules.Hit(first);
    var next=key with {Random=123457};
    pair.Set(next,interval,12,w,p,z,episode);
    C(pair.Take(next,interval+700,12,w,p,z,episode,out long second));rules.Hit(second);
    C(rules.Tick(8,interval+701,true)==(interval<=2500?12:8));
    C(rules.Tick(8,interval+702,true)==8);
}
Console.WriteLine($"{n-localChecks} remote original-hit confirmation checks passed.");
