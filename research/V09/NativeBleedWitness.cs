using System;

namespace BladeForgeButcherResearch
{
    // Offline build witness, NOT registered. Its caller must prove the precise native
    // EntityStats.UpdateNPCStatsOverTime -> DamageEntity event and a nonmixed
    // buff episode before using either reading. No damage or CVar is modified.
    internal static class NativeBleedWitness
    {
        internal readonly struct Before
        {
            internal readonly World World;
            internal readonly EntityPlayerLocal Owner;
            internal readonly EntityAlive Target;
            internal readonly BuffValue Buff;
            internal readonly int SourceId;
            internal readonly int Health;
            internal Before(World w,EntityPlayerLocal p,EntityAlive t,BuffValue buff) {
                World=w; Owner=p; Target=t; Buff=buff; SourceId=buff.InstigatorId; Health=t.Health;
            }
        }

        internal static Before ObserveBefore(World w,EntityPlayerLocal p,EntityAlive t,DamageSource d)
        {
            if(GameManager.IsDedicatedServer||w==null||p==null||t==null||t is EntityPlayer||
               p.isEntityRemote||t.isEntityRemote||t.Health<=0||d==null||
               !ReferenceEquals(GameManager.Instance?.World,w)||!ReferenceEquals(w.GetPrimaryPlayer(),p)||
               !ReferenceEquals(w.GetEntity(t.entityId),t)||!ReferenceEquals(w.GetEntity(p.entityId),p))
                return default;
            var current=t.Buffs?.GetBuff("buffInjuryBleeding");
            if(current==null||current.BuffClass==null||current.InstigatorId!=p.entityId||
               !ReferenceEquals(d.BuffClass,current.BuffClass))return default;
            return new Before(w,p,t,current);
        }

        internal static int ObserveHealthLoss(in Before before,World w,EntityPlayerLocal p,EntityAlive t)
        {
            if(before.Health<=0||w==null||p==null||t==null||p.isEntityRemote||t.isEntityRemote||
               !ReferenceEquals(w,before.World)||!ReferenceEquals(p,before.Owner)||!ReferenceEquals(t,before.Target)||
               !ReferenceEquals(GameManager.Instance?.World,w)||!ReferenceEquals(w.GetEntity(t.entityId),t)||
               !ReferenceEquals(w.GetEntity(p.entityId),p))return 0;
            var current=t.Buffs?.GetBuff("buffInjuryBleeding");
            if(current==null||!ReferenceEquals(current,before.Buff)||current.InstigatorId!=before.SourceId||
               current.InstigatorId!=p.entityId)return 0;
            return Math.Max(0,before.Health-Math.Max(0,t.Health));
        }
    }
}
