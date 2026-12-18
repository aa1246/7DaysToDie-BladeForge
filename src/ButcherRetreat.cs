using System;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // Both self-calculated and accepted network damage reach the original
    // player-local response. Observe real HP loss, irrespective of damage source.
    internal static class ButcherRetreat
    {
        internal const string Visible="buffMaryBladeButcherRetreatActive";
        const string Book="perkMaryBladeButcher06";
        internal static bool Enabled {get;private set;}

        internal static bool TryInstall()
        {

            var call=AccessTools.DeclaredMethod(typeof(EntityPlayerLocal),nameof(EntityPlayerLocal.ProcessDamageResponseLocal),
                new[]{typeof(DamageResponse)});
            var packet=AccessTools.DeclaredMethod(typeof(NetPackageAddRemoveBuff),nameof(NetPackageAddRemoveBuff.ProcessPackage),
                new[]{typeof(World),typeof(GameManager)});
            if(call==null||packet==null)return false;
            var h=new Harmony("aa1246.mary.bladeforge.butcher.v06");
            HarmonyMethod Hook(string n)=>new HarmonyMethod(typeof(ButcherRetreat),n);
            try {
                if(!GameManager.IsDedicatedServer)h.Patch(call,prefix:Hook(nameof(BeforeDamage)),postfix:Hook(nameof(AfterDamage)));
                h.Patch(packet,prefix:Hook(nameof(KeepLocalStatus)));
                return Enabled=!GameManager.IsDedicatedServer;
            }catch(Exception){h.UnpatchSelf();return false;}
        }

        // This one buff is intentionally never sent or accepted over the wire.
        static bool KeepLocalStatus(NetPackageAddRemoveBuff __instance)=>
            !string.Equals(__instance?.buffName,Visible,StringComparison.OrdinalIgnoreCase);

        static bool OwnPlayer(EntityPlayerLocal p)
        {
            if(!Enabled||p==null||p.isEntityRemote||p.IsDead()||p.Stats?.Health==null||
                p.Progression?.GetProgressionValue(Book)?.Level!=1)return false;
            var w=GameManager.Instance?.World;
            if(w==null||w.IsEditor()||!ReferenceEquals(w,p.world)||
                !ReferenceEquals(w.GetPrimaryPlayer(),p)||!ReferenceEquals(w.GetEntity(p.entityId),p))return false;
            return w.IsRemote()?ButcherMeal.HostEnablesRemote(ButcherRetreatRemote.Rules):ConnectionManager.Instance?.IsServer==true;
        }

        internal static void BeforeDamage(EntityPlayerLocal __instance,DamageResponse __0,out float __state)
        {
            __state=float.NaN;
            try {if(__0.Strength>0&&OwnPlayer(__instance))__state=__instance.Stats.Health.Value;}
            catch(Exception){}
        }

        internal static void AfterDamage(EntityPlayerLocal __instance,float __state)
        {
            try {
                if(!float.IsNaN(__state)&&OwnPlayer(__instance)&&
                    ButcherRetreatRules.Triggers(__state,__instance.Stats.Health.Value,__instance.Stats.Health.ModifiedMax))
                {
                    var buffs=__instance.Buffs;
                    if(buffs!=null&&buffs.AddBuff(Visible,_netSync:false)==EntityBuffs.BuffStatus.Added)
                    {
                        // Native replace refreshes the timer. It does not cancel an expiry
                        // already queued for removal at the end of this same stock tick.
                        var value=buffs.GetBuff(Visible);
                        if(value!=null)value.Remove=false;
                    }
                }
            }catch(Exception){/* Never change the native damage response. */}
        }
    }
}
