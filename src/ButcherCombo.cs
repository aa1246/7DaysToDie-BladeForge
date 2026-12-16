using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    internal static class ButcherCombo
    {
        const string Id="aa1246.mary.bladeforge.butcher.v07";
        static readonly Stopwatch time=Stopwatch.StartNew();
        static readonly ConditionalWeakTable<EntityPlayerLocal,Session> sessions=new();
        internal static bool Enabled{get;private set;}
        sealed class Session
        {
            internal readonly ButcherComboRules Rules=new();
            internal WeakReference<ItemActionData> Data;
            internal float Stamp;
            internal int Type;
            internal long Swing;
            internal bool Used,UsedBleed,Heavy;
        }
        readonly struct Start
        {
            internal readonly EntityPlayerLocal Player;
            internal readonly float Stamp;
            internal readonly int Type;
            internal Start(EntityPlayerLocal player,float stamp,int type){Player=player;Stamp=stamp;Type=type;}
        }
        internal sealed class Ticket
        {
            internal ButcherComboRules Rules;
            internal bool Heavy;
            internal long At;
            internal int Extra;
        }

        internal static bool TryInstall()
        {
            var m=typeof(ItemActionDynamicMelee).GetMethod(nameof(ItemActionDynamicMelee.ExecuteAction),
                new[]{typeof(ItemActionData),typeof(bool)});
            var il=m?.GetMethodBody()?.GetILAsByteArray();
            if(il==null||m.DeclaringType!=typeof(ItemActionDynamicMelee))return false;
            using var hash=SHA256.Create();
            if(BitConverter.ToString(hash.ComputeHash(il)).Replace("-","").ToLowerInvariant()!="8a42fe2486e9f3e98c06546eb988fa3f7293aeedc1f08d1eebbce7b23b69b43e")return false;
            var h=new Harmony(Id);
            try {
                h.Patch(m,prefix:new HarmonyMethod(typeof(ButcherCombo),nameof(Before)),
                    postfix:new HarmonyMethod(typeof(ButcherCombo),nameof(Accepted)));
                return Enabled=true;
            }catch(Exception){h.UnpatchSelf();return false;}
        }

        static bool Knife(ItemValue value)
        {
            string id=value?.ItemClass?.GetItemName();
            return id is "maryBladeSeax" or "maryBladeTanto" or "maryBladeClearingMachete" or "maryBladeBowie" or "maryBladeKukri" or "maryBladeTang"
                or "meleeWpnBladeT0BoneKnife" or "meleeWpnBladeT1HuntingKnife" or "meleeWpnBladeT3Machete";
        }
        static void Before(ItemActionData __0,bool __1,out Start __state)
        {
            __state=default;
            try {
                if(__1||__0 is not ItemActionDynamicMelee.ItemActionDynamicMeleeData d||d.Attacking||
                    d.invData?.holdingEntity is not EntityPlayerLocal p||!ButcherBloodBreath.IsLocal(p)||
                    (p.Progression?.GetProgressionValue("perkMaryBladeButcher07")?.Level!=1&&
                     !ButcherContinueBleed.Learned(p)))return;
                var value=d.invData.itemValue;
                if(!Knife(value)){
                    if(sessions.TryGetValue(p,out var old)){old.Used=true;old.Rules.Broken();}
                    return;
                }
                __state=new Start(p,d.lastUseTime,value.type);
            }catch(Exception){}
        }
        static void Accepted(ItemActionData __0,Start __state)
        {
            try {
                if(__state.Player==null||__0 is not ItemActionDynamicMelee.ItemActionDynamicMeleeData d||
                    !d.Attacking||!d.HasExecuted||d.lastUseTime==__state.Stamp||
                    d.indexInEntityOfAction is <0 or >1||d.invData.itemValue.type!=__state.Type)return;
                var s=sessions.GetValue(__state.Player,_=>new Session());
                if((s.Swing!=0&&!s.Used)||s.Type!=__state.Type||d.IsHarvesting)s.Rules.Broken();
                if(d.IsHarvesting){s.Used=true;s.UsedBleed=true;return;}
                s.Swing++;s.Used=false;s.UsedBleed=false;s.Heavy=d.indexInEntityOfAction==1;s.Type=__state.Type;
                s.Data=new WeakReference<ItemActionData>(d);
                s.Stamp=d.lastUseTime;
            }catch(Exception){}
        }
        internal static bool TakeBleed(EntityPlayerLocal player,ItemActionData action,DamageSource source)
        {
            if(!Enabled||player==null||action==null||!sessions.TryGetValue(player,out var s)||s.UsedBleed||
                s.Data==null||!s.Data.TryGetTarget(out var data)||!ReferenceEquals(action,data)||
                action.lastUseTime!=s.Stamp)return false;
            s.UsedBleed=true; // each real swing can attempt only its first direct native target
            return source?.AttackingItem?.type==s.Type;
        }

        static bool Take(EntityPlayerLocal player,ItemActionData action,out Session s)
        {
            s=null;
            if(!Enabled||player==null||action==null||player.Progression?.GetProgressionValue("perkMaryBladeButcher07")?.Level!=1||
                !sessions.TryGetValue(player,out var candidate)||candidate.Used||
                candidate.Data==null||!candidate.Data.TryGetTarget(out var d)||!ReferenceEquals(action,d)||
                action.lastUseTime!=candidate.Stamp)return false;
            candidate.Used=true;s=candidate;
            return true;
        }
        internal static Ticket StartHit(EntityPlayerLocal player,ItemActionData action,EntityZombie zombie,
            DamageSource src,int incoming,float originalBase)
        {
            if(!Take(player,action,out var s))return null;
            if(zombie==null||src?.AttackingItem?.type!=s.Type||float.IsNaN(originalBase)||float.IsInfinity(originalBase)||
                originalBase<1||originalBase>=int.MaxValue){s.Rules.Broken();return null;}
            long now=time.ElapsedMilliseconds;
            return s.Rules.Begin(zombie,s.Type,s.Swing,now,s.Heavy,incoming,(int)originalBase,out int extra)?
                new Ticket{Rules=s.Rules,Heavy=s.Heavy,At=now,Extra=extra}:null;
        }
        internal static void EndHit(Ticket t,bool confirmed)
        {
            if(t!=null)t.Rules.Finish(t.Heavy,t.At,t.Extra,confirmed);
        }
    }
}
