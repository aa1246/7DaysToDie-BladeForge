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
        internal static bool StatusActive(uint elapsedTicks,bool removed,bool paused)
            =>!removed&&!paused&&elapsedTicks<DurationMs/50;
        internal static bool PositivePulseBand(string name)
        {
            const string prefix="hbBandP";
            if(name==null||!name.StartsWith(prefix,StringComparison.Ordinal))return false;
            var suffix=name.AsSpan(prefix.Length);
            return suffix.Length is 1 or 2&&suffix[0]>='1'&&suffix[0]<='9'&&
                (suffix.Length==1||suffix[1]>='0'&&suffix[1]<='9'&&
                    (suffix[0]=='1'||suffix[0]=='2'&&suffix[1]=='0'));
        }
        internal static float ExtraRunSpeed(float actualPositiveHeartRateBonus)=>
            float.IsNaN(actualPositiveHeartRateBonus)||float.IsInfinity(actualPositiveHeartRateBonus)?0f:
                Math.Max(0f,0.12f-Math.Max(0f,actualPositiveHeartRateBonus));
    }
}
