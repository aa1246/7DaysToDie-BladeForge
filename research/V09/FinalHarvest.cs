using System;
using System.Collections.Generic;

namespace BladeForgeButcherResearch
{
    internal readonly record struct StockHarvest(long World,int Corpse,long Instance,long FinalPayout,
        bool Confirmed,bool Original,bool Terminal,bool IntactWild,bool Learned,bool RawMeat,long StockCount);
    // Research-only mutation proposal: it adjusts the existing aggregate reward once,
    // returns the native amount unchanged otherwise; it never creates any new grant.
    internal sealed class FinalHarvest
    {
        readonly object gate=new();
        readonly int limit;
        readonly HashSet<(int,long)> done=new();
        long world;
        internal FinalHarvest(int maxRemembered)
        {
            if(maxRemembered<1)throw new ArgumentOutOfRangeException(nameof(maxRemembered));
            limit=maxRemembered;
        }
        internal bool Start(long epoch,bool trusted)
        {
            lock(gate){
                if(!trusted||epoch<1||epoch<=world)return false;
                world=epoch;done.Clear();return true;
            }
        }
        internal long OriginalOrAdjusted(StockHarvest p)
        {
            lock(gate){
                if(world<=0||p.World!=world||p.Corpse<=0||p.Instance<=0||p.FinalPayout<=0||
                    !p.Confirmed||!p.Original||!p.Terminal||!p.IntactWild||!p.RawMeat||p.StockCount<=0||
                    p.StockCount>long.MaxValue-3||done.Count>=limit||
                    !done.Add((p.Corpse,p.Instance)))return p.StockCount;
                return p.StockCount+CleanCut.AdditionalRawMeat(p.StockCount,p.Learned,true,true,true,true,true);
            }
        }
    }
}
