using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;

namespace MaryBladeForge.Research
{
    // RESEARCH ONLY: no ModInfo, InitMod, automatic Harmony registration, damage or rewards.
    // An isolated fresh-save harness may explicitly choose to mount this observer.
    internal sealed class NativeBiomeObserver
    {
        private static NativeBiomeObserver active;
        private readonly World world;
        private readonly int thread;
        private readonly NativeInstanceFence<EntityAlive> seen;

        internal NativeBiomeObserver(World verifiedFreshSandboxWorld,int capacity)
        {
            world=verifiedFreshSandboxWorld??throw new ArgumentNullException(nameof(verifiedFreshSandboxWorld));
            thread=Environment.CurrentManagedThreadId;
            seen=new NativeInstanceFence<EntityAlive>(capacity);
        }

        // Method and handler must be registered explicitly by an isolated harness, not here.
        internal static bool TryDescribe(out MethodInfo source,out HarmonyMethod handler,out MethodInfo unload,out HarmonyMethod unloadHandler)
        {
            source=null; handler=null; unload=null; unloadHandler=null;
            var type=AccessTools.TypeByName("SpawnManagerBiomes");
            var flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
            var methods=type?.GetMethods(flags).Where(m=>m.Name=="OnEntitySpawned"&&m.ReturnType==typeof(void)&&IsSpawn(m)).ToArray();
            var removals=typeof(World).GetMethods(flags).Where(m=>m.Name=="RemoveEntityFromMap"&&m.ReturnType==typeof(void)&&IsRemove(m)).ToArray();
            if(methods==null||methods.Length!=1||removals.Length!=1)return false;
            source=methods[0];handler=new HarmonyMethod(typeof(NativeBiomeObserver),nameof(AfterBiomeSpawn));
            unload=removals[0];unloadHandler=new HarmonyMethod(typeof(NativeBiomeObserver),nameof(AfterMapRemoval));
            return true;
        }
        private static bool Whole(Type t) => t==typeof(int)||t==typeof(uint)||t==typeof(long)||t==typeof(ulong);
        private static bool IsSpawn(MethodInfo m)
        {
            var p=m.GetParameters();
            return p.Length==3&&p[0].Name=="_entity"&&typeof(Entity).IsAssignableFrom(p[0].ParameterType)&&
                p[1].Name=="_masterChunkKey"&&Whole(p[1].ParameterType)&&p[2].Name=="_biomeIdHash"&&Whole(p[2].ParameterType);
        }
        private static bool IsRemove(MethodInfo m)
        {
            var p=m.GetParameters();
            return p.Length==2&&p[0].Name=="_entity"&&typeof(Entity).IsAssignableFrom(p[0].ParameterType)&&p[1].Name=="_reason"&&p[1].ParameterType.IsEnum;
        }
        internal bool BindInHarness()
        {
            // Never implicitly replace an existing binding; it might be the same save reopening.
            return InHarnessWorld()&&Interlocked.CompareExchange(ref active,this,null)==null;
        }
        private bool InHarnessWorld()
        {
            return Environment.CurrentManagedThreadId==thread&&!GameManager.IsDedicatedServer&&
                ConnectionManager.Instance!=null&&ConnectionManager.Instance.IsServer&&
                ReferenceEquals(GameManager.Instance?.World,world)&&!world.IsEditor();
        }
        private static void AfterBiomeSpawn(Entity __0)
        {
            var observed=active;
            if(observed==null||!observed.InHarnessWorld()||!(__0 is EntityAlive alive)||alive.isEntityRemote||
                alive is EntityPlayer||alive.IsDead())return;
            // Merely observe exact objects in the normal biome callback. This is not a wild-animals
            // allowlist, neither does it qualify generic World.SpawnEntityInWorld or loaded data.
            observed.seen.TryRecord(alive.entityId,alive);
        }
        private static void AfterMapRemoval(Entity __0,World __instance)
        {
            var observed=active;
            if(observed==null||!observed.InHarnessWorld()||!ReferenceEquals(observed.world,__instance)||!(__0 is EntityAlive alive))return;
            observed.seen.MarkRemoved(alive.entityId,alive);
        }
        internal bool WasObservedInBiome(EntityAlive candidate)
        {
            return candidate!=null&&InHarnessWorld()&&!candidate.isEntityRemote&&seen.IsObserved(candidate.entityId,candidate);
        }
    }
}
