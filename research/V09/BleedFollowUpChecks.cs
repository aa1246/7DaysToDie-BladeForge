using System;
using BladeForgeButcherResearch;
static class BleedFollowUpChecks{
 static int n;static void C(bool b,string l){if(!b)throw new Exception(l);n++;}
 static void Main(){
  var w=Guid.NewGuid();var a=Guid.NewGuid();var z=Guid.NewGuid();var other=Guid.NewGuid();
  var k=new CutKey(w,a,z,1);
  var b=new BleedFollowUp(w,8);
  C(b.ObserveHit(k,0,1,true,true,true,true),"first");
  C(!b.ObserveHit(k,1,1,true,true,true,true),"duplicate hit");
  C(b.ObserveHit(k,2500,2,true,true,true,true),"boundary");
  C(b.BonusOnNativeTick(k with{Actor=other},2501,1,24,true,true)==0,"no ally award");
  C(b.BonusOnNativeTick(k,2501,1,24,false,true)==0,"not authoritative");
  C(b.BonusOnNativeTick(k,2501,1,24,true,false)==0,"wrong bleeding instance source");
  C(b.BonusOnNativeTick(k,2501,1,24,true,true)==6,"caps gain");
  C(b.BonusOnNativeTick(k,2501,1,24,true,true)==0,"duplicate tick");
  C(b.ObserveHit(k,2600,3,true,true,true,true)&&b.ObserveHit(k,2601,4,true,true,true,true),"build in cooldown");
  C(b.BonusOnNativeTick(k,6500,2,7,true,true)==0,"cooldown not yet finished");
  C(b.BonusOnNativeTick(k,6501,3,7,true,true)==0,"no delayed award");
  var otherBleed=k with{BleedInstance=2};
  C(b.ObserveHit(otherBleed,6502,1,true,true,true,true)&&b.ObserveHit(otherBleed,6503,2,true,true,true,true),"new instance");
  C(b.BonusOnNativeTick(otherBleed,6504,1,7,true,true)==3,"rounded down");
  C(b.EndBleed(otherBleed,true)&&!b.ObserveHit(otherBleed,7500,3,true,true,true,true),"ended instance not resurrected");
  for(int dt=2490;dt<=2520;dt++)for(int damage=1;damage<=100;damage++){
    var x=new BleedFollowUp(w,2);
    x.ObserveHit(k,0,1,true,true,true,true);
    x.ObserveHit(k,dt,2,true,true,true,true);
    C(x.BonusOnNativeTick(k,dt+1,1,damage,true,true)==(dt<=2500?Math.Min(6,damage/2):0),"window matrix");
  }
  n+=BleedDamageBoundaryChecks.Run()+BleedCarryLedgerChecks.Run()+Vol2EpisodeBridgeChecks.Run();
  Console.WriteLine($"{n} same-source bleed, cap and cooldown assertions passed.");
 }
}
