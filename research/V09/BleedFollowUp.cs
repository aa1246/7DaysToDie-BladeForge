using System;
using System.Collections.Generic;
namespace BladeForgeButcherResearch
{
    internal readonly record struct CutKey(Guid World,Guid Actor,Guid Zombie,long BleedInstance);
    // Isolated Volume 2 policy. The engine adapter must prove the same player's
    // authority and exact bleeding instance, not just a matching debuff name.
    internal sealed class BleedFollowUp
    {
        const long Window=2500, Cooldown=4000;
        readonly Guid world;
        readonly int limit;
        readonly object gate=new();
        readonly Dictionary<CutKey,State> rows=new();
        readonly Dictionary<(Guid,Guid),long> nextBonus=new();
        sealed class State { internal long Hit=-1, LastHitId, TickId, LastTime=-1; internal bool Armed; }
        internal BleedFollowUp(Guid knownWorld,int capacity)
        {
            if(knownWorld==Guid.Empty||capacity<1)throw new ArgumentOutOfRangeException();
            world=knownWorld;limit=capacity;
        }
        bool Valid(CutKey k,long t,long id)=>k.World==world&&k.Actor!=Guid.Empty&&k.Zombie!=Guid.Empty&&k.BleedInstance>0&&t>=0&&t<=long.MaxValue-Cooldown&&id>0;

        internal bool ObserveHit(CutKey k,long t,long id,bool host,bool learned,bool primaryKnife,bool existingBleed)
        {
            lock(gate){
                if(!Valid(k,t,id)||!host||!learned||!primaryKnife||!existingBleed)return false;
                if(!rows.TryGetValue(k,out var s)){
                    if(rows.Count>=limit)return false;
                    rows.Add(k,s=new State());
                }
                if(id<=s.LastHitId||t<s.LastTime)return false;
                s.LastHitId=id;s.LastTime=t;
                if(s.Hit>=0&&t-s.Hit<=Window)s.Armed=true;
                s.Hit=t;
                return true;
            }
        }
        internal int BonusOnNativeTick(CutKey k,long t,long id,int positiveBase,bool host,bool ownsExactBleed,bool attributableWhole=true)
        {
            lock(gate){
                if(!Valid(k,t,id)||positiveBase<=0||!host||!ownsExactBleed||
                   !rows.TryGetValue(k,out var s)||id<=s.TickId||t<s.LastTime)return 0;
                s.TickId=id;s.LastTime=t;
                if(!s.Armed)return 0;
                s.Armed=false;s.Hit=-1; // next legitimate tick only; never carry a denied bonus forward
                // A real tick spent the proc even if the original whole damage is mixed.
                if(!attributableWhole)return 0;
                var owner=(k.Actor,k.Zombie);
                if(nextBonus.TryGetValue(owner,out long cooldown)&&t<cooldown)return 0;
                if(!nextBonus.ContainsKey(owner)&&nextBonus.Count>=limit)return 0;
                var amount=Math.Min(6,positiveBase/2);
                if(amount>0)nextBonus[owner]=t+Cooldown;
                return amount;
            }
        }
        internal bool EndBleed(CutKey k,bool trusted)
        {
            lock(gate) {
                if(!trusted||k.World!=world||!rows.TryGetValue(k,out var s))return false;
                // Tombstone until world drain; old callbacks must not reopen the same instance.
                s.Armed=false;s.Hit=-1;s.LastTime=long.MaxValue;return true;
            }
        }
    }
}
