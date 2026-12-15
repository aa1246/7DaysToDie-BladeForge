using System;
using MaryBladeForge.ClearingMachete;
internal static class SweepChecks
{
    static int n;
    static void Check(bool value) { if (!value) throw new Exception("Sweep assertion "+(n+1)); n++; }
    static void Main()
    {
        ulong last=0;
        var p=new Contact(2,true,true,true);
        var other=new Contact(3,true,true,true);
        var friendly=new Contact(4,false,true,true);
        var dead=new Contact(5,true,false,true);
        var hidden=new Contact(6,true,true,false);
        var extra=new Contact(7,true,true,true);
        var ordered=new[]{p,friendly,dead,hidden,other,extra};
        Check(!SweepPolicy.TryReserve(ref last,0,true,true,p,ordered).Exists);
        Check(!SweepPolicy.TryReserve(ref last,1,false,true,p,ordered).Exists);
        Check(!SweepPolicy.TryReserve(ref last,1,true,false,p,ordered).Exists);
        Check(!SweepPolicy.TryReserve(ref last,1,true,true,friendly,ordered).Exists);
        Check(last==0);
        var hit=SweepPolicy.TryReserve(ref last,1,true,true,p,ordered);
        Check(hit.Exists&&hit.Entity==3&&last==1);
        Check(Math.Abs(hit.DamageScale-.35f)<1e-6&&!hit.AllowExtraEffects);
        Check(!SweepPolicy.TryReserve(ref last,1,true,true,p,new[]{extra}).Exists);
        Check(!SweepPolicy.TryReserve(ref last,2,true,true,p,new[]{p,friendly,dead,hidden}).Exists);
        Check(last==2&&!SweepPolicy.TryReserve(ref last,2,true,true,p,ordered).Exists);
        Check(!SweepPolicy.TryReserve(ref last,1,true,true,p,ordered).Exists);
        Check(SweepPolicy.TryReserve(ref last,3,true,true,p,new[]{extra,other}).Entity==7);
        Check(!SweepPolicy.TryReserve(ref last,4,true,true,p,null).Exists&&last==4);
        Console.WriteLine($"{n} isolated game sweep policy assertions.");
    }
}
