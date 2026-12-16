using System;
using System.Runtime.CompilerServices;

namespace BladeForgeButcherResearch
{
    // Shared game-bridge session for one verified authoritative world. No polling
    // after death, no network ID as identity. Host must feed every native AddBuff
    // decision and every proven primary hit before it enables the rewrite.
    internal sealed class Vol2EpisodeBridge
    {
        sealed class Lane
        {
            internal object Buff;
            internal Guid Actor;
            internal readonly Guid Target=Guid.NewGuid();
            internal long Episode;
            internal long HitSerial;
            internal bool Unique;
        }
        sealed class Sequence { internal long Value; }
        readonly ConditionalWeakTable<object,Lane> targets=new();
        readonly ConditionalWeakTable<object,Sequence> statStores=new();
        readonly Guid world;
        readonly BleedFollowUp policy;
        readonly BleedStoreAdapter damage;
        readonly object gate=new();
        long episodeSerial;
        internal Vol2EpisodeBridge(Guid worldId,int capacity)
        {
            world=worldId;policy=new BleedFollowUp(worldId,capacity);
            damage=new BleedStoreAdapter(policy);
        }
        void Clear(Lane lane)
        {
            if(lane.Episode>0&&lane.Actor!=Guid.Empty)
                policy.EndBleed(new CutKey(world,lane.Actor,lane.Target,lane.Episode),true);
            lane.Episode=0;lane.Buff=null;lane.Actor=Guid.Empty;lane.Unique=false;
        }
        internal void ObserveNativeApply(object target,object before,object after,Guid authenticatedCaster,bool trusted)
        {
            if(!trusted||target==null)return;
            lock(gate) {
                var lane=targets.GetValue(target,_=>new Lane());
                if(after==null) {Clear(lane);return;}
                if(before==null) {
                    if(ReferenceEquals(lane.Buff,after)){
                        // An existing object cannot become a new exclusive episode by replay.
                        if(lane.Actor!=authenticatedCaster)lane.Unique=false;
                        return;
                    }
                    Clear(lane);
                    lane.Buff=after;
                    lane.Actor=authenticatedCaster;
                    lane.Episode=++episodeSerial;
                    lane.Unique=authenticatedCaster!=Guid.Empty;
                    return;
                }
                if(!ReferenceEquals(before,after)||!ReferenceEquals(lane.Buff,after)||lane.Actor!=authenticatedCaster) {
                    Clear(lane);lane.Buff=after;
                }
            }
        }
        internal bool ObserveConfirmedHit(object target,object currentBuff,Guid caster,long time,long swing,
            bool trusted,bool learned,bool playerKnifePrimaryPositive)
        {
            if(!trusted||target==null||currentBuff==null||caster==Guid.Empty||!playerKnifePrimaryPositive||!learned)return false;
            lock(gate) {
                if(!targets.TryGetValue(target,out var lane)||!lane.Unique||!ReferenceEquals(lane.Buff,currentBuff)||
                   caster!=lane.Actor||swing<=lane.HitSerial)return false;
                lane.HitSerial=swing;
                return policy.ObserveHit(new CutKey(world,caster,lane.Target,lane.Episode),time,swing,true,true,true,true);
            }
        }
        internal int ObserveStore(object stats,object target,object exactNativeBleedValue,Guid observedCaster,bool trusted,
            long time,int vanilla,float before,float after,float magnitude)
        {
            if(!trusted||stats==null||target==null)return vanilla;
            lock(gate) {
                CutKey? key=null;
                if(exactNativeBleedValue!=null&&targets.TryGetValue(target,out var lane)&&lane.Unique&&lane.Actor==observedCaster&&
                    ReferenceEquals(lane.Buff,exactNativeBleedValue))
                    key=new CutKey(world,lane.Actor,lane.Target,lane.Episode);
                var seq=statStores.GetValue(stats,_=>new Sequence());
                return damage.ArgumentAtNativeStore(stats,++seq.Value,key,time,vanilla,before,after,magnitude,true);
            }
        }
    }
}
