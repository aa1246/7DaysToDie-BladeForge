using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    internal static class ButcherCombo
    {
        internal const string Book="perkMaryBladeButcher07";
        internal const string RemoteRules="buffMaryBladeButcherComboRemoteV2";
        const string Id="aa1246.mary.bladeforge.butcher.v07";
        const string SlotHookId="aa1246.mary.bladeforge.butcher.v07.slot";
        // Combat follows the same scaled clock as volume I. Host packet
        // freshness checks are intentionally kept on their real-time clock.
        internal static long CombatMs=>(long)(UnityEngine.Time.timeAsDouble*1000d);
        static readonly ConditionalWeakTable<EntityPlayerLocal,Session> sessions=new();
        internal static bool Enabled{get;private set;}
        internal static bool SlotHookEnabled{get;private set;}
        sealed class Session
        {
            internal readonly ButcherComboRules Rules=new();
            internal WeakReference<ItemActionData> Data;
            internal float Stamp;
            internal ButcherComboRules.Weapon Weapon;
            internal long Swing;
            internal bool Used,UsedBleed,Heavy;
            internal readonly World World;
            internal Session(World world){World=world;}
        }
        readonly struct Start
        {
            internal readonly EntityPlayerLocal Player;
            internal readonly float Stamp;
            internal readonly ButcherComboRules.Weapon Weapon;
            internal Start(EntityPlayerLocal player,float stamp,ButcherComboRules.Weapon weapon)
            {Player=player;Stamp=stamp;Weapon=weapon;}
        }
        internal sealed class Ticket
        {
            internal ButcherComboRules Rules;
            internal bool Heavy;
            internal long At,SlotRevision;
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
                Enabled=true;
                TryObserveSlotSelection();
                return true;
            }catch(Exception){h.UnpatchSelf();return false;}
        }

        // A successful stock slot change ends VII even if the player
        // changes back before their next strike. It never changes the belt.
        static void TryObserveSlotSelection()
        {
            Harmony h=null;
            try {
                var m=typeof(Hand).GetMethod(nameof(Hand.SelectSlot),new[]{typeof(int),typeof(bool)});
                var il=m?.GetMethodBody()?.GetILAsByteArray();
                if(il==null||m.DeclaringType!=typeof(Hand))return;
                using var hash=SHA256.Create();
                if(BitConverter.ToString(hash.ComputeHash(il)).Replace("-","").ToLowerInvariant()!="b1300a4c046bce00ce02babbbdede38d129c8a2089b1aeec20488dfa766917cd")return;
                h=new Harmony(SlotHookId);
                h.Patch(m,prefix:new HarmonyMethod(typeof(ButcherCombo),nameof(BeforeSlot)),
                    postfix:new HarmonyMethod(typeof(ButcherCombo),nameof(AfterSlot)));
                SlotHookEnabled=true;
            }catch(Exception){try{h?.UnpatchSelf();}catch(Exception){}}
        }

        static void BeforeSlot(EntityAlive ___entity,int __0,out int? __state)
        {
            __state=null;
            try {
                if(___entity is EntityPlayerLocal p&&p.inventory!=null&&sessions.TryGetValue(p,out _)&&
                    p.inventory.holdingItemIdx!=__0)__state=p.inventory.holdingItemIdx;
            }catch(Exception){}
        }

        static void AfterSlot(EntityAlive ___entity,int __0,int? __state)
        {
            try {
                if(__state.HasValue&&___entity is EntityPlayerLocal p&&p.inventory!=null&&
                    sessions.TryGetValue(p,out var s)&&s.Rules.InvalidateForSlotChange(__state.Value,__0,p.inventory.holdingItemIdx))
                    s.Used=true;
            }catch(Exception){}
        }

        internal static bool Knife(ItemValue value)
        {
            string id=value?.ItemClass?.GetItemName();
            return id is "maryBladeSeax" or "maryBladeTanto" or "maryBladeClearingMachete" or "maryBladeBowie" or "maryBladeKukri" or "maryBladeTang"
                or "maryBladeArcback" or "maryBladeSawback" or "maryBladeBroadcleaver"
                or "meleeWpnBladeT0BoneKnife" or "meleeWpnBladeT1HuntingKnife" or "meleeWpnBladeT3Machete";
        }
        static ButcherComboRules.Weapon Identify(ItemValue v,int slot)=>
            v==null?default:new ButcherComboRules.Weapon(v.type,slot,v.Seed,v.Quality);

        static ButcherComboRules.Weapon CurrentKnife(EntityPlayerLocal p,ItemActionData d)
        {
            var belt=p?.inventory;
            if(belt==null||d?.invData==null||!ReferenceEquals(d.invData.holdingEntity,p)||
                d.invData.slotIdx!=belt.holdingItemIdx)return default;
            var item=Identify(d.invData.itemValue,belt.holdingItemIdx);
            return item.Valid&&item==Identify(belt.holdingItemItemValue,belt.holdingItemIdx)?item:default;
        }

        static void Before(ItemActionData __0,bool __1,out Start __state)
        {
            __state=default;
            try {
                if(__1||__0 is not ItemActionDynamicMelee.ItemActionDynamicMeleeData d||d.Attacking||
                    d.invData?.holdingEntity is not EntityPlayerLocal p)return;
                bool learned=p.Progression?.GetProgressionValue(Book)?.Level==1;
                bool eligible=ButcherBloodBreath.IsLocal(p)?learned||ButcherContinueBleed.Learned(p):
                    learned&&ButcherBloodBreath.IsComboGuest(p)||ButcherContinueBleed.Guest(p);
                if(!eligible){sessions.Remove(p);return;}
                var value=d.invData.itemValue;
                if(!Knife(value)){
                    if(sessions.TryGetValue(p,out var old)){old.Used=true;old.Rules.Broken();}
                    return;
                }
                __state=new Start(p,d.lastUseTime,Identify(value,d.invData.slotIdx));
            }catch(Exception){}
        }
        static void Accepted(ItemActionData __0,Start __state)
        {
            try {
                if(__state.Player==null||__0 is not ItemActionDynamicMelee.ItemActionDynamicMeleeData d||
                    !d.Attacking||!d.HasExecuted||d.lastUseTime==__state.Stamp||
                    d.indexInEntityOfAction is <0 or >1||d.invData.itemValue.type!=__state.Weapon.Type)return;
                var p=__state.Player;
                if(!ReferenceEquals(d.invData.world,p.world)||p.world==null)return;
                if(sessions.TryGetValue(p,out var old)&&!ReferenceEquals(old.World,p.world))sessions.Remove(p);
                var s=sessions.GetValue(p,_=>new Session(p.world));
                if((s.Swing!=0&&!s.Used)||s.Weapon!=__state.Weapon||d.IsHarvesting)s.Rules.Broken();
                if(d.IsHarvesting){s.Used=true;s.UsedBleed=true;return;}
                s.Swing++;s.Used=false;s.UsedBleed=false;s.Heavy=d.indexInEntityOfAction==1;s.Weapon=__state.Weapon;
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
            return source?.AttackingItem?.type==s.Weapon.Type;
        }

        static bool Take(EntityPlayerLocal player,ItemActionData action,out Session s)
        {
            s=null;
            if(!Enabled||player==null||action==null||player.Progression?.GetProgressionValue(Book)?.Level!=1||
                !sessions.TryGetValue(player,out var candidate)||candidate.Used||!ReferenceEquals(candidate.World,player.world)||
                candidate.Data==null||!candidate.Data.TryGetTarget(out var d)||!ReferenceEquals(action,d)||
                action.lastUseTime!=candidate.Stamp||CurrentKnife(player,action)!=candidate.Weapon)return false;
            candidate.Used=true;s=candidate;
            return true;
        }
        internal static Ticket StartHit(EntityPlayerLocal player,ItemActionData action,EntityZombie zombie,
            DamageSource src,int incoming,float originalBase)
        {
            if(!ButcherBloodBreath.IsLocal(player)&&!ButcherBloodBreath.IsComboGuest(player)||!Take(player,action,out var s))return null;
            if(zombie==null||Identify(src?.AttackingItem,s.Weapon.Slot)!=s.Weapon||float.IsNaN(originalBase)||float.IsInfinity(originalBase)||
                originalBase<1||originalBase>=int.MaxValue){s.Rules.Broken();return null;}
            long now=CombatMs;
            return s.Rules.Begin(zombie,s.Weapon,s.Swing,now,s.Heavy,incoming,(int)originalBase,out int extra)?
                new Ticket{Rules=s.Rules,Heavy=s.Heavy,At=now,Extra=extra,SlotRevision=s.Rules.SlotRevision}:null;
        }
        internal static void EndHit(Ticket t,bool confirmed)
        {
            if(t!=null&&t.SlotRevision==t.Rules.SlotRevision)t.Rules.Finish(t.Heavy,t.At,confirmed);
        }
    }
}
