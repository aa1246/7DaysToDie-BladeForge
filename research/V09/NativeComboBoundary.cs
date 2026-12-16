using System;
namespace BladeForgeButcherResearch {
    // Bridge for the exact original ItemActionAttack.Hit -> DamageEntity call,
    // never a global damage listener. Deployment must independently establish
    // same accepted swing, primary (not graze/sweep), direct route, knife family,
    // zombie classification and pre-conditional base power. No self-registration.
    internal static class NativeComboBoundary {
        internal sealed class Pending {
            internal World World; internal EntityPlayerLocal Actor; internal EntityAlive Zombie;
            internal DamageSource Source; internal int Health;
            internal ComboTransaction.Ticket Ticket;
        }
        internal static Pending AtNativeCall(ComboTransaction policy, World world,
            EntityPlayerLocal actor, EntityAlive target, DamageSource source,
            Guid worldKey, Guid actorKey, Guid zombieInstance, long swing, long time,
            bool heavy,bool book,bool knife,bool hostileZombie,bool validatedPrimaryAndDirect,
            int originalPower,int basePower,int appliedConditionalBp) {
            // Exact stock single-player candidate only. A server needs independent
            // authenticated attacker and authoritative health-write proof.
            if(GameManager.IsDedicatedServer||policy==null||world==null||actor==null||target==null||
               target is EntityPlayer||actor.isEntityRemote||target.isEntityRemote||
               !(source is DamageSourceEntity)||target.Health<=0||
               !ReferenceEquals(GameManager.Instance?.World,world)||!ReferenceEquals(world.GetPrimaryPlayer(),actor)||
               !ReferenceEquals(world.GetEntity(actor.entityId),actor)||!ReferenceEquals(world.GetEntity(target.entityId),target))
                return null;
            var t=policy.Plan(worldKey,actorKey,zombieInstance,swing,time,heavy,originalPower,basePower,
                appliedConditionalBp,true,book,knife,hostileZombie,validatedPrimaryAndDirect);
            return t==null?null:new Pending{World=world,Actor=actor,Zombie=target,
                Source=source,Health=target.Health,Ticket=t};
        }
        internal static int OriginalArgument(Pending p,int original)=>p?.Ticket.Strength??original;
        internal static bool AfterOriginal(ComboTransaction policy,Pending p,DamageSource source,
            EntityAlive target,bool originalReturned) {
            if(p==null)return false;
            bool match=originalReturned&&ReferenceEquals(p.Zombie,target)&&ReferenceEquals(p.Source,source)&&
                !target.isEntityRemote&&!p.Actor.isEntityRemote&&ReferenceEquals(GameManager.Instance?.World,p.World)&&
                ReferenceEquals(p.World.GetPrimaryPlayer(),p.Actor)&&
                ReferenceEquals(p.World.GetEntity(p.Actor.entityId),p.Actor)&&
                ReferenceEquals(p.World.GetEntity(target.entityId),target);
            return policy.Finish(p.Ticket,match,match?Math.Max(0,p.Health-Math.Max(0,target.Health)):0);
        }
    }
}
