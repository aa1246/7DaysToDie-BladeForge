using System;

namespace BladeForgeButcherResearch
{
    internal static class ButcherRetreatRules
    {
        internal const int DurationMs=3000, CooldownMs=25000;
        internal static bool Crossed(float before,float after,float maxBefore,float maxAfter,long now,long next)
        {
            if(now<next||float.IsNaN(maxBefore)||float.IsInfinity(maxBefore)||
               float.IsNaN(before)||float.IsInfinity(before)||float.IsNaN(after)||float.IsInfinity(after)||
               maxBefore!=maxAfter||maxBefore<=0||before<=after||after<=0)return false;
            float threshold=maxBefore*0.40f;
            return before>=threshold&&after<threshold;
        }
        internal static float ExtraRunSpeed(float actualPositiveHeartRateBonus)=>
            float.IsNaN(actualPositiveHeartRateBonus)||float.IsInfinity(actualPositiveHeartRateBonus)?0f:
                Math.Max(0f,0.12f-Math.Max(0f,actualPositiveHeartRateBonus));
    }
}
