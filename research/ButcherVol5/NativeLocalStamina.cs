using System;

// Source-compatibility sample only. Not registered with Harmony or ModInfo.
internal sealed class NativeLocalStamina : IStamina
{
    private readonly string boundActor;
    private readonly EntityPlayerLocal boundPlayer;
    private readonly int hostThread;
    public NativeLocalStamina(string trustedStableActorId, EntityPlayerLocal trustedPrimaryPlayer)
    {
        if (string.IsNullOrWhiteSpace(trustedStableActorId) || trustedPrimaryPlayer == null)
            throw new ArgumentException("Primary local player not bound");
        boundActor=trustedStableActorId;
        boundPlayer=trustedPrimaryPlayer;
        hostThread=Environment.CurrentManagedThreadId;
    }

    public float RestoreAtMost(string stablePlayerId,float amount)
    {
        // Never assume a remote client's stamina authority or dedicated-server replication.
        if (Environment.CurrentManagedThreadId!=hostThread || GameManager.IsDedicatedServer ||
            !ConnectionManager.Instance.IsServer || stablePlayerId!=boundActor || boundPlayer.isEntityRemote ||
            boundPlayer.IsDead()) return 0;
        var world=GameManager.Instance?.World;
        if (world==null || world.IsEditor() || !ReferenceEquals(world.GetPrimaryPlayer(),boundPlayer)) return 0;
        var before=boundPlayer.Stamina;
        var max=boundPlayer.GetMaxStamina();
        var target=StaminaMath.Target(before,max,amount);
        if (!(target>before)) return 0;
        boundPlayer.Stamina=target;
        return boundPlayer.Stamina-before;
    }
}
