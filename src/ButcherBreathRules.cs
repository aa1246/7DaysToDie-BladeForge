using System;

namespace BladeForgeButcherResearch
{
    internal static class ButcherBreathRules
    {
        internal const int CooldownMs=6000;
        internal static bool TryRestore(int hpBefore,int hpAfter,bool dead,int nativeCalls,bool sameSource,
            long now,long next,float stamina,float max,out float restored)
        {
            restored=stamina;
            if(hpBefore<=0||hpAfter>0||!dead||nativeCalls!=1||!sameSource||now<next)return false;
            return TryGain(stamina,max,out restored);
        }

        internal static bool TryGain(float stamina,float max,out float restored)
        {
            restored=stamina;
            if(float.IsNaN(stamina)||float.IsInfinity(stamina)||float.IsNaN(max)||float.IsInfinity(max)||
                stamina<0||max<=stamina)return false;
            restored=Math.Min(max,stamina+12f);
            return restored>stamina;
        }
    }
}
