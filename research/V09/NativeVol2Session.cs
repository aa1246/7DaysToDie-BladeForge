using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // Candidate world adapter. The tested hit transaction owns the call to
    // ObservePrimaryHit; AddBuff prefix/postfix must span exactly one original call.
    // No IModApi registration and no effect on installed versions.
    internal sealed class NativeVol2Session
    {
        const string Bleed="buffInjuryBleeding", Learned="perkMaryBladeButcher02";
        static readonly FieldInfo StatOwner=AccessTools.Field(typeof(EntityStats),"m_entity");
        readonly World world;
        readonly EntityPlayerLocal player;
        readonly Guid actor=Guid.NewGuid();
        readonly Vol2EpisodeBridge decision=new Vol2EpisodeBridge(Guid.NewGuid(),8192);
        readonly ConditionalWeakTable<EntityBuffs,Target> known=new();
        readonly Stopwatch timer=Stopwatch.StartNew();
        sealed class Target { internal readonly EntityAlive Mob;internal Target(EntityAlive mob)=>Mob=mob; }

        internal NativeVol2Session(World world,EntityPlayerLocal player)
        { this.world=world;this.player=player; }

        bool Host() => !GameManager.IsDedicatedServer&&player!=null&&world!=null&&
            SingletonMonoBehaviour<ConnectionManager>.Instance?.IsServer==true&&
            !player.isEntityRemote&&ReferenceEquals(GameManager.Instance?.World,world)&&
            ReferenceEquals(world.GetPrimaryPlayer(),player)&&ReferenceEquals(world.GetEntity(player.entityId),player);
        bool NativeZombie(EntityAlive target) => target is EntityZombie&&!target.isEntityRemote&&
            ReferenceEquals(world.GetEntity(target.entityId),target);
        bool KnowsVolume()=>player.Progression?.GetProgressionValue(Learned)?.Level==1;

        internal void TrackCandidate(EntityAlive target)
        {
            if(!Host()||!NativeZombie(target)||target.Buffs==null)return;
            known.GetValue(target.Buffs,_=>new Target(target));
        }
        internal BuffValue BeforeNativeAdd(EntityBuffs buffs,string name)
        {
            return name==Bleed&&buffs!=null&&Host()&&known.TryGetValue(buffs,out var lane)&&NativeZombie(lane.Mob)?
                buffs.GetBuff(Bleed):null;
        }
        internal void AfterNativeAdd(EntityBuffs buffs,string name,int instigator,BuffValue before)
        {
            if(name!=Bleed||buffs==null||!Host()||!known.TryGetValue(buffs,out var lane)||!NativeZombie(lane.Mob))return;
            var source=instigator==player.entityId?actor:Guid.Empty;
            var current=buffs.GetBuff(Bleed);
            // The native request ID alone is not passed through. Require the
            // installed instance to agree. Mismatched/unknown sources poison it.
            if(current==null||current.InstigatorId!=instigator)source=Guid.Empty;
            decision.ObserveNativeApply(lane.Mob,before,current,source,true);
        }
        internal void ObservePrimaryHit(EntityPlayerLocal attacker,EntityAlive target,BuffValue beforeHit,
            int beforeHealth,long actualSwingSequence,bool verifiedKnifePrimary)
        {
            if(!Host()||!ReferenceEquals(attacker,player)||!NativeZombie(target)||!verifiedKnifePrimary||
                beforeHealth<=target.Health||target.Health<=0||beforeHit==null||!KnowsVolume())return;
            var current=target.Buffs?.GetBuff(Bleed);
            if(!ReferenceEquals(beforeHit,current)||current.InstigatorId!=player.entityId)return;
            decision.ObserveConfirmedHit(target,current,actor,timer.ElapsedMilliseconds,actualSwingSequence,true,true,true);
        }
        internal int ObserveStore(EntityStats stats,BuffValue exactSource,float magnitude,int stock,float before,float after)
        {
            if(!Host()||stats==null||StatOwner?.GetValue(stats) is not EntityAlive target||!NativeZombie(target)||
                target.Health<=0)return stock;
            var current=target.Buffs?.GetBuff(Bleed);
            var ours=KnowsVolume()&&current!=null&&current.InstigatorId==player.entityId&&ReferenceEquals(current,exactSource);
            return decision.ObserveStore(stats,target,ours?exactSource:null,ours?actor:Guid.Empty,true,
                timer.ElapsedMilliseconds,stock,before,after,magnitude);
        }
    }
}
