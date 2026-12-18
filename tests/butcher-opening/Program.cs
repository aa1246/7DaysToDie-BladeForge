using System;
using System.Runtime.CompilerServices;
using BladeForgeButcherResearch;
int n=0;
void C(bool v){if(!v)throw new Exception("Opening check "+n);n++;}
var layers=new OpeningExpirations();
C(layers.CountAt(0)==0&&layers.Add(0));
C(layers.Add(1)&&layers.CountAt(1)==2);
C(layers.Add(4.99)&&layers.CountAt(4.99)==3);
C(layers.CountAt(5)==2);
C(layers.CountAt(6)==1);
C(layers.CountAt(9.99)==0);
layers.Clear();
for(int i=0;i<255;i++)C(layers.Add(i/1000.0));
C(!layers.Add(4.999)&&layers.CountAt(4.999)==255);
C(layers.CountAt(5)==254&&layers.Add(5)&&layers.CountAt(5)==255);
C(layers.CountAt(5.3)==1&&layers.CountAt(9.9)==1&&layers.CountAt(10)==0);
C(layers.Add(20)&&layers.CountAt(19)==0); // game clock rewind invalidates old timestamps
C(!layers.Add(double.NaN)&&layers.CountAt(double.PositiveInfinity)==0);
var model=new System.Collections.Generic.Queue<double>();
var rand=new Random(40);
double time=0;
for(int i=0;i<10000;i++){
    time+=rand.NextDouble()/10;
    while(model.TryPeek(out var head)&&head<=time)model.Dequeue();
    C(layers.CountAt(time)==model.Count);
    if(rand.Next(3)==0 && layers.Add(time))model.Enqueue(time+5);
    C(layers.CountAt(time)==model.Count);
}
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
Console.WriteLine($"{n} independent attack-layer timing and original wildlife identity checks passed.");
