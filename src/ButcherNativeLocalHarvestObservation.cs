using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using HarmonyLib;
using UnityEngine;

namespace BladeForgeButcherResearch
{
    // The original local owner handles harvest GUI. Remote world capture is
    // paired with an independent original host mutation.
    internal static class NativeLocalHarvestObservation
    {
        internal readonly record struct Evidence(World World,EntityPlayerLocal Owner,EntityAlive Corpse,
            int Previous,int Current,int Limit,int ActualRawMeat,bool Last,bool Deferred,bool NaturalAtHit,bool ExactRaw,bool TrackRaw);
        sealed class Frame
        {
            internal World World;
            internal EntityPlayerLocal Owner;
            internal EntityAlive Corpse;
            internal ItemActionData Action;
            internal ItemActionAttack.AttackHitInfo Details;
            internal int Previous,Current,Limit,Raw;
            internal ButcherStockHarvestReceipt Receipt;
            internal bool InCollect,Invalid,Deferred,NaturalAtHit,NeedRaw,RawUncertain,Reported;
            internal NativeCorpseBlockHarvest.Evidence? Block;
        }
        const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
        const string HookId="aa1246.mary.bladeforge.v09.localharvest";
        const string NativeHarvestHash="935bf33856536b5b801dd944ec4b99364f9ffd981173baf7bd2525aa4f8d6ef4";
        const string NativeCollectHash="4c9f4e2dd6756e22f8a13bf7659e10ef289300a2f98256417b64a227cf56a963";
        [ThreadStatic] static Frame active;
        static readonly MethodInfo StockAdd=Find(typeof(XUiM_PlayerInventory),"AddItem",typeof(ItemStack));
        static readonly MethodInfo InspectAdd=Find(typeof(NativeLocalHarvestObservation),nameof(ObserveOriginalInventoryAdd),
            typeof(XUiM_PlayerInventory),typeof(ItemStack));
        static readonly MethodInfo StockDrop=Find(typeof(GameManager),"ItemDropServer",
            typeof(ItemStack),typeof(Vector3),typeof(Vector3),typeof(int),typeof(float),typeof(bool));
        static readonly MethodInfo InspectDrop=Find(typeof(NativeLocalHarvestObservation),nameof(ObserveOriginalDrop),
            typeof(GameManager),typeof(ItemStack),typeof(Vector3),typeof(Vector3),typeof(int),typeof(float),typeof(bool));
        static bool collectRewritten,receiptReady;
        static Action<Evidence> report;
        static Action<NativeCorpseBlockHarvest.Evidence> reportBlock;

