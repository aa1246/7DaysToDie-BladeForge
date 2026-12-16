using System;
using System.Runtime.CompilerServices;
using BladeForgeButcherResearch;
int n=0;
void C(bool v){if(!v)throw new Exception("Opening check "+n);n++;}
var a=new ButcherOpeningAnimal();
C(a.Begin());C(!a.Begin());a.Finish(false,false);C(a.Begin());a.Finish(true,false);C(!a.Begin());
var b=new ButcherOpeningAnimal();
C(b.Begin());b.Finish(false,true);C(!b.Begin());
C(ButcherOpeningRules.CooldownMs==8000);
C(ButcherOpeningRules.Extra(80,7999,8000,true)==0);
C(ButcherOpeningRules.Extra(80,8000,8000,true)==20);
C(ButcherOpeningRules.Extra(80,9000,8000,false)==0);
C(ButcherOpeningRules.Extra(int.MaxValue,9000,8000,true)==0);
for(int power=1;power<=2000;power++) {
 C(ButcherOpeningRules.Extra(power,8000,8000,true)==power/4);
 C(ButcherOpeningRules.Extra(power,7999,8000,true)==0);
}
var nativeInstances=new ConditionalWeakTable<object,ButcherOpeningAnimal>();
var original=new object();
var originalHit=OriginalBiomeInstance.Remember(nativeInstances,original,_=>new());
C(originalHit.Begin());originalHit.Finish(true,false);
var repeated=OriginalBiomeInstance.Remember(nativeInstances,original,_=>throw new Exception("Repeated callback replaced state"));
C(ReferenceEquals(originalHit,repeated));C(!repeated.Begin());
var genuinelyNew=OriginalBiomeInstance.Remember(nativeInstances,new object(),_=>new());
C(!ReferenceEquals(genuinelyNew,originalHit));C(genuinelyNew.Begin());
Console.WriteLine($"{n} opening, per-animal witness and cooldown checks passed.");
