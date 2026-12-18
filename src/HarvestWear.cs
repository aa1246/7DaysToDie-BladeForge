using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace MaryBladeForge.Gameplay
{
    // Match exactly the stock wear calculation, before ItemValue.UseTimes and the stock break check.
    // If V3.5's instruction sequence is absent, keep the original method and fail closed (-0%).
    internal static class HarvestWear
    {
        internal static bool IsPatched { get; private set; }
        internal static void MarkUnavailable() => IsPatched = false;
        private static readonly MethodInfo AdjustMethod = AccessTools.Method(typeof(HarvestWear), nameof(Adjust));
        private static readonly FieldInfo InstructionLabels = AccessTools.Field(typeof(CodeInstruction), "labels");
        private static readonly FieldInfo WorldWearMultiplier = AccessTools.Field(typeof(ItemAction), nameof(ItemAction.ItemDegradationModifier));

        internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            IsPatched = false;
            var body = instructions.ToList();
            var matches = new List<int>();
            for (int i = 1; i + 3 < body.Count; i++)
            {
                if (body[i].opcode != OpCodes.Ldsfld || !Equals(body[i].operand, WorldWearMultiplier)) continue;
                if (body[i - 1].opcode != OpCodes.Call || !(body[i - 1].operand is MethodInfo effect) ||
                    effect.DeclaringType != typeof(EffectManager) || effect.Name != nameof(EffectManager.GetValue) ||
                    effect.ReturnType != typeof(float)) continue;
                if (body[i + 1].opcode != OpCodes.Mul || body[i + 2].opcode != OpCodes.Add ||
                    !(body[i + 3].operand is MethodInfo setter) || setter.DeclaringType != typeof(ItemValue) ||
                    setter.Name != "set_UseTimes" || !(InstructionLabels?.GetValue(body[i]) is ICollection labels) || labels.Count != 0 || body[i].blocks.Count != 0) continue;
                matches.Add(i);
            }
            if (matches.Count != 1)
            {
                Debug.LogWarning("[MaryBladeForge] Native durability hook signature differs; nominal wear preserved.");
                return body;
            }
            body.InsertRange(matches[0], new[] {
                new CodeInstruction(OpCodes.Ldarg_1), // ItemActionData _actionData
                new CodeInstruction(OpCodes.Ldarg_2), // WorldRayHitInfo hitInfo
                new CodeInstruction(OpCodes.Call, AdjustMethod),
            });
            IsPatched = true;
            return body;
        }

        private static float Adjust(float original, ItemActionData action, WorldRayHitInfo hit)
        {
            try
            {
                // Don't infer an effect from a model, display name, ammo category or a mere hit.
                var dyn = action as ItemActionDynamic.ItemActionDynamicData;
                var owner = dyn?.invData?.holdingEntity;
                if (owner == null || !(owner is EntityPlayerLocal) || owner.isEntityRemote || !dyn.IsHarvesting ||
                    dyn.invData.itemValue?.ItemClass?.GetItemName() != Rules.ItemName || hit == null ||
                    !hit.bHitValid || string.IsNullOrEmpty(hit.tag)) return original;
                var world = dyn.invData.world;
                if (world == null || world.IsEditor()) return original;
                Dictionary<EnumDropEvent, List<Block.SItemDropProb>> drops = null;
                if (hit.tag.StartsWith("E_", StringComparison.Ordinal))
                {
                    var target = GameUtils.GetHitRootEntity(hit.tag, hit.transform) as EntityAlive;
                    if (target == null || target is EntityPlayer || !target.IsDead() || target.Health > 0)
                        return original;
                    drops = target.EntityClass?.itemsToDrop;
                }
                else if (GameUtils.IsBlockOrTerrain(hit.tag))
                {
                    // Explicitly require the native butcher-drop category, so live enemy hits
                    // and hits on walls, plants, rocks and other blocks aren't discounted.
                    var block = ItemActionAttack.GetBlockHit(world, hit);
                    if (block.isair || block.Block == null) return original;
                    drops = block.Block.itemsToDrop;
                }
                bool actualButcher = drops != null && drops.TryGetValue(EnumDropEvent.Harvest, out var list) &&
                    list != null && list.Any(d => string.Equals(d.toolCategory, "Butcher", StringComparison.OrdinalIgnoreCase));
                return Rules.ApplyWear(original, itemIsSeax: true, nativeHarvest: true, actualButcherTarget: actualButcher);
            }
            catch
            {
                // Gameplay remains vanilla for any unsupported third-party target/input.
                return original;
            }
        }
    }

    public sealed class ModEntry : IModApi
    {
        public void InitMod(Mod mod)
        {
            // The game makes the owning client's native hit and sends its ordinary inventory
            // state. The map reward has its own scoped completion message;
            // native damage and inventory synchronization are not replaced.
            try { CombatInheritanceHook.Install(); }
            catch (Exception ex) { Debug.LogWarning("[MaryBladeForge] Scoped combat inheritance unavailable: " + ex.Message); }
            bool guestBreath = false, retreatGuest = false, meal = false;
            try { Debug.Log("[MaryBladeForge] Butcher attack speed I="+global::BladeForgeButcherResearch.ButcherOpening.TryInstall()); }
            catch(Exception ex){ Debug.LogWarning("[MaryBladeForge] Butcher attack speed unavailable: "+ex.Message); }
            try
            {
                guestBreath=global::BladeForgeButcherResearch.ButcherBreathMultiplayer.TryInstall();
                Debug.Log($"[MaryBladeForge] Butcher guest V={guestBreath}");
            }
            catch(Exception ex) { Debug.LogWarning("[MaryBladeForge] Butcher guest V unavailable: " + ex.Message); }
            try { Debug.Log("[MaryBladeForge] Butcher guest III-map="+global::BladeForgeButcherResearch.ButcherMapMultiplayer.TryInstall()); }
            catch(Exception ex){ Debug.LogWarning("[MaryBladeForge] Butcher guest III-map unavailable: "+ex.Message); }
            bool wild = false, breath = false;
            try { wild = global::BladeForgeButcherResearch.ButcherWildOrigin.TryInstall(); }
            catch (Exception ex) { Debug.LogWarning("[MaryBladeForge] Wild-spawn witness unavailable: " + ex.Message); }
            global::BladeForgeButcherResearch.ButcherEntityMultiplayer.Install(guestBreath,wild);
            try { bool loot=global::BladeForgeButcherResearch.ButcherLoot.TryInstall(); Debug.Log($"[MaryBladeForge] Butcher IV-loot={loot}"); }
            catch (Exception ex) { Debug.LogWarning("[MaryBladeForge] Butcher IV loot unavailable: " + ex.Message); }
            try { Debug.Log("[MaryBladeForge] melee kill XP="+global::BladeForgeButcherResearch.ButcherMeleeKillXP.TryInstall()); }
            catch(Exception ex){Debug.LogWarning("[MaryBladeForge] melee kill XP unavailable: "+ex.Message);}
            if (GameManager.IsDedicatedServer)
            {
                // No server-side personal buff, but prevent client attempts to send it.
                global::BladeForgeButcherResearch.ButcherRetreat.TryInstall();
                global::BladeForgeButcherResearch.ButcherContinueBleed.TryInstall(false,guestBreath);
                global::BladeForgeButcherResearch.ButcherSessionStatus.Install(guestBreath, false, false);
                return;
            }
            try { breath = global::BladeForgeButcherResearch.ButcherBloodBreath.TryInstall(); }
            catch (Exception ex) { Debug.LogWarning("[MaryBladeForge] Stock strike unavailable: " + ex.Message); }

            try
            {
                var butcherRoll = new System.Random();
                var ready = global::BladeForgeButcherResearch.NativeHostCorpseRouter.TryInstall(breath,true,
                    (world, animal) => wild && global::BladeForgeButcherResearch.ButcherWildOrigin.Verified(world, animal),
                    () => butcherRoll.Next(1, 11));
                global::BladeForgeButcherResearch.ButcherSessionStatus.EntityGuestReady = ready.entity;
                global::BladeForgeButcherResearch.ButcherSessionStatus.MeatGuestReady = ready.receipt;
                Debug.Log($"[MaryBladeForge] Butcher local-host: III-entity={ready.entity}; III-block={ready.block}; III-wild={ready.receipt && wild}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MaryBladeForge] Butcher hooks unavailable: " + ex.Message);
            }

            try { RecipeUnlockPresentation.TryInstall(); }
            catch(Exception ex){Debug.LogWarning("[MaryBladeForge] Recipe unlock row unavailable: "+ex.Message);}
            bool retreatSpeed = false;
            try
            {
                // VI observes actual accepted damage on the owning client in both play modes.
                retreatSpeed = global::BladeForgeButcherResearch.ButcherRetreat.TryInstall();
                retreatGuest = retreatSpeed && global::BladeForgeButcherResearch.ButcherRetreatRemote.TryInstall();
                Debug.Log($"[MaryBladeForge] Butcher guest VI={retreatGuest}; damage-hook={retreatSpeed}");
            }
            catch (Exception ex) { Debug.LogWarning("[MaryBladeForge] Butcher guest VI unavailable: " + ex.Message); }

            try
            {
                bool retreat = retreatSpeed;
                bool combo = breath && global::BladeForgeButcherResearch.ButcherCombo.TryInstall();
                bool bleed = global::BladeForgeButcherResearch.ButcherContinueBleed.TryInstall(breath&&combo,guestBreath);
                Debug.Log($"[MaryBladeForge] Butcher local-host: II={bleed}; V={breath}; VI={retreat}; VII={combo}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MaryBladeForge] Butcher V unavailable: " + ex.Message);
            }

            try
            {
                meal = global::BladeForgeButcherResearch.ButcherMeal.TryInstall();
                Debug.Log($"[MaryBladeForge] Butcher local-host set bonus={meal}");
            }
            catch (Exception ex) { Debug.LogWarning("[MaryBladeForge] Butcher set bonus unavailable: " + ex.Message); }

            try { global::BladeForgeButcherResearch.ButcherSessionStatus.Install(guestBreath, retreatGuest, meal); }
            catch (Exception ex) { Debug.LogWarning("[MaryBladeForge] Session diagnostics unavailable: " + ex.Message); }

            // Separately installed visual features never gate the native item or wear hook.
            try { global::MaryBladeForge.SeaxAppearance.Initialize(mod); }
            catch (Exception ex) { Debug.LogWarning("[MaryBladeForge] Custom model unavailable: " + ex.Message); }
            try { global::MaryBladeForge.SeaxMotion.Install(new Harmony("aa1246.mary.bladeforge.motion")); }
            catch (Exception ex) { Debug.LogWarning("[MaryBladeForge] Custom motion unavailable: " + ex.Message); }
            try
            {
                var orig = AccessTools.Method(typeof(ItemActionDynamic), "hitTarget",
                    new[] { typeof(ItemActionData), typeof(WorldRayHitInfo), typeof(bool) });
                if (orig == null) throw new MissingMethodException(nameof(ItemActionDynamic), "hitTarget");
                new Harmony("aa1246.mary.bladeforge.gameplay").Patch(orig, transpiler:
                    new HarmonyMethod(typeof(HarvestWear), nameof(HarvestWear.Transpile)));
            }
            catch (Exception ex)
            {
                HarvestWear.MarkUnavailable();
                Debug.LogWarning("[MaryBladeForge] Native durability hook unavailable; nominal wear preserved: " + ex.Message);
            }
        }
    }

    public static class MaryBridge
    {
        public static Dictionary<string,string> Read()
        {
            var state=CombatInheritanceHook.ReadStatus();
            return new Dictionary<string,string> {
                ["HarvestWearReductionPercent"] = HarvestWear.IsPatched ? "15" : "0",
                ["CombatProfilesIsolated"] = state.isolated.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["CombatProfilesFallback"] = state.fallback.ToString(System.Globalization.CultureInfo.InvariantCulture)
            };
        }
        public static string ReadHudStatusParameters(string id)
        {
            if(id!=global::BladeForgeButcherResearch.ButcherOpening.Boost)return null;
            var p=GameManager.Instance?.World?.GetPrimaryPlayer();
            int count=global::BladeForgeButcherResearch.ButcherOpening.Count(p);
            if(count<=0)return null;
            return "近战攻速 +"+(count*10).ToString(System.Globalization.CultureInfo.InvariantCulture)+"%";
        }
        public static bool CanEdit() => false;
        public static void Apply(Dictionary<string,string> settings) => throw new InvalidOperationException("刀系锻造的这组状态仅供查看。");
    }
}
