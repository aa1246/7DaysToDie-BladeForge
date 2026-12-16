using System;
using System.Threading;

// Compile-only observer for an isolated game test. No Harmony registration,
// damage writes, perk grant or network paths. One instance per test world.
internal sealed class NativeSwingObserver
{
    private long next;
    internal readonly struct Begin
    {
        internal readonly ItemActionDynamicMelee.ItemActionDynamicMeleeData Data;
        internal readonly EntityPlayerLocal Actor;
        internal readonly string Item;
        internal readonly int Phase;
        internal Begin(ItemActionDynamicMelee.ItemActionDynamicMeleeData data,
                       EntityPlayerLocal actor, string item)
        { Data=data; Actor=actor; Item=item; Phase=data.indexInEntityOfAction; }
    }

    internal static Begin Before(ItemActionData action, bool released, EntityPlayerLocal testWorldOwner)
    {
        if (released || GameManager.IsDedicatedServer || testWorldOwner == null ||
            !(action is ItemActionDynamicMelee.ItemActionDynamicMeleeData data) ||
            data.Attacking || data.IsHarvesting ||
            !ReferenceEquals(data.invData?.holdingEntity, testWorldOwner) ||
            (data.indexInEntityOfAction != 0 && data.indexInEntityOfAction != 1)) return default;
        var item=data.invData.item?.GetItemName();
        return string.IsNullOrEmpty(item) ? default : new Begin(data,testWorldOwner,item);
    }

    // Observed transition only; this is neither a confirmed hit nor proof of authority.
    // The isolated host harness must independently prove world and player exclusivity.
    internal long ObserveAccepted(in Begin before, ItemActionData action, EntityPlayerLocal testWorldOwner)
    {
        if (before.Data == null || testWorldOwner == null || !ReferenceEquals(before.Actor,testWorldOwner) ||
            !ReferenceEquals(before.Data,action) || !before.Data.Attacking ||
            !before.Data.HasExecuted || before.Data.IsHarvesting ||
            before.Data.indexInEntityOfAction != before.Phase ||
            !ReferenceEquals(before.Data.invData?.holdingEntity,testWorldOwner) ||
            !string.Equals(before.Data.invData.item?.GetItemName(),before.Item,StringComparison.Ordinal))
            return 0;
        var serial=Interlocked.Increment(ref next);
        return serial>0 ? serial : 0;
    }
}
