using System;
using HarmonyLib;
using UnityEngine;

namespace MaryBladeForge
{
    internal static class SeaxMotion
    {
        private static bool failed;
        private static readonly System.Collections.Generic.HashSet<string> started=new(StringComparer.Ordinal);

        internal static void Install(Harmony harmony)
        {
            if (GameManager.IsDedicatedServer) return;
            var entry = AccessTools.Method(typeof(ItemActionDynamicMelee), nameof(ItemActionDynamicMelee.ExecuteAction),
                new[] { typeof(ItemActionData), typeof(bool) });
            if (entry == null){Debug.LogError("[MaryBladeForge] custom motion hook unavailable: original melee entry missing.");return;}
            harmony.Patch(entry,
                prefix: new HarmonyMethod(typeof(SeaxMotion), nameof(Before)),
                postfix: new HarmonyMethod(typeof(SeaxMotion), nameof(After)));
        }

        private struct Start
        {
            internal Transform Held;
            internal float OldStamp;
            internal bool Heavy, Tanto, Clearing, Bowie, Kukri, Tang;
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
                    data.Attacking || !(data.invData?.holdingEntity is EntityPlayerLocal)) return;
                var id = data.invData.item?.GetItemName();
                bool tanto = string.Equals(id, SeaxAppearance.TantoName, StringComparison.Ordinal);
                bool clearing = string.Equals(id, SeaxAppearance.ClearingName, StringComparison.Ordinal);
                bool bowie = string.Equals(id, SeaxAppearance.BowieName, StringComparison.Ordinal);
                bool kukri = string.Equals(id, SeaxAppearance.KukriName, StringComparison.Ordinal);
                bool tang = string.Equals(id, SeaxAppearance.TangName, StringComparison.Ordinal);
                if (!tanto && !clearing && !bowie && !kukri && !tang && !string.Equals(id, SeaxAppearance.ItemName, StringComparison.Ordinal)) return;
                __state.Tanto = tanto;
                __state.Clearing = clearing;
                __state.Bowie = bowie;
                __state.Kukri = kukri;
                __state.Tang = tang;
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
                var holder = __state.Held.GetComponent<SeaxHeldMotion>();
                var player = holder != null ? holder.Player : null;
                if (player != null && player.gameObject.activeInHierarchy)
                {
                    player.StartPose(__state.Heavy, __state.Tanto, data.lastUseTime,
                        __state.Clearing, __state.Bowie, __state.Kukri, __state.Tang);
                    string key=data.invData.item?.GetItemName()+(__state.Heavy?":heavy":":light");
                    if(started.Add(key))Debug.Log("[MaryBladeForge] custom visual pose started "+key);
                }
            }
            catch (Exception error) { DisableMotion(error); }
        }
        private static void DisableMotion(Exception error)
        {
            if (failed) return;
            failed = true;
            Debug.LogWarning("[MaryBladeForge] custom blade visual motion disabled; native actions unchanged: " + error.GetType().Name);
        }
    }

    // Owned by the stock held instance: released automatically with it, no world cache.
    public sealed class SeaxHeldMotion : MonoBehaviour
    {
        [SerializeField] private SeaxPosePlayer player;
        internal SeaxPosePlayer Player => player;

        internal static void Bind(GameObject root, GameObject decoration)
        {
            var pose = decoration.GetComponent<SeaxPosePlayer>();
            if (pose == null)
            {
                pose = decoration.AddComponent<SeaxPosePlayer>();
                pose.enabled = false;
            }
            var holder = root.GetComponent<SeaxHeldMotion>();
            if (holder == null) holder = root.AddComponent<SeaxHeldMotion>();
            holder.player = pose;
        }
    }

    public sealed class SeaxPosePlayer : MonoBehaviour
    {
        private Quaternion baseline;
        private bool active, heavy, tanto, clearing, bowie, kukri, tang;
        private float startTimestamp;

        internal void StartPose(bool isHeavy, bool isTanto, float timestamp, bool isClearing = false, bool isBowie = false, bool isKukri = false, bool isTang = false)
        {
            if (!active) baseline = transform.localRotation;
            heavy = isHeavy;
            tanto = isTanto;
            clearing = isClearing;
            bowie = isBowie;
            kukri = isKukri;
            tang = isTang;
            startTimestamp = timestamp;
            active = true;
            enabled = true;
        }

        private void LateUpdate()
        {
            if (!active) return;
            float elapsed = Time.time - startTimestamp;
            if (elapsed < 0f || elapsed >= SeaxPose.Duration(heavy, tanto, clearing, bowie, kukri, tang))
            {
                enabled = false; // OnDisable restores the original bind pose.
                return;
            }
            var pose = SeaxPose.Evaluate(heavy, elapsed, tanto, clearing, bowie, kukri, tang);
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
