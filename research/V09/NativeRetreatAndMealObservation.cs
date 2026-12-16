using System;

namespace BladeForgeButcherResearch
{
    // This boundary is compile-checked but not auto-registered; registering a generic
    // OnDamage callback would make a direct zombie attack indistinguishable from replay.
    internal static class NativeRetreatAndMealObservation
    {
        internal readonly struct Hit
        {
            internal readonly World World;
            internal readonly EntityPlayerLocal Target;
            internal readonly EntityZombie Attacker;
            internal readonly DamageSource Source;
            internal readonly float Life, Maximum;
            internal Hit(World world, EntityPlayerLocal target,EntityZombie attacker,DamageSource source)
            {
                World=world; Target=target; Attacker=attacker; Source=source;
                Life=target.Stats.Health.Value; Maximum=target.Stats.Health.ModifiedMax;
            }
        }

        private static bool LocalState(World world,EntityPlayerLocal player) =>
            !GameManager.IsDedicatedServer&&world!=null&&player!=null&&!player.isEntityRemote&&
            ReferenceEquals(GameManager.Instance?.World,world)&&
            ReferenceEquals(world.GetPrimaryPlayer(),player)&&
            ReferenceEquals(world.GetEntity(player.entityId),player)&&player.Stats!=null;

        internal static Hit BeginHit(World world,EntityPlayerLocal target,EntityZombie attacker,
            DamageSource source,bool authorityForThisTransaction,bool provenSameDirectAttack)
        {
            if(!authorityForThisTransaction||!provenSameDirectAttack||!LocalState(world,target)||
               attacker==null||attacker.isEntityRemote||source is not DamageSourceEntity||
               source.BuffClass!=null||!ReferenceEquals(world.GetEntity(attacker.entityId),attacker)||
               !ReferenceEquals(attacker.GetAttackTarget(),target))return default;
            return new Hit(world,target,attacker,source);
        }

        internal static bool FinishHit(in Hit hit,World world,EntityPlayerLocal target,
            EntityZombie attacker,DamageSource source,RetreatAndMeal policy,Guid worldKey,
            Guid playerKey,long time,long sequence,bool authoritative,bool learned)
        {
            if(hit.Target==null||!authoritative||!LocalState(world,target)||
               !ReferenceEquals(hit.World,world)||!ReferenceEquals(hit.Target,target)||
               !ReferenceEquals(hit.Source,source)||!ReferenceEquals(hit.Attacker,attacker)||
               !ReferenceEquals(world.GetEntity(attacker.entityId),attacker))return false;
            return policy.ObserveZombieHit(worldKey,playerKey,time,sequence,true,learned,true,
                hit.Life,target.Stats.Health.Value,hit.Maximum,target.Stats.Health.ModifiedMax);
        }

        internal readonly struct Meal
        {
            internal readonly World World;
            internal readonly EntityPlayerLocal Player;
            internal readonly float Before, Maximum;
            internal Meal(World world,EntityPlayerLocal player)
            {
                World=world; Player=player; Before=player.Stats.Food.Value;
                Maximum=player.Stats.Food.ModifiedMax;
            }
        }
        internal static Meal BeginMeal(World world,EntityPlayerLocal player,
            bool authoritative,bool validatedNativeUseOfCookedMeat) =>
            authoritative&&validatedNativeUseOfCookedMeat&&LocalState(world,player)?new Meal(world,player):default;

        internal static float ComputeCompletedMealIncrement(in Meal meal,World world,
            EntityPlayerLocal player,RetreatAndMeal policy,Guid worldKey,Guid playerKey,long time,
            long sequence, bool authoritative,bool consumedOnce,int learnedVolumes)
        {
            if(meal.Player==null||!authoritative||!consumedOnce||!LocalState(world,player)||
               !ReferenceEquals(meal.World,world)||!ReferenceEquals(meal.Player,player)||
               meal.Maximum!=player.Stats.Food.ModifiedMax)return 0f;
            return policy.AdditionalMealFullness(worldKey,playerKey,time,sequence,true,true,
                learnedVolumes,player.Stats.Food.Value-meal.Before,meal.Maximum-player.Stats.Food.Value);
        }
    }
}
