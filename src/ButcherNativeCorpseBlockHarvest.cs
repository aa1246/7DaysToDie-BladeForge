using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // Token exists only between the original Hit and HarvestOnAttack.
    // Never scans the world, holds a per-position cache, or restores a token.
    internal static class NativeCorpseBlockHarvest
    {
        internal readonly record struct Evidence(World World,EntityPlayerLocal Owner,BlockValueRef At,Chunk Chunk,string Remains)
        {
            internal bool StillRemoved()=>ReferenceEquals(World.ChunkCache?.GetChunkFromWorldPos(At),Chunk)&&
                MatchesRemains(World.GetBlock(At),Remains);
        }
        internal sealed class HitFrame
        {
            internal World World;
            internal EntityPlayerLocal Owner;
            internal ItemActionAttack.AttackHitInfo Details;
            internal Dictionary<string,ItemActionAttack.Bonuses> Tools;
            internal BlockValue Before;
            internal BlockValueRef At;
            internal Chunk Chunk;
            internal string Remains;
            internal bool Began,Destroyed,Invalid;
            internal int Stamp;
            internal ItemActionData DeferredAction;
            internal float DeferredUse;
        }

        // Exact V3.5.0 identities with the inherited stock Butcher flesh drop.
        // Empty names mean stock air; null means an unsupported block.
        static string ExpectedRemains(string originalName)=>originalName switch
        {
            "goreBlockAnimal" or
            "goreBlockHumanCorpse" or
            "goreBlockHumanCorpse1" or
            "goreBlockHumanCorpse2" or
            "goreBlockHumanCorpse2Offset" or
            "goreBlockHumanCorpse3" => "",
            "corpseHangingLog1White" or
            "corpseHangingLog1Brown" or
            "corpseHangingLog1Red" or
            "corpseHangingLog1Green" or
            "corpseHangingLog1Blue" or
            "corpseHangingLog1Grey" or
            "corpseHangingRope1White" or
            "corpseHangingRope1Brown" or
            "corpseHangingRope1Red" or
            "corpseHangingRope1Green" or
            "corpseHangingRope1Blue" or
            "corpseHangingRope1Grey" => "noCorpseHangingLog1",
            "corpseHangingLog2White" or
            "corpseHangingLog2Brown" or
            "corpseHangingLog2Red" or
            "corpseHangingLog2Green" or
            "corpseHangingLog2Blue" or
            "corpseHangingLog2Grey" or
            "corpseHangingLog3White" or
            "corpseHangingLog3Brown" or
            "corpseHangingLog3Red" or
            "corpseHangingLog3Green" or
            "corpseHangingLog3Blue" or
            "corpseHangingLog3Grey" => "noCorpseHangingLog2",
            _=>null
        };
        static bool MatchesRemains(BlockValue after,string remains)=>
            remains.Length==0?after.isair:!after.isair&&after.Block?.GetBlockName()==remains;
        [ThreadStatic] static HitFrame active;
        [ThreadStatic] static HitFrame ready;

        internal static bool Install(Harmony harmony)
        {
            const BindingFlags flags=BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly;
            var methods=typeof(ItemActionAttack).GetMethods(flags).Where(x=>x.Name=="Hit"&&
                x.GetParameters().Length==26&&x.GetParameters()[12].ParameterType==typeof(ItemActionAttack.AttackHitInfo)&&
                x.GetParameters()[17].ParameterType==typeof(Dictionary<string,ItemActionAttack.Bonuses>)&&
                x.GetParameters()[18].ParameterType==typeof(ItemActionAttack.EnumAttackMode)).ToArray();
            var damage=typeof(Block).GetMethod("DamageBlock",new[]{typeof(WorldBase),typeof(BlockValueRef),
                typeof(BlockValue),typeof(int),typeof(int),typeof(ItemActionAttack.AttackHitInfo),typeof(bool),typeof(bool)});
            if(methods.Length!=1||
                !Matches(methods[0],"aa2fbf6ca8a7a238d19418aab5f8f887aefc42aa957a995fe7de3f44a2659d05")||
                !Matches(damage,"65468216a8dd30b07c38c42c031a874e40f85f6a5360c3a8bdd03b138b767bf7"))return false;
            HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(NativeCorpseBlockHarvest),name);
            harmony.Patch(methods[0],prefix:Hook(nameof(BeginHit)),finalizer:Hook(nameof(EndHit)));
            harmony.Patch(damage,prefix:Hook(nameof(BeginDamage)),postfix:Hook(nameof(EndDamage)));
            return true;
        }

        static bool Matches(MethodBase m,string expected)
        {
            var bytes=m?.GetMethodBody()?.GetILAsByteArray();
            if(bytes==null)return false;
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()==expected;
        }

        static void BeginHit(WorldRayHitInfo __0,int __1,ItemActionAttack.AttackHitInfo __12,
            Dictionary<string,ItemActionAttack.Bonuses> __17, ItemActionAttack.EnumAttackMode __18,int __20,
            out HitFrame __state)
        {
            __state=null;ready=null;
            try {
            if(active!=null){active.Invalid=true;return;}
            if(__0?.tag==null||!GameUtils.IsBlockOrTerrain(__0.tag)||
                ExpectedRemains(__0.hit.blockValue.Block?.GetBlockName())==null||
                __12==null||__17==null||__17.Count==0||__18==ItemActionAttack.EnumAttackMode.Simulate||
                (__20!=-1&&__20!=-2)||GameManager.IsDedicatedServer||ConnectionManager.Instance?.IsServer!=true)return;
            var world=GameManager.Instance?.World;
            var owner=world?.GetPrimaryPlayer();
            if(owner==null||__1!=owner.entityId||owner.isEntityRemote||owner.IsDead()||world.IsEditor())return;
            if(!ButcherHarvestInterest.ObserveBlock(
                owner.Progression?.GetProgressionValue(ButcherHarvestInterest.Book4)?.Level==1))return;
            active=__state=new HitFrame{World=world,Owner=owner,Details=__12,Tools=__17};
            }catch(Exception){if(active!=null)active.Invalid=true;}
        }

        static void BeginDamage(Block __instance,WorldBase __0,BlockValueRef __1,BlockValue __2,
            int __3,int __4,ItemActionAttack.AttackHitInfo __5,bool __6,bool __7,out HitFrame __state)
        {
            __state=null;
            var s=active;
            try {
            if(s==null||s.Invalid||__3<=0||__4!=s.Owner.entityId||!__6||__7||
                !ReferenceEquals(s.World,__0)||!ReferenceEquals(s.Details,__5)||
                __1.Type!=BlockValueRefType.Block||__2.isair||__2.ischild||
                !ReferenceEquals(__instance,__2.Block)||__instance.MaxDamage<=__2.damage)return;
            if(s.Began){s.Invalid=true;return;}
            var remains=ExpectedRemains(__instance.GetBlockName());
            if(remains==null||
                !__instance.itemsToDrop.TryGetValue(EnumDropEvent.Harvest,out var harvest)||harvest==null||
                !harvest.Any(drop=>!string.IsNullOrEmpty(drop.toolCategory)&&s.Tools.TryGetValue(drop.toolCategory,out var tool)&&(ButcherStockCorpseRules.ResourceYield(tool.Tool)||
                    string.Equals(drop.toolCategory,"Butcher",StringComparison.Ordinal)&&ButcherStockCorpseRules.CorpsesTool(tool.Damage))))
                return;
            var chunk=s.World.ChunkCache?.GetChunkFromWorldPos(__1) as Chunk;
            if(chunk==null)return;
            var actual=s.World.GetBlock(__1);
            if(actual.type!=__2.type||actual.damage!=__2.damage||actual.ischild)return;
            s.At=__1;s.Before=__2;s.Chunk=chunk;s.Remains=remains;s.Began=true;__state=s;
            }catch(Exception){if(s!=null)s.Invalid=true;}
        }

        static void EndDamage(int __result,HitFrame __state)
        {
            if(__state==null||__state.Invalid||!ReferenceEquals(active,__state))return;
            try {__state.Destroyed=__result>=__state.Before.Block.MaxDamage&&StillRemoved(__state);}
            catch(Exception){__state.Invalid=true;}
        }

        static bool StillRemoved(HitFrame s)=>
            ReferenceEquals(s.World.ChunkCache?.GetChunkFromWorldPos(s.At),s.Chunk)&&
            MatchesRemains(s.World.GetBlock(s.At),s.Remains);

        static Exception EndHit(HitFrame __state,Exception __exception)
        {
            if(__state==null)return __exception;
            if(ReferenceEquals(active,__state))active=null;
            if(__exception==null&&__state.Destroyed&&!__state.Invalid&&__state.Details.bBlockHit&&
                __state.Details.bKilled&&__state.Details.damageGiven>0&&
                __state.Details.hitRef.Equals(__state.At)&&
                __state.Details.blockBeingDamaged.type==__state.Before.type){
                __state.Stamp=Environment.TickCount;
                ready=__state;
            }
            return __exception;
        }

        // Used only inside the exact stock deferred callback; all geometry,
        // expected remains and one-shot capture are the same as the normal path.
        internal static HitFrame TakeForDelay(ItemActionData action)
        {
            if(!MatchesAction(ready,action))return null;
            var token=ready;
            ready=null;
            token.DeferredAction=action;
            token.DeferredUse=action.lastUseTime;
            return token;
        }

        internal static void ResumeDeferred(HitFrame token,Action original)
        {
            var previous=ready;
            ready=token;
            try {original();}
            finally {ready=previous;}
        }

        internal static void ClearAction(ItemActionData action)
        {
            if(action!=null&&ReferenceEquals(ready?.Details,action.attackDetails))ready=null;
        }

        static bool MatchesAction(HitFrame s,ItemActionData action)
            =>s!=null&&ReferenceEquals(action?.attackDetails,s.Details)&&s.Details.bBlockHit&&s.Details.bKilled&&
                s.Details.hitRef.Equals(s.At)&&ReferenceEquals(action.invData?.world,s.World)&&
                ReferenceEquals(action.invData.holdingEntity,s.Owner)&&StillRemoved(s);

        internal static bool TryTake(ItemActionData action,out Evidence evidence)
        {
            evidence=default;
            var s=ready;ready=null;
            if(!MatchesAction(s,action))return false;
            if(s.DeferredAction==null)
            {
                if(unchecked((uint)(Environment.TickCount-s.Stamp))>1500)return false;
            }
            else if(!ButcherStockDeferredHarvest.SameDeferredAction(s.DeferredAction,action,s.DeferredUse,action.lastUseTime))return false;
            evidence=new Evidence(s.World,s.Owner,s.At,s.Chunk,s.Remains);
            return true;
        }
    }
}
