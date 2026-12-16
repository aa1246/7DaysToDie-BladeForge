using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // Optional local-host adapter. Nothing auto-registers this class. The caller
    // must supply the current world's learned-volume and hostile NPC classifiers.
    // No server credit, no packet handlers, no synthetic DamageEntity call.
    internal sealed class NativeBloodBreath
    {
        const string HarmonyId = "aa1246.mary.bladeforge.butcher.v05.local-probe";
        const int CooldownMs = 6000;
        static NativeBloodBreath current;
        static bool packedCallFence;
        static readonly Type[] damageSignature={typeof(DamageSource),typeof(int),typeof(bool),typeof(float)};
        static readonly BindingFlags all = BindingFlags.DeclaredOnly|BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        readonly World world;
        readonly EntityPlayerLocal actor;
        readonly int mainThread;
        readonly Func<EntityPlayerLocal,bool> learned;
        readonly Func<EntityAlive,bool> hostile;
        internal delegate void VerifiedHit(World world,EntityPlayerLocal actor,EntityAlive target,
            ItemValue item, DamageSource source, BuffValue bleedingBefore,int hpBefore,int hpAfter,long hostMs);
        // Marker only, not a combat event. Receives the original DamageSource
        // identity for this direct call (not a swing identifier).
        internal delegate void BeforeHit(World world,EntityPlayerLocal actor,EntityAlive target,
            ItemValue item, DamageSource source,long hostMs);
        BeforeHit ready;
        VerifiedHit observed;
        internal void SetHitObserver(VerifiedHit sink,BeforeHit before=null) {
            if(Environment.CurrentManagedThreadId!=mainThread)throw new InvalidOperationException("Must bind on the native host thread");
            ready=before;observed=sink;
        }
        readonly Stopwatch time = Stopwatch.StartNew();
        readonly Harmony harmony = new Harmony(HarmonyId);
        readonly ConditionalWeakTable<EntityAlive,Empty> usedVictims = new ConditionalWeakTable<EntityAlive,Empty>();
        readonly MethodInfo dynamicHit,attackHit,nativeDamage,damageBody;
        long next;
        int hitDepth;
        private sealed class Empty {}
        private sealed class Frame
        {
            internal EntityAlive Target;
            internal DamageSource Source;
            internal int NativeCalls;
            internal int Health;
            internal BuffValue BeforeBleeding;
            internal bool Noise;
        }
        Frame active;
        private NativeBloodBreath(World world,EntityPlayerLocal actor,Func<EntityPlayerLocal,bool> learned,Func<EntityAlive,bool> hostile,
            MethodInfo dynamicHit,MethodInfo attackHit,MethodInfo nativeDamage,MethodInfo damageBody)
        {
            this.world=world;this.actor=actor;this.learned=learned;this.hostile=hostile;
            this.dynamicHit=dynamicHit;this.attackHit=attackHit;this.nativeDamage=nativeDamage;this.damageBody=damageBody;
            mainThread=Environment.CurrentManagedThreadId;
        }
        static MethodInfo One(Type t,string n) {
            var rows=t.GetMethods(all).Where(m=>m.Name==n).Take(2).ToArray();return rows.Length==1 ? rows[0] : null;
        }
        static bool Exact(MethodInfo method,string expected)
        {
            try {
                var body=method?.GetMethodBody()?.GetILAsByteArray();
                if(body==null)return false;
                using var sha=SHA256.Create();
                return string.Equals(BitConverter.ToString(sha.ComputeHash(body)).Replace("-",""),expected,StringComparison.OrdinalIgnoreCase);
            } catch(Exception){return false;}
        }
        static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(NativeBloodBreath),name);

        internal static bool TryInstall(World world,EntityPlayerLocal actor,Func<EntityPlayerLocal,bool> learned,
                                        Func<EntityAlive,bool> hostile,out NativeBloodBreath binding)
        {
            binding=null;
            if(current!=null||world==null||actor==null||learned==null||hostile==null)return false;
            var dynamicHit=One(typeof(ItemActionDynamic),"hitTarget");
            var attackHit=One(typeof(ItemActionAttack),"Hit");
            var nativeDamage=typeof(Entity).GetMethod("DamageEntity",all,null,damageSignature,null);
            var damageBody=typeof(EntityAlive).GetMethod("DamageEntity",all,null,damageSignature,null);
            if(dynamicHit==null||attackHit==null||nativeDamage==null||damageBody==null||
               nativeDamage.ReturnType!=typeof(int)||damageBody.ReturnType!=typeof(int))return false;
            if(!Exact(dynamicHit,"038a00b8d2807f07c5b21cf4f54d5e27b4e408850f656e0afdcd81517226f7f5")||
                !Exact(attackHit,"aa2fbf6ca8a7a238d19418aab5f8f887aefc42aa957a995fe7de3f44a2659d05")||
                !Exact(damageBody,"4079cd7c4d12a34dc0467f200bb528c59fcbf8868ec1ff46d2c8cf9e20445599"))return false;
            var p=attackHit.GetParameters();
            if(p.Length!=26||p[21].ParameterType!=typeof(ItemValue)||p[22].ParameterType!=typeof(bool)||p[23].ParameterType!=typeof(bool)||
                p[22].Name!="_isGrazingHit"||p[23].Name!="_forceNoDamage")return false;
            var adapter=new NativeBloodBreath(world,actor,learned,hostile,dynamicHit,attackHit,nativeDamage,damageBody);
            if(!adapter.Authority())return false;
            current=adapter;
            try {
                adapter.harmony.Patch(dynamicHit,prefix:Patch(nameof(ScopeStart)),finalizer:Patch(nameof(ScopeEnd)));
                adapter.harmony.Patch(damageBody,prefix:Patch(nameof(ObserveNativeDamage)));
                adapter.harmony.Patch(attackHit,transpiler:Patch(nameof(OnlyStockHitCall)));
                if(!packedCallFence){adapter.Remove();return false;}
                binding=adapter;
                return true;
            }
            catch(Exception){adapter.Remove();return false;}
        }
        internal void Remove()
        {
            if(!ReferenceEquals(current,this))return;
            current=null;packedCallFence=false;
            harmony.Unpatch(dynamicHit,HarmonyPatchType.All,HarmonyId);
            harmony.Unpatch(attackHit,HarmonyPatchType.All,HarmonyId);
            harmony.Unpatch(damageBody,HarmonyPatchType.All,HarmonyId);
        }
        bool Authority()
        {
            if(Environment.CurrentManagedThreadId!=mainThread||GameManager.IsDedicatedServer||
               ConnectionManager.Instance==null||!ConnectionManager.Instance.IsServer||actor.isEntityRemote||actor.IsDead())return false;
            return ReferenceEquals(GameManager.Instance?.World,world)&&!world.IsEditor()&&
                ReferenceEquals(world.GetPrimaryPlayer(),actor)&&ReferenceEquals(world.GetEntity(actor.entityId),actor);
        }
        static void ScopeStart(out bool __state) {
            var a=current;
            __state=a!=null&&Environment.CurrentManagedThreadId==a.mainThread;
            if(!__state)return;
            a.hitDepth++;
            if(a.active!=null)a.active.Noise=true;
        }
        static Exception ScopeEnd(Exception __exception,bool __state) {
            if(__state&&current!=null&&current.hitDepth>0)current.hitDepth--;
            return __exception;
        }
        static void ObserveNativeDamage(EntityAlive __instance,DamageSource __0)
        {
            var a=current;
            if(a==null||Environment.CurrentManagedThreadId!=a.mainThread||a.active==null)return;
            var f=a.active;
            if(!ReferenceEquals(f.Target,__instance))return;
            f.NativeCalls++;
            if(!ReferenceEquals(f.Source,__0)||f.NativeCalls!=1)f.Noise=true;
        }

        static IEnumerable<CodeInstruction> OnlyStockHitCall(IEnumerable<CodeInstruction> instructions)
        {
            var code=instructions.ToList();var a=current;
            packedCallFence=false;
            if(a==null)return code;
            var matches=code.Select((ins,i)=>(ins,i)).Where(x=>x.ins.opcode==OpCodes.Callvirt&&Equals(x.ins.operand,a.nativeDamage)).ToArray();
            if(matches.Length!=1||matches[0].ins.blocks.Count!=0)return code;
            var (original,index)=matches[0];
            var proxy=new CodeInstruction(OpCodes.Call,typeof(NativeBloodBreath).GetMethod(nameof(DirectHit),all));
            int self=a.attackHit.IsStatic?0:1;
            var first=new CodeInstruction(OpCodes.Ldarg,(short)(self+21));
            first.labels.AddRange(original.labels);
            code[index]=first;
            code.Insert(index+1,new CodeInstruction(OpCodes.Ldarg,(short)(self+22)));
            code.Insert(index+2,new CodeInstruction(OpCodes.Ldarg,(short)(self+23)));
            code.Insert(index+3,proxy);packedCallFence=true;
            return code;
        }

        static int DirectHit(Entity victim,DamageSource source,int strength,bool critical,float impulse,ItemValue item,bool isGraze,bool forcedNoDamage)
        {
            var a=current;
            Frame f=null;
            if(a!=null&&Environment.CurrentManagedThreadId==a.mainThread) {
                if(a.active!=null) {
                    if(ReferenceEquals(a.active.Target,victim))a.active.Noise=true;
                } else try {
                    if(a.hitDepth==1&&!isGraze&&!forcedNoDamage&&strength>0&&victim is EntityAlive target&&a.Authority()&&
                       target is not EntityPlayer&&!target.isEntityRemote&&target.Health>0&&!target.IsDead()&&
                       ReferenceEquals(a.world.GetEntity(target.entityId),target)&&source!=null&&
                       source.GetType()==typeof(DamageSourceEntity)&&source.BuffClass==null&&
                       source.getEntityId()==a.actor.entityId&&a.hostile(target)) {
                        a.active=f=new Frame{Target=target,Source=source,Health=target.Health};
                        // Mark the candidate before capture and the exact stock call;
                        // an unexpected nested write invalidates the outer witness.
                        a.ready?.Invoke(a.world,a.actor,target,item,source,a.time.ElapsedMilliseconds);
                        if(target.Health!=f.Health||target.IsDead())f.Noise=true;
                        f.BeforeBleeding=target.Buffs?.GetBuff("buffInjuryBleeding");
                    }
                } catch(Exception){ if(f!=null)f.Noise=true; }
            }
            int result;
            try { result=victim.DamageEntity(source,strength,critical,impulse); }
            finally { if(f!=null)a.active=null; }
            if(f!=null)try {
                if(f.Noise||f.NativeCalls!=1||f.Target.Health>=f.Health||!a.Authority())return result;
                int hpAfter=Math.Max(0,f.Target.Health);
                if(a.observed!=null)try{
                    a.observed(a.world,a.actor,f.Target,item,source,f.BeforeBleeding,f.Health,hpAfter,a.time.ElapsedMilliseconds);
                }catch(Exception){ }
                if(hpAfter==0&&f.Target.IsDead()&&a.learned(a.actor)&&!a.usedVictims.TryGetValue(f.Target,out _)) {
                    a.usedVictims.Add(f.Target,new Empty());
                    long now=a.time.ElapsedMilliseconds;
                    var before=a.actor.Stamina;var upper=a.actor.GetMaxStamina();
                    if(now>=a.next&&!(float.IsNaN(before)||float.IsInfinity(before)||float.IsNaN(upper)||float.IsInfinity(upper))&&
                       before>=0&&upper>before) {
                        a.next=now+CooldownMs;
                        a.actor.Stamina=Math.Min(upper,before+12f);
                    }
                }
            } catch(Exception){ /* never alter return value or repeat a stock damage call */ }
            return result;
        }
    }
}
