using System;
using System.Collections.Generic;

namespace BladeForgeButcherResearch
{
    internal enum RewardMaterial { RawMeat=1, RottenMeat=2, AnimalFat=3, Leather=4 }
    internal readonly record struct RewardSlot(RewardMaterial Material,int Count,bool Plain,bool AcceptsFill);
    internal enum DeliveryResult { Rejected, Deferred, AlreadyReserved, Uncertain, Applied }

    internal static class BundlePlacement
    {
        internal readonly record struct Split(RewardSlot[] Slots,HarvestReward Overflow);

        internal static RewardSlot[] Plan(RewardSlot[] actual,HarvestReward rewards,Func<RewardMaterial,int> cap)
        {
            var split=PlanOverflow(actual,rewards,cap);
            return split.HasValue&&split.Value.Overflow.Empty?split.Value.Slots:null;
        }

        // A certified plain stack may merge; quality/modifiers/metadata-bearing and
        // locked slots are preserved verbatim. Remainders form ONE container.
        internal static Split? PlanOverflow(RewardSlot[] actual,HarvestReward rewards,Func<RewardMaterial,int> cap)
        {
            if(actual==null||cap==null||actual.Length==0||actual.Length>512||
                rewards.Meat is <0 or >3||rewards.Rot is <0 or >10||
                rewards.Fat is <0 or >10||rewards.Leather is <0 or >10||rewards.Empty||
                (rewards.Rot==0||rewards.Fat==0||rewards.Leather==0)&&
                 (rewards.Rot!=0||rewards.Fat!=0||rewards.Leather!=0))return null;
            var copy=(RewardSlot[])actual.Clone();
            var items=new[]{rewards.Meat,rewards.Rot,rewards.Fat,rewards.Leather};
            for(int k=0;k<items.Length;k++){
                int left=items[k];if(left==0)continue;
                var key=(RewardMaterial)(k+1);int ceiling=cap(key);
                if(ceiling<1||ceiling>65535)return null;
                for(int i=0;i<copy.Length&&left>0;i++){
                    var s=copy[i];
                    if(!s.AcceptsFill||!s.Plain||s.Material!=key||s.Count<=0||s.Count>=ceiling)continue;
                    int add=Math.Min(left,ceiling-s.Count);
                    copy[i]=s with{Count=s.Count+add};
                    left-=add;
                }
                for(int i=0;i<copy.Length&&left>0;i++){
                    var s=copy[i];
                    if(!s.AcceptsFill||!s.Plain||s.Count!=0||s.Material!=0)continue;
                    int add=Math.Min(left,ceiling);
                    copy[i]=new RewardSlot(key,add,true,true);
                    left-=add;
                }
                items[k]=left;
            }
            return new Split(copy,new HarvestReward(items[0],items[1],items[2],items[3]));
        }
    }

}
