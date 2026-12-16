using System;
using BladeForgeButcherResearch;
static class Test
{
    static void Main()
    {
        int n=0;
        void C(bool result){if(!result)throw new Exception("Breath assertion "+n);n++;}
        bool Try(int a=10,int b=0,bool dead=true,int hits=1,bool same=true,long now=6000,long next=6000,float s=40,float max=100)
        {
            bool r=ButcherBreathRules.TryRestore(a,b,dead,hits,same,now,next,s,max,out var output);
            C(!r||output==Math.Min(s+12,max));return r;
        }
        C(Try());C(Try(s:99));C(Try(a:1,b:-1));C(!Try(a:0));C(!Try(b:1));C(!Try(dead:false));
        C(!Try(hits:0));C(!Try(hits:2));C(!Try(same:false));C(!Try(now:5999));C(!Try(s:100));
        C(!Try(s:-1));C(!Try(s:float.NaN));C(!Try(max:float.PositiveInfinity));
        C(ButcherBreathRules.CooldownMs==6000);
        for(int s=0;s<200;s++)for(int max=1;max<200;max+=13)C(Try(s:s,max:max)==(s<max));
        Console.WriteLine($"{n} breath policy checks passed.");
    }
}
