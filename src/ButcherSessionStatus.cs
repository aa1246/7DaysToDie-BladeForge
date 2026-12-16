using System;
using UnityEngine;

namespace BladeForgeButcherResearch
{
    // Diagnostics only. No polling, packet, player tracking or gameplay change.
    internal static class ButcherSessionStatus
    {
        internal const string Build = "v0.9.0-rc.16";
        static bool guestV, guestVI, guestSet;

        internal static void Install(bool v, bool vi, bool set)
        {
            guestV = v;
            guestVI = vi;
            guestSet = set;
            bool dedicated = GameManager.IsDedicatedServer;
            Debug.Log($"[MaryBladeForge] {Build}; process={(dedicated ? "dedicated-server" : "client")}; V-hook={v}; VI-hook={vi}; set-hook={set}");
            if (!dedicated) ModEvents.PlayerSpawnedInWorld.RegisterHandler(OnSpawn);
        }

        internal static void OnSpawn(ref ModEvents.SPlayerSpawnedInWorldData data)
        {
            if (!data.IsLocalPlayer) return;
            var world = GameManager.Instance?.World;
            if (world == null || world.IsEditor() || !world.IsRemote()) return;
            try
            {
                bool synced = WorldStaticData.AllConfigsReceivedAndLoaded();
                if (!synced)
                {
                    Debug.LogWarning($"[MaryBladeForge] {Build} guest rules: waiting for world configuration");
                    return;
                }
                Debug.Log($"[MaryBladeForge] {Build} guest rules: V={Result(guestV, ButcherMeal.HostEnablesRemote(ButcherBreathMultiplayer.Credit))}; VI={Result(guestVI, ButcherMeal.HostEnablesRemote(ButcherRetreatRemote.Rules))}; set={Result(guestSet, ButcherMeal.HostEnablesRemote(ButcherMeal.RemoteRules))}");
            }
            catch (Exception ex) { Debug.LogWarning("[MaryBladeForge] Could not read guest rule status: " + ex.Message); }
        }

        internal static string Result(bool installed, bool fromHost) =>
            !installed ? "local-hook-unavailable" : fromHost ? "rules-loaded" : "host-rules-not-loaded";
    }
}
