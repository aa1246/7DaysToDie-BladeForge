using System;
using BladeForgeButcherResearch;
static class Vol2EpisodeBridgeChecks
{
    internal static int Run() {
        int n=0; void C(bool a,string cause) {if(!a)throw new Exception(cause);n++;}
        var world=Guid.NewGuid();var actor=Guid.NewGuid();var ally=Guid.NewGuid();
        var b=new Vol2EpisodeBridge(world,32);var target=new object();var buff=new object();var stats=new object();
        int Tick(object current,Guid owner,long time,bool trusted=true)=>b.ObserveStore(stats,target,current,owner,trusted,time,6,0,0,6);
        bool Hit(object current,Guid caster,long time,long seq)=>b.ObserveConfirmedHit(target,current,caster,time,seq,true,true,true);
        b.ObserveNativeApply(target,buff,buff,actor,true);
        C(!Hit(buff,actor,10,1),"preexisting buff has no verified owner");
        b.ObserveNativeApply(target,buff,null,actor,true);b.ObserveNativeApply(target,null,buff,actor,true);
        C(Hit(buff,actor,21,1)&&Hit(buff,actor,22,2),"direct hits matched native local object");
        C(!Hit(buff,actor,22,2),"same swing cannot be counted twice");
        C(Tick(buff,actor,23,false)==6,"client cannot grant");
        C(Tick(buff,actor,24)==9,"single valid award");
        C(Tick(buff,actor,25)==6,"next tick no award");
        C(Hit(buff,actor,5000,3)&&Hit(buff,actor,5001,4),"armed a fresh second proc");
        b.ObserveNativeApply(target,buff,buff,ally,true);
        C(Tick(buff,actor,5002)==6,"another caster invalidates existing episode");
        b.ObserveNativeApply(target,buff,buff,actor,true);
        C(Tick(buff,actor,5003)==6,"original caster cannot clear ambiguous attribution");
        var newer=new object();
        b.ObserveNativeApply(target,buff,null,actor,true);
        b.ObserveNativeApply(target,null,newer,actor,true);
        C(!Hit(buff,actor,5004,5),"stale references cannot act on new buff");
        C(Hit(newer,actor,5005,6)&&Hit(newer,actor,5006,7),"new clean episode");
        C(Tick(newer,actor,5007)==9,"new clean episode can grant");
        return n;
    }
}
