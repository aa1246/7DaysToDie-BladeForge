using System;

namespace BladeForgeButcherResearch
{
    // Compile-only counterpart to NativeOpeningRoutes. Not a hook and not packaged.
    // Passing a matching target/source does not prove attack attribution; the host
    // caller must independently certify direct, native, ordered local damage.
    internal static class NativeHpObservation
    {
        internal readonly struct Baseline
        {
            internal readonly World World;
            internal readonly EntityPlayerLocal Owner;
            internal readonly EntityAlive Target;
            internal readonly DamageSource Source;
            internal readonly int Before;
            internal Baseline(World w,EntityPlayerLocal p,EntityAlive t,DamageSource source) {
                World=w;Owner=p;Target=t;Source=source;Before=t.Health;
            }
        }
        internal static Baseline ReadBefore(World w,EntityPlayerLocal p,EntityAlive t,DamageSource source)
        {
            if (GameManager.IsDedicatedServer||w==null||p==null||t==null||t is EntityPlayer||p.isEntityRemote||
                t.isEntityRemote||source==null||source is not DamageSourceEntity||t.Health<=0||
                !ReferenceEquals(GameManager.Instance?.World,w)||!ReferenceEquals(w.GetPrimaryPlayer(),p))return default;
            return new Baseline(w,p,t,source);
        }
        internal static int ObserveLocalDelta(in Baseline old,World w,EntityPlayerLocal p,EntityAlive t,DamageSource source)
        {
            if (old.Before<=0||p==null||t==null||t.isEntityRemote||p.isEntityRemote||
               !ReferenceEquals(old.World,w)||!ReferenceEquals(old.Owner,p)||!ReferenceEquals(old.Target,t)||
               !ReferenceEquals(old.Source,source)||!ReferenceEquals(GameManager.Instance?.World,w)||
               !ReferenceEquals(w.GetPrimaryPlayer(),p))return 0;
            return Math.Max(0,old.Before-Math.Max(0,t.Health));
        }
    }
}
