using System;
using MaryBladeForge.Research;
internal static class PursuitChecks {
    static int checks;
    static void Need(bool ok) {if(!ok) throw new Exception("Pursuit failure "+checks);checks++;}
    static void Main() {
        var p=new PursuitPolicy();
        Need(p.ConfirmedHit(false,true,true,true,1,0,52)==0);
        Need(p.ConfirmedHit(true,true,true,true,1,0,52)==0);
        Need(p.ConfirmedHit(true,false,true,true,2,0,52)==0);
        Need(p.ConfirmedHit(true,true,false,true,3,0,52)==0);
        Need(p.ConfirmedHit(true,true,true,false,4,0,52)==0);
        Need(p.ConfirmedHit(true,true,true,true,5,0,9)==0);
        Need(p.ConfirmedHit(true,true,true,true,6,0,52)==5);
        Need(p.ConfirmedHit(true,true,true,true,6,61,52)==0);
        Need(p.ConfirmedHit(true,true,true,true,7,59,600)==0);
        Need(p.ConfirmedHit(true,true,true,true,8,60,600)==6);
        Need(p.ConfirmedHit(true,true,true,true,7,121,52)==0);
        Need(p.ConfirmedHit(true,true,true,true,9,121,10)==1);
        Need(p.ConfirmedHit(true,true,true,true,10,long.MaxValue,10)==0);
        Need(new PursuitPolicy().ConfirmedHit(true,true,true,true,1,0,52)==5);
        Console.WriteLine(checks+" offline pursuit checks (not wired into game).");
    }
}
