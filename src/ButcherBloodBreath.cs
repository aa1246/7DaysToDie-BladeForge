using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // Watch one original direct melee damage call. No duplicate hit, timer,
    // victim ledger, save file or network registration.
    internal static class ButcherBloodBreath
    {
        const string Id="aa1246.mary.bladeforge.butcher.v05";
        const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly;
        static readonly Type[] DamageArgs={typeof(DamageSource),typeof(int),typeof(bool),typeof(float)};
        static readonly Stopwatch time=Stopwatch.StartNew();
        static readonly ConditionalWeakTable<EntityPlayerLocal,Cooldown> cooldowns=new();
        static MethodInfo damageCall;
        static bool patchedCall;
        static int ownerThread;
        [ThreadStatic] static EntityPlayerLocal actor;
        [ThreadStatic] static EntityZombie zombieActor;
        [ThreadStatic] static ItemActionData meleeData;
        readonly record struct Scope(EntityPlayerLocal Player,EntityZombie Zombie,ItemActionData Data);
        [ThreadStatic] static Frame active;
        sealed class Cooldown {internal long Next;}
        sealed class Frame
        {
            internal EntityZombie Target;
            internal DamageSource Source;
            internal int Health,Calls;
            internal bool Noisy;
        }

        internal static bool TryInstall()
        {
            var dynamic=typeof(ItemActionDynamic).GetMethod("hitTarget",Flags,null,
                new[]{typeof(ItemActionData),typeof(WorldRayHitInfo),typeof(bool)},null);
            var melee=typeof(ItemActionMelee).GetMethod("hitTheTarget",Flags,null,
                new[]{typeof(ItemActionMelee.InventoryDataMelee),typeof(WorldRayHitInfo),typeof(float)},null);
            var hit=typeof(ItemActionAttack).GetMethods(Flags).SingleOrDefault(m=>m.Name=="Hit"&&m.GetParameters().Length==26);
            var observed=typeof(EntityAlive).GetMethod("DamageEntity",Flags,null,DamageArgs,null);
            damageCall=typeof(Entity).GetMethod("DamageEntity",Flags,null,DamageArgs,null);
            if(!Matches(dynamic,"038a00b8d2807f07c5b21cf4f54d5e27b4e408850f656e0afdcd81517226f7f5")||
               !Matches(melee,"cdba4329ea6d234fc1ff0d2e8133f6aa2c339996162fa13a3f3855be41e5fb82")||
               !Matches(hit,"aa2fbf6ca8a7a238d19418aab5f8f887aefc42aa957a995fe7de3f44a2659d05")||
               !Matches(observed,"4079cd7c4d12a34dc0467f200bb528c59fcbf8868ec1ff46d2c8cf9e20445599")||damageCall==null)return false;
            ownerThread=Environment.CurrentManagedThreadId;
            var h=new Harmony(Id);
            HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(ButcherBloodBreath),name);
            try {
                h.Patch(dynamic,prefix:Hook(nameof(BeginDynamic)),finalizer:Hook(nameof(EndMelee)));
                h.Patch(melee,prefix:Hook(nameof(BeginLegacy)),finalizer:Hook(nameof(EndMelee)));
                h.Patch(observed,prefix:Hook(nameof(NativeDamage)));
                h.Patch(hit,transpiler:Hook(nameof(FenceCall)));
                if(patchedCall)return true;
                h.UnpatchSelf();
            }catch(Exception){h.UnpatchSelf();}
            return false;
        }

        static bool Matches(MethodBase m,string expected)
        {
            var bytes=m?.GetMethodBody()?.GetILAsByteArray();
            if(bytes==null)return false;
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()==expected;
        }

        internal static bool IsLocal(EntityPlayerLocal player)
        {
            if(Environment.CurrentManagedThreadId!=ownerThread||player==null||GameManager.IsDedicatedServer||
                ConnectionManager.Instance?.IsServer!=true||player.isEntityRemote||player.IsDead())return false;
            var w=GameManager.Instance?.World;
            return w!=null&&!w.IsEditor()&&ReferenceEquals(w.GetPrimaryPlayer(),player)&&
                ReferenceEquals(w.GetEntity(player.entityId),player);
        }

        static void BeginDynamic(ItemActionDynamic __instance,ItemActionData __0,out Scope __state)=>
            BeginMelee(__instance is ItemActionDynamicMelee?__0:null,out __state);
        static void BeginLegacy(ItemActionMelee.InventoryDataMelee __0,out Scope __state)=>BeginMelee(__0,out __state);

        static void BeginMelee(ItemActionData data,out Scope old)
        {
            old=new Scope(actor,zombieActor,meleeData);actor=null;zombieActor=null;meleeData=null;
            if(active!=null)active.Noisy=true;
            try {
                if(old.Player!=null||old.Zombie!=null)return;
                var holder=data?.invData?.holdingEntity;
                if(holder is EntityPlayerLocal player&&IsLocal(player)&&
                    (ButcherContinueBleed.Learned(player)||ButcherOpening.Enabled||player.Progression?.GetProgressionValue("perkMaryBladeButcher05")?.Level==1||
                    ButcherCombo.Enabled&&player.Progression?.GetProgressionValue("perkMaryBladeButcher07")?.Level==1))
                {actor=player;meleeData=data;}
                else if(ButcherRetreat.Enabled&&Environment.CurrentManagedThreadId==ownerThread&&
                    holder is EntityZombie z&&!z.isEntityRemote)zombieActor=z;
            }catch(Exception){}
        }
        static Exception EndMelee(Scope __state,Exception __exception)
        {actor=__state.Player;zombieActor=__state.Zombie;meleeData=__state.Data;return __exception;}

        static void NativeDamage(EntityAlive __instance,DamageSource __0)
        {
            ButcherRetreat.ObserveDamage(__instance,__0);
            ButcherOpening.Observe(__instance,__0);
            var f=active;
            if(f==null||!ReferenceEquals(f.Target,__instance))return;
            f.Calls++;
            if(!ReferenceEquals(f.Source,__0)||f.Calls!=1)f.Noisy=true;
        }

        static IEnumerable<CodeInstruction> FenceCall(IEnumerable<CodeInstruction> instructions)
        {
            var code=instructions.ToList();
            var matches=code.Select((c,i)=>(c,i)).Where(x=>x.c.opcode==OpCodes.Callvirt&&Equals(x.c.operand,damageCall)).ToArray();
            patchedCall=false;
            if(matches.Length!=1||matches[0].c.blocks.Count!=0)return code;
            var entry=matches[0];
            // Reuse the instruction to keep the original branch labels attached.
            entry.c.opcode=OpCodes.Ldarg;
            entry.c.operand=(short)22;
            code.Insert(entry.i+1,new CodeInstruction(OpCodes.Ldarg,(short)23));
            code.Insert(entry.i+2,new CodeInstruction(OpCodes.Ldarg,(short)4));
            code.Insert(entry.i+3,new CodeInstruction(OpCodes.Call,typeof(ButcherBloodBreath).GetMethod(nameof(Strike),Flags)));
            patchedCall=true;
            return code;
        }

        static int Strike(Entity victim,DamageSource source,int strength,bool critical,float impulse,bool graze,bool forced,float baseline)
        {
            var player=actor;
            Frame f=null;
            if(active!=null){if(ReferenceEquals(victim,active.Target))active.Noisy=true;}
            else try {
                if(!graze&&!forced&&strength>0&&player!=null&&IsLocal(player)&&
                    victim is EntityZombie zombie&&!zombie.isEntityRemote&&zombie.EntityClass.bIsEnemyEntity&&
                    zombie.Health>0&&!zombie.IsDead()&&ReferenceEquals(GameManager.Instance.World.GetEntity(zombie.entityId),zombie)&&
                    source?.GetType()==typeof(DamageSourceEntity)&&source.GetSource()==EnumDamageSource.External&&
                    source.BuffClass==null&&source.CreatorEntityId<0&&source.getEntityId()==player.entityId)
                    active=f=new Frame{Health=zombie.Health,Target=zombie,Source=source};
            }catch(Exception){}
            ButcherRetreat.Witness retreat=null;
            if(!graze&&!forced&&strength>0&&ButcherRetreat.Enabled)
                try {retreat=ButcherRetreat.StartStrike(zombieActor,victim,source);}catch(Exception){}
            ButcherCombo.Ticket combo=null;
            if(!graze&&!forced&&strength>0&&ButcherCombo.Enabled&&player!=null)try {
                combo=ButcherCombo.StartHit(player,meleeData,f?.Target,source,strength,baseline);
            }catch(Exception){}
            ButcherContinueBleed.Cut bleed=null;
            if(!graze&&!forced&&strength>0&&ButcherContinueBleed.Enabled&&player!=null)
                try {bleed=ButcherContinueBleed.BeforeHit(player,f?.Target,meleeData,source);}catch(Exception){}
            ButcherOpening.Ticket opening=null;
            if(!graze&&!forced&&strength>0&&ButcherOpening.Enabled)try {
                opening=ButcherOpening.Start(player??ButcherOpening.Ranged,victim,source,strength);
            }catch(Exception){}
            int result=0;
            bool returned=false;
            try {
                result=victim.DamageEntity(source,strength+(combo?.Extra??0)+(opening?.Extra??0),critical,impulse);
                returned=true;
            }
            finally {
                if(f!=null)active=null;
                ButcherRetreat.Clear(retreat);
                if(opening!=null)try {ButcherOpening.Finish(opening,returned,result);}catch(Exception){}
                if(combo!=null&&!returned)ButcherCombo.EndHit(combo,false);
            }
            if(bleed!=null)try {
                ButcherContinueBleed.AfterHit(bleed,f.Calls==1&&!f.Noisy&&result>0&&f.Target.Health<f.Health&&IsLocal(player));
            }catch(Exception){}
            if(combo!=null)try {
                ButcherCombo.EndHit(combo,f.Calls==1&&!f.Noisy&&result>0&&f.Target.Health<f.Health&&IsLocal(player));
            }catch(Exception){ButcherCombo.EndHit(combo,false);}
            if(retreat!=null)try {ButcherRetreat.EndStrike(retreat,result);}catch(Exception){}
            if(f!=null&&!f.Noisy&&result>0)try {
                if(!IsLocal(player)||f.Target.Health>0||!f.Target.IsDead()||
                    player.Progression?.GetProgressionValue("perkMaryBladeButcher05")?.Level!=1)return result;
                var cd=cooldowns.GetValue(player,_=>new Cooldown());
                long now=time.ElapsedMilliseconds;
                if(ButcherBreathRules.TryRestore(f.Health,f.Target.Health,f.Target.IsDead(),f.Calls,!f.Noisy,
                    now,cd.Next,player.Stamina,player.GetMaxStamina(),out float restored))
                {
                    player.Stamina=restored;
                    cd.Next=now+ButcherBreathRules.CooldownMs;
                }
            }catch(Exception){}
            return result;
        }
    }
}
