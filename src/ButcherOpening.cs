using System;
using HarmonyLib;
using UnityEngine;

namespace BladeForgeButcherResearch
{
    // Confirmed original melee damage feeds a bounded lane for the owning player.
    // The native buff still calculates weapon attack speed and shows its last
    // expiry; that visual timer is never used to refresh or age older layers.
    internal static class ButcherWeaponTags
    {
        static readonly FastTags<TagGroup.Global> Required=FastTags<TagGroup.Global>.Parse("melee,weapon");
        static readonly FastTags<TagGroup.Global> Excluded=FastTags<TagGroup.Global>.Parse("tool,turretMelee,ranged");
        internal static bool Eligible(ItemValue item)=>item?.ItemClass is ItemClass weapon &&
            weapon.HasAllTags(Required)&&!weapon.HasAnyTags(Excluded);
        internal static bool SameStrike(ItemValue incoming,ItemValue held)=>
            incoming!=null&&incoming.type>0&&held!=null&&incoming.type==held.type&&Eligible(held);
    }

    internal static class ButcherOpening
    {
        internal const string Boost="buffMaryBladeButcherAttackSpeed";
        internal const string RemoteRules="buffMaryBladeButcherOpeningRemoteV2";
        internal const string HitCredit="buffMaryBladeButcherOpeningHitV1";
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

        internal static bool StockBuff(NetPackageAddRemoveBuff __instance,World __0=null)
        {
            string id=__instance?.buffName;
            if(string.Equals(id,HitCredit,StringComparison.OrdinalIgnoreCase))
            {
                // The marker is only an authenticated server message to the
                // owning client; never apply/save it as a real buff.
                try
                {
                    if(__instance.adding && ConnectionManager.Instance?.IsServer==false &&
                       __0!=null && __0.IsRemote() && ReferenceEquals(GameManager.Instance?.World,__0) &&
                       __0.GetPrimaryPlayer() is EntityPlayerLocal p && p.entityId==__instance.entityId)
                        Attack(p);
                }
                catch{ /* keep stock packets and hit behavior untouched */ }
                return false;
            }
            return !string.Equals(id,Boost,StringComparison.OrdinalIgnoreCase)&&
                !string.Equals(id,"buffMaryBladeButcherKillSpeed",StringComparison.OrdinalIgnoreCase);
        }

        internal static bool Learned(EntityPlayer p)=>Enabled&&p?.Progression?.GetProgressionValue(Book)?.Level==1;

        static bool Eligible(EntityPlayerLocal p)
        {
            if(!Enabled||p==null||p.isEntityRemote||p.IsDead()||p.world==null||p.world.IsEditor()||
               !ReferenceEquals(GameManager.Instance?.World,p.world)||
               !ReferenceEquals(p.world.GetPrimaryPlayer(),p)||
               !Learned(p))return false;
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

        internal static void ConfirmRemoteHit(ClientInfo peer,EntityPlayer p,EntityAlive victim,int before)
        {
            try
            {
                if(!Learned(p)||p==null||p.IsDead()||victim==null||before<=0||victim.Health>=before||
                   peer==null||!peer.loginDone||!peer.bAttachedToEntity||peer.entityId!=p.entityId||
                   ConnectionManager.Instance?.IsServer!=true||
                   !ReferenceEquals(ConnectionManager.Instance.Clients.ForEntityId(p.entityId),peer)||
                   !ReferenceEquals(GameManager.Instance?.World,p.world)||
                   !ReferenceEquals(p.world?.GetEntity(p.entityId),p)||
                   !ReferenceEquals(p.world?.GetEntity(victim.entityId),victim))return;
                peer.SendPackage(NetPackageManager.GetPackage<NetPackageAddRemoveBuff>()
                    .Setup(p.entityId,HitCredit,-1f,true,-1,Vector3i.zero));
            }
            catch { /* base hit already complete */ }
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
