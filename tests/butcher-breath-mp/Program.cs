using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BladeForgeButcherResearch;
using HarmonyLib;

static class QA
{
    static int count;
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);count++;}
    static (World,EntityPlayer,EntityZombie,NetPackageDamageEntity,DamageResponse) Setup()
    {
        var w=new World();var p=new EntityPlayer{world=w,entityId=7,isEntityRemote=true};
        var z=new EntityZombie{world=w,entityId=31,Health=5};
        var sender=new ClientInfo{loginDone=true,bAttachedToEntity=true,entityId=p.entityId};
        w.Z=z;w.P=p;ConnectionManager.Instance.Clients.One=sender;
        ConnectionManager.Instance.IsServer=true;GameManager.Instance.World=w;
        ButcherMeal.Remote=true;
        var source=new DamageSourceEntity{Id=p.entityId,AttackingItem=p.inventory.holdingItemItemValue};
        var data=new DamageResponse{Source=source,Strength=5};
        var packet=new NetPackageDamageEntity{Sender=sender,attackerEntityId=p.entityId,entityId=z.entityId,strength=5};
        return(w,p,z,packet,data);
    }
    static void Main()
    {
        var type=typeof(ButcherBreathMultiplayer);
        type.GetField("enabled",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,true);
        type.GetField("thread",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,Environment.CurrentManagedThreadId);
        var (w,p,z,packet,data)=Setup();
        ButcherBreathMultiplayer.ObserveNative(z,data,packet,w);
        Check(z.IsDead()&&z.NativeCalls==1&&p.Buffs.Issued==1&&packet.Sender.Sent==1&&packet.Sender.Last.entityId==p.entityId,"native kill completes once; only the credited remote client gets stock marker");
        ButcherBreathMultiplayer.ObserveNative(z,data,packet,w);
        Check(z.NativeCalls==2&&p.Buffs.Issued==1,"dead target cannot yield another reward");
        (w,p,z,packet,data)=Setup();p.Buffs.Has=true;
        ButcherBreathMultiplayer.ObserveNative(z,data,packet,w);
        Check(z.IsDead()&&p.Buffs.Issued==1,"another native kill can be credited immediately");
        (w,p,z,packet,data)=Setup(); data.Strength=3;
        ButcherBreathMultiplayer.ObserveNative(z,data,packet,w);
        Check(z.Health==2&&p.Buffs.Issued==0,"nonlethal");
        foreach(var c in new[]{
          ("no credit",(Action<World,EntityPlayer,EntityZombie,NetPackageDamageEntity,DamageResponse>)((ww,pp,zz,req,hit)=>zz.NoCredit=true)),
          ("different credited attacker",(ww,pp,zz,req,hit)=>zz.CreditOther=true),
          ("double award",(ww,pp,zz,req,hit)=>zz.Double=true),
          ("hit didn't settle",(ww,pp,zz,req,hit)=>zz.NoLoss=true),
          ("unauthenticated sender",(ww,pp,zz,req,hit)=>req.Sender.loginDone=false),
          ("not attached",(ww,pp,zz,req,hit)=>req.Sender.bAttachedToEntity=false),
          ("mismatched session",(ww,pp,zz,req,hit)=>ConnectionManager.Instance.Clients.One=new ClientInfo()),
          ("different packet attacker",(ww,pp,zz,req,hit)=>req.attackerEntityId=55),
          ("different native attacker",(ww,pp,zz,req,hit)=>hit.Source.Id=55),
          ("wrong zombie",(ww,pp,zz,req,hit)=>req.entityId=55),
          ("replica instead of authoritative zombie",(ww,pp,zz,req,hit)=>zz.isEntityRemote=true),
          ("non hostile",(ww,pp,zz,req,hit)=>zz.EntityClass.bIsEnemyEntity=false),
          ("client is not host",(ww,pp,zz,req,hit)=>ConnectionManager.Instance.IsServer=false),
          ("wrong world",(ww,pp,zz,req,hit)=>GameManager.Instance.World=new World()),
          ("not external",(ww,pp,zz,req,hit)=>hit.Source.Source=EnumDamageSource.Internal),
          ("not melee damage type",(ww,pp,zz,req,hit)=>hit.Source.Damage=EnumDamageTypes.Heat),
          ("periodic buff damage",(ww,pp,zz,req,hit)=>hit.Source.BuffClass=new object()),
          ("trap credit",(ww,pp,zz,req,hit)=>hit.Source.bTrapKillXP=true),
          ("indirect creator",(ww,pp,zz,req,hit)=>hit.Source.CreatorEntityId=47),
          ("non-melee item",(ww,pp,zz,req,hit)=>pp.inventory.holdingItemItemValue.ItemClass.Actions[0]=new ItemAction()),
          ("dual-purpose weapon",(ww,pp,zz,req,hit)=>pp.inventory.holdingItemItemValue.ItemClass.Actions[1]=new ItemAction()),
          ("different held item",(ww,pp,zz,req,hit)=>hit.Source.AttackingItem=new ItemValue{type=99}),
          ("missing weapon proof",(ww,pp,zz,req,hit)=>hit.Source.AttackingItem=null),
          ("out of melee distance",(ww,pp,zz,req,hit)=>pp.Position=new Vec(100f)),
          ("actor dead",(ww,pp,zz,req,hit)=>pp.Health=0),
          ("book not read in server snapshot; no native credit message",(ww,pp,zz,req,hit)=>pp.Progression.Value.Level=0),
          ("native player progression changes before credit commit",(ww,pp,zz,req,hit)=>zz.DuringCredit=()=>pp.Progression.Value.Level=0),
          ("host snapshot has no progression; hold back optional stamina",(ww,pp,zz,req,hit)=>pp.Progression=null),
          ("host local uses original book logic",(ww,pp,zz,req,hit)=>pp.isEntityRemote=false),
        }){
            (w,p,z,packet,data)=Setup();
            c.Item2(w,p,z,packet,data);
            ButcherBreathMultiplayer.ObserveNative(z,data,packet,w);
            Check(z.NativeCalls==1&&p.Buffs.Issued==0&&packet.Sender.Sent==0,c.Item1);
        }
        (w,p,z,packet,data)=Setup();
        var credit=new NetPackageAddRemoveBuff{buffName=ButcherBreathMultiplayer.Credit,adding=true,entityId=7};
        Check(!ButcherBreathMultiplayer.BeforeBuff(credit,w,out _),"native intake refuses client requests for this marker");
        var other=new NetPackageAddRemoveBuff{buffName="other",adding=true,entityId=7};
        Check(ButcherBreathMultiplayer.BeforeBuff(other,w,out _),"ordinary stock buffs untouched");

        var guest=new EntityPlayerLocal{world=w,entityId=7,Stamina=96};
        w.P=guest;w.Remote=true;ConnectionManager.Instance.IsServer=false;
        Check(ButcherBreathMultiplayer.BeforeBuff(credit,w,out var before)&&ReferenceEquals(before,guest),"guest observes just its own credit");
        guest.Buffs.Has=true; ButcherBreathMultiplayer.AfterBuff(w,before);
        Check(guest.Stamina==100,"+12 capped to max");
        guest.Stamina=50;
        CallBuff(credit,w,guest);
        Check(guest.Stamina==62,"next authenticated native credit still grants during the hidden marker lifetime");
        p.Buffs.Has=false;
        guest.Buffs.Has=false;guest.Progression.Value.Level=0;CallBuff(credit,w,guest);
        Check(guest.Stamina==62,"book still required on actual player");
        guest.Buffs.Has=false;guest.Progression.Value.Level=1;ButcherMeal.Remote=false;CallBuff(credit,w,guest);
        Check(guest.Stamina==62,"old host / no received definition no reward");
        guest.Buffs.Has=false;ButcherMeal.Remote=true;credit.entityId=999;CallBuff(credit,w,guest);
        Check(guest.Stamina==62,"wrong player no reward");
        guest.Buffs.Has=false;credit.entityId=7;
        ButcherBreathMultiplayer.BeforeBuff(credit,w,out before);
        ButcherBreathMultiplayer.AfterBuff(w,before);
        Check(guest.Stamina==62,"unapplied native buff cannot grant");
        // Loaded buff is inert: a reload does not call the credit receipt.
        guest.Buffs.Has=true;ButcherBreathMultiplayer.AfterBuff(w,guest,false);
        Check(guest.Stamina==62,"saved marker without a new authenticated notification is inert");
        var native=typeof(Entity).GetMethod(nameof(Entity.ProcessDamageResponse));
        var hit=new CodeInstruction(OpCodes.Callvirt,native);
        var edited=ButcherBreathMultiplayer.Rewrite(new[]{hit}).ToArray();
        Check(edited.Length==3&&edited[0].opcode==OpCodes.Ldarg_0&&edited[1].opcode==OpCodes.Ldarg_1&&edited[2].opcode==OpCodes.Call,
            "only the native damage call is routed, preserving its stack");
        Console.WriteLine(count+" existing stamina checks passed.");
        Check(ButcherOpening.TryInstall(),"test native hooks installed");
        var hub=GameManager.Instance;var cm=ConnectionManager.Instance;
        foreach(bool remote in new[]{false,true})for(int repeat=0;repeat<50;repeat++)
        {
            var actor=new EntityPlayerLocal{entityId=11};
            hub.World=actor.world=new World{P=actor,Remote=remote};
            cm.IsServer=!remote;
            ButcherMeal.Remote=false;
            UnityEngine.Time.timeAsDouble=0;
            if(remote){ButcherOpening.Attack(actor);Check(ButcherOpening.Count(actor)==0,"unadvertised remote world");}
            ButcherMeal.Remote=true;
            actor.Progression.Value.Level=0;
            ButcherOpening.Attack(actor);Check(ButcherOpening.Count(actor)==0,"unread volume");
            actor.Progression.Value.Level=1;
            ButcherOpening.Attack(actor);
            UnityEngine.Time.timeAsDouble=2;
            ButcherOpening.Attack(actor);
            Check(ButcherOpening.Count(actor)==2,"two actual attacks");
            UnityEngine.Time.timeAsDouble=5;
            var nativeMod=typeof(ButcherOpening).GetMethod("ApplyNativeCount",BindingFlags.NonPublic|BindingFlags.Static);
            var args=new object[]{new BuffClass{ Name=ButcherOpening.Boost },actor,PassiveEffects.AttacksPerMinute,actor.Buffs.Stack};
            Check((bool)nativeMod.Invoke(null,args)&&actor.Buffs.Stack.StackEffectMultiplier==1,"first expired despite later attack");
            UnityEngine.Time.timeAsDouble=7;
            Check(!(bool)nativeMod.Invoke(null,args)&&ButcherOpening.Count(actor)==0,"second expired at own boundary");
            ButcherOpening.Attack(actor);
            actor.Health=0;Check(ButcherOpening.Count(actor)==0,"death clears all layers");
        }
        // An authoritative nonlethal melee weapon strike grants one private stack.
        foreach(string mode in new[]{"valid","no damage","tool","ranged","unarmed","forged","wrong item","out of reach","bleed","missing book"})
        {
            (w,p,z,packet,data)=Setup();data.Strength=3;
            if(mode=="no damage")z.NoLoss=true;
            if(mode=="tool")p.inventory.holdingItemItemValue.ItemClass.ItemTags=new FastTags<TagGroup.Global>(7);
            if(mode=="ranged")p.inventory.holdingItemItemValue.ItemClass.ItemTags=new FastTags<TagGroup.Global>(18);
            if(mode=="unarmed")p.inventory.holdingItemItemValue.ItemClass.ItemTags=new FastTags<TagGroup.Global>(1);
            if(mode=="forged")packet.attackerEntityId=99;
            if(mode=="wrong item")data.Source.AttackingItem=new ItemValue{type=19};
            if(mode=="out of reach")p.Position=new Vec(100);
            if(mode=="bleed")data.Source.BuffClass=new object();
            if(mode=="missing book")p.Progression.Value.Level=0;
            ButcherBreathMultiplayer.ObserveNative(z,data,packet,w);
            Check(packet.Sender.Sent==(mode=="valid"?1:0),mode);
            if(mode=="valid")Check(packet.Sender.Last.buffName==ButcherOpening.HitCredit,"confirmed hit sends only the private I marker");
        }
        var receipt=new NetPackageAddRemoveBuff{buffName=ButcherOpening.HitCredit,adding=true,entityId=3};
        var client=new EntityPlayerLocal{entityId=3};
        var remoteWorld=new World{P=client,Remote=true};
        hub.World=client.world=remoteWorld;
        cm.IsServer=true;
        ButcherOpening.StockBuff(receipt,remoteWorld);Check(ButcherOpening.Count(client)==0,"server refuses client supplied opening hit");
        cm.IsServer=false;
        ButcherMeal.Remote=false;ButcherOpening.StockBuff(receipt,remoteWorld);Check(ButcherOpening.Count(client)==0,"no matching authenticated host rule");
        ButcherMeal.Remote=true;receipt.entityId=77;ButcherOpening.StockBuff(receipt,remoteWorld);Check(ButcherOpening.Count(client)==0,"other player gets no stack");
        receipt.entityId=3;
        Check(!ButcherOpening.StockBuff(receipt,remoteWorld)&&ButcherOpening.Count(client)==1,"own host grant is consumed once as a stack without installing the marker");
        Check(!ButcherOpening.StockBuff(new NetPackageAddRemoveBuff{buffName=ButcherOpening.Boost}),"never accepts display stacks from packets");
        Check(ButcherOpening.StockBuff(new NetPackageAddRemoveBuff{buffName=ButcherBreathMultiplayer.Credit}),"does not intercept V");
        Console.WriteLine(count+" total native stamina and owning player's attack-speed adapter checks passed.");
    }
    static void CallBuff(NetPackageAddRemoveBuff packet,World w,EntityPlayerLocal p)
    {
        ButcherBreathMultiplayer.BeforeBuff(packet,w,out var mark);
        p.Buffs.Has=true;
        ButcherBreathMultiplayer.AfterBuff(w,mark);
    }
}
namespace HarmonyLib {
 public class CodeInstruction {
  public OpCode opcode; public object operand; public List<object> blocks=new();
  public CodeInstruction(OpCode op,object arg=null){opcode=op;operand=arg;}
 }
 public class Harmony {public Harmony(string id){} public void Patch(MethodInfo m,HarmonyMethod prefix=null,HarmonyMethod postfix=null,HarmonyMethod transpiler=null){} public void UnpatchSelf(){}}
 public class HarmonyMethod {public HarmonyMethod(Type t,string n){}}
 public static class AccessTools {public static MethodInfo DeclaredMethod(Type t,string n,Type[] a=null){
  const BindingFlags b=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
  return a==null?t.GetMethod(n,b):t.GetMethod(n,b,null,a,null);
 }}
}
namespace BladeForgeButcherResearch {
 internal static class ButcherMeal {internal static bool Remote;internal static bool HostEnablesRemote(string name)=>Remote&&(name==ButcherBreathMultiplayer.Credit||name==ButcherOpening.RemoteRules);}
}
public class GameManager {public static bool IsDedicatedServer;public static GameManager Instance=new();public World World;
 public void AwardKill(EntityAlive killer,EntityAlive target)=>ButcherBreathMultiplayer.StockCredit(killer,target);
}
public class World {public EntityPlayer P;public EntityZombie Z;public EntityAlive Other;public bool Remote,Editor;
 public bool IsRemote()=>Remote;public bool IsEditor()=>Editor;public EntityPlayerLocal GetPrimaryPlayer()=>P as EntityPlayerLocal;
 public Entity GetEntity(int id)=>id==P?.entityId?P:id==Z?.entityId?Z:id==Other?.entityId?Other:null;
}
public class ConnectionManager {public static ConnectionManager Instance=new();public bool IsServer;public ClientSet Clients=new();}
public class ClientSet {public ClientInfo One;public ClientInfo ForEntityId(int n)=>One?.entityId==n?One:null;}
public class ClientInfo {public int entityId,Sent;public bool loginDone,bAttachedToEntity;public NetPackageAddRemoveBuff Last;public void SendPackage(NetPackageAddRemoveBuff msg){Sent++;Last=msg;}}
public class NetPackageDamageEntity {public ClientInfo Sender;public int entityId,attackerEntityId,strength;public void ProcessPackage(World w,GameManager g){}}
public class NetPackageAddRemoveBuff {public int entityId;public string buffName;public bool adding;public void ProcessPackage(World w,GameManager g){}
 public NetPackageAddRemoveBuff Setup(int id,string name,float duration,bool add,int from,Vector3i pos){entityId=id;buffName=name;adding=add;return this;}}
