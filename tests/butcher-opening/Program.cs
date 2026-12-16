using System;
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
Console.WriteLine($"{n} opening, per-animal witness and cooldown checks passed.");
