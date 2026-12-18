using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // V3.5 uses one authoritative drop decision. Adjust only its stack
    // operand, after stock perks and server settings, before its RNG call.
    internal static class ButcherLoot
    {
        const string Book = "perkMaryBladeButcher04";
        static bool patched;
        internal static bool TryInstall()
        {
            patched = false;
            var target = AccessTools.DeclaredMethod(typeof(EntityAlive), "dropItemOnDeath", Type.EmptyTypes);
            if (target == null) return false;
            var h = new Harmony("aa1246.mary.bladeforge.butcher.kill-bag");
            try
            {
                h.Patch(target, transpiler: new HarmonyMethod(typeof(ButcherLoot), nameof(AdjustNativeRoll)));
                if (!patched) h.UnpatchSelf();
                return patched;
            }
            catch (Exception) { h.UnpatchSelf(); return false; }
        }

        internal static IEnumerable<CodeInstruction> AdjustNativeRoll(IEnumerable<CodeInstruction> instructions)
        {
            var codes = instructions.ToList();
            var chance = AccessTools.Field(typeof(Entity), nameof(Entity.lootDropProb));
            var random = AccessTools.Field(typeof(Entity), nameof(Entity.rand));
            var nextRoll = AccessTools.PropertyGetter(typeof(GameRandom), nameof(GameRandom.RandomFloat));
            if (chance == null || random == null || nextRoll == null) return codes;
            int point = -1;
            for (int i = 0; i + 4 < codes.Count; i++)
            {
                if (codes[i].opcode != OpCodes.Ldarg_0 ||
                    !codes[i + 1].LoadsField(chance) ||
                    codes[i + 2].opcode != OpCodes.Ldarg_0 ||
                    !codes[i + 3].LoadsField(random) || !codes[i + 4].Calls(nextRoll)) continue;
                if (point >= 0) return codes; // unknown or already rewritten layout
                point = i + 2;
            }
            var apply = AccessTools.DeclaredMethod(typeof(ButcherLoot), nameof(ForKiller));
            if (point < 0 || (typeof(CodeInstruction).GetField("labels")?.GetValue(codes[point]) is not System.Collections.ICollection labels || labels.Count != 0) || codes[point].blocks.Count != 0 || apply == null)
                return codes;
            codes.Insert(point, new CodeInstruction(OpCodes.Ldarg_0));
            codes.Insert(point + 1, new CodeInstruction(OpCodes.Call, apply));
            patched = true;
            return codes;
        }

        internal static float ForKiller(float stock, EntityAlive target)
        {
            if (stock <= 0f || stock >= 1f || target is not EntityZombie ||
                target.entityThatKilledMe is not EntityPlayer killer || target.isEntityRemote ||
                ConnectionManager.Instance?.IsServer != true) return stock;
            var world = target.world;
            return ButcherLootRules.AdjustBagRoll(stock,
                world != null && !world.IsRemote() && !world.IsEditor() &&
                ReferenceEquals(world.GetEntity(target.entityId), target) &&
                ReferenceEquals(world.GetEntity(killer.entityId), killer) &&
                killer.Progression?.GetProgressionValue(Book)?.Level == 1);
        }
    }
}