public struct Vector3i {public static Vector3i zero;}
public static class NetPackageManager {public static T GetPackage<T>() where T:new()=>new();}

public enum EnumDamageSource {External,Internal}
public enum EnumDamageTypes {Bashing,Piercing,Heat}
public class DamageSource {public int Id,CreatorEntityId=-1;public bool bTrapKillXP;public object BuffClass;public EnumDamageSource Source;public EnumDamageTypes Damage;public ItemValue AttackingItem;
 public int getEntityId()=>Id;public EnumDamageSource GetSource()=>Source;public EnumDamageTypes GetDamageType()=>Damage;
}
public class DamageSourceEntity:DamageSource {}
public struct DamageResponse {public DamageSource Source;public int Strength;}
public struct Vec {public float X;public Vec(float x){X=x;}public float sqrMagnitude=>X*X;public static Vec operator-(Vec a,Vec b)=>new(a.X-b.X);}
public class Entity {public World world;public int entityId;public bool isEntityRemote;public int Health=100;public bool IsDead()=>Health<=0;public Vec Position;
 public Vec GetPosition()=>Position;public virtual void ProcessDamageResponse(DamageResponse d){}
}
public class EntityAlive:Entity {public DamageResponse lastDamageResponse;public EntityAlive entityThatKilledMe;}
public class EntityZombie:EntityAlive {
 public ZombieClass EntityClass=new();public int NativeCalls;public bool NoCredit,CreditOther,Double,NoLoss;public Action DuringCredit;
 public override void ProcessDamageResponse(DamageResponse d){
  NativeCalls++;if(IsDead()||NoLoss)return;lastDamageResponse=d;Health-=d.Strength;if(IsDead()&&!NoCredit){
   var actor=CreditOther?new EntityPlayer():world.P;GameManager.Instance.AwardKill(actor,this);DuringCredit?.Invoke();if(Double)GameManager.Instance.AwardKill(actor,this);
  }
 }
}
public class ZombieClass {public bool bIsEnemyEntity=true;}
public class EntityPlayer:EntityAlive {public Prog Progression=new();public Inventory inventory=new();public EntityBuffs Buffs=new();}
public class EntityPlayerLocal:EntityPlayer {public float Stamina;public float GetMaxStamina()=>100;}
public class Prog {public LevelValue Value=new();public LevelValue GetProgressionValue(string n)=>Value;}
public class LevelValue {public int Level=1;}
public class Inventory {public ItemValue holdingItemItemValue=new();}
public class ItemValue {public int type=3;public ItemClass ItemClass=new();}
public static class TagGroup{public struct Global{}}
public struct FastTags<T>{
 int mask;public FastTags(int v){mask=v;}
 public static FastTags<T> Parse(string tags)=>new(tags=="melee,weapon"?3:28);
 public bool All(FastTags<T> other)=>(mask&other.mask)==other.mask;
 public bool Any(FastTags<T> other)=>(mask&other.mask)!=0;
}
public class ItemClass {public FastTags<TagGroup.Global> ItemTags=new(3);
 public bool HasAllTags(FastTags<TagGroup.Global> t)=>ItemTags.All(t);
 public bool HasAnyTags(FastTags<TagGroup.Global> t)=>ItemTags.Any(t);
 public ItemAction[] Actions={new ItemActionMelee(),new ItemActionDynamicMelee()};}
