using System;

namespace BladeForgeButcherResearch;

// Host-owned, one available receipt per connected player. No corpse history,
// position index, polling loop, or re-grant on reconnect.
internal sealed class ButcherMapReceipt
{
    internal const long LifetimeMs=5000;
    internal readonly record struct Stamp(int X,int Y,int Z,uint Before,uint After)
    {
        internal bool IsTransition=>Before!=After;
    }
    internal readonly record struct Context(object World,object Player,object Chunk);
    Stamp stamp;
    WeakReference<object> world,player,chunk;
    long start;
    bool live;

    internal void Remember(Stamp key, Context source,long now)
    {
        Discard();
        if(!key.IsTransition||source.World==null||source.Player==null||source.Chunk==null||now<0)return;
        stamp=key;world=new(source.World);player=new(source.Player);chunk=new(source.Chunk);
        start=now;live=true;
    }

    internal void Discard(){live=false;world=player=chunk=null;stamp=default;start=0;}

    static bool Same(WeakReference<object> held,object actual)
        =>held!=null&&held.TryGetTarget(out var obj)&&ReferenceEquals(obj,actual);

    internal bool Take(Stamp wanted,Context actual,long now)
    {
        if(!live)return false;
        if(now<start||now-start>LifetimeMs) {Discard();return false;}
        if(stamp!=wanted)return false;
        var valid=Same(world,actual.World)&&Same(player,actual.Player)&&Same(chunk,actual.Chunk);
        Discard();
        return valid;
    }
}
