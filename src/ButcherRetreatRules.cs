using System;

namespace BladeForgeButcherResearch
{
    internal static class ButcherRetreatRules
    {
        internal static bool Triggers(float before,float after,float max)=>
            !float.IsNaN(before)&&!float.IsInfinity(before)&&
            !float.IsNaN(after)&&!float.IsInfinity(after)&&
            !float.IsNaN(max)&&!float.IsInfinity(max)&&max>0&&after>0&&before>after&&after<=max*.40f;
    }
}