public class ItemAction {}
public class ItemActionMelee:ItemAction {}
public class ItemActionDynamicMelee:ItemAction {}
public static class BuffManager {public static readonly Dictionary<string,object> Buffs=new(){["buffMaryBladeButcherBreathAwardV2"]=new object()};public static object GetBuff(string s)=>Buffs.TryGetValue(s,out var val)?val:null;}
public class BuffValue { public bool Remove,Finished;public uint DurationInTicks; public int StackEffectMultiplier; }
public class EntityBuffs {public BuffValue Stack;public BuffValue GetBuff(string s)=>Stack;
 public enum BuffStatus{Added};public bool Has;public int Issued;public bool HasBuff(string s)=>Has;
 public BuffStatus AddBuff(string s,bool _netSync){
   if(s==ButcherOpening.Boost){Stack??=new BuffValue();return BuffStatus.Added;}
   Issued++;Has=true;return BuffStatus.Added;
 }
}
namespace UnityEngine {public static class Time {public static double timeAsDouble;}}
public enum PassiveEffects{AttacksPerMinute}
public class BuffClass {public string Name;public void ModifyValue(){}public void GetModifiedValueData(){}}
public static class ModEvents {
 public struct SPlayerSpawnedInWorldData {public bool IsLocalPlayer;}
 public delegate void Spawn(ref SPlayerSpawnedInWorldData data);
 public static class PlayerSpawnedInWorld {public static void RegisterHandler(Spawn h){}}
}
