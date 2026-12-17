using System;
using System.Runtime.CompilerServices;

namespace BladeForgeButcherResearch;

// Pair the original completing tool action with the host's own original
// already-dead health transition. No damage, corpse or spawns are changed.
internal static class ButcherEntityMultiplayer
{
    internal const string Marker="buffMaryBladeButcherEntityRemoteV1";
    static readonly ConditionalWeakTable<ClientInfo,Slot> Pending=new();
    static readonly System.Diagnostics.Stopwatch Clock=System.Diagnostics.Stopwatch.StartNew();
    static bool installed;
    internal static bool Enabled=>installed&&ButcherMapMultiplayer.Enabled;
    internal static void Install(bool nativeDamage)
    {
        if(!nativeDamage)return;
        ButcherBreathMultiplayer.CaptureCorpse=Before;
        ButcherBreathMultiplayer.CreditCorpse=After;
        installed=true;
    }
    internal readonly record struct Stamp(int Id,int Class,int Previous,int Current,int Limit)
    {
        internal bool Complete=>Id>0&&Class>=0&&Limit>0&&Previous>=0&&Previous<Limit&&Current==Limit;
    }
    sealed record Frame(World World,ClientInfo Peer,EntityPlayer Player,EntityAlive Body,int Before,int Limit,int Expected);
    sealed class Slot
    {
        internal Stamp Stamp;
        internal long Expires;
        internal WeakReference<World> World;
        internal WeakReference<EntityPlayer> Player;
        internal WeakReference<EntityAlive> Body;
    }
    static bool Current(World w)=>Enabled&&ButcherMapMultiplayer.Current(w,GameManager.Instance);
    internal static bool CanObserve(EntityPlayerLocal player)=>
        installed&&ButcherMapMultiplayer.CanObserve(player)&&ButcherMeal.HostEnablesRemote(Marker);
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
            ButcherMapMultiplayer.Remote(world,peer) is not EntityPlayer p||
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
        return new Frame(world,peer,p,body,before,limit,-before-damage.Strength);
    }
    static void After(object witness)
    {
        if(witness is not Frame f||!Current(f.World)||
            !ReferenceEquals(ButcherMapMultiplayer.Remote(f.World,f.Peer),f.Player)||
            f.Body.Health>0||!f.Body.IsDead()||f.Body.DeathHealth!=f.Expected||f.Body.DeathHealth> -f.Limit)return;
        var actual=f.World.GetEntity(f.Body.entityId);
        if(actual!=null&&!ReferenceEquals(actual,f.Body))return;
        var s=Pending.GetValue(f.Peer,_=>new Slot());
        s.Stamp=new Stamp(f.Body.entityId,f.Body.entityClass,f.Before,f.Limit,f.Limit);
        s.World=new(f.World);s.Player=new(f.Player);s.Body=new(f.Body);
        s.Expires=Clock.ElapsedMilliseconds+5000;
    }
    internal static void Report(NativeLocalHarvestObservation.Evidence e)
    {
        if(!e.Last||!CanObserve(e.Owner))return;
        var stamp=new Stamp(e.Corpse.entityId,e.Corpse.entityClass,e.Previous,e.Current,e.Limit);
        if(!stamp.Complete)return;
        ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageMaryBladeMapHarvest>()
            .EntityCompletion(stamp.Id,stamp.Class,stamp.Previous,stamp.Current,stamp.Limit));
    }
    internal static void Complete(World world,GameManager manager,ClientInfo peer,int id,int type,int before,uint after,uint limit)
    {
        if(after>int.MaxValue||limit>int.MaxValue)return;
        var stamp=new Stamp(id,type,before,(int)after,(int)limit);
        if(!stamp.Complete||!Current(world)||!ReferenceEquals(GameManager.Instance,manager)||
            ButcherMapMultiplayer.Remote(world,peer) is not EntityPlayer p||
            !Pending.TryGetValue(peer,out var s))return;
        if(Clock.ElapsedMilliseconds>s.Expires){Pending.Remove(peer);return;}
        if(s.Stamp!=stamp)return;
        Pending.Remove(peer); // consumed before credit, even if later validation fails
        if(!s.World.TryGetTarget(out var w)||!ReferenceEquals(w,world)||
            !s.Player.TryGetTarget(out var actor)||!ReferenceEquals(actor,p))return;
        var present=world.GetEntity(id);
        if(present!=null&&(!s.Body.TryGetTarget(out var body)||!ReferenceEquals(present,body)))return;
        ButcherMapMultiplayer.Award(peer,p);
    }
}
