using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // Exact live objects only. No saved records, ID history, or periodic work.
    internal static class ButcherWildOrigin
    {
        sealed class Origin
        {
            internal readonly World World;
            internal readonly int Id;
            internal readonly ButcherOpeningAnimal FirstHit=new();
            internal Origin(World world,int id){World=world;Id=id;}
        }
        static readonly ConditionalWeakTable<EntityAlive,Origin> origins=new();
        const BindingFlags Flags=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        const string Id="aa1246.mary.bladeforge.v09.wild-origin";

        internal static bool TryInstall()
        {
            var spawn=typeof(SpawnManagerBiomes).GetMethods(Flags).Where(m=>m.Name=="OnEntitySpawned"&&m.ReturnType==typeof(void)&&m.GetParameters() is ParameterInfo[] p&&
                p.Length==3&&p[0].Name=="_entity"&&typeof(Entity).IsAssignableFrom(p[0].ParameterType)&&
                p[1].Name=="_masterChunkKey"&&p[2].Name=="_biomeIdHash").ToArray();
            var remove=typeof(World).GetMethods(Flags).Where(m=>m.Name=="RemoveEntityFromMap"&&m.ReturnType==typeof(void)&&m.GetParameters() is ParameterInfo[] p&&
                p.Length==2&&p[0].Name=="_entity"&&typeof(Entity).IsAssignableFrom(p[0].ParameterType)&&
                p[1].Name=="_reason"&&p[1].ParameterType.IsEnum).ToArray();
            if(spawn.Length!=1||remove.Length!=1||!Matches(spawn[0],"341b37a8b29ce4806d03e4275f3a1875f96ecf7a6a72c2ebdd2e4f33d8920487")||!Matches(remove[0],"d38879e5fee6b82451cc8df59e916859f8822d45975d1f36523ad56ad5a8c846"))return false;
            var h=new Harmony(Id);
            try {
                h.Patch(spawn[0],postfix:new HarmonyMethod(typeof(ButcherWildOrigin),nameof(AfterSpawn)));
                h.Patch(remove[0],prefix:new HarmonyMethod(typeof(ButcherWildOrigin),nameof(BeforeRemoval)));
                return true;
            }
            catch(Exception){h.UnpatchSelf();return false;}
        }

        static bool Matches(MethodBase method,string expected)
        {
            var bytes=method.GetMethodBody()?.GetILAsByteArray();
            if(bytes==null)return false;
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()==expected;
        }

        static void AfterSpawn(SpawnManagerBiomes __instance,Entity __0)
        {
            try {
                var world=GameManager.Instance?.World;
                if(world==null||!ReferenceEquals(world,__instance?.world)||__0 is not EntityAlive animal||animal is EntityPlayer||
                    !OriginalBiomeInstance.CanObserve(ConnectionManager.Instance?.IsServer==true,
                        world.IsRemote(),world.IsEditor(),animal.isEntityRemote,animal.EntityClass?.bIsAnimalEntity==true,
                        !animal.IsDead(),animal.GetSpawnerSource()==EnumSpawnerSource.Biome,animal.entityId))return;
                // Repeated notification for this exact native instance must not
                // restore a consumed first hit. No per-ID history is saved.
                OriginalBiomeInstance.Remember(origins,animal,_=>new Origin(world,animal.entityId));
            }catch(Exception){}
        }

        static void BeforeRemoval(Entity __0)
        {
            if(__0 is EntityAlive animal)origins.Remove(animal);
        }

        internal static bool Verified(World world,EntityAlive animal)=>Find(world,animal)!=null;

        static Origin Find(World world,EntityAlive animal)=>
            world!=null&&animal!=null&&origins.TryGetValue(animal,out var origin)&&
            OriginalBiomeInstance.SameGeneration(world,origin.World,world.GetEntity(animal.entityId),animal,
                origin.Id,animal.entityId)?origin:null;

        internal static ButcherOpeningAnimal Opening(World world,EntityAlive animal)=>Find(world,animal)?.FirstHit;
    }
}