        internal static (bool entity,bool block,bool receipt) TryInstall(Action<Evidence> consumer,
            Action<NativeCorpseBlockHarvest.Evidence> blockConsumer,bool wantReceipt)
        {
            if ((consumer==null && blockConsumer==null)||report!=null||reportBlock!=null) return default;
            var harvest=Find(typeof(GameUtils),"HarvestOnAttack",typeof(ItemActionData),
                typeof(Dictionary<string,ItemActionAttack.Bonuses>));
            var collect=Find(typeof(GameUtils),"collectHarvestedItem",typeof(ItemActionData),
                typeof(ItemValue),typeof(int),typeof(float),typeof(bool));
            var common=new Harmony(HookId);
            var receipts=new Harmony(HookId+".receipt");
            var blocks=new Harmony(HookId+".block");
            var installed=ButcherHarvestInstall.Install(() => {
                if (!Matches(harvest, NativeHarvestHash)) return false;
                common.Patch(harvest,prefix:Hook(nameof(EnterHarvest)),finalizer:Hook(nameof(FinishHarvest)));
                return true;
            },common.UnpatchSelf,consumer==null?null:()=>true,()=>{},
            blockConsumer==null ? null : () => NativeCorpseBlockHarvest.Install(blocks),blocks.UnpatchSelf);

            receiptReady=ButcherHarvestInstall.InstallOptionalReceipt(installed.entity&&wantReceipt,()=>{
                if(!Matches(collect,NativeCollectHash)||StockAdd?.ReturnType!=typeof(bool)||InspectAdd==null||
                    StockDrop?.ReturnType!=typeof(void)||InspectDrop==null)return false;
                collectRewritten=false;
                receipts.Patch(collect,prefix:Hook(nameof(EnterCollect)),postfix:Hook(nameof(CompleteCollect)),
                    transpiler:Hook(nameof(RewriteStockCollect)),finalizer:Hook(nameof(FinishCollect)),ilmanipulator:null);
                return collectRewritten;
            },receipts.UnpatchSelf);
            if(installed.entity)report=consumer;
            if(installed.block)reportBlock=blockConsumer;
            return(installed.entity,installed.block,receiptReady);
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
                    __0?.invData?.holdingEntity is not EntityPlayerLocal player||player.IsDead()||player.isEntityRemote)return;
                var world=GameManager.Instance?.World;
                if(world==null||world.IsEditor()||!ReferenceEquals(world,__0.invData.world)||
                    !ReferenceEquals(world.GetPrimaryPlayer(),player))return;
                bool remote=world.IsRemote();
                if(remote?!(ButcherMapMultiplayer.CanObserve(player)||ButcherEntityMultiplayer.CanObserve(player)):ConnectionManager.Instance?.IsServer!=true)return;
                var info=__0.attackDetails;
                if(reportBlock!=null&&NativeCorpseBlockHarvest.TryTake(__0,out var block))
                {
                    active=__state=new Frame{World=world,Owner=player,Action=__0,Details=info,Block=block};
                    return;
                }
                if((remote?!ButcherEntityMultiplayer.CanObserve(player):report==null)||info==null||info.bBlockHit||
                    info.entityHit is not EntityAlive body||body is EntityPlayer||!body.IsDead()||(!remote&&body.isEntityRemote)||
                    info.itemsToDrop==null)return;
                if(remote&&body is not EntityZombie&&body.EntityClass?.bIsAnimalEntity!=true)return;
                var strike=ButcherBloodBreath.TakeHarvestStrike();
                bool deferred=strike?.Deferred==true;
                if(!ButcherStockDeferredHarvest.CanUseCorpse(world.GetEntity(body.entityId),body,deferred,info.bKilled))return;
                bool stockHarvest=info.itemsToDrop.TryGetValue(EnumDropEvent.Harvest,out var stock)&&stock!=null&&stock.Count>0;
                // Ordinary deer/rabbit etc. keep vanilla tool behavior. A fresh zombie
                // has no vanilla harvest table; require an actual harvesting tool here
                // rather than treat any cosmetic destruction as material collection.
                if(!stockHarvest&&(!(body is EntityZombie)||__1==null||!__1.TryGetValue("Butcher",out var corpseTool)||
                    !ButcherStockCorpseRules.CorpsesTool(corpseTool.Damage)))return;
                var progression=player.Progression;
                bool needRaw=receiptReady&&collectRewritten&&stockHarvest&&EntityClass.list[body.entityClass].bIsAnimalEntity&&
                    (remote?ButcherEntityMultiplayer.GuestMeat(player):progression?.GetProgressionValue(ButcherHarvestInterest.Book3)?.Level==1);
                if(progression==null||!ButcherHarvestInterest.ObserveEntity(
                    needRaw,
                    progression.GetProgressionValue(ButcherHarvestInterest.Book4)?.Level==1,
                    stockHarvest&&EntityClass.list[body.entityClass].bIsAnimalEntity,info.bKilled))return;
                int maximum=EntityClass.list[body.entityClass].DeadBodyHitPoints;
                if(!ButcherStockCorpseRules.Capture(body.DeathHealth,info.damageTotalOfTarget,
                    info.damageGiven,maximum,info.damageMax,info.bKilled,out int previous,out int current))return;
                if(!ButcherStockCorpseStrike.Match(strike,player,__0,body,maximum,previous,current))return;
                active=__state=new Frame{World=world,Owner=player,Corpse=body,Action=__0,Details=info,
                    Previous=previous,Current=current,Limit=maximum,Deferred=deferred,NaturalAtHit=strike.NaturalAtHit,NeedRaw=needRaw,RawUncertain=!needRaw};
            }catch(Exception) {active=null;__state=null;}
        }

        static Exception FinishHarvest(Frame __state,Exception __exception)
        {
            if(__state==null)return __exception;
            if(ReferenceEquals(active,__state))active=null;
            if(__exception!=null||__state.Invalid||__state.InCollect||
                !ButcherHarvestInterest.TryReportOnce(ref __state.Reported))return __exception;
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
                    !ButcherStockDeferredHarvest.CanUseCorpse(__state.World.GetEntity(__state.Corpse.entityId),__state.Corpse,
                        __state.Deferred,__state.Current==__state.Limit))return __exception;
                var evidence=new Evidence(__state.World,__state.Owner,__state.Corpse,
                    __state.Previous,__state.Current,__state.Limit,__state.Raw,__state.Current==__state.Limit,__state.Deferred,__state.NaturalAtHit,!__state.RawUncertain,__state.NeedRaw);
                if(__state.World.IsRemote())ButcherEntityMultiplayer.Report(evidence);
                else report?.Invoke(evidence);
            }catch(Exception){}
            return __exception;
        }

        static void EnterCollect(ItemActionData __0,out Frame __state)
        {
            __state=null;var f=active;if(f==null||f.Invalid||!f.NeedRaw||f.Block.HasValue)return;
            if(f.InCollect||!ReferenceEquals(f.Action,__0)){f.Invalid=true;return;}
            __state=f;f.InCollect=true;f.Receipt=default;
        }

        static IEnumerable<CodeInstruction> RewriteStockCollect(IEnumerable<CodeInstruction> input)
        {
            var code=input.ToList();
            var add=code.Where(i=>i.opcode==OpCodes.Callvirt&&Equals(i.operand,StockAdd)).ToArray();
            var drop=code.Where(i=>i.opcode==OpCodes.Callvirt&&Equals(i.operand,StockDrop)).ToArray();
            collectRewritten=false;
            if(add.Length!=1||drop.Length!=1||add[0].blocks.Count!=0||drop[0].blocks.Count!=0||
                code.IndexOf(add[0])>=code.IndexOf(drop[0]))return code;
            add[0].opcode=OpCodes.Call;
            add[0].operand=InspectAdd;
            drop[0].opcode=OpCodes.Call;
            drop[0].operand=InspectDrop;
            collectRewritten=true;
            return code;
        }

        static bool IsRawMeat(ItemStack stack)=>stack?.itemValue?.type==ItemClass.GetItem("foodRawMeat").type;

        static bool ObserveOriginalInventoryAdd(XUiM_PlayerInventory inventory,ItemStack stack)
        {
            var f=active;
            if(f==null||!f.InCollect||f.Invalid||f.RawUncertain)return inventory.AddItem(stack);
            int requested=stack?.count??0;
            bool raw=false;
            try {raw=IsRawMeat(stack);}
            catch(Exception){f.RawUncertain=true;}
            bool result=inventory.AddItem(stack);
            f.Receipt.Add(requested,stack?.count??0,result,raw);
            return result;
        }

        static void ObserveOriginalDrop(GameManager manager,ItemStack stock,Vector3 pos,Vector3 force,int owner,float life,bool remote)
        {
            var f=active;
            int count=stock?.count??0;
            bool raw=false;
            if(f!=null&&f.InCollect&&!f.Invalid&&!f.RawUncertain)
            {
                try {raw=IsRawMeat(stock);}
                catch(Exception){f.RawUncertain=true;}
            }
            manager.ItemDropServer(stock,pos,force,owner,life,remote);
            if(f!=null&&f.InCollect&&!f.Invalid&&!f.RawUncertain)f.Receipt.Drop(count,raw);
        }

        static void CompleteCollect(bool __result,Frame __state)
        {
            var f=__state;if(f==null||f.Invalid||f.RawUncertain)return;
            if(!f.Receipt.TryRead(__result,out int amount)||amount>int.MaxValue-f.Raw)
                f.RawUncertain=true; // III loses its proof; IV still follows exact completion
            else f.Raw+=amount;
        }

        static Exception FinishCollect(Frame __state,Exception __exception)
        {
            if(__state!=null){__state.InCollect=false;if(__exception!=null)__state.Invalid=true;}
            return __exception;
        }
    }
}
