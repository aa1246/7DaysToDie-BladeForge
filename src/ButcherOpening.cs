using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Reflection;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    internal static class ButcherOpening
    {
        static readonly Stopwatch time=Stopwatch.StartNew();
        static readonly ConditionalWeakTable<EntityPlayerLocal,Clock> cooldowns=new();
        [ThreadStatic] static Ticket active;
        internal static bool Enabled{get;private set;}
        [ThreadStatic] static EntityPlayerLocal ranged;
        internal static EntityPlayerLocal Ranged=>ranged;

        internal static bool TryInstall(bool wild,bool hit)
        {
            if(!wild||!hit)return false;
            var shot=typeof(ItemActionRanged).GetMethod("fireShot",new[]{typeof(int),
                typeof(ItemActionRanged.ItemActionDataRanged),typeof(bool).MakeByRefType()});
            var arrow=typeof(ProjectileMoveScript).GetMethod("checkCollision",Type.EmptyTypes);
            if(!Pinned(shot,"ece2c35221b1b2d2063941f6250f079df4b64661a9236bf1fd6ad82ef246e4d3")||!Pinned(arrow,"1c22c2a40a2cfef1715e921d16a1e4a130a141969de2925c4a56ee29b3754490"))return false;
            var h=new Harmony("aa1246.mary.bladeforge.butcher.v01");
            HarmonyMethod Hook(string n)=>new HarmonyMethod(typeof(ButcherOpening),n);
            try {
                h.Patch(shot,prefix:Hook(nameof(BeginShot)),finalizer:Hook(nameof(EndRanged)));
                h.Patch(arrow,prefix:Hook(nameof(BeginProjectile)),finalizer:Hook(nameof(EndRanged)));
                return Enabled=true;
            }catch(Exception){h.UnpatchSelf();return false;}
        }

        static bool Pinned(MethodInfo m,string expected)
        {
            var il=m?.GetMethodBody()?.GetILAsByteArray();
            if(il==null)return false;
            using var hash=SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(il)).Replace("-","").ToLowerInvariant()==expected;
        }

        static void OpenRanged(EntityPlayerLocal p,out EntityPlayerLocal previous)
        {
            previous=ranged;ranged=null;
            if(active!=null){active.Noise=true;return;}
            if(previous==null&&p!=null&&ButcherBloodBreath.IsLocal(p))ranged=p;
        }
        static void BeginShot(ItemActionRanged.ItemActionDataRanged __1,out EntityPlayerLocal __state)
            =>OpenRanged(__1?.invData?.holdingEntity as EntityPlayerLocal,out __state);
        static void BeginProjectile(ProjectileMoveScript __instance,out EntityPlayerLocal __state)
        {
            var p=__instance.firingEntity as EntityPlayerLocal;
            OpenRanged(p!=null&&__instance.ProjectileOwnerID==p.entityId&&
                __instance.itemActionProjectile!=null&&__instance.itemActionProjectile.Explosion.ParticleIndex<=0?p:null,
                out __state);
        }
        static Exception EndRanged(EntityPlayerLocal __state,Exception __exception)
        {ranged=__state;return __exception;}

        internal sealed class Clock {internal long Next;}
        internal sealed class Ticket
        {
            internal World World;
            internal EntityAlive Animal;
            internal EntityPlayerLocal Player;
            internal DamageSource Source;
            internal ButcherOpeningAnimal First;
            internal Clock Cooldown;
            internal int Health,Extra,Calls;
            internal long At;
            internal bool Noise;
        }

        static bool StockAnimal(EntityAlive animal)=>
            animal.EntityClass.entityClassName is "animalStag" or "animalDoe" or "animalRabbit" or "animalChicken" or
                "animalBoar" or "animalWolf" or "animalCoyote" or "animalMountainLion" or "animalBear";

        internal static Ticket Start(EntityPlayerLocal player,Entity victim,DamageSource source,int strength)
        {
            if(!Enabled)return null;
            if(active!=null){
                if(ReferenceEquals(active.Animal,victim))active.Noise=true;
                return null;
            }
            if(strength<=0||player==null||!ButcherBloodBreath.IsLocal(player)||
                victim is not EntityAlive animal||animal is EntityPlayer||animal.isEntityRemote||
                !animal.EntityClass.bIsAnimalEntity||!StockAnimal(animal)||animal.Health<=0||animal.IsDead()||
                source?.GetType()!=typeof(DamageSourceEntity)||source.GetSource()!=EnumDamageSource.External||
                source.BuffClass!=null||source.CreatorEntityId>=0||source.getEntityId()!=player.entityId)return null;
            var world=GameManager.Instance?.World;
            var first=ButcherWildOrigin.Opening(world,animal);
            if(first==null)return null;
            var cd=cooldowns.GetValue(player,_=>new Clock());
            long now=time.ElapsedMilliseconds;
            int extra=ButcherOpeningRules.Extra(strength,now,cd.Next,
                player.Progression?.GetProgressionValue("perkMaryBladeButcher01")?.Level==1);
            if(!first.Begin())return null;
            return active=new Ticket{World=world,Player=player,Animal=animal,Source=source,First=first,Cooldown=cd,
                At=now,Health=animal.Health,Extra=extra};
        }
        internal static void Observe(EntityAlive target,DamageSource source)
        {
            var t=active;
            if(t==null||!ReferenceEquals(t.Animal,target))return;
            if(++t.Calls!=1||!ReferenceEquals(t.Source,source))t.Noise=true;
        }
        internal static void Finish(Ticket t,bool returned,int result)
        {
            if(t==null)return;
            if(ReferenceEquals(t,active))active=null;
            bool uncertain=true;
            bool confirmed=false;
            try {
                uncertain=!returned||t.Noise||t.Calls!=1||!ButcherBloodBreath.IsLocal(t.Player)||
                    !ReferenceEquals(GameManager.Instance?.World,t.World);
                confirmed=!uncertain&&result>0&&t.Animal.Health<t.Health;
                if(confirmed&&t.Extra>0)t.Cooldown.Next=t.At+ButcherOpeningRules.CooldownMs;
            }finally {t.First.Finish(confirmed,uncertain);}
        }
    }
}
