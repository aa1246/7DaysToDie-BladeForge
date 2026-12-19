using System;
using BladeForgeButcherResearch;
int n=0;
void C(bool v){if(!v)throw new Exception("Bleed check "+n);n++;}
var r=new ButcherBleedRules();
r.Hit(0);r.Hit(2500);C(r.Tick(0,1,true)==0);C(r.Tick(4,1,true)==5);C(r.Tick(4,1,true)==4);
r.Hit(3000);r.Hit(3100);C(r.Tick(18,2,true)==27);
r.Hit(6600);r.Hit(6900);C(r.Tick(18,3,true)==31);
r.Hit(12000);r.Hit(14501);C(r.Tick(18,3,true)==18);
r.Hit(16000);r.Hit(16100);C(r.Tick(18,3,false)==18);C(r.Tick(18,3,true)==18);
r.Hit(20000);r.Hit(20100);r.ResetEpisode();C(r.Tick(18,3,true)==18);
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
for(int stock=1;stock<=5000;stock++)for(int layers=1;layers<=12;layers++){
    var a=new ButcherBleedRules();a.Hit(100);a.Hit(200);
    C(a.Tick(stock,layers,true)==stock+stock*layers/4);
    C(a.Tick(stock,layers,true)==stock);
}
foreach(float layers in new[]{0,.5f,1.5f,-1,float.NaN,float.PositiveInfinity,float.NegativeInfinity}) {
    r.Hit(0);r.Hit(1);C(r.Tick(100,layers,true)==100);C(r.Tick(100,4,true)==100);
}
r.Hit(0);r.Hit(5);C(r.Tick(int.MaxValue-1,float.MaxValue,true)==int.MaxValue);
r.Hit(10);r.Hit(11);C(r.Tick(1,3,true)==1);
r.Hit(12);r.Hit(13);C(r.Tick(1,4,true)==2);
Console.WriteLine($"{n} bleed episode, provenance, consecutive triggers, and actual native-layer scaling checks passed.");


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
    C(rules.Tick(8,3,true)==(interval<=2500?14:8));
    C(rules.Tick(8,3,true)==8);
}
// Wall-clock packet age and the gameplay interval are deliberately independent.
var paused=new ButcherBleedRules();
pair.Set(key,1000,12,w,p,z,episode,250);
C(pair.Take(key,1300,12,w,p,z,episode,out long start)&&start==250);paused.Hit(start);
pair.Set(key,9000,12,w,p,z,episode,2750);
C(pair.Take(key,9600,12,w,p,z,episode,out long end)&&end==2750);paused.Hit(end);
C(paused.Tick(8,1,true)==10);
pair.Set(key,10000,12,w,p,z,episode,2750);
C(!Take(key,10901));
Console.WriteLine($"{n-localChecks} remote original-hit confirmation checks passed.");
