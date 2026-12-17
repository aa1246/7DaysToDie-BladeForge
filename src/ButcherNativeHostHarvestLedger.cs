using System;
using System.Runtime.CompilerServices;

namespace BladeForgeButcherResearch
{
    // Local host only. No ledger file, inventory wait list or periodic sweep.
    // Only the living native corpse object owns the small transient Vol.3
    // aggregate needed to compute the bonus across several vanilla tool hits.
    internal sealed class NativeHostHarvestLedger
    {
        internal readonly record struct Eligibility(bool WildAnimal,bool EligibleCorpse);
        sealed class Lane
        {
            internal readonly NativeHarvestActionFence Fence=new();
            internal int StockMeat;
            internal bool Exact=true;
        }

        readonly World world;
        readonly EntityPlayerLocal owner;
        readonly int mainThread=Environment.CurrentManagedThreadId;
        readonly Func<EntityAlive,Eligibility> resolve;
        readonly Func<int> roll;
        readonly ConditionalWeakTable<EntityAlive,Lane> lanes=new();

        internal NativeHostHarvestLedger(World originalWorld,EntityPlayerLocal originalOwner,
            Func<EntityAlive,Eligibility> resolveAuthoritativeCorpse,Func<int> rollMaterial)
        {
            world=originalWorld??throw new ArgumentNullException(nameof(originalWorld));
            owner=originalOwner??throw new ArgumentNullException(nameof(originalOwner));
            resolve=resolveAuthoritativeCorpse??throw new ArgumentNullException(nameof(resolveAuthoritativeCorpse));
            roll=rollMaterial??throw new ArgumentNullException(nameof(rollMaterial));
        }

        internal void Observe(NativeLocalHarvestObservation.Evidence observed)
        {
            if(Environment.CurrentManagedThreadId!=mainThread||
                GameManager.IsDedicatedServer||ConnectionManager.Instance?.IsServer!=true||
                ReferenceEquals(observed.Corpse,null)||!ReferenceEquals(GameManager.Instance?.World,world)||
                !ReferenceEquals(observed.World,world)||!ReferenceEquals(observed.Owner,owner)||
                !ReferenceEquals(world.GetPrimaryPlayer(),owner)||
                !ButcherStockDeferredHarvest.CanUseCorpse(world.GetEntity(observed.Corpse.entityId),observed.Corpse,
                    observed.Deferred,observed.Last)||
                observed.ActualRawMeat<0)return;
            var eligible=resolve(observed.Corpse);
            if(!eligible.EligibleCorpse)return;
            bool natural=eligible.WildAnimal||observed.Deferred&&observed.Last&&observed.NaturalAtHit;
            // The callback consumes the stock melee/harvest witness before reporting.
            // For IV, one completed stock action is enough, without retaining a body row.
            Lane lane=null;
            if(ButcherHarvestInterest.TrackMeat(natural,observed.TrackRaw))
            {
                lane=lanes.GetValue(observed.Corpse,_=>new Lane());
                if(!lane.Fence.Observe(observed.Previous,observed.Current,observed.Limit,observed.Last))return;
                if(!observed.ExactRaw)lane.Exact=false;
                if(observed.ActualRawMeat>int.MaxValue-lane.StockMeat)lane.Exact=false;
                else lane.StockMeat+=observed.ActualRawMeat;
            }
            if(!observed.Last)return;
            lanes.Remove(observed.Corpse); // the original body has finished, no tombstone needed

            bool book3=owner.Progression?.GetProgressionValue(ButcherHarvestInterest.Book3)?.Level==1;
            bool book4=owner.Progression?.GetProgressionValue(ButcherHarvestInterest.Book4)?.Level==1;
            int meat=lane==null?0:CleanCut.AdditionalRawMeat(lane.StockMeat,book3,true,true,true,natural,
                lane.Exact&&lane.Fence.Exact);
            int rot=0,fat=0,leather=0;
            if(book4){
                int a=roll(),b=roll(),c=roll();
                if(a is >=1 and <=10&&b is >=1 and <=10&&c is >=1 and <=10)
                    (rot,fat,leather)=(a,b,c);
            }
            var extra=new HarvestReward(meat,rot,fat,leather);
            if(!extra.Empty)NativeCorpseBackpack.TrySettleHostOverflow(new CorpseOverflowEvent(),world,owner,extra);
        }
    }
}
