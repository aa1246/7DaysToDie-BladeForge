namespace BladeForgeButcherResearch
{
    // Pure proposal for one final native raw-meat award, not for each swing/drop.
    internal static class CleanCut
    {
        internal static int AdditionalRawMeat(long stockMeat, bool learned, bool authoritative,
            bool completed, bool intact, bool wild, bool exactExistingPayout)
        {
            if(stockMeat<=0 || !learned || !authoritative || !completed || !intact || !wild || !exactExistingPayout)
                return 0;
            if(stockMeat>=8)return 3;
            if(stockMeat>=5)return 2;
            return 1;
        }
    }
}
