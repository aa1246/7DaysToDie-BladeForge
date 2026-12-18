using System;
using System.Runtime.CompilerServices;

namespace BladeForgeButcherResearch
{
    internal static class OriginalBiomeInstance
    {
        // Dedicated and local host both own their natural spawns. A connected
        // guest or a remote instance is not the authority for that identity.
        internal static bool CanObserve(bool host,bool remoteWorld,bool editor,bool remoteEntity,
            bool animal,bool alive,bool biome,int id)
            =>host&&!remoteWorld&&!editor&&!remoteEntity&&animal&&alive&&biome&&id>0;

        internal static bool SameGeneration(object world,object birthWorld,object registered,object original,int birthId,int currentId)
            =>world!=null&&original!=null&&birthId>0&&birthId==currentId&&ReferenceEquals(world,birthWorld)&&
                ReferenceEquals(registered,original);

        internal static TValue Remember<TKey,TValue>(ConditionalWeakTable<TKey,TValue> instances,
            TKey key, ConditionalWeakTable<TKey,TValue>.CreateValueCallback create)
            where TKey : class where TValue : class => instances.GetValue(key,create);
    }

    // Only live expirations. Fixed size because the original buff stores its
    // multiplier in a byte. No combat history, persistence or frame polling.
    internal sealed class OpeningExpirations
    {
        internal const int Limit=255;
        internal const double Seconds=5d;
        readonly double[] expiry=new double[Limit];
        int head,count;
        double last=double.NegativeInfinity;
        internal void Clear(){head=count=0;last=double.NegativeInfinity;}
        internal int CountAt(double now)
        {
            if(double.IsNaN(now)||double.IsInfinity(now)){Clear();return 0;}
            if(now<last)Clear();
            last=now;
            while(count>0&&expiry[head]<=now){head=(head+1)%Limit;count--;}
            return count;
        }
        internal bool Add(double now)
        {
            if(double.IsNaN(now)||double.IsInfinity(now))return false;
            CountAt(now);
            if(count==Limit)return false;
            expiry[(head+count)%Limit]=now+Seconds;
            count++;
            return true;
        }
    }
}
