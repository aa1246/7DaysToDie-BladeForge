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

    internal static class ButcherOpeningRules
    {
        internal static bool Trigger(bool host,bool nativeKill,bool learned,bool cooling)
            =>host&&nativeKill&&learned&&!cooling;
    }
}
