using System;
using UnityEngine;

namespace BladeForgeButcherResearch
{
    // Diagnostics only. No polling, packet, player tracking or gameplay change.
    internal static class ButcherSessionStatus
    {
        internal const string Build = "v0.9.0-rc.43";
        internal static bool EntityGuestReady,MeatGuestReady;
        static bool guestV, guestVI, guestSet;

        internal static void Install(bool v, bool vi, bool set)
        {
            guestV = v;
            guestVI = vi;
            guestSet = set;
            bool dedicated = GameManager.IsDedicatedServer;
            Debug.Log($"[MaryBladeForge] {Build}; process={(dedicated ? "dedicated-server" : "client")}; V-hook={v}; VI-hook={vi}; set-hook={set}; set-held={ButcherMeal.HeldHook}; set-inventory={ButcherMeal.InstantHook}; VII-action={ButcherCombo.Enabled}; VII-slot={ButcherCombo.SlotHookEnabled}");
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
                bool mealRemote=ButcherMeal.HostEnablesRemote(ButcherMeal.RemoteRules);
                Debug.Log($"[MaryBladeForge] {Build} guest rules: III-map={Result(ButcherMapMultiplayer.Enabled, ButcherMeal.HostEnablesRemote(ButcherMapMultiplayer.Marker))}; II={Result(ButcherContinueBleed.Enabled && ButcherCombo.Enabled, ButcherMeal.HostEnablesRemote(ButcherContinueBleed.Marker))}; III-wild={Result(MeatGuestReady && ButcherEntityMultiplayer.Enabled, ButcherMeal.HostEnablesRemote(ButcherEntityMultiplayer.MeatMarker))}; III-entity={Result(EntityGuestReady && ButcherEntityMultiplayer.Enabled, ButcherMeal.HostEnablesRemote(ButcherEntityMultiplayer.Marker))}; V={Result(guestV, ButcherMeal.HostEnablesRemote(ButcherBreathMultiplayer.Credit))}; VI={Result(guestVI, ButcherMeal.HostEnablesRemote(ButcherRetreatRemote.Rules))}; VII={Result(ButcherCombo.Enabled && ButcherCombo.SlotHookEnabled, ButcherMeal.HostEnablesRemote(ButcherCombo.RemoteRules))}; set={Result(guestSet, mealRemote)}; set-held={Result(ButcherMeal.HeldHook, mealRemote)}; set-inventory={Result(ButcherMeal.InstantHook, mealRemote)}");
            }
            catch (Exception ex) { Debug.LogWarning("[MaryBladeForge] Could not read guest rule status: " + ex.Message); }
        }

        internal static string Result(bool installed, bool fromHost) =>
            !installed ? "local-hook-unavailable" : fromHost ? "rules-loaded" : "host-rules-not-loaded";
    }
}
