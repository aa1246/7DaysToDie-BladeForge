using System;
using System.Runtime.CompilerServices;
using BladeForgeButcherResearch;
int n=0;
void C(bool v){if(!v)throw new Exception("Opening check "+n);n++;}
for(int flags=0;flags<16;flags++)
 C(ButcherOpeningRules.Trigger((flags&1)!=0,(flags&2)!=0,(flags&4)!=0,(flags&8)!=0)==(flags==7));
// Exactly one authoritative, live, original wildlife combination is valid.
for(int flags=0;flags<128;flags++){
    bool Has(int bit)=>(flags&(1<<bit))!=0;
    foreach(int id in new[]{-1,0,1,int.MaxValue}){
        bool ok=OriginalBiomeInstance.CanObserve(Has(0),Has(1),Has(2),Has(3),Has(4),Has(5),Has(6),id);
        C(ok==(flags==113&&id>0));
    }
}
var world=new object();
var animal=new object();
var laterWorld=new object();
var reusedId=new object();
C(OriginalBiomeInstance.SameGeneration(world,world,animal,animal,1,1));
C(!OriginalBiomeInstance.SameGeneration(laterWorld,world,animal,animal,1,1));
C(!OriginalBiomeInstance.SameGeneration(world,world,reusedId,animal,1,1));
C(!OriginalBiomeInstance.SameGeneration(world,world,null,animal,1,1));
C(!OriginalBiomeInstance.SameGeneration(world,world,animal,animal,1,2));
var nativeInstances=new ConditionalWeakTable<object,object>();
var tracked=OriginalBiomeInstance.Remember(nativeInstances,animal,_=>new());
C(ReferenceEquals(tracked,OriginalBiomeInstance.Remember(nativeInstances,animal,_=>throw new Exception("Replaced origin"))));
Console.WriteLine($"{n} opening eligibility and original wildlife identity checks passed.");
