using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // Only the original killer's AwardKillXPServer direct award site is
    // rewritten. The separate party share and all other XP paths stay native.
    internal static class ButcherMeleeKillXP
    {
        const string Owner="aa1246.mary.bladeforge.butcher.melee-kill-xp";
        const string NativeAwardHash="0180c7efa4b2879f084a67568df8440d4fca276d33bd0fbf82024c9006a6d7e5";
        static readonly MethodInfo Award=AccessTools.DeclaredMethod(typeof(EntityPlayer),nameof(EntityPlayer.AddKillXP),
            new[]{typeof(EntityAlive),typeof(ItemValue),typeof(float)});
        static readonly MethodInfo Reward=AccessTools.DeclaredMethod(typeof(ButcherMeleeKillXP),nameof(RewardOriginal));
        static readonly FastTags<TagGroup.Global> Melee=FastTags<TagGroup.Global>.Parse("melee,weapon");
        static readonly FastTags<TagGroup.Global> Excluded=FastTags<TagGroup.Global>.Parse("tool,turretMelee,ranged");
        static bool rewritten;

        internal static bool TryInstall()
        {
            var target=AccessTools.DeclaredMethod(typeof(EntityAlive),nameof(EntityAlive.AwardKillXPServer),
                new[]{typeof(DamageSource),typeof(EntityAlive)});
            var il=target?.GetMethodBody()?.GetILAsByteArray();
            if(Award==null||Reward==null||il==null)return false;
            using var sha=SHA256.Create();
            if(!string.Equals(BitConverter.ToString(sha.ComputeHash(il)).Replace("-",""),NativeAwardHash,StringComparison.OrdinalIgnoreCase))return false;
            var h=new Harmony(Owner);
            rewritten=false;
            try
            {
                h.Patch(target,transpiler:new HarmonyMethod(typeof(ButcherMeleeKillXP),nameof(Rewrite)));
                if(rewritten)return true;
            }
            catch {}
            h.UnpatchSelf();
            return false;
        }

        internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> input)
        {
            rewritten=false;
            var code=input.ToList();
            var sites=code.Select((c,i)=>(c,i)).Where(x=>x.c.opcode==OpCodes.Callvirt&&Equals(x.c.operand,Award)).ToArray();
            if(sites.Length!=1||sites[0].c.blocks.Count!=0)return code;
            var call=sites[0];
            // Stack: player, victim, item, scale, then append death source.
            // Reuse the labeled original instruction as the new load.
            call.c.opcode=OpCodes.Ldarg_1;
            call.c.operand=null;
            code.Insert(call.i+1,new CodeInstruction(OpCodes.Call,Reward));
            rewritten=true;
            return code;
        }

        internal static float Scale(float original,bool eligible)
        {
            if(!eligible||!float.IsFinite(original)||original<=0f)return original;
            var adjusted=original*1.20f;
            return float.IsFinite(adjusted)?adjusted:original;
        }

        static void RewardOriginal(EntityPlayer player,EntityAlive victim,ItemValue item,float original,DamageSource source)
        {
            bool eligible=false;
            try{eligible=Eligible(player,victim,item,source);}
            catch{ /* retain stock XP on an unsupported actor/source */ }
            player.AddKillXP(victim,item,Scale(original,eligible));
        }

        internal static bool Eligible(EntityPlayer player,EntityAlive victim,ItemValue item,DamageSource source)
        {
            var world=GameManager.Instance?.World;
            if(ConnectionManager.Instance?.IsServer!=true||world==null||world.IsRemote()||world.IsEditor()||
               player==null||victim==null||ReferenceEquals(player,victim)||
               !ReferenceEquals(player.world,world)||!ReferenceEquals(victim.world,world)||
               !ReferenceEquals(world.GetEntity(player.entityId),player)||
               !ReferenceEquals(victim.entityThatKilledMe,player)||
               source is not DamageSourceEntity||source.GetSource()!=EnumDamageSource.External||
               source.BuffClass!=null||source.bTrapKillXP||source.CreatorEntityId>=0||
               source.getEntityId()!=player.entityId||item==null||item.type<=0||
               player.inventory?.holdingItemItemValue?.type!=item.type||
               item.ItemClass is not ItemClass weapon||
               !weapon.HasAllTags(Melee)||weapon.HasAnyTags(Excluded)||!ButcherBreathMultiplayer.NativeMelee(item))return false;
            if(player.Progression==null)return false;
            foreach(string book in ButcherMealRules.Books)
                if(player.Progression.GetProgressionValue(book)?.Level!=1)return false;
            return true;
        }
    }
}
