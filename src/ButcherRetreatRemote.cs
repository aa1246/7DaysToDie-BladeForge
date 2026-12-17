using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // Observe one native, range-accepted NPC strike against this client's own player.
    // Never modifies damage, broadcasts a status or creates a custom message.
    internal static class ButcherRetreatRemote
    {
        const string PatchOwner="aa1246.mary.bladeforge.butcher.retreat.remote";
        internal const string Rules="buffMaryBladeButcherRetreatRemoteV1";
        static readonly MethodInfo Damage=AccessTools.DeclaredMethod(typeof(Entity),nameof(Entity.DamageEntity),
            new[]{typeof(DamageSource),typeof(int),typeof(bool),typeof(float)});
        static readonly MethodInfo Routed=AccessTools.DeclaredMethod(typeof(ButcherRetreatRemote),nameof(ObserveStrike));
        static bool routed;
        static int gameThread;

        static readonly HashSet<string> StockHands=new HashSet<string>(StringComparer.Ordinal) {
            "meleeHandZombie01", "meleeHandZombie02", "meleeHandZombieFeral",
            "meleeHandZombie02Feral", "meleeHandZombieCharged", "meleeHandZombieInfernal",
            "meleeHandZombieShort", "meleeHandZombieShortFeral", "meleeHandZombieBurning",
            "meleeHandZombieBurningFeral", "meleeHandZombieBurningCharged", "meleeHandZombieBurningInfernal",
            "meleeHandZombieBurningCrawler", "meleeHandZombieCop", "meleeHandZombieCopFeral",
            "meleeHandZombieCopRadiated", "meleeHandZombieRancher", "meleeHandZombieRancherFeral",
            "meleeHandZombieRancherCharged", "meleeHandZombieRancherInfernal", "meleeHandZombieChuck",
            "meleeHandZombieChuckFeral", "meleeHandZombieChuckCharged", "meleeHandZombieChuckInfernal",
            "meleeHandZombieStrong", "meleeHandZombieDemolition", "meleeHandZombieStrongFeral",
            "meleeHandZombieHazMat", "meleeHandZombieHazMatFeral", "meleeHandZombieWorker",
            "meleeHandZombieWorkerFeral", "meleeHandZombiePartyGirl", "meleeHandZombiePartyGirlFeral",
            "meleeHandZombieBoar",
        };

        internal static bool TryInstall()
        {
            var original=AccessTools.DeclaredMethod(typeof(NetPackageRangeCheckDamageEntity),
                nameof(NetPackageRangeCheckDamageEntity.ProcessPackage),new[]{typeof(World),typeof(GameManager)});
            var il=original?.GetMethodBody()?.GetILAsByteArray();
            if(il==null || Damage==null || Routed==null)return false;
            using var sha=SHA256.Create();
            if(BitConverter.ToString(sha.ComputeHash(il)).Replace("-","").ToLowerInvariant()!=
                "757d17b5aaa94222fd0ef83dc2dcb6f342fb51a098e8e0715ebeb942cb08d6b5")return false;
            var h=new Harmony(PatchOwner);
            try
            {
                gameThread=Environment.CurrentManagedThreadId;
                h.Patch(original,transpiler:new HarmonyMethod(typeof(ButcherRetreatRemote),nameof(Rewrite)));
                if(routed)return true;
            }
            catch { }
            h.UnpatchSelf();
            return false;
        }
        internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            var code=instructions.ToList();
            var calls=code.Select((c,index)=>(c,index)).Where(x=>x.c.opcode==OpCodes.Callvirt&&Equals(x.c.operand,Damage)).ToArray();
            routed=false;
            if(calls.Length!=1||calls[0].c.blocks.Count!=0)return code;
            var call=calls[0];
            // Keep branch labels and original operand stack at the only native damage call.
            call.c.opcode=OpCodes.Ldarg_0;
            call.c.operand=null;
            code.Insert(call.index+1,new CodeInstruction(OpCodes.Ldarg_1));
            code.Insert(call.index+2,new CodeInstruction(OpCodes.Call,Routed));
            routed=true;
            return code;
        }

        static bool OwnGuest(EntityPlayerLocal p,World world)
        {
            return p!=null && !p.IsDead() && !p.isEntityRemote && !GameManager.IsDedicatedServer &&
                Environment.CurrentManagedThreadId==gameThread && world!=null && world.IsRemote() && !world.IsEditor() &&
                ReferenceEquals(world,p.world) && ReferenceEquals(world,GameManager.Instance?.World) &&
                ReferenceEquals(world.GetPrimaryPlayer(),p) && ReferenceEquals(world.GetEntity(p.entityId),p) &&
                ButcherMeal.HostEnablesRemote(Rules);
        }
        internal static bool OriginalStrike(Entity victim,DamageSource source,int amount,NetPackageRangeCheckDamageEntity p,World world)
        {
            if(victim is not EntityPlayerLocal player || p==null || p.bIsDamageTransfer || amount<=0 ||
                p.entityId!=player.entityId||p.strength!=amount||p.damageStr!=EnumDamageSource.External||
                p.damageTyp!=EnumDamageTypes.Bashing || source?.GetType()!=typeof(DamageSourceEntity) ||
                source.GetSource()!=EnumDamageSource.External || source.GetDamageType()!=EnumDamageTypes.Bashing ||
                source.CreatorEntityId>=0 || source.BuffClass!=null || source.getEntityId()!=p.attackerEntityId ||
                !OwnGuest(player,world) || player.Progression?.GetProgressionValue("perkMaryBladeButcher06")?.Level!=1 ||
                world.GetEntity(p.attackerEntityId) is not EntityZombie z || !z.isEntityRemote || z.IsDead() ||
                z.EntityClass?.bIsEnemyEntity!=true)
                return false;
            var stockHand=z.inventory?.holdingItemItemValue?.ItemClass?.GetItemName();
            // V3.5 standard zombie hands inherit the original bashing melee action.
            return stockHand!=null && StockHands.Contains(stockHand);
        }
        internal static int ObserveStrike(Entity victim,DamageSource source,int amount,bool critical,float impulse,
            NetPackageRangeCheckDamageEntity request,World world)
        {
            EntityPlayerLocal p=null;
            float before=0,maxBefore=0;
            try
            {
                if(OriginalStrike(victim,source,amount,request,world)&&victim is EntityPlayerLocal local&&local.Stats?.Health!=null)
                {
                    before=local.Stats.Health.Value;maxBefore=local.Stats.Health.ModifiedMax;
                    p=local;
                }
            }
            catch { p=null; }

            int applied=victim.DamageEntity(source,amount,critical,impulse);
            try
            {
                if(applied>0&&p!=null&&OwnGuest(p,world)&&ReferenceEquals(p.RecordedDamage.Source,source))
                    ButcherRetreat.StartWindow(p,before,maxBefore);
            }
            catch { /* A skipped bonus may never disrupt the engine's combat outcome. */ }
            return applied;
        }
    }
}
