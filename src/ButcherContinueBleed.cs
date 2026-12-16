using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    internal static class ButcherContinueBleed
    {
        const string Name="buffInjuryBleeding";
        const string Id="aa1246.mary.bladeforge.butcher.v02";
        static readonly Stopwatch clock=Stopwatch.StartNew();
        static readonly ConditionalWeakTable<EntityZombie,Lane> lanes=new();
        internal static bool Enabled {get;private set;}

        sealed class Lane
        {
            internal BuffValue Current,CarryOwner;
            internal EntityPlayerLocal Owner;
            internal float Carry;
            internal readonly ButcherBleedRules Rules=new();
            internal void Change(BuffValue buff,EntityPlayerLocal p)
            {Current=buff;Owner=p;CarryOwner=null;Carry=0;Rules.ResetEpisode();}
        }
        readonly struct Add
        {
            internal readonly EntityZombie Mob;
            internal readonly BuffValue Before;
            internal readonly int Source;
            internal readonly bool WasActive;
            internal Add(EntityZombie mob,BuffValue before,int source)
            {Mob=mob;Before=before;Source=source;WasActive=before!=null&&!before.Remove&&!before.Paused;}
        }
        internal sealed class Cut
        {
            internal EntityZombie Mob;
            internal BuffValue Before;
            internal EntityPlayerLocal Owner;
        }

        internal static bool TryInstall(bool direct,bool swings)
        {
            if(!direct||!swings)return false;
            var add=typeof(EntityBuffs).GetMethod("AddBuff",new[]{typeof(string),typeof(Vector3i),typeof(int),typeof(bool),typeof(bool),typeof(float),typeof(string)});
            var tick=typeof(EntityStats).GetMethod("UpdateNPCStatsOverTime",new[]{typeof(float)});
            if(add==null||tick==null)return false;
            var h=new Harmony(Id);
            try {
                h.Patch(add,prefix:new HarmonyMethod(typeof(ButcherContinueBleed),nameof(BeforeAdd)),
                    postfix:new HarmonyMethod(typeof(ButcherContinueBleed),nameof(AfterAdd)));
                NativeBleedRewrite.Observer=AtStore;
                h.Patch(tick,transpiler:new HarmonyMethod(typeof(NativeBleedRewrite),nameof(NativeBleedRewrite.Rewrite)));
                if(NativeBleedRewrite.Installed)return Enabled=true;
            }catch(Exception){}
            NativeBleedRewrite.Observer=null;
            try {h.UnpatchSelf();}catch(Exception){}
            return false;
        }

        static EntityPlayerLocal Local()=>GameManager.Instance?.World?.GetPrimaryPlayer();
        static bool InWorld(EntityZombie z)=>z!=null&&!z.isEntityRemote&&!z.IsDead()&&
            ReferenceEquals(GameManager.Instance?.World?.GetEntity(z.entityId),z);
        static BuffValue Active(EntityZombie z)
        {
            var b=z.Buffs?.GetBuff(Name);
            return b!=null&&!b.Remove&&!b.Paused?b:null;
        }
        static void BeforeAdd(EntityBuffs __instance,string __0,int __2,bool __4,out Add __state)
        {
            __state=default;
            try {
                if(Enabled&&string.Equals(__0,Name,StringComparison.OrdinalIgnoreCase)&&__instance.parent is EntityZombie z&&
                    ButcherBloodBreath.IsLocal(Local())&&InWorld(z))
                    __state=new Add(z,z.Buffs?.GetBuff(Name),__4?-1:__2);
            }catch(Exception){}
        }
        static void AfterAdd(EntityBuffs.BuffStatus __result,Add __state)
        {
            try {
                var z=__state.Mob;
                if(z==null||__result!=EntityBuffs.BuffStatus.Added||!InWorld(z))return;
                var p=Local();var b=Active(z);
                bool hasLane=lanes.TryGetValue(z,out var row);
                bool ours=ButcherBloodBreath.IsLocal(p)&&b!=null&&__state.Source==p.entityId&&b.InstigatorId==p.entityId;
                var decision=ButcherBleedRules.ObserveAdd(hasLane,ours,__state.Before==null,
                    b!=null&&ReferenceEquals(row?.Current,b),
                    __state.WasActive&&b!=null&&ReferenceEquals(__state.Before,b),
                    hasLane&&ReferenceEquals(row.Owner,p));
                if(decision==ButcherBleedRules.AddDecision.Begin)
                    (row??lanes.GetValue(z,_=>new Lane())).Change(b,p);
                else if(decision==ButcherBleedRules.AddDecision.Invalidate)
                    row.Change(b,null);
            }catch(Exception){}
        }

        internal static bool Learned(EntityPlayerLocal p)=>Enabled&&p!=null&&
            p.Progression?.GetProgressionValue("perkMaryBladeButcher02")?.Level==1;

        internal static Cut BeforeHit(EntityPlayerLocal p,EntityZombie mob,ItemActionData action,DamageSource src)
        {
            if(!Learned(p)||!ButcherCombo.TakeBleed(p,action,src))return null;
            if(mob==null||!InWorld(mob)||!lanes.TryGetValue(mob,out var row)||!ReferenceEquals(row.Owner,p))return null;
            var buff=Active(mob);
            if(buff==null||!ReferenceEquals(row.Current,buff)||buff.InstigatorId!=p.entityId)return null;
            return new Cut{Mob=mob,Before=buff,Owner=p};
        }
        internal static void AfterHit(Cut c,bool confirmed)
        {
            if(c==null||!confirmed||!InWorld(c.Mob)||!lanes.TryGetValue(c.Mob,out var row)||
                !ReferenceEquals(c.Owner,row.Owner)||!ReferenceEquals(c.Before,row.Current)||
                !ReferenceEquals(c.Before,Active(c.Mob)))return;
            row.Rules.Hit(clock.ElapsedMilliseconds);
        }
        static int AtStore(EntityStats stats,BuffValue source,float magnitude,int stock,float before,float after)
        {
            if(!Enabled||stats?.m_entity is not EntityZombie z||!lanes.TryGetValue(z,out var row))return stock;
            var owner=row.Owner;
            bool exact=owner!=null&&source!=null&&ReferenceEquals(source,row.Current)&&
                ReferenceEquals(source,Active(z))&&source.InstigatorId==owner.entityId&&
                ButcherBloodBreath.IsLocal(owner)&&InWorld(z);
            bool same=ReferenceEquals(row.CarryOwner,source)&&
                BitConverter.SingleToInt32Bits(row.Carry)==BitConverter.SingleToInt32Bits(before);
            bool owns=exact&&ButcherBleedRules.OwnsStock(before,after,magnitude,stock,same);
            row.Carry=after;row.CarryOwner=owns?source:null;
            if(!exact||!Learned(owner)||stock<=0)return stock;
            return row.Rules.Tick(stock,clock.ElapsedMilliseconds,owns);
        }
    }
}
