using System;

namespace BladeForgeButcherResearch
{
    // Original ItemActionAttack.ReadFrom maps the ToolCategory value to
    // resource yield and param1 to the damage multiplier. A stock blade
    // can have zero base Butcher yield yet still be a real butchering tool.
    internal static class ButcherStockCorpseRules
    {
        internal static bool CorpsesTool(float damageMultiplier)
            =>float.IsFinite(damageMultiplier)&&damageMultiplier>1f;

        internal static bool ResourceYield(float categoryYield)
            =>float.IsFinite(categoryYield)&&categoryYield>0f;

        internal static bool StockBlockFinished(int nativeResult,int limit,int beforeType,int afterType,bool air)
            =>limit>0&&nativeResult>=limit&&beforeType>0&&beforeType!=afterType&&
               (air?afterType==0:afterType>0);

        internal static bool SameAction(int oldHealth,int newHealth,int max,int before,int after)
            =>max>0&&oldHealth<=0&&newHealth<oldHealth&&oldHealth!=int.MinValue&&newHealth!=int.MinValue&&
               -oldHealth==before&&Math.Min(max,-newHealth)==after&&before<after;

        // Native dead-body hit info reports an unclamped total but a clamped
        // increment. A completion crosses the native limit on this action,
        // not at unload and not simply for any body whose value is depleted.
        internal static bool Capture(int deathHealth,float nativeTotal,int nativeDelta,
            int max,float hitLimit,bool nativeKilled,out int before,out int after)
        {
            before=after=0;
            if(deathHealth>=0||deathHealth==int.MinValue||max<=0||hitLimit!=max||
                !float.IsFinite(nativeTotal)||nativeTotal!=(float)(-deathHealth)||nativeDelta<=0)
                return false;

            int capped=Math.Min(max,-deathHealth);
            if(nativeDelta>capped||nativeKilled!=(capped==max))return false;
            before=capped-nativeDelta;
            after=capped;
            return true;
        }
    }
}
