using System;
using System.Collections.Generic;

internal enum DamageKind { Unknown, DirectMelee, Ranged, Periodic, Trap }
internal enum VictimKind { Unknown, HostileZombie, FriendlyZombie, Animal, Player }
internal enum Outcome { Rejected, Duplicate, Cooldown, NoRoom, Restored }

// Input can only be built by a future host-side game adapter, never deserialized from clients.
internal readonly record struct DeathSignal(
    Guid Save, Guid Death, string StableKillerId, long ConfirmedAtMs, DamageKind Damage,
    VictimKind Victim, bool HostConfirmedDeath, bool AliveToDead, bool AuthenticatedKiller,
    bool LocalSimulationOnly, bool KnowsVolume, bool SelfAttributed);

internal interface IStamina
{
    // Adapter must operate synchronously on the host game thread. Return actual new stamina delta.
    // A failed grant (zero) must leave native player state unchanged.
    float RestoreAtMost(string stablePlayerId, float amount);
}

internal sealed class BreathAfterKill
{
    public const long CooldownMs = 6000, MaxEventAgeMs = 3000;
    public const float StaminaAmount = 12;
    private readonly Guid save;
    private readonly IStamina stamina;
    private readonly object gate = new();
    private readonly Dictionary<string,long> next = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid,long> received = new();
    private readonly Queue<(Guid Death,long DropAfter)> expiry = new();
    private long latestNow = -1;

    public BreathAfterKill(Guid save, IStamina stamina)
    {
        if (save == Guid.Empty) throw new ArgumentException("Need authoritative world identity", nameof(save));
        this.save=save;
        this.stamina=stamina??throw new ArgumentNullException(nameof(stamina));
    }

    public Outcome Confirm(DeathSignal e,long serverNowMs)
    {
        if (e.Save != save || e.Death == Guid.Empty || string.IsNullOrWhiteSpace(e.StableKillerId)
            || !e.HostConfirmedDeath || !e.AliveToDead || !e.AuthenticatedKiller || e.LocalSimulationOnly
            || !e.KnowsVolume || !e.SelfAttributed || e.Victim != VictimKind.HostileZombie
            || e.Damage != DamageKind.DirectMelee || e.ConfirmedAtMs < 0 || serverNowMs < e.ConfirmedAtMs
            || serverNowMs > long.MaxValue-CooldownMs || serverNowMs-e.ConfirmedAtMs > MaxEventAgeMs)
            return Outcome.Rejected;
        lock (gate)
        {
            if (serverNowMs < latestNow) return Outcome.Rejected;
            latestNow=serverNowMs;
            while (expiry.Count>0 && expiry.Peek().DropAfter < serverNowMs)
                received.Remove(expiry.Dequeue().Death);
            if (!received.TryAdd(e.Death,serverNowMs+MaxEventAgeMs)) return Outcome.Duplicate;
            expiry.Enqueue((e.Death,serverNowMs+MaxEventAgeMs));
            if (next.TryGetValue(e.StableKillerId,out var available) && serverNowMs < available)
                return Outcome.Cooldown;
            // Reserve before calling the native adapter. Reentrant or failed callbacks may not duplicate
            // a grant or squeeze an extra one into this player's cooldown.
            next[e.StableKillerId]=serverNowMs+CooldownMs;
            var restored=stamina.RestoreAtMost(e.StableKillerId,StaminaAmount);
            if (!float.IsFinite(restored) || restored < 0 || restored > StaminaAmount)
                throw new InvalidOperationException("Native stamina adapter violated restore cap");
            if (restored>0) return Outcome.Restored;
            next.Remove(e.StableKillerId);
            return Outcome.NoRoom;
        }
    }
}
