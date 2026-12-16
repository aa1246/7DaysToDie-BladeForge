using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // Normal single-player / local hosted owner only. Remote client's stock GUI
    // harvest callback is not evidence for a dedicated server payout.
    internal static class NativeLocalHarvestObservation
    {
        internal readonly record struct Evidence(World World,EntityPlayerLocal Owner,EntityAlive Corpse,
            int Previous,int Current,int Limit,int ActualRawMeat,bool Last);
        sealed class Frame
        {
            internal World World;
            internal EntityPlayerLocal Owner;
            internal EntityAlive Corpse;
            internal ItemActionData Action;
            internal ItemActionAttack.AttackHitInfo Details;
            internal int Previous,Current,Limit,Raw,CurrentRaw,Events;
            internal bool InCollect,Invalid;
            internal NativeCorpseBlockHarvest.Evidence? Block;
        }
        const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
        const string HookId="aa1246.mary.bladeforge.v09.localharvest";
        const string NativeHarvestHash="935bf33856536b5b801dd944ec4b99364f9ffd981173baf7bd2525aa4f8d6ef4";
        const string NativeCollectHash="4c9f4e2dd6756e22f8a13bf7659e10ef289300a2f98256417b64a227cf56a963";
        [ThreadStatic] static Frame active;
        static Action<Evidence> report;
        static Action<NativeCorpseBlockHarvest.Evidence> reportBlock;

        internal static (bool entity, bool block) TryInstall(Action<Evidence> consumer,
            Action<NativeCorpseBlockHarvest.Evidence> blockConsumer=null)
        {
            if ((consumer==null && blockConsumer==null)||report!=null||reportBlock!=null) return default;
            var harvest=Find(typeof(GameUtils),"HarvestOnAttack",typeof(ItemActionData),
                typeof(Dictionary<string,ItemActionAttack.Bonuses>));
            var collect=Find(typeof(GameUtils),"collectHarvestedItem",typeof(ItemActionData),
                typeof(ItemValue),typeof(int),typeof(float),typeof(bool));
            var events=typeof(QuestEventManager).GetMethods(Flags)
                .Where(x=>x.Name=="HarvestedItem"&&x.GetParameters().Length==3&&
                    x.GetParameters()[0].ParameterType==typeof(ItemValue)&&
                    x.GetParameters()[1].ParameterType==typeof(ItemStack)&&
                    x.GetParameters()[2].ParameterType==typeof(BlockValue)).ToArray();
            var common=new Harmony(HookId);
            var entities=new Harmony(HookId+".entity");
            var blocks=new Harmony(HookId+".block");
            var installed=ButcherHarvestInstall.Install(() => {
                if (!Matches(harvest, NativeHarvestHash)) return false;
                common.Patch(harvest,prefix:Hook(nameof(EnterHarvest)),finalizer:Hook(nameof(FinishHarvest)));
                return true;
            },common.UnpatchSelf,
            consumer==null ? null : () => {
                if(!Matches(collect,NativeCollectHash)||events.Length!=1)return false;
                entities.Patch(collect,prefix:Hook(nameof(EnterCollect)),postfix:Hook(nameof(CompleteCollect)),
                    finalizer:Hook(nameof(FinishCollect)));
                entities.Patch(events[0],prefix:Hook(nameof(ObserveNativeStack)));
                return true;
            },entities.UnpatchSelf,
            blockConsumer==null ? null : () => NativeCorpseBlockHarvest.Install(blocks),blocks.UnpatchSelf);
            if(installed.entity)report=consumer;
            if(installed.block)reportBlock=blockConsumer;
            return installed;
        }

        static MethodInfo Find(Type t,string name,params Type[] parameters)=>t.GetMethod(name,Flags,null,parameters,null);
        static HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(NativeLocalHarvestObservation),name);
        static bool Matches(MethodBase m,string expected)
        {
            byte[] il=m?.GetMethodBody()?.GetILAsByteArray();
            if(il==null)return false;
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(il)).Replace("-","").ToLowerInvariant()==expected;
        }

        static void EnterHarvest(ItemActionData __0,Dictionary<string,ItemActionAttack.Bonuses> __1,out Frame __state)
        {
            __state=null;
            try {
                if(active!=null){active.Invalid=true;return;}
                if((report==null&&reportBlock==null)||GameManager.IsDedicatedServer||
                    ConnectionManager.Instance?.IsServer!=true||
                    __0?.invData?.holdingEntity is not EntityPlayerLocal player||player.IsDead()||player.isEntityRemote)return;
                var world=GameManager.Instance?.World;
                var info=__0.attackDetails;
                if(reportBlock!=null&&NativeCorpseBlockHarvest.TryTake(__0,out var block))
                {
                    active=__state=new Frame{World=world,Owner=player,Action=__0,Details=info,Block=block};
                    return;
                }
                if(report==null||world==null||world.IsEditor()||!ReferenceEquals(world,__0.invData.world)||
                    !ReferenceEquals(world.GetPrimaryPlayer(),player)||info==null||info.bBlockHit||
                    info.entityHit is not EntityAlive body||body is EntityPlayer||!body.IsDead()||body.isEntityRemote||
                    !ReferenceEquals(world.GetEntity(body.entityId),body)||info.itemsToDrop==null)return;
                bool stockHarvest=info.itemsToDrop.TryGetValue(EnumDropEvent.Harvest,out var stock)&&stock!=null&&stock.Count>0;
                // Ordinary deer/rabbit etc. keep vanilla tool behavior. A fresh zombie
                // has no vanilla harvest table; require an actual harvesting tool here
                // rather than treat any cosmetic destruction as material collection.
                if(!stockHarvest&&(!(body is EntityZombie)||__1==null||!__1.ContainsKey("Butcher")))return;
                var progression=player.Progression;
                if(progression==null||!ButcherHarvestInterest.ObserveEntity(
                    progression.GetProgressionValue(ButcherHarvestInterest.Book3)?.Level==1,
                    progression.GetProgressionValue(ButcherHarvestInterest.Book4)?.Level==1,
                    stockHarvest&&EntityClass.list[body.entityClass].bIsAnimalEntity,info.bKilled))return;
                int maximum=EntityClass.list[body.entityClass].DeadBodyHitPoints;
                if(maximum<=0||info.damageMax!=maximum||float.IsNaN(info.damageTotalOfTarget)||
                    float.IsInfinity(info.damageTotalOfTarget)||body.DeathHealth==int.MinValue||
                    info.damageTotalOfTarget!=-(float)body.DeathHealth)return;
                int current=Math.Min(maximum,-body.DeathHealth);
                int previous=current-info.damageGiven;
                if(previous<0||previous>=current||info.bKilled!=(current==maximum))return;
                active=__state=new Frame{World=world,Owner=player,Corpse=body,Action=__0,Details=info,
                    Previous=previous,Current=current,Limit=maximum};
            }catch(Exception) {active=null;__state=null;}
        }

        static Exception FinishHarvest(Frame __state,Exception __exception)
        {
            if(__state==null)return __exception;
            if(ReferenceEquals(active,__state))active=null;
            if(__exception!=null||__state.Invalid||__state.InCollect)return __exception;
            try {
                if(__state.Block is NativeCorpseBlockHarvest.Evidence block){
                    if(ReferenceEquals(GameManager.Instance?.World,block.World)&&
                        ReferenceEquals(block.World.GetPrimaryPlayer(),block.Owner)&&
                        !block.Owner.IsDead()&&ReferenceEquals(__state.Action.attackDetails,__state.Details)&&
                        __state.Details.bBlockHit&&__state.Details.bKilled&&block.StillRemoved())
                        reportBlock?.Invoke(block);
                    return __exception;
                }
                if(!ReferenceEquals(GameManager.Instance?.World,__state.World)||
                    !ReferenceEquals(__state.World.GetPrimaryPlayer(),__state.Owner)||
                    !ReferenceEquals(__state.Action.attackDetails,__state.Details)||
                    __state.Details.bKilled!=(__state.Current==__state.Limit)||
                    !ReferenceEquals(__state.World.GetEntity(__state.Corpse.entityId),__state.Corpse))return __exception;
                report?.Invoke(new Evidence(__state.World,__state.Owner,__state.Corpse,
                    __state.Previous,__state.Current,__state.Limit,__state.Raw,__state.Current==__state.Limit));
            }catch(Exception){}
            return __exception;
        }

        static void EnterCollect(ItemActionData __0,out Frame __state)
        {
            __state=null;var f=active;if(f==null||f.Invalid||f.Block.HasValue)return;
            if(f.InCollect||!ReferenceEquals(f.Action,__0)){f.Invalid=true;return;}
            __state=f;f.InCollect=true;f.Events=0;f.CurrentRaw=0;
        }

        static void ObserveNativeStack(ItemStack __1)
        {
            var f=active;if(f==null||!f.InCollect||f.Invalid)return;
            try {
                if(++f.Events!=1||__1==null||__1.count<=0||__1.itemValue==null){f.Invalid=true;return;}
                if(__1.itemValue.type==ItemClass.GetItem("foodRawMeat").type)f.CurrentRaw=__1.count;
            }catch(Exception){f.Invalid=true;}
        }

        static void CompleteCollect(bool __result,Frame __state)
        {
            var f=__state;if(f==null||f.Invalid)return;
            if((__result&&f.Events!=1)||(!__result&&f.Events!=0)||f.CurrentRaw>int.MaxValue-f.Raw)
                f.Invalid=true;
            else if(__result)f.Raw+=f.CurrentRaw;
        }

        static Exception FinishCollect(Frame __state,Exception __exception)
        {
            if(__state!=null){__state.InCollect=false;if(__exception!=null)__state.Invalid=true;}
            return __exception;
        }
    }
}
