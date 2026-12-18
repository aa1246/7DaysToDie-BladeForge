using System;
using HarmonyLib;
using UnityEngine;

namespace BladeForgeButcherResearch
{
    // Original accepted attacks feed a bounded lane for the owning player.
    // The native buff still calculates weapon attack speed and shows its last
    // expiry; that visual timer is never used to refresh or age older layers.
    internal static class ButcherOpening
    {
        internal const string Boost="buffMaryBladeButcherAttackSpeed";
        internal const string RemoteRules="buffMaryBladeButcherOpeningRemoteV1";
        const string Book="perkMaryBladeButcher01";
        static readonly WeakReference<EntityPlayerLocal> Owner=new WeakReference<EntityPlayerLocal>(null);
        static readonly WeakReference<World> OwnerWorld=new WeakReference<World>(null);
        static readonly OpeningExpirations Live=new OpeningExpirations();
        internal static bool Enabled{get;private set;}

        internal static bool TryInstall()
        {
            var incoming=AccessTools.DeclaredMethod(typeof(NetPackageAddRemoveBuff),
                nameof(NetPackageAddRemoveBuff.ProcessPackage),new[]{typeof(World),typeof(GameManager)});
            if(incoming==null)return false;
            var h=new Harmony("aa1246.mary.bladeforge.butcher.attack-speed");
            HarmonyMethod Hook(string n)=>new HarmonyMethod(typeof(ButcherOpening),n);
            try
            {
                h.Patch(incoming,prefix:Hook(nameof(StockBuff)));
                if(!GameManager.IsDedicatedServer)
                {
                    var modify=AccessTools.DeclaredMethod(typeof(BuffClass),nameof(BuffClass.ModifyValue));
                    var detailed=AccessTools.DeclaredMethod(typeof(BuffClass),nameof(BuffClass.GetModifiedValueData));
                    if(modify==null||detailed==null)throw new MissingMethodException("native buff passive");
                    h.Patch(modify,prefix:Hook(nameof(ApplyNativeCount)));
                    h.Patch(detailed,prefix:Hook(nameof(ApplyNativeCount)));
                    ModEvents.PlayerSpawnedInWorld.RegisterHandler(OnSpawn);
                }
                return Enabled=true;
            }
            catch{h.UnpatchSelf();return false;}
        }

        static void OnSpawn(ref ModEvents.SPlayerSpawnedInWorldData data)
        {
            if(data.IsLocalPlayer)Reset();
        }

        static void Reset(){Owner.SetTarget(null);OwnerWorld.SetTarget(null);Live.Clear();}

        internal static bool StockBuff(NetPackageAddRemoveBuff __instance)=>
            !string.Equals(__instance?.buffName,Boost,StringComparison.OrdinalIgnoreCase)&&
            !string.Equals(__instance?.buffName,"buffMaryBladeButcherKillSpeed",StringComparison.OrdinalIgnoreCase);

        static bool Eligible(EntityPlayerLocal p)
        {
            if(!Enabled||p==null||p.isEntityRemote||p.IsDead()||p.world==null||p.world.IsEditor()||
               !ReferenceEquals(GameManager.Instance?.World,p.world)||
               !ReferenceEquals(p.world.GetPrimaryPlayer(),p)||
               p.Progression?.GetProgressionValue(Book)?.Level!=1)return false;
            return p.world.IsRemote()?ButcherMeal.HostEnablesRemote(RemoteRules):ConnectionManager.Instance?.IsServer==true;
        }

        internal static void Attack(EntityPlayerLocal p)
        {
            if(!Eligible(p)||p.Buffs==null)return;
            if(!Owner.TryGetTarget(out var old)||!ReferenceEquals(p,old)||
               !OwnerWorld.TryGetTarget(out var oldWorld)||!ReferenceEquals(p.world,oldWorld))
            {
                Reset();Owner.SetTarget(p);OwnerWorld.SetTarget(p.world);
            }
            double now=Time.timeAsDouble;
            if(!Live.Add(now))return;
            // This native buff is one HUD row. Its duration reflects the
            // newest layer's end; every layer still expires on its own.
            if(p.Buffs.AddBuff(Boost,_netSync:false)!=EntityBuffs.BuffStatus.Added){Reset();return;}
            var active=p.Buffs.GetBuff(Boost);
            if(active==null){Reset();return;}
            active.Remove=false;
            active.DurationInTicks=0;
            active.StackEffectMultiplier=Live.CountAt(now);
        }

        internal static int Count(EntityPlayerLocal p)
        {
            if(p==null||!Owner.TryGetTarget(out var old)||!ReferenceEquals(p,old))return 0;
            if(p.IsDead()||!OwnerWorld.TryGetTarget(out var oldWorld)||
               !ReferenceEquals(p.world,oldWorld)||!ReferenceEquals(GameManager.Instance?.World,oldWorld))
            {
                Reset();return 0;
            }
            return Live.CountAt(Time.timeAsDouble);
        }

        static bool ApplyNativeCount(BuffClass __instance,EntityAlive _self,PassiveEffects _effect,BuffValue _bv)
        {
            if(_effect!=PassiveEffects.AttacksPerMinute||__instance.Name!=Boost)return true;
            int count=Count(_self as EntityPlayerLocal);
            if(count==0||_bv==null)return false;
            _bv.StackEffectMultiplier=count;
            return true;
        }
    }
}
