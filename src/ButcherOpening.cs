using System;
using System.Reflection;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // The original host already credited this kill. No hit prediction,
    // target-specific eligibility, new packet, or second damage transaction.
    internal static class ButcherOpening
    {
        internal const string Boost="buffMaryBladeButcherKillSpeed";
        const string OldCooldown="buffMaryBladeButcherKillSpeedCooldown";
        const string Book="perkMaryBladeButcher01";
        internal static bool Enabled{get;private set;}

        internal static bool TryInstall()
        {
            var award=AccessTools.DeclaredMethod(typeof(GameManager),nameof(GameManager.AwardKill),
                new[]{typeof(EntityAlive),typeof(EntityAlive)});
            var inbound=AccessTools.DeclaredMethod(typeof(NetPackageAddRemoveBuff),nameof(NetPackageAddRemoveBuff.ProcessPackage),
                new[]{typeof(World),typeof(GameManager)});
            var addBuff=AccessTools.DeclaredMethod(typeof(EntityBuffs),nameof(EntityBuffs.AddBuff),
                new[]{typeof(string),typeof(Vector3i),typeof(int),typeof(bool),typeof(bool),typeof(float),typeof(string)});
            if(addBuff==null||!Pinned(award,"b86effdf86bfb7bc60709966c319f4539b538e784de8879ab73b3dcdb6b25cce")||
               !Pinned(inbound,"df683594be904bde069cd849c38c0307fbe5a1634cb4e5eae39c99bfdf336242"))return false;
            var h=new Harmony("aa1246.mary.bladeforge.butcher.kill-speed");
            try {
                h.Patch(inbound,prefix:new HarmonyMethod(typeof(ButcherOpening),nameof(StockBuff)));
                h.Patch(addBuff,prefix:new HarmonyMethod(typeof(ButcherOpening),nameof(BeforeBoost)),
                    postfix:new HarmonyMethod(typeof(ButcherOpening),nameof(AfterBoost)));
                h.Patch(award,postfix:new HarmonyMethod(typeof(ButcherOpening),nameof(StockAward)));
                return Enabled=true;
            }catch(Exception){h.UnpatchSelf();return false;}
        }

        static bool Pinned(MethodInfo m,string expected)
        {
            var il=m?.GetMethodBody()?.GetILAsByteArray();
            if(il==null)return false;
            using var hash=SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(il)).Replace("-","").ToLowerInvariant()==expected;
        }

        internal static bool StockBuff(NetPackageAddRemoveBuff __instance)
            =>ConnectionManager.Instance?.IsServer!=true||
              !string.Equals(__instance?.buffName,Boost,StringComparison.OrdinalIgnoreCase)&&
              !string.Equals(__instance?.buffName,OldCooldown,StringComparison.OrdinalIgnoreCase);

        static void BeforeBoost(EntityBuffs __instance,string __0,out bool __state)
        {
            __state=false;
            if(!string.Equals(__0,Boost,StringComparison.OrdinalIgnoreCase))return;
            var active=__instance.GetBuff(Boost);
            __state=active==null||active.Remove||active.Finished||active.DurationInTicks>=100u;
        }

        static void AfterBoost(EntityBuffs __instance,string __0,bool __state,EntityBuffs.BuffStatus __result)
        {
            if(__result!=EntityBuffs.BuffStatus.Added||!string.Equals(__0,Boost,StringComparison.OrdinalIgnoreCase))return;
            var active=__instance.GetBuff(Boost);
            if(active==null)return;
            if(__state)active.StackEffectMultiplier=1;
            active.Remove=false;
            active.DurationInTicks=0;
        }

        internal static void StockAward(GameManager __instance,EntityAlive __0,EntityAlive __1)
        {
            try
            {
                var world=__instance?.World;
                var conn=ConnectionManager.Instance;
                if(__0 is not EntityPlayer p||__1==null||world==null||world.IsEditor()||
                    !ReferenceEquals(__instance,GameManager.Instance)||
                    !ReferenceEquals(world.GetEntity(p.entityId),p)||
                    !ReferenceEquals(world.GetEntity(__1.entityId),__1)||
                    !ReferenceEquals(__1.entityThatKilledMe,p))return;
                if(!ButcherOpeningRules.Trigger(Enabled&&conn?.IsServer==true&&!world.IsRemote(),
                    p!=__1&&!p.IsDead()&&__1.IsDead()&&__1.Health<=0,
                    p.Progression?.GetProgressionValue(Book)?.Level==1))return;
                ClientInfo recipient=null;
                if(p.isEntityRemote)
                {
                    recipient=conn.Clients.ForEntityId(p.entityId);
                    if(recipient==null||!recipient.loginDone||!recipient.bAttachedToEntity)return;
                }
                if(p.Buffs==null||BuffManager.Buffs==null||
                    BuffManager.GetBuff(Boost)==null)return;
                if(p.Buffs.AddBuff(Boost,_netSync:false)!=EntityBuffs.BuffStatus.Added)return;
                if(recipient!=null)
                    recipient.SendPackage(NetPackageManager.GetPackage<NetPackageAddRemoveBuff>()
                        .Setup(p.entityId,Boost,-1f,true,-1,Vector3i.zero));
            }
            catch(Exception){/* Original kill and its rewards are already complete. */}
        }
    }
}
