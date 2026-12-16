using System;
using System.Threading.Tasks;
using System.Linq;

internal static class ComboChecks
{
    static readonly Guid World=Guid.NewGuid(),Z=Guid.NewGuid(),Other=Guid.NewGuid();
    static KnifeHit Hit(long i,long t,KnifeStroke s=KnifeStroke.Light)=>new(World,"local",Z,i,t,s,true,true,true,true,true,true,0);
    static void Eq(int e,int a,string x){if(e!=a)throw new Exception(x+": "+a);}
    static KnifeCombo Ready(){var m=new KnifeCombo(World);m.OnPrimaryHit(Hit(1,0));m.OnPrimaryHit(Hit(2,2500));return m;}
    static void Main(){
        int matrix=0;
        for(int mask=0;mask<64;mask++)
        for(int conditions=0;conditions<=3000;conditions+=125){
            bool B(int i)=>(mask&(1<<i))!=0;
            var candidate=Hit(3,4500,KnifeStroke.Heavy) with {Confirmed=B(0),Read=B(1),Knife=B(2),HostileNpcZombie=B(3),Primary=B(4),Direct=B(5),AppliedConditionalBp=conditions};
            Eq(mask==63?Math.Max(0,Math.Min(2000,2500-conditions)):0,Ready().OnPrimaryHit(candidate),"flags/cap "+mask);
            matrix++;
        }
        Eq(2000,Ready().OnPrimaryHit(Hit(3,4500,KnifeStroke.Heavy)),"inclusive timing");
        Eq(0,Ready().OnPrimaryHit(Hit(3,4501,KnifeStroke.Heavy)),"heavy expired");
        var late=new KnifeCombo(World);late.OnPrimaryHit(Hit(1,0));late.OnPrimaryHit(Hit(2,2501));
        Eq(0,late.OnPrimaryHit(Hit(3,2700,KnifeStroke.Heavy)),"pair expired");
        var p=new KnifeCombo(World);
        p.OnPrimaryHit(Hit(1,100));p.OnPrimaryHit(Hit(1,100));
        Eq(0,p.OnPrimaryHit(Hit(2,200,KnifeStroke.Heavy)),"duplicate light");
        p.OnPrimaryHit(Hit(3,300));p.OnPrimaryHit(Hit(4,400));
        Eq(0,p.OnPrimaryHit(Hit(5,500,KnifeStroke.Heavy) with {Zombie=Other}),"wrong target");
        Eq(0,p.OnPrimaryHit(Hit(6,600,KnifeStroke.Heavy) with {Player="second"}),"other player");
        Eq(0,p.OnPrimaryHit(Hit(7,650,KnifeStroke.Heavy) with {Primary=false}),"secondary sweep");
        Eq(2000,p.OnPrimaryHit(Hit(7,650,KnifeStroke.Heavy)),"primary after secondary");
        Eq(0,p.OnPrimaryHit(Hit(7,650,KnifeStroke.Heavy)),"second animation beat");
        p.OnPrimaryHit(Hit(8,6450));p.OnPrimaryHit(Hit(9,6500));
        Eq(0,p.OnPrimaryHit(Hit(10,6649,KnifeStroke.Heavy)),"before cooldown");
        p.OnPrimaryHit(Hit(11,6649));p.OnPrimaryHit(Hit(12,6650));
        Eq(2000,p.OnPrimaryHit(Hit(13,6650,KnifeStroke.Heavy)),"inclusive cooldown");
        Eq(0,p.OnPrimaryHit(Hit(14,6649)),"clock rollback");
        Eq(0,p.OnPrimaryHit(Hit(15,6660,KnifeStroke.Heavy) with {World=Other}),"foreign world");
        var q=Ready();
        var grants=Enumerable.Range(0,96).AsParallel().Select(_=>q.OnPrimaryHit(Hit(3,3200,KnifeStroke.Heavy))).ToArray();
        Eq(2000,grants.Sum(),"concurrent duplicate");
        Console.WriteLine("Validated "+matrix+" eligibility and shared-cap combinations plus targeted timing/identity/replay checks.");
    }
}
