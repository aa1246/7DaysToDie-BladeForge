using System;
using System.Runtime.CompilerServices;

namespace BladeForgeButcherResearch;

// Pair the original completing tool action with the host's own original
// already-dead health transition. No damage, corpse or spawns are changed.
internal static class ButcherEntityMultiplayer
{
    internal const string Marker="buffMaryBladeButcherEntityRemoteV2";
    static readonly ConditionalWeakTable<ClientInfo,Slot> Pending=new();
    static readonly System.Diagnostics.Stopwatch Clock=System.Diagnostics.Stopwatch.StartNew();
    internal const string MeatMarker="buffMaryBladeButcherMeatRemoteV2";
    static readonly ConditionalWeakTable<EntityAlive,MeatLane> MeatLanes=new();
    static GuestSlot guest;
    sealed record GuestSlot(Stamp Stamp,WeakReference<World> World,WeakReference<EntityPlayerLocal> Player,int Meat,long Expires);
    sealed class MeatLane
    {
        internal readonly NativeHarvestActionFence Fence=new();
        internal int Stock;
        internal bool Exact=true;
    }
    static bool installed,wildReady;
    internal static bool Enabled=>installed&&ButcherMapMultiplayer.Enabled;
    internal static void Install(bool nativeDamage,bool wild)
    {
        if(!nativeDamage)return;
        ButcherBreathMultiplayer.CaptureCorpse=Before;
        ButcherBreathMultiplayer.CreditCorpse=After;
        installed=true;wildReady=wild;
    }
    internal readonly record struct Stamp(int Id,int Class,int Previous,int Current,int Limit)
    {
        internal bool Complete=>Id>0&&Class>=0&&Limit>0&&Previous>=0&&Previous<Limit&&Current==Limit;
    }
    sealed record Frame(World World,ClientInfo Peer,EntityPlayer Player,EntityAlive Body,int Before,int Limit,int Expected,bool Wild,bool IV);
    sealed class Slot
    {
        internal Stamp Stamp;
        internal long Expires;
        internal bool Wild,IV;
        internal WeakReference<World> World;
        internal WeakReference<EntityPlayer> Player;
        internal WeakReference<EntityAlive> Body;
    }
    static bool Current(World w)=>Enabled&&ButcherMapMultiplayer.Current(w,GameManager.Instance);
    static bool Read(EntityPlayer p,string book)=>p?.Progression?.GetProgressionValue(book)?.Level==1;
    internal static bool GuestMeat(EntityPlayerLocal p)=>installed&&ButcherMapMultiplayer.Guest(p)&&
        Read(p,ButcherHarvestInterest.Book3)&&ButcherMeal.HostEnablesRemote(MeatMarker);
    internal static bool GuestIV(EntityPlayerLocal p)=>installed&&ButcherMapMultiplayer.Guest(p)&&
        Read(p,ButcherHarvestInterest.Book4)&&ButcherMeal.HostEnablesRemote(Marker);
    internal static bool CanObserve(EntityPlayerLocal player)=>GuestMeat(player)||GuestIV(player);
    static bool Eligible(EntityAlive body,ItemValue held)
    {
        var actions=held?.ItemClass?.Actions;
        var drops=body.EntityClass?.itemsToDrop;
        if(actions==null||drops==null)return false;
        var nativeHarvest=drops.TryGetValue(EnumDropEvent.Harvest,out var harvest)&&harvest!=null&&harvest.Count>0;
        if(body is not EntityZombie&&(!body.EntityClass.bIsAnimalEntity||!nativeHarvest))return false;
        foreach(var a in actions)
        {
            if((a is not ItemActionMelee&&a is not ItemActionDynamicMelee)||
               a is not ItemActionAttack attack||attack.ToolBonuses==null)continue;
            if(nativeHarvest&&NativeCorpseBlockHarvest.ToolMatches(harvest,attack.ToolBonuses))return true;
            if(!nativeHarvest&&body is EntityZombie&&attack.ToolBonuses.TryGetValue("Butcher",out var tool)&&
               ButcherStockCorpseRules.CorpsesTool(tool.Damage))return true;
        }
        return false;
    }
    static object Before(Entity target,DamageResponse damage,NetPackageDamageEntity packet,World world)
    {
        if(!Current(world)||packet?.Sender is not ClientInfo peer||
            ButcherMapMultiplayer.Remote(world,peer,false) is not EntityPlayer p||
            target is not EntityAlive body||body.isEntityRemote||body is EntityPlayer||
            !ReferenceEquals(world.GetEntity(body.entityId),body)||!body.IsDead()||body.Health>0||
            body.DeathHealth>0||body.DeathHealth==int.MinValue||packet.entityId!=body.entityId||
            packet.attackerEntityId!=p.entityId||damage.Source is not DamageSourceEntity src||
            src.getEntityId()!=p.entityId||src.GetSource()!=EnumDamageSource.External||src.BuffClass!=null||
            src.bTrapKillXP||src.CreatorEntityId>=0||
            (src.GetDamageType()!=EnumDamageTypes.Bashing&&src.GetDamageType()!=EnumDamageTypes.Piercing)||
            !((p.GetPosition()-body.GetPosition()).sqrMagnitude<=25f))return null;
        int limit=body.EntityClass?.DeadBodyHitPoints??0;
        int before=-body.DeathHealth;
        if(limit<=before||damage.Strength<limit-before)return null;
        var held=p.inventory?.holdingItemItemValue;
        if(held==null||held.type<=0||held.type!=src.AttackingItem?.type||!Eligible(body,held))return null;
        bool wild=wildReady&&Read(p,ButcherHarvestInterest.Book3)&&body.EntityClass.bIsAnimalEntity&&
            ButcherWildOrigin.Verified(world,body);
        bool iv=Read(p,ButcherHarvestInterest.Book4);
        if(!wild&&!iv)return null;
        return new Frame(world,peer,p,body,before,limit,-before-damage.Strength,wild,iv);
    }
    static void After(object witness)
    {
        if(witness is not Frame f||!Current(f.World)||
            !ReferenceEquals(ButcherMapMultiplayer.Remote(f.World,f.Peer,false),f.Player)||
            f.Body.Health>0||!f.Body.IsDead()||f.Body.DeathHealth!=f.Expected||f.Body.DeathHealth> -f.Limit)return;
        var actual=f.World.GetEntity(f.Body.entityId);
        if(actual!=null&&!ReferenceEquals(actual,f.Body))return;
        var s=Pending.GetValue(f.Peer,_=>new Slot());
        s.Stamp=new Stamp(f.Body.entityId,f.Body.entityClass,f.Before,f.Limit,f.Limit);
        s.World=new(f.World);s.Player=new(f.Player);s.Body=new(f.Body);
        s.Wild=f.Wild;s.IV=f.IV;s.Expires=Clock.ElapsedMilliseconds+5000;
    }
    internal static void Report(NativeLocalHarvestObservation.Evidence e)
    {
        if(!CanObserve(e.Owner))return;
        int meat=0;
        if(e.TrackRaw&&GuestMeat(e.Owner))
        {
            var lane=MeatLanes.GetValue(e.Corpse,_=>new MeatLane());
            if(lane.Fence.Observe(e.Previous,e.Current,e.Limit,e.Last))
            {
                if(!e.ExactRaw||e.ActualRawMeat<0||e.ActualRawMeat>int.MaxValue-lane.Stock)lane.Exact=false;
                else lane.Stock+=e.ActualRawMeat;
                if(e.Last)meat=CleanCut.AdditionalRawMeat(lane.Stock,true,true,true,true,true,lane.Exact&&lane.Fence.Exact);
            }
        }
        if(!e.Last)return;
        MeatLanes.Remove(e.Corpse);
        if(meat==0&&!GuestIV(e.Owner))return;
        var stamp=new Stamp(e.Corpse.entityId,e.Corpse.entityClass,e.Previous,e.Current,e.Limit);
        if(!stamp.Complete)return;
        guest=new(stamp,new(e.World),new(e.Owner),meat,Clock.ElapsedMilliseconds+5000);
        ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageMaryBladeMapHarvest>()
            .EntityCompletion(stamp.Id,stamp.Class,stamp.Previous,stamp.Current,stamp.Limit));
    }
    internal static void Complete(World world,GameManager manager,ClientInfo peer,int id,int type,int before,uint after,uint limit)
    {
        if(after>int.MaxValue||limit>int.MaxValue)return;
        var stamp=new Stamp(id,type,before,(int)after,(int)limit);
        if(!stamp.Complete||!Current(world)||!ReferenceEquals(GameManager.Instance,manager)||
            ButcherMapMultiplayer.Remote(world,peer,false) is not EntityPlayer p||
            !Pending.TryGetValue(peer,out var s))return;
        if(Clock.ElapsedMilliseconds>s.Expires){Pending.Remove(peer);return;}
        if(s.Stamp!=stamp)return;
        Pending.Remove(peer); // consumed before credit, even if later validation fails
        if(!s.World.TryGetTarget(out var w)||!ReferenceEquals(w,world)||
            !s.Player.TryGetTarget(out var actor)||!ReferenceEquals(actor,p))return;
        var present=world.GetEntity(id);
        if(present!=null&&(!s.Body.TryGetTarget(out var body)||!ReferenceEquals(present,body)))return;
        bool meat=s.Wild&&Read(p,ButcherHarvestInterest.Book3);
        bool iv=s.IV&&Read(p,ButcherHarvestInterest.Book4);
        if(!meat&&!iv)return;
        var r=iv?ButcherMapMultiplayer.Roll():default;
        peer.SendPackage(NetPackageManager.GetPackage<NetPackageMaryBladeMapHarvest>()
            .EntityAward(stamp.Id,stamp.Class,stamp.Previous,stamp.Current,stamp.Limit,meat,r));
    }
    internal static void Deliver(World world,GameManager manager,int id,int type,int before,uint after,uint limit,int permit,HarvestReward extra)
    {
        if(after>int.MaxValue||limit>int.MaxValue||!Current(world)||!ReferenceEquals(GameManager.Instance,manager)||
            !world.IsRemote()||world.GetPrimaryPlayer() is not EntityPlayerLocal player||!CanObserve(player))return;
        var s=guest;
        if(s==null)return;
        if(Clock.ElapsedMilliseconds>s.Expires){guest=null;return;}
        if(s.Stamp!=new Stamp(id,type,before,(int)after,(int)limit))return;
        guest=null;
        if(!s.World.TryGetTarget(out var w)||!ReferenceEquals(w,world)||
            !s.Player.TryGetTarget(out var actor)||!ReferenceEquals(actor,player))return;
        var reward=GuestIV(player)?extra:default;
        int meat=permit==1&&GuestMeat(player)?s.Meat:0;
        if(meat!=0||reward.Rot!=0)
            NativeCorpseBackpack.TrySettleRemoteOverflow(new CorpseOverflowEvent(),world,player,
                new HarvestReward(meat,reward.Rot,reward.Fat,reward.Leather),()=>CanObserve(player));
    }
}
