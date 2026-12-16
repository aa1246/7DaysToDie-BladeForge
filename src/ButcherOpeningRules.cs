using System;
using System.Runtime.CompilerServices;

namespace BladeForgeButcherResearch
{
    // Lives with the native biome-spawn object, not an ID or a save file.
    internal sealed class ButcherOpeningAnimal
    {
        bool spent, pending;
        internal bool Begin()
        {
            if(spent||pending)return false;
            pending=true;return true;
        }
        internal void Finish(bool confirmed,bool uncertain)
        {
            if(!pending)return;
            pending=false;
            if(confirmed||uncertain)spent=true;
        }
    }

    internal static class OriginalBiomeInstance
    {
        internal static TValue Remember<TKey,TValue>(ConditionalWeakTable<TKey,TValue> instances,
            TKey key, ConditionalWeakTable<TKey,TValue>.CreateValueCallback create)
            where TKey : class where TValue : class => instances.GetValue(key,create);
    }

    internal static class ButcherOpeningRules
    {
        internal const long CooldownMs=8000;
        internal static int Extra(int power,long now,long next,bool learned)
        {
            if(!learned||now<next||power<=0)return 0;
            return Math.Min(power/4,int.MaxValue-power);
        }
    }
}
