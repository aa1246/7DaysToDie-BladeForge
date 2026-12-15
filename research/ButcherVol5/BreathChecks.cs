using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

internal static class BreathChecks
{
    static readonly Guid Save=Guid.Parse("513df609-9fd8-4bea-9a4e-8d6c4ff67ea9");
    static DeathSignal Good(string id="p1",long now=9000)=>new(Save,Guid.NewGuid(),id,now,
        DamageKind.DirectMelee,VictimKind.HostileZombie,true,true,true,false,true,true);
    static void Must(bool yes,string what){if(!yes)throw new Exception(what);}
    static void Eq(Outcome expected,Outcome actual,string what)=>Must(expected==actual,what+": "+actual);
    sealed class Stamina : IStamina
    {
        public float Current=73;
        public int Calls;
        public bool Fail;
        public Action Reenter;
        public float RestoreAtMost(string who,float amt)
        {
            Calls++;
            Reenter?.Invoke();
            if(Fail)throw new InvalidOperationException("simulated native exception");
            var real=Math.Min(100-Current,amt); Current+=real; return real;
        }
    }
    public static void Main()
    {
        var at=9000L;
        var good=Good();
        int count=0;
        foreach(var d in Enum.GetValues<DamageKind>())
        foreach(var v in Enum.GetValues<VictimKind>())
        for(int mask=0;mask<64;mask++)
        {
            var s=new Stamina(); var probe=new BreathAfterKill(Save,s);
            bool B(int i)=>(mask & (1<<i))!=0;
            var e=good with {Damage=d,Victim=v,HostConfirmedDeath=B(0),AliveToDead=B(1),AuthenticatedKiller=B(2),
                LocalSimulationOnly=B(3),KnowsVolume=B(4),SelfAttributed=B(5)};
            var pass=d==DamageKind.DirectMelee && v==VictimKind.HostileZombie && mask==55;
            Eq(pass?Outcome.Restored:Outcome.Rejected,probe.Confirm(e,at),"authority/damage matrix");
            Must(s.Current==(pass?85:73) && s.Calls==(pass?1:0),"stamina or duplicate touch");
            count++;
        }
        {
            var s=new Stamina(){Current=98}; var p=new BreathAfterKill(Save,s);
            Eq(Outcome.Restored,p.Confirm(good,at),"stamina reaches cap");
            Must(s.Current==100,"cap");
            Eq(Outcome.Duplicate,p.Confirm(good,at),"same zombie");
            Eq(Outcome.Duplicate,p.Confirm(good with {StableKillerId="p2"},at),"same death cannot pay two players");
            var onCooldown=Good(now:at+5999);
            Eq(Outcome.Cooldown,p.Confirm(onCooldown,at+5999),"six second cooldown");
            s.Current=65;
            Eq(Outcome.Duplicate,p.Confirm(onCooldown,at+6000),"no deferred cooldown grant");
            Eq(Outcome.Restored,p.Confirm(Good(now:at+6000),at+6000),"exact cooldown boundary");
            Eq(Outcome.Restored,p.Confirm(Good("p2",at+6000),at+6000),"separate actor");
            Eq(Outcome.Rejected,p.Confirm(good,at+6000),"old playback rejected");
            Eq(Outcome.Rejected,p.Confirm(Good(now:at+5999),at+5999),"host clock rollback");
        }
        {
            var s=new Stamina(){Current=100}; var p=new BreathAfterKill(Save,s);
            Eq(Outcome.NoRoom,p.Confirm(good,at),"full stamina");
            s.Current=65;
            Eq(Outcome.Duplicate,p.Confirm(good,at),"old death can't be used after stamina falls");
            Eq(Outcome.Restored,p.Confirm(Good(),at),"full stamina did not waste cooldown");
        }
        {
            var s=new Stamina(); var p=new BreathAfterKill(Save,s);
            foreach(var bad in new[]{good with { Save=Guid.NewGuid() },good with {Death=Guid.Empty},
                    good with {StableKillerId=""},good with {ConfirmedAtMs=at+1},
                    good with {ConfirmedAtMs=at-3001}})
                Eq(Outcome.Rejected,p.Confirm(bad,at),"invalid event");
            Eq(Outcome.Restored,p.Confirm(good with {ConfirmedAtMs=at-3000},at),"valid age boundary");
        }
        {
            var s=new Stamina(); var p=new BreathAfterKill(Save,s);
            var xs=new ConcurrentBag<Outcome>();
            Parallel.For(0,128,_=>xs.Add(p.Confirm(good,at)));
            Must(xs.Count(o=>o==Outcome.Restored)==1&&xs.Count(o=>o==Outcome.Duplicate)==127&&s.Calls==1,"atomic process duplicates");
        }
        {
            var s=new Stamina(); var p=new BreathAfterKill(Save,s);
            s.Reenter=()=>Eq(Outcome.Duplicate,p.Confirm(good,at),"reentrant grant");
            Eq(Outcome.Restored,p.Confirm(good,at),"outer grant");
            s.Reenter=null; s.Fail=true;
            bool threw=false;
            var bad=Good(now:at+6000);
            try{p.Confirm(bad,at+6000);}catch(InvalidOperationException){threw=true;}
            Must(threw,"native exception detected");
            s.Fail=false;
            Eq(Outcome.Duplicate,p.Confirm(bad,at+6001),"unknown commit adapter may not replay");
            Eq(Outcome.Cooldown,p.Confirm(Good(now:at+6001),at+6001),"fail closed after unknown grant");
        }
        for(int i=0;i<3600;i++){
            var current=i/16f;
            var max=current + (i%90)/24f;
            var result=StaminaMath.Target(current,max,12f);
            Must(result>=current && result<=max && (double)result-current<=12f,"native target bounds");
        }
        Must(StaminaMath.Target(80,100,float.NaN)==80,"reject nonfinite grant");
        Must(StaminaMath.Target(80,100,13)==80,"reject excessive grant");
        Must(StaminaMath.Target(95,100,12)==100,"clamp at max");
        Console.WriteLine($"Passed {count} authority/damage permutations, five scenario groups and 3603 stamina-bound checks.");
    }
}
