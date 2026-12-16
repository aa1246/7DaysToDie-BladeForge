namespace BladeForgeButcherResearch
{
    internal readonly record struct HarvestReward(int Meat,int Rot,int Fat,int Leather)
    {
        internal bool Empty=>Meat==0&&Rot==0&&Fat==0&&Leather==0;
    }
}

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}
