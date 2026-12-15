using System.Collections.Generic;

namespace MaryBladeForge.ClearingMachete
{
    // Offline game policy only. Input is the host's ordered, already
    // validated contacts from one native swing; this is not hit detection.
    internal readonly struct Contact
    {
        internal readonly int Entity;
        internal readonly bool HostileNpc, Alive, NativeVisible;
        internal Contact(int entity, bool hostileNpc, bool alive, bool nativeVisible)
        { Entity = entity; HostileNpc = hostileNpc; Alive = alive; NativeVisible = nativeVisible; }
        internal bool Eligible => Entity > 0 && HostileNpc && Alive && NativeVisible;
    }

    internal readonly struct Secondary
    {
        internal readonly int Entity;
        internal readonly float DamageScale;
        internal bool Exists => Entity > 0;
        internal bool AllowExtraEffects => false;
        internal Secondary(int entity) { Entity = entity; DamageScale = .35f; }
    }

    internal static class SweepPolicy
    {
        // The holder binds this state to one authenticated player-life/session.
        // A new owner or life uses a fresh state, never a client-supplied ID.
        internal static Secondary TryReserve(ref ulong lastProcessedSwing, ulong nativeSwingSequence,
            bool nativeHeavy, bool isClearingMachete, Contact primary, IReadOnlyList<Contact> orderedDistinctOverlaps)
        {
            if (nativeSwingSequence == 0 || nativeSwingSequence <= lastProcessedSwing
                || !isClearingMachete || !nativeHeavy || !primary.Eligible)
                return default;
            // One decision per native hit. A second callback doesn't earn
            // another target; finding nothing isn't a reason to retry the roll.
            lastProcessedSwing = nativeSwingSequence;
            if (orderedDistinctOverlaps == null)
                return default;
            for (var i=0; i<orderedDistinctOverlaps.Count; i++)
            {
                var contact=orderedDistinctOverlaps[i];
                if (contact.Entity != primary.Entity && contact.Eligible)
                    return new Secondary(contact.Entity);
            }
            return default;
        }
    }
}
