using System;
using System.Linq;
internal static class SweepChecks
{
    static void Must(bool x,string msg){if(!x)throw new Exception(msg);}
    public static void Main(){
        var world=Guid.NewGuid(); var one=Guid.NewGuid(); var two=Guid.NewGuid(); var three=Guid.NewGuid();
        var swing=new SwingKey(world,"local",1);
        var g=new NativeGraze(swing,two,true,true,false,true,true,true,20,48);
        int cases=0;
        for(int flags=0;flags<512;flags++)
        {
            bool B(int i)=>(flags&(1<<i))!=0;
            var s=new ClearingSweep(world);
            s.MarkPrimary(swing,one,B(0),B(1),B(2));
            var d=s.Next(g with{NativeAccepted=B(3),HostLocal=B(4),Primary=!B(5),HostileZombie=B(6),ReachAndLineVerified=B(7),UnmodifiedHitContext=B(8)});
            Must(d.DirectDamage==(flags==511?12:0)&&!d.Headshot&&!d.Bleed,"qualification/damage mode "+flags);
            cases++;
        }
        for(int body=0;body<=60;body++)
        for(int graze=-1;graze<=30;graze++){
            var s=new ClearingSweep(world);s.MarkPrimary(swing,one,true,true,true);
            Must(s.Next(g with {PrimaryBaseDamage=body,NativeDamage=graze}).DirectDamage==Math.Max(0,Math.Min(graze,body/4)),"stock low damage only");
            cases++;
        }
        var t=new ClearingSweep(world);
        Must(t.MarkPrimary(swing,one,true,true,true),"original primary");
        Must(t.Next(g with {Victim=one}).DirectDamage==0,"cannot hit primary twice");
        Must(t.Next(g with {Swing=swing with {Actor="another"}}).DirectDamage==0,"another actor");
        var choices=Enumerable.Range(0,96).AsParallel().Select(i=>t.Next(g with{Victim=i%2==0?two:three}).DirectDamage).ToArray();
        Must(choices.Sum()==12,"only one concurrent secondary");
        Must(!t.MarkPrimary(swing,one,true,true,true),"no same-swing reset");
        Must(t.MarkPrimary(swing with {Serial=2},one,true,true,true),"next swing permitted");
        Must(t.Next(g).DirectDamage==0,"old serial unusable");
        Console.WriteLine($"Validated {cases} scope and stock-damage combinations plus duplicate/concurrent cases.");
    }
}
