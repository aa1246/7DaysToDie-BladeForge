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
        internal readonly record struct Evidence(World World,EntityPlayerLocal Owner,BlockValueRef At,Chunk Chunk,uint Before,uint Replacement)
        {
            internal bool StillRemoved()=>ReferenceEquals(World.ChunkCache?.GetChunkFromWorldPos(At),Chunk)&&
                World.GetBlock(At).rawData==Replacement;
        }
        internal sealed class HitFrame
        {
            internal World World;
            internal EntityPlayerLocal Owner;
            internal ItemActionAttack.AttackHitInfo Details;
            internal BlockValue Before;
            internal BlockValueRef At;
            internal Chunk Chunk;
            internal uint Replacement;
            internal bool Destroyed,Invalid;
            internal int Stamp;
            internal ItemActionData DeferredAction;
            internal float DeferredUse;
        }

        // Inclusion list only: never infer a replacement from a custom name.
        // Read the replacement from the actual native transition below.
        internal static bool IsStockCorpse(string originalName)=>originalName switch
        {
            "goreBlockAnimal" or
            "goreBlockHumanCorpse" or
            "goreBlockHumanCorpse1" or
            "goreBlockHumanCorpse2" or
            "goreBlockHumanCorpse2Offset" or
            "goreBlockHumanCorpse3" => true,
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
            "corpseHangingRope1Grey" => true,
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
            "corpseHangingLog3Grey" => true,
            _=>false
        };
        internal static bool ToolMatches(List<Block.SItemDropProb> harvest, Dictionary<string,ItemActionAttack.Bonuses> tools)
            =>harvest!=null&&tools!=null&&harvest.Any(drop=>!string.IsNullOrEmpty(drop.toolCategory)&&
                tools.TryGetValue(drop.toolCategory,out var tool)&&
                (ButcherStockCorpseRules.ResourceYield(tool.Tool)||
                 string.Equals(drop.toolCategory,"Butcher",StringComparison.Ordinal)&&ButcherStockCorpseRules.CorpsesTool(tool.Damage)));
        readonly record struct HitScope(World World,EntityPlayerLocal Owner,ItemActionAttack.AttackHitInfo Details,
            Dictionary<string,ItemActionAttack.Bonuses> Tools);
        [ThreadStatic] static HitScope scope;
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
            out HitScope __state)
        {
            __state=scope;scope=default;ready=null;
            try {
            if(active!=null){active.Invalid=true;return;}
            if(__0?.tag==null||!GameUtils.IsBlockOrTerrain(__0.tag)||
                __12==null||__17==null||__17.Count==0||__18==ItemActionAttack.EnumAttackMode.Simulate||
                (__20!=-1&&__20!=-2)||GameManager.IsDedicatedServer)return;
            var world=GameManager.Instance?.World;
            var owner=world?.GetPrimaryPlayer();
            if(owner==null||__1!=owner.entityId||owner.isEntityRemote||owner.IsDead()||world.IsEditor()||
                (world.IsRemote()?!ButcherMapMultiplayer.CanObserve(owner):ConnectionManager.Instance?.IsServer!=true))return;
            if(!ButcherHarvestInterest.ObserveBlock(
                owner.Progression?.GetProgressionValue(ButcherHarvestInterest.Book4)?.Level==1))return;
            scope=new HitScope(world,owner,__12,__17);
            }catch(Exception){if(active!=null)active.Invalid=true;}
        }

        static void BeginDamage(Block __instance,WorldBase __0,BlockValueRef __1,BlockValue __2,
            int __3,int __4,ItemActionAttack.AttackHitInfo __5,bool __6,bool __7,out HitFrame __state)
        {
            __state=null;
            var s=scope;
            try {
                if(s.World==null||__3<=0||__4!=s.Owner.entityId||!__6||__7||
                    !ReferenceEquals(s.World,__0)||!ReferenceEquals(s.Details,__5)||
                    __1.Type!=BlockValueRefType.Block||__2.isair||__2.ischild||
                    !ReferenceEquals(__instance,__2.Block)||__instance.MaxDamage<=__2.damage)return;
                if(active!=null){active.Invalid=true;return;}
                // The base game has already resolved the ray, current block
                // and, for native multiblocks, the actual parent block.
                if(!IsStockCorpse(__instance.GetBlockName())||
                    !__instance.itemsToDrop.TryGetValue(EnumDropEvent.Harvest,out var harvest)||!ToolMatches(harvest,s.Tools))
                    return;
                var chunk=s.World.ChunkCache?.GetChunkFromWorldPos(__1) as Chunk;
                if(chunk==null||s.World.GetBlock(__1).rawData!=__2.rawData)return;
                active=__state=new HitFrame{World=s.World,Owner=s.Owner,Details=s.Details,At=__1,Before=__2,Chunk=chunk};
            }catch(Exception){if(active!=null)active.Invalid=true;}
        }

        static void EndDamage(int __result,HitFrame __state)
        {
            if(__state==null||__state.Invalid||!ReferenceEquals(active,__state))return;
            try
            {
                var s=__state;
                if(!ReferenceEquals(s.World.ChunkCache?.GetChunkFromWorldPos(s.At),s.Chunk))return;
                var after=s.World.GetBlock(s.At);
                if(!ButcherStockCorpseRules.StockBlockFinished(__result,s.Before.Block.MaxDamage,s.Before.type,after.type,after.isair))return;
                s.Replacement=after.rawData;s.Destroyed=true;
            }
            catch(Exception){__state.Invalid=true;}
        }

        static bool StillRemoved(HitFrame s)=>
            ReferenceEquals(s.World.ChunkCache?.GetChunkFromWorldPos(s.At),s.Chunk)&&
            s.World.GetBlock(s.At).rawData==s.Replacement;

        static Exception EndHit(HitScope __state,Exception __exception)
        {
            var finished=active;
            bool own=scope.Details!=null&&ReferenceEquals(finished?.Details,scope.Details);
            scope=__state;
            if(!own)return __exception;
            active=null;
            if(__exception==null&&finished.Destroyed&&!finished.Invalid&&finished.Details.bBlockHit&&
                finished.Details.bKilled&&finished.Details.damageGiven>0&&
                finished.Details.hitRef.Equals(finished.At)&&
                finished.Details.blockBeingDamaged.type==finished.Before.type){
                finished.Stamp=Environment.TickCount;
                ready=finished;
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
            evidence=new Evidence(s.World,s.Owner,s.At,s.Chunk,s.Before.rawData,s.Replacement);
            return true;
        }
    }
}
