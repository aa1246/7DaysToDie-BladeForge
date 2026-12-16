using System;
using BladeForgeButcherResearch;
internal static class RetreatAndMealChecks
{
    private static int n;
    private static void C(bool yes,string step) {n++;if(!yes)throw new Exception(step);}
    private static bool Eq(float l,float r)=>Math.Abs(l-r)<0.00001f;

    private static void Main()
    {
        var w=Guid.Parse("00000000-0000-0000-0000-000000000001");
        var a=Guid.Parse("00000000-0000-0000-0000-000000000002");
        var b=Guid.Parse("00000000-0000-0000-0000-000000000003");
        for(int before=1;before<=100;before++) for(int after=0;after<=100;after++)
        {
            var engine=new RetreatAndMeal(w,3);
            C(engine.ObserveZombieHit(w,a,10,1,true,true,true,before,after,100,100)
                ==(before>=40&&after>0&&after<40),"health crossover matrix");
        }
        var p=new RetreatAndMeal(w,2);
        bool Hit(Guid player,long time,long seq,bool host=true,bool learned=true,bool direct=true,float maxAfter=100) =>
            p.ObserveZombieHit(w,player,time,seq,host,learned,direct,42,39,100,maxAfter);
        C(!Hit(a,0,1,host:false),"network replay");
        C(!Hit(a,0,1,learned:false),"book not learned");
        C(!Hit(a,0,1,direct:false),"not original direct hostile zombie");
        C(!Hit(a,0,1,maxAfter:90),"health max changed mid-hit");
        C(Hit(a,0,1),"trigger");
        C(!Hit(a,100,1),"duplicate");
        C(Hit(b,100,1),"other user has own cooldown");
        C(Eq(p.AdditionalRunSpeed(w,a,100,true,true,true,.05f),.07f),"only +7% on heartbeat +5%");
        C(Eq(p.AdditionalRunSpeed(w,a,100,true,true,true,.18f),0f),"stronger heartbeat wins");
        C(Eq(p.AdditionalRunSpeed(w,a,100,true,true,true,-.05f),.12f),"retains heartbeat's negative penalty");
        C(Eq(p.AdditionalRunSpeed(w,a,100,true,true,false,.18f),0f),"unknown heartbeat state declines");
        C(Eq(p.AdditionalRunSpeed(w,a,100,false,true,true,0f),0f),"dead players cannot use movement boost");
        C(Eq(p.AdditionalRunSpeed(w,a,2999,true,true,true,0f),.12f),"still active at 2999ms");
        C(Eq(p.AdditionalRunSpeed(w,a,3000,true,true,true,0f),0f),"expires exactly 3000ms");
        C(!Hit(a,24999,2),"cooldown");
        C(!Hit(a,25000,2),"cooldown hit cannot replay after waiting");
        C(Hit(a,25000,3),"exact cooldown end");
        C(!Hit(a,20000,4),"old timestamp");
        C(!p.ObserveZombieHit(Guid.Empty,a,100000,5,true,true,true,50,10,100,100),"world changed");
        C(!Hit(Guid.NewGuid(),26000,1),"capacity fail closed");

        float E(Guid player,long t,long seq,int mask,float increase,float room,bool host=true,bool cooked=true) =>
            p.AdditionalMealFullness(w,player,t,seq,host,cooked,mask,increase,room);
        for (int mask=0;mask<127;mask++) C(E(a,30000,1,mask,20f,20f)==0f,"one or more books missing");
        C(E(a,30000,1,127,20f,20f,host:false)==0f,"meal must be authoritative");
        C(E(a,30000,1,127,20f,20f,cooked:false)==0f,"non-cooked/raw meat not valid");
        C(E(a,30000,1,127,0f,20f)==0f,"no actual native gain");
        C(E(a,30000,1,127,20f,0f)==0f,"already full");
        C(Eq(E(a,30000,1,127,20f,20f),4f),"exact 20 percent");
        C(E(a,30000,1,127,60f,20f)==0f,"meal replay");
        C(E(a,149999,2,127,60f,20f)==0f,"two-minute meal cooldown");
        C(E(a,150000,2,127,60f,20f)==0f,"no replay after cooldown");
        C(Eq(E(a,150000,3,127,60f,20f),8f),"cap eight and exact cooldown end");
        C(Eq(E(b,30000,1,127,25f,.75f),.75f),"cap by remaining room and isolate other actor");
        C(E(b,150000,2,127,float.NaN,1f)==0f,"NaN original amount");
        Console.WriteLine($"{n} Vol 6 and all-book meal assertions verified.");
    }
}
