using System;

namespace BladeForgeButcherResearch;

internal sealed class ButcherBleedConfirmation
{
    internal const long LifetimeMs=900;
    internal readonly record struct Hit(int Target,int Item,int Strength,int Random);
    Hit hit;
    long time=-1;
    long tick,combatAt;
    WeakReference<object> world,owner,target,buff;
    internal void Set(Hit value,long received,long revision,object w,object p,object z,object b,long? combatMs=null)
    {
        hit=value;time=received;combatAt=combatMs??received;tick=revision;world=new(w);owner=new(p);target=new(z);buff=new(b);
    }
    internal static bool Same(WeakReference<object> r,object value)=>r!=null&&value!=null&&r.TryGetTarget(out var obj)&&ReferenceEquals(obj,value);
    internal bool Take(Hit wanted,long now,long revision,object w,object p,object z,object b,out long original)
    {
        original=-1;
        if(time<0||now<time||now-time>LifetimeMs){time=-1;world=owner=target=buff=null;return false;}
        if(hit!=wanted)return false;
        long t=combatAt;
        time=-1;
        var valid=tick==revision&&Same(world,w)&&Same(owner,p)&&Same(target,z)&&Same(buff,b);
        world=owner=target=buff=null;
        if(valid) original=t;
        return valid;
    }
}
