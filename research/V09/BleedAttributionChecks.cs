using System;
using BladeForgeButcherResearch;
static class BleedAttributionChecks {
 static int n;static void C(bool v,string k){n++;if(!v)throw new Exception(k);}
 static void Main(){
   Guid w=new("11111111-1111-1111-1111-111111111111"),a=Guid.NewGuid(),b=Guid.NewGuid(),z=Guid.NewGuid(),y=Guid.NewGuid();
   foreach(bool trust in new[]{false,true})foreach(bool clear in new[]{false,true})
    foreach(bool sourceKnown in new[]{false,true})foreach(bool same in new[]{false,true}){
     var t=new BleedAttributionFence(w,1);
     Guid source=sourceKnown?a:Guid.Empty;
     C(t.Start(z,w,1,source,trust,clear)==trust,"start trusted");
     C(t.TryRead(z,w,1,a,true,out _)==(trust&&clear&&sourceKnown),"requires owner, instance and known clean start");
     C(t.Refresh(z,w,2,1,same?a:b,true)==trust,"refresh");
     C(t.TryRead(z,w,1,a,true,out _)==(trust&&clear&&sourceKnown&&same),"blended source conservatively denied");
     C(!t.TryRead(z,w,1,b,true,out _),"never grant an ambiguous refresh to second attacker");
     C(!t.TryRead(z,w,1,a,false,out _),"unauthenticated tick");
     C(!t.ConfirmEnd(z,w,3,1,true,false),"expired-looking but not verified absent");
     if(trust)C(t.ConfirmEnd(z,w,4,1,true,true),"verified close");
     C(t.Start(z,w,5,b,true,true),"same entity can have a new proven episode");
     C(!t.TryRead(z,w,1,a,true,out _),"old tick stale");
     C(t.TryRead(z,w,5,b,true,out var key)&&key.Actor==b,"new owner only after proven cleared");
     C(!t.Start(y,w,6,a,true,true),"memory ceiling does not overwrite an active episode");
     C(!t.Start(z,w,5,a,true,true),"replayed registration denied");
    }
    Console.WriteLine($"{n} independent bleed provenance, refresh and stale event checks passed.");
 }
}
