using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    internal static class ButcherContinueBleed
    {
        internal const string Marker="buffMaryBladeButcherBleedRemoteV2";
        static readonly ConditionalWeakTable<ClientInfo,ButcherBleedConfirmation> pending=new();
        static int thread;
        static bool acceptsRemote;
        const string Name="buffInjuryBleeding";
        const string Id="aa1246.mary.bladeforge.butcher.v02";
        static readonly Stopwatch clock=Stopwatch.StartNew();
        static readonly ConditionalWeakTable<EntityZombie,Lane> lanes=new();
        internal static bool Enabled {get;private set;}

        sealed class Lane
        {
            internal BuffValue Current,CarryOwner;
            internal EntityPlayer Owner;
            internal float Carry;
            internal long TickSerial;
            internal readonly ButcherBleedRules Rules=new();
            internal void Change(BuffValue buff,EntityPlayer p)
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

        internal static bool TryInstall(bool local,bool remoteAuthority)
        {
            if(!local&&!remoteAuthority)return false;
            var add=typeof(EntityBuffs).GetMethod("AddBuff",new[]{typeof(string),typeof(Vector3i),typeof(int),typeof(bool),typeof(bool),typeof(float),typeof(string)});
            var tick=typeof(EntityStats).GetMethod("UpdateNPCStatsOverTime",new[]{typeof(float)});
            if(add==null||tick==null)return false;
            var h=new Harmony(Id);
            try {
                h.Patch(add,prefix:new HarmonyMethod(typeof(ButcherContinueBleed),nameof(BeforeAdd)),
                    postfix:new HarmonyMethod(typeof(ButcherContinueBleed),nameof(AfterAdd)));
                NativeBleedRewrite.Observer=AtStore;
                h.Patch(tick,transpiler:new HarmonyMethod(typeof(NativeBleedRewrite),nameof(NativeBleedRewrite.Rewrite)));
                if(NativeBleedRewrite.Installed)
                {
                    thread=Environment.CurrentManagedThreadId;
                    if(remoteAuthority)
                    {
                        ButcherBreathMultiplayer.CaptureBleed=Capture;
                        ButcherBreathMultiplayer.CreditBleed=Credit;
                        acceptsRemote=true;
                    }
                    return Enabled=true;
                }
            }catch(Exception){}
            NativeBleedRewrite.Observer=null;
            try {h.UnpatchSelf();}catch(Exception){}
            return false;
        }

        static bool Host(World w)=>Enabled&&Environment.CurrentManagedThreadId==thread&&w!=null&&
            !w.IsRemote()&&!w.IsEditor()&&ReferenceEquals(w,GameManager.Instance?.World)&&ConnectionManager.Instance?.IsServer==true;
        static bool Owner(World w,EntityPlayer p)=>p!=null&&!p.IsDead()&&Host(w)&&
            ReferenceEquals(w.GetEntity(p.entityId),p)&&
            (p is EntityPlayerLocal local?ButcherBloodBreath.IsLocal(local):
              acceptsRemote&&ReferenceEquals(ButcherMapMultiplayer.Remote(w,ConnectionManager.Instance?.Clients.ForEntityId(p.entityId),false),p));
        internal static bool Guest(EntityPlayerLocal p)=>p!=null&&Learned(p)&&ButcherMapMultiplayer.Guest(p)&&
            ButcherMeal.HostEnablesRemote(Marker);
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
                    Host(z.world)&&InWorld(z))
                    __state=new Add(z,z.Buffs?.GetBuff(Name),__4?-1:__2);
            }catch(Exception){}
        }
        static void AfterAdd(EntityBuffs.BuffStatus __result,Add __state)
        {
            try {
                var z=__state.Mob;
                if(z==null||__result!=EntityBuffs.BuffStatus.Added||!InWorld(z))return;
                var p=z.world.GetEntity(__state.Source) as EntityPlayer;var b=Active(z);
                bool hasLane=lanes.TryGetValue(z,out var row);
                bool ours=Owner(z.world,p)&&b!=null&&__state.Source==p.entityId&&b.InstigatorId==p.entityId;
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

        internal static bool Learned(EntityPlayer p)=>Enabled&&p!=null&&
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
            row.Rules.Hit(ButcherCombo.CombatMs);
        }
        sealed record Pair(World World,ClientInfo Sender,EntityPlayer Owner,EntityZombie Target,BuffValue Buff,
            DamageSource Source,int Health,long TickSerial,ButcherBleedConfirmation.Hit Hit);
        static object Capture(Entity victim,DamageResponse result,NetPackageDamageEntity packet,World w)
        {
            if(!acceptsRemote||!Host(w)||packet?.Sender is not ClientInfo peer||
                ButcherMapMultiplayer.Remote(w,peer,false) is not EntityPlayer p||!Learned(p)||
                victim is not EntityZombie z||!InWorld(z)||z.Health<=0||z.EntityClass?.bIsEnemyEntity!=true||
                packet.entityId!=z.entityId||packet.attackerEntityId!=p.entityId||
                result.Source is not DamageSourceEntity src||src.getEntityId()!=p.entityId||src.CreatorEntityId>=0||
                src.BuffClass!=null||src.bTrapKillXP||src.GetSource()!=EnumDamageSource.External||
                (src.GetDamageType()!=EnumDamageTypes.Bashing&&src.GetDamageType()!=EnumDamageTypes.Piercing)||
                result.Strength<=0||!float.IsFinite(result.Random)||
                src.AttackingItem?.type!=p.inventory?.holdingItemItemValue?.type||
                !ButcherCombo.Knife(src.AttackingItem)||!((p.GetPosition()-z.GetPosition()).sqrMagnitude<=25f)||
                !lanes.TryGetValue(z,out var row)||!ReferenceEquals(row.Owner,p)||
                Active(z) is not BuffValue b||!ReferenceEquals(row.Current,b)||b.InstigatorId!=p.entityId)return null;
            var key=new ButcherBleedConfirmation.Hit(z.entityId,src.AttackingItem.type,result.Strength,BitConverter.SingleToInt32Bits(result.Random));
            return new Pair(w,peer,p,z,b,src,z.Health,row.TickSerial,key);
        }
        static void Credit(object proof)
        {
            if(proof is not Pair f||!InWorld(f.Target)||f.Target.Health>=f.Health||
                !ReferenceEquals(f.Target.RecordedDamage.Source,f.Source)||!ReferenceEquals(f.Buff,Active(f.Target)))return;
            pending.GetValue(f.Sender,_=>new ButcherBleedConfirmation()).Set(f.Hit,clock.ElapsedMilliseconds,f.TickSerial,f.World,f.Owner,f.Target,f.Buff,ButcherCombo.CombatMs);
        }
        internal static void Report(EntityPlayerLocal p,EntityZombie z,DamageSource source)
        {
            if(!Guest(p)||z==null||z.IsDead()||!ReferenceEquals(p.world.GetEntity(z.entityId),z))return;
            var hit=z.RecordedDamage;
            if(!ReferenceEquals(hit.Source,source)||source.AttackingItem==null||hit.Strength<=0||!float.IsFinite(hit.Random))return;
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageMaryBladeMapHarvest>()
                .BleedConfirmation(z.entityId,source.AttackingItem.type,hit.Strength,BitConverter.SingleToInt32Bits(hit.Random)));
        }
        internal static void Complete(World world,GameManager manager,ClientInfo sender,int target,int item,int strength,int random)
        {
            if(!acceptsRemote||!Host(world)||!ReferenceEquals(manager,GameManager.Instance)||
                ButcherMapMultiplayer.Remote(world,sender,false) is not EntityPlayer p||!Learned(p)||
                world.GetEntity(target) is not EntityZombie z||!InWorld(z)||
                !pending.TryGetValue(sender,out var receipt)||!lanes.TryGetValue(z,out var row)||
                !ReferenceEquals(row.Owner,p)||Active(z) is not BuffValue b||
                !ReferenceEquals(row.Current,b)||b.InstigatorId!=p.entityId)return;
            if(receipt.Take(new(target,item,strength,random),clock.ElapsedMilliseconds,row.TickSerial,world,p,z,b,out long original))
                row.Rules.Hit(original);
        }
        static int AtStore(EntityStats stats,BuffValue source,float magnitude,int stock,float before,float after)
        {
            if(!Enabled||stats?.m_entity is not EntityZombie z||!lanes.TryGetValue(z,out var row))return stock;
            var owner=row.Owner;
            bool exact=owner!=null&&source!=null&&ReferenceEquals(source,row.Current)&&
                ReferenceEquals(source,Active(z))&&source.InstigatorId==owner.entityId&&
                Owner(z.world,owner)&&InWorld(z);
            bool same=ReferenceEquals(row.CarryOwner,source)&&
                BitConverter.SingleToInt32Bits(row.Carry)==BitConverter.SingleToInt32Bits(before);
            bool owns=exact&&ButcherBleedRules.OwnsStock(before,after,magnitude,stock,same);
            row.Carry=after;row.CarryOwner=owns?source:null;
            if(!exact||stock<=0)return stock;
            row.TickSerial++;
            if(!Learned(owner))return stock;
            return row.Rules.Tick(stock,owns?z.Buffs.GetCustomVar("bleedCounter"):0f,owns);
        }
    }
}
