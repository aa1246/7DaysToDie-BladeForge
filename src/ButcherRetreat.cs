using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // One player timer, started only on a native same-call zombie damage witness.
    // Speed arbitration observes actual vanilla Heartbeat buff contributions.
    internal static class ButcherRetreat
    {
        const string Id="aa1246.mary.bladeforge.butcher.v06";
        internal const string Visible="buffMaryBladeButcherRetreatActive";
        static readonly Stopwatch clock=Stopwatch.StartNew();
        static readonly ConditionalWeakTable<EntityPlayerLocal,Window> windows=new();
        internal static bool Enabled {get;private set;}
        sealed class Window {internal long Next;internal World World;internal BuffValue Active;internal readonly Query Speed=new();}
        internal sealed class Witness
        {
            internal EntityPlayerLocal Player;
            internal World World;
            internal DamageSource Source;
            internal float Health,Max;
            internal int Calls;
            internal bool Ambiguous;
        }
        sealed class Query
        {
            internal EntityBuffs Buffs;
            internal float Positive;
            internal bool Invalid;
        }
        [ThreadStatic] static Witness activeHit;
        [ThreadStatic] static Query activeQuery;

        internal static bool TryInstall()
        {
            var tags=typeof(FastTags<TagGroup.Global>);
            var byRef=typeof(float).MakeByRefType();
            var query=typeof(EntityBuffs).GetMethod("ModifyValue",new[]{typeof(PassiveEffects),byRef,byRef,tags});
            var contribution=typeof(BuffClass).GetMethod("ModifyValue",new[]{typeof(EntityAlive),typeof(PassiveEffects),typeof(BuffValue),byRef,byRef,tags});
            if(!Pinned(query,"123152035e17db81abf843469ada4eb17135dd9062bf1e21872be8b057af7e7d")||
               !Pinned(contribution,"4dc87330cd9b28a6a9d452eef9e12ab675b80cc4136bf081822862f51c07b1c2"))return false;
            var h=new Harmony(Id);
            HarmonyMethod Hook(string n)=>new HarmonyMethod(typeof(ButcherRetreat),n);
            try {
                h.Patch(query,prefix:Hook(nameof(BeginSpeed)),finalizer:Hook(nameof(EndSpeed)));
                h.Patch(contribution,prefix:Hook(nameof(BeginContribution)),postfix:Hook(nameof(EndContribution)));
                return Enabled=true;
            }catch(Exception){h.UnpatchSelf();return false;}
        }

        static bool Pinned(MethodInfo method,string expected)
        {
            var il=method?.GetMethodBody()?.GetILAsByteArray();
            if(il==null)return false;
            using var hash=SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(il)).Replace("-","").ToLowerInvariant()==expected;
        }

        internal static Witness StartStrike(EntityZombie zombie,Entity victim,DamageSource source)
        {
            if(activeHit!=null){activeHit.Ambiguous=true;return null;}
            if(!Enabled||zombie==null||victim is not EntityPlayerLocal p||p.isEntityRemote||p.IsDead()||
               !zombie.EntityClass.bIsEnemyEntity||zombie.isEntityRemote||zombie.IsDead()||
               !ReferenceEquals(zombie.GetAttackTarget(),p)||
               source?.GetType()!=typeof(DamageSourceEntity)||source.GetSource()!=EnumDamageSource.External||
               source.BuffClass!=null||source.CreatorEntityId>=0||source.getEntityId()!=zombie.entityId||
               ConnectionManager.Instance?.IsServer!=true||p.Progression?.GetProgressionValue("perkMaryBladeButcher06")?.Level!=1||
               p.Stats?.Health==null)return null;
            var w=GameManager.Instance?.World;
            if(w==null||w.IsEditor()||!ReferenceEquals(w.GetPrimaryPlayer(),p)||
               !ReferenceEquals(w.GetEntity(zombie.entityId),zombie)||!ReferenceEquals(w.GetEntity(p.entityId),p))return null;
            return activeHit=new Witness{Player=p,World=w,Source=source,Health=p.Stats.Health.Value,Max=p.Stats.Health.ModifiedMax};
        }

        internal static void ObserveDamage(EntityAlive victim,DamageSource source)
        {
            var w=activeHit;
            if(w==null||!ReferenceEquals(w.Player,victim))return;
            if(++w.Calls!=1||!ReferenceEquals(w.Source,source))w.Ambiguous=true;
        }

        internal static void Clear(Witness witness)
        {
            if(witness!=null&&ReferenceEquals(activeHit,witness))activeHit=null;
        }

        internal static void EndStrike(Witness hit,int result)
        {
            if(hit==null||hit.Ambiguous||hit.Calls!=1||result<=0||hit.Player.IsDead()||!ReferenceEquals(hit.Player.RecordedDamage.Source,hit.Source)||
               !ReferenceEquals(GameManager.Instance?.World,hit.World)||!ReferenceEquals(hit.World.GetPrimaryPlayer(),hit.Player))return;
            StartWindow(hit.Player,hit.Health,hit.Max);
        }

        internal static void StartWindow(EntityPlayerLocal player,float health,float maxHealth)
        {
            if(!Enabled||player?.Stats?.Health==null||player.IsDead())return;
            var now=clock.ElapsedMilliseconds;
            if(windows.TryGetValue(player,out var current)&&current.World==player.world&&now<current.Next)return;
            if(!ButcherRetreatRules.Crossed(health,player.Stats.Health.Value,maxHealth,player.Stats.Health.ModifiedMax,now,0))return;
            if(player.Buffs==null||BuffManager.GetBuff(Visible)==null||
                player.Buffs.AddBuff(Visible,_netSync:false)!=EntityBuffs.BuffStatus.Added)return;
            var status=player.Buffs.GetBuff(Visible);
            if(status==null||status.Remove||status.Paused)return;
            var window=windows.GetValue(player,_=>new Window());
            window.World=player.world;
            window.Active=status;
            window.Next=now+ButcherRetreatRules.CooldownMs;
        }

        static void BeginSpeed(EntityBuffs __instance,PassiveEffects __0,out Query __state)
        {
            __state=null;
            if(__0!=PassiveEffects.RunSpeed)return;
            if(activeQuery!=null){if(ReferenceEquals(activeQuery.Buffs,__instance))activeQuery.Invalid=true;return;}
            if(__instance.parent is not EntityPlayerLocal p||p.isEntityRemote||p.IsDead()||
                !windows.TryGetValue(p,out var w)||w.World!=p.world||w.Active==null||
                !ButcherRetreatRules.StatusActive(w.Active.DurationInTicks,w.Active.Remove,w.Active.Paused))return;
            var q=w.Speed;
            q.Buffs=__instance;q.Positive=0;q.Invalid=false;
            activeQuery=__state=q;
        }

        static Exception EndSpeed(Query __state,ref float __2,Exception __exception)
        {
            if(__state==null)return __exception;
            if(ReferenceEquals(activeQuery,__state))activeQuery=null;
            if(__exception==null&&!__state.Invalid)__2+=ButcherRetreatRules.ExtraRunSpeed(__state.Positive);
            __state.Buffs=null;
            return __exception;
        }

        readonly struct Contribution
        {
            internal readonly Query Query;
            internal readonly float Before;
            internal Contribution(Query query,float before){Query=query;Before=before;}
        }
        static void BeginContribution(BuffClass __instance,EntityAlive __0,PassiveEffects __1,ref float __4,out Contribution __state)
        {
            __state=default;
            var q=activeQuery;
            if(q!=null&&__1==PassiveEffects.RunSpeed&&ReferenceEquals(__0,q.Buffs.parent)&&
               ButcherRetreatRules.PositivePulseBand(__instance.Name))
                __state=new Contribution(q,__4);
        }
        static void EndContribution(ref float __4,Contribution __state)
        {
            if(__state.Query==null)return;
            float delta=__4-__state.Before;
            if(float.IsNaN(delta)||float.IsInfinity(delta)){__state.Query.Invalid=true;return;}
            if(delta>0)__state.Query.Positive+=delta;
        }
    }
}
