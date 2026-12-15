using System;
using HarmonyLib;
using UnityEngine;

namespace MaryBladeForge
{
    internal static class SeaxMotion
    {
        private const string Item = "maryBladeSeax";
        private const string Visual = "MarySeaxVisual";
        private static bool failed;

        internal static void Install(Harmony harmony)
        {
            if (GameManager.IsDedicatedServer) return;
            var entry = AccessTools.Method(typeof(ItemActionDynamicMelee), nameof(ItemActionDynamicMelee.ExecuteAction),
                new[] { typeof(ItemActionData), typeof(bool) });
            if (entry == null) return;
            harmony.Patch(entry,
                prefix: new HarmonyMethod(typeof(SeaxMotion), nameof(Before)),
                postfix: new HarmonyMethod(typeof(SeaxMotion), nameof(After)));
        }

        private struct Start
        {
            internal Transform Held;
            internal float OldStamp;
            internal bool Heavy;
        }

        private static void Before(ItemActionData _actionData, bool _bReleased, out Start __state)
        {
            __state = default(Start);
            // Input, animation acceptance and hit testing all remain stock. Only
            // the local weapon's generated decoration gets these small pose accents.
            if (failed) return;
            try
            {
                if (_bReleased || !(_actionData is ItemActionDynamicMelee.ItemActionDynamicMeleeData data) ||
                    data.Attacking || !(data.invData?.holdingEntity is EntityPlayerLocal) ||
                    !string.Equals(data.invData.item?.GetItemName(), Item, StringComparison.Ordinal)) return;
                __state.Held = data.invData.model;
                __state.OldStamp = data.lastUseTime;
                __state.Heavy = data.indexInEntityOfAction == 1;
            }
            catch (Exception error)
            {
                __state = default(Start);
                DisableMotion(error);
            }
        }

        private static void After(ItemActionData _actionData, Start __state)
        {
            if (failed) return;
            try
            {
                if (__state.Held == null ||
                    !(_actionData is ItemActionDynamicMelee.ItemActionDynamicMeleeData data) ||
                    !data.Attacking || !data.HasExecuted || data.IsHarvesting || data.lastUseTime == __state.OldStamp)
                    return;
                foreach (var node in __state.Held.GetComponentsInChildren<Transform>(true))
                {
                    if (node == null || !string.Equals(node.name, Visual, StringComparison.Ordinal)) continue;
                    var player = node.GetComponent<SeaxPosePlayer>();
                    if (player == null) player = node.gameObject.AddComponent<SeaxPosePlayer>();
                    player.StartPose(__state.Heavy, data.lastUseTime);
                    return;
                }
            }
            catch (Exception error) { DisableMotion(error); }
        }
        private static void DisableMotion(Exception error)
        {
            if (failed) return;
            failed = true;
            Debug.LogWarning("[MaryBladeForge] Seax visual motion disabled; native actions unchanged: " + error.GetType().Name);
        }
    }

    public sealed class SeaxPosePlayer : MonoBehaviour
    {
        private Quaternion baseline;
        private bool active, heavy;
        private float startTimestamp;

        internal void StartPose(bool isHeavy, float timestamp)
        {
            if (!active) baseline = transform.localRotation;
            heavy = isHeavy;
            startTimestamp = timestamp;
            active = true;
            enabled = true;
        }

        private void LateUpdate()
        {
            if (!active) return;
            float elapsed = Time.time - startTimestamp;
            if (elapsed < 0f || elapsed >= SeaxPose.Duration(heavy))
            {
                enabled = false; // OnDisable restores the original bind pose.
                return;
            }
            var pose = SeaxPose.Evaluate(heavy, elapsed);
            transform.localRotation = baseline * Quaternion.Euler((float)pose.Tilt, 0f, (float)pose.Roll);
        }

        private void OnDisable()
        {
            if (!active) return;
            transform.localRotation = baseline;
            active = false;
        }
    }
}
