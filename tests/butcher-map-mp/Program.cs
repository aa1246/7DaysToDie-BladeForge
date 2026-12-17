using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BladeForgeButcherResearch;
using UnityEngine;
using static BladeForgeButcherResearch.ButcherMapReceipt;

int total=0;
void Check(bool success, string label) {total++;if(!success)throw new Exception(label);}
void HookField(string name,object value)=>typeof(ButcherMapMultiplayer)
    .GetField(name,BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,value);
HookField("enabled",true);
HookField("thread",Environment.CurrentManagedThreadId);
NetPackageManager.packageClassToPackageId[typeof(NetPackageMaryBladeMapHarvest)]=7;
var c=ConnectionManager.Instance;
var point=new Vector3i(12,50,15);
BlockValueRef at=point;
var key=new Stamp(12,50,15,2,0);
var air=new BlockValue{rawData=0,type=0,isair=true};
var corpse=new BlockValue{rawData=2,type=2,Block=new Block()};
var outOfRange=key with{X=500000};
ClientInfo Setup(bool book=true,bool remote=false)
{
    c.IsServer=!remote;
    c.Sent.Clear();c.Clients.map.Clear();
    GameManager.Instance.World=new World{Remote=remote,Block=corpse};
    var w=GameManager.Instance.World;
    var person=new EntityPlayerLocal{world=w,entityId=11,isEntityRemote=!remote,Progression=new Progression {Read=book}};
    w.Primary=person;
    var peer=new ClientInfo{entityId=11,loginDone=true,bAttachedToEntity=true};
    c.Clients.map.Add(11,peer);
    return peer;
}
void Apply(ClientInfo peer,bool consent=true,BlockValue? next=null,int local=11)
{
    var mgr=GameManager.Instance;
    mgr.Accept=consent;
    var edits=new List<BlockChangeInfo>{new(){blockValueRef=at,blockValue=next??air,bChangeBlockValue=true}};
    ButcherMapMultiplayer.ObserveStock(mgr,null,edits,new NetPackageSetBlock{Sender=peer,localPlayerThatChanged=local},mgr.World);
}
NetPackageMaryBladeMapHarvest Message(ClientInfo peer,Stamp data)
{
    return new NetPackageMaryBladeMapHarvest{Sender=peer}.Completion(data);
}
void Complete(ClientInfo peer,Stamp data)
{
    var mgr=GameManager.Instance;
    var wire=Message(peer,data);
    using var stream=new MemoryStream();
    wire.write(new PooledBinaryWriter(stream));
    Check(stream.Length==30,"fixed wire length: native ID plus one payload");
    stream.Position=sizeof(ushort);
    var decoded=new NetPackageMaryBladeMapHarvest{Sender=peer};
    decoded.read(new PooledBinaryReader(stream));
    decoded.ProcessPackage(mgr.World,mgr);
}
var p=Setup();
Complete(p,key);
Check(p.Sent.Count==0,"client request alone cannot award");
Apply(p);
Check(GameManager.Instance.World.Block.rawData==0,"stock actually mutated");
Complete(p,outOfRange);Check(p.Sent.Count==0,"wrong position rejected");
Complete(p,key with{Before=3});Check(p.Sent.Count==0,"wrong before image");
Complete(p,key);
Check(p.Sent.Count==1&&p.Sent[0] is NetPackageMaryBladeMapHarvest {Kind:2,EntityId:11,
    Rot:>=1 and <=10,Fat:>=1 and <=10,Leather:>=1 and <=10},"stock plus same original action awards three bounded quantities");
Complete(p,key);
Check(p.Sent.Count==1,"duplicate completion");
Apply(p);
Complete(p,key);
Check(p.Sent.Count==1,"nothing to harvest a second time");

p=Setup();Apply(p);
var race=new ClientInfo{entityId=11,loginDone=true,bAttachedToEntity=true};
c.Clients.map[11]=race;
Apply(race);
Complete(race,key);
c.Clients.map[11]=p;
Complete(p,key);
Check(race.Sent.Count==0&&p.Sent.Count==1,"second claimant cannot consume an already removed corpse");
p=Setup();Apply(p,true,next:new BlockValue{type=9,rawData=9});Complete(p,key with{After=9});
Check(p.Sent.Count==0,"unrelated replacement cannot turn into a corpse reward");
p=Setup();Apply(p,true,local:12);Complete(p,key);Check(p.Sent.Count==0,"stock owner correlation required");
p=Setup();Apply(p,false);Complete(p,key);Check(p.Sent.Count==0,"blocked world change");
p=Setup(false);Apply(p);Complete(p,key);Check(p.Sent.Count==0,"unread book");
p=Setup();Apply(p);p.loginDone=false;Complete(p,key);Check(p.Sent.Count==0,"disconnected");
p=Setup();Apply(p);GameManager.Instance.World.ChunkCache.Current=new Chunk();Complete(p,key);Check(p.Sent.Count==0,"world chunk replaced");
p=Setup();Apply(p);var other=new ClientInfo{entityId=11,loginDone=true,bAttachedToEntity=true};
c.Clients.map[11]=other;Complete(other,key);Check(other.Sent.Count==0,"new connection cannot use old receipt");
p=Setup();Apply(p);var w2=GameManager.Instance.World;w2.Block=corpse;
Complete(p,key);Check(p.Sent.Count==0,"stock restored original position");
p=Setup();new NetPackageMaryBladeMapHarvest().Award(11,1,2,3).ProcessPackage(GameManager.Instance.World,GameManager.Instance);
Check(NativeCorpseBackpack.Deliveries==0,"a client cannot send itself a reward on the server");
p=Setup(true,true);var w=GameManager.Instance.World;
ButcherMapMultiplayer.Report(new NativeCorpseBlockHarvest.Evidence(w,w.Primary,at,corpse.rawData,air.rawData));
Check(c.Sent.Count==1&&c.Sent[0] is NetPackageMaryBladeMapHarvest{Kind:1},"guest completion follows its local original harvest");
new NetPackageMaryBladeMapHarvest().Award(11,1,2,3).ProcessPackage(w,GameManager.Instance);
Check(NativeCorpseBackpack.Deliveries==1,"guest uses normal reward and overflow");
new NetPackageMaryBladeMapHarvest().Award(11,255,2,3).ProcessPackage(w,GameManager.Instance);
Check(NativeCorpseBackpack.Deliveries==1,"reject invalid reward bounds");
new NetPackageMaryBladeMapHarvest().Award(12,1,2,3).ProcessPackage(w,GameManager.Instance);
Check(NativeCorpseBackpack.Deliveries==1,"wrong recipient rejected");
ButcherMeal.Advertised=false;
new NetPackageMaryBladeMapHarvest().Award(11,1,2,3).ProcessPackage(w,GameManager.Instance);
Check(NativeCorpseBackpack.Deliveries==1,"world without opt-in cannot award");
ButcherMeal.Advertised=true;
var receipt=new ButcherMapReceipt();var ctx=new Context(new object(),new object(),new object());
foreach(long delta in new long[]{-1,0,1,4999,5000,5001,long.MaxValue})
{
    receipt.Remember(key,ctx,1);
    Check(receipt.Take(key,ctx,delta)==(delta>=1&&delta<=5001),"timeout");
    Check(!receipt.Take(key,ctx,delta),"never reuse a receipt");
}
int mapTotal=total;
ButcherEntityMultiplayer.Install(true,true);
EntityAlive Body(bool animal=false)
{
    EntityAlive b=animal?new EntityAlive():new EntityZombie();
    b.entityId=30;b.entityClass=12;b.EntityClass.DeadBodyHitPoints=50;b.DeathHealth=-30;
    if(animal){b.EntityClass.bIsAnimalEntity=true;b.EntityClass.itemsToDrop.Add(EnumDropEvent.Harvest,new(){new()});}
    return b;
}
void EntityHit(ClientInfo peer,EntityAlive body,bool changes=true,int amount=21,EnumDamageTypes kind=EnumDamageTypes.Bashing,int? senderId=null)
{
    var source=new DamageSourceEntity{AttackingItem=new(),Id=senderId??peer.entityId,Kind=kind};
    var witness=ButcherBreathMultiplayer.CaptureCorpse(body,new DamageResponse(amount,source),
        new NetPackageDamageEntity{Sender=peer,entityId=body.entityId,attackerEntityId=source.Id},GameManager.Instance.World);
    if(changes)body.DeathHealth-=amount;
    ButcherBreathMultiplayer.CreditCorpse(witness);
}
void EntityComplete(ClientInfo peer,int body=30,int before=30)
{
    var mgr=GameManager.Instance;
    using var stream=new MemoryStream();
    new NetPackageMaryBladeMapHarvest{Sender=peer}.EntityCompletion(body,12,before,50,50)
        .write(new PooledBinaryWriter(stream));
    Check(stream.Length==30,"entity completion same bounded native packet length");
    stream.Position=2;
    var decoded=new NetPackageMaryBladeMapHarvest{Sender=peer};decoded.read(new PooledBinaryReader(stream));
    decoded.ProcessPackage(mgr.World,mgr);
}
foreach(bool animal in new[]{false,true})
{
    p=Setup();var b=Body(animal);GameManager.Instance.World.Body=b;
    EntityComplete(p);Check(p.Sent.Count==0,"entity report alone cannot award");
    EntityHit(p,b);Check(p.Sent.Count==0,"native hit without local harvest does not award");
    EntityComplete(p,body:31);EntityComplete(p,before:29);Check(p.Sent.Count==0,"entity and original counter must match");
    EntityComplete(p);Check(p.Sent.Count==1&&p.Sent[0] is NetPackageMaryBladeMapHarvest{Kind:4,Rot:>=1 and <=10,Fat:>=1 and <=10,Leather:>=1 and <=10},"paired terminal reward");
    EntityComplete(p);EntityHit(p,b);EntityComplete(p);Check(p.Sent.Count==1,"no repeat for already finished corpse");
}
foreach(var mode in new[]{"kill","little","noMutation","wrongAttacker","notMelee","unread","replaced","expiredOrNewWorld","reconnect","wrongHeld"})
{
    p=Setup(mode!="unread");var b=Body();GameManager.Instance.World.Body=b;
    if(mode=="kill")b.Health=20;
    if(mode=="wrongHeld")GameManager.Instance.World.Primary.inventory.holdingItemItemValue.type=9;
    EntityHit(p,b,mode!="noMutation",mode=="little"?10:21,
        mode=="notMelee"?EnumDamageTypes.Heat:EnumDamageTypes.Bashing,mode=="wrongAttacker"?99:null);
    if(mode=="kill")b.Health=0;
    if(mode=="replaced")GameManager.Instance.World.Body=Body();
    if(mode=="expiredOrNewWorld"){var old=GameManager.Instance.World;GameManager.Instance.World=new World{Primary=old.Primary,Body=b};}
    if(mode=="reconnect"){p=new ClientInfo{entityId=11,loginDone=true,bAttachedToEntity=true};c.Clients.map[11]=p;}
    EntityComplete(p);
    Check(p.Sent.Count==0,mode+" cannot award");
}
p=Setup();var finished=Body();GameManager.Instance.World.Body=finished;EntityHit(p,finished);
GameManager.Instance.World.Body=null;EntityComplete(p);Check(p.Sent.Count==1,"normal native retirement after proved terminal harvest");
p=Setup();finished=Body();GameManager.Instance.World.Body=finished;
var peer2=new ClientInfo{entityId=12,loginDone=true,bAttachedToEntity=true};
GameManager.Instance.World.Other=new EntityPlayer{entityId=12,isEntityRemote=true};
c.Clients.map[12]=peer2;
EntityHit(p,finished);EntityHit(peer2,finished);EntityComplete(peer2);EntityComplete(p);
Check(peer2.Sent.Count==0&&p.Sent.Count==1,"two players competing for final native crossing");
p=Setup(true,true);w=GameManager.Instance.World;
ButcherEntityMultiplayer.Report(new NativeLocalHarvestObservation.Evidence(w,w.Primary,Body(),30,49,50,false));
Check(c.Sent.Count==0,"nonterminal client harvest does not report");
ButcherEntityMultiplayer.Report(new NativeLocalHarvestObservation.Evidence(w,w.Primary,Body(),30,50,50,true));
Check(c.Sent.Count==1&&c.Sent[0] is NetPackageMaryBladeMapHarvest{Kind:3},"completing client harvest sends matching observation");
int existing=total;
NetPackageMaryBladeMapHarvest Authorize(bool wild,bool third,bool fourth)
{
    var peer=Setup();var world=GameManager.Instance.World;
    world.Primary.Progression=new Progression{Read=fourth,Third=third};
    var b=Body(true);b.Wild=wild;world.Body=b;
    EntityHit(peer,b);EntityComplete(peer);
    return peer.Sent.Count==0?null:(NetPackageMaryBladeMapHarvest)peer.Sent[0];
}
var only3=Authorize(true,true,false);
Check(only3 is {Kind:4,Z:1,Rot:0,Fat:0,Leather:0},"server authorizes natural decline/receipt without accepting any amount");
Check(Authorize(false,true,false)==null,"summoned and unverifiable wildlife excluded");
var both=Authorize(true,true,true);
Check(both is {Kind:4,Z:1,Rot:>=1 and <=10},"one scoped acknowledgement for both books");
var only4=Authorize(false,true,true);
Check(only4 is {Kind:4,Z:0,Rot:>=1 and <=10},"no meat permission for unverified animal, IV preserved");
foreach(var row in new (int Raw,int Expected,bool Exact,bool Gap)[]{(0,0,true,false),(1,1,true,false),(5,2,true,false),
     (8,3,true,false),(100,3,true,false),(8,0,false,false),(8,0,true,true)})
{
    p=Setup(true,true);w=GameManager.Instance.World;w.Primary.Progression.Third=true;
    var animal=Body(true);w.Body=animal;
    // Keep IV on so even the fail-closed III cases receive the single valid IV response.
    ButcherEntityMultiplayer.Report(new(w,w.Primary,animal,0,row.Gap?25:30,50,false,0,true,true));
    ButcherEntityMultiplayer.Report(new(w,w.Primary,animal,30,50,50,true,row.Raw,row.Exact,true));
    Check(c.Sent.Count==1,"only final harvest requests handoff");
    int deliveries=NativeCorpseBackpack.Deliveries;
    new NetPackageMaryBladeMapHarvest().EntityAward(31,12,30,50,50,true,new(0,1,1,1)).ProcessPackage(w,GameManager.Instance);
    Check(NativeCorpseBackpack.Deliveries==deliveries,"wrong authorizing action rejected");
    both.ProcessPackage(w,GameManager.Instance);
    Check(NativeCorpseBackpack.Deliveries==deliveries+1&&NativeCorpseBackpack.Last.Meat==row.Expected
        &&NativeCorpseBackpack.Last.Rot==both.Rot,"exact bounded native meat and IV are delivered together once");
    both.ProcessPackage(w,GameManager.Instance);
    Check(NativeCorpseBackpack.Deliveries==deliveries+1,"replayed authority cannot settle twice");
}
p=Setup(false,true);w=GameManager.Instance.World;w.Primary.Progression.Third=true;
var wildGuest=Body(true);w.Body=wildGuest;
ButcherEntityMultiplayer.Report(new(w,w.Primary,wildGuest,0,30,50,false,5,true,true));
ButcherEntityMultiplayer.Report(new(w,w.Primary,wildGuest,30,50,50,true,2,true,true));
Check(c.Sent.Count==1,"III works independently of IV and combines multiple native receipt portions");
int prior=NativeCorpseBackpack.Deliveries;
only3.ProcessPackage(w,GameManager.Instance);
Check(NativeCorpseBackpack.Deliveries==prior+1&&NativeCorpseBackpack.Last is {Meat:2,Rot:0},"III-only permission awards the floor of 40 percent");
Console.WriteLine($"{total-existing} wild provenance, native meat, combined delivery and replay checks passed.");
Console.WriteLine($"{mapTotal} native-map checks and {existing-mapTotal} native-entity and delivery checks passed.");

public class PooledBinaryWriter : BinaryWriter { public PooledBinaryWriter(Stream s):base(s){} }
public class PooledBinaryReader : BinaryReader { public PooledBinaryReader(Stream s):base(s){} }
public abstract class NetPackage
{
    public ClientInfo Sender;
    public virtual void write(PooledBinaryWriter w)=>w.Write((ushort)7);
    public virtual void read(PooledBinaryReader r){}
    public abstract void ProcessPackage(World w,GameManager m);
}
public sealed class NetPackageSetBlock:NetPackage {public int localPlayerThatChanged; public override void ProcessPackage(World w,GameManager m){}}
public static class NetPackageManager
{
    public static Dictionary<Type,int> packageClassToPackageId=new();
    public static T GetPackage<T>() where T:NetPackage,new()=>new T();
}
public class ClientInfo
{
    public int entityId;
    public bool loginDone,bAttachedToEntity;
    public readonly List<NetPackage> Sent=new();
    public void SendPackage(NetPackage packet)=>Sent.Add(packet);
}
public class ClientList
{
    public readonly Dictionary<int,ClientInfo> map=new();
    public ClientInfo ForEntityId(int id)=>map.GetValueOrDefault(id);
}
public class ConnectionManager
{
    public static ConnectionManager Instance=new();
    public bool IsServer;
    public readonly ClientList Clients=new();
    public readonly List<NetPackage> Sent=new();
    public void SendToServer(NetPackage p)=>Sent.Add(p);
}
public class Progression
{
    public bool Read,Third;
    public Rank GetProgressionValue(string s)=>new((s=="III"?Third:Read)?1:0);
    public record Rank(int Level);
}
public class Entity
{
    public int entityId,entityClass,Health;
    public bool isEntityRemote;
    public bool IsDead()=>Health<=0;
    public Vector3 GetPosition()=>new(12,50,15);
}
public class EntityAlive:Entity
{
    public int DeathHealth;public bool Wild;
    public EntityClass EntityClass=new();
}
public class EntityZombie:EntityAlive {}
public class EntityClass
{
    public bool bIsAnimalEntity;
    public int DeadBodyHitPoints;
    public Dictionary<EnumDropEvent,List<object>> itemsToDrop=new();
}
public enum EnumDamageTypes { Bashing,Piercing,Heat }
public enum EnumDamageSource { External }
public class DamageSourceEntity
{
    public ItemValue AttackingItem;
    public int CreatorEntityId=-1,Id;
    public EnumDamageTypes Kind;
    public object BuffClass;
    public bool bTrapKillXP;
    public int getEntityId()=>Id;
    public EnumDamageSource GetSource()=>EnumDamageSource.External;
    public EnumDamageTypes GetDamageType()=>Kind;
}
public record struct DamageResponse(int Strength,DamageSourceEntity Source);
public class NetPackageDamageEntity:NetPackage
{
    public int entityId,attackerEntityId;
    public override void ProcessPackage(World w,GameManager m){}
}
public class EntityPlayer:EntityAlive
{
    public Progression Progression;
    public Inventory inventory=new();
    public EntityPlayer(){Health=100;Progression=new(){Read=true};}
}
public class EntityPlayerLocal:EntityPlayer { public World world; }
public class Inventory {public ItemValue holdingItemItemValue=new();}
public class ItemValue {public int type=1;public ItemClass ItemClass=new();}
public class ItemClass {public ItemActionAttack[] Actions={new ItemActionMelee()};}
public class ItemActionAttack {public record Bonus(float Damage);public Dictionary<string,Bonus> ToolBonuses=new(){{"Butcher",new(2)}};}
public class ItemActionMelee:ItemActionAttack {}
public class ItemActionDynamicMelee:ItemActionAttack {}
public enum BlockValueRefType { Block }
public readonly record struct Vector3i(int x,int y,int z);
public readonly record struct BlockValueRef(Vector3i Position)
{
    public BlockValueRefType Type=>BlockValueRefType.Block;
    public bool TryGetBlockPos(out Vector3i pos){pos=Position;return true;}
    public static implicit operator BlockValueRef(Vector3i pos)=>new(pos);
}
public sealed class BlockChangeInfo
{
    public BlockValueRef blockValueRef;
    public BlockValue blockValue;
    public bool bChangeBlockValue,bChangeDamage;
}
public enum EnumDropEvent {Harvest}
public sealed class Block
{
    public string GetBlockName()=>"goreBlockHumanCorpse";
    public int MaxDamage=10;public BlockValue DowngradeBlock=new(){isair=true};
    public Dictionary<EnumDropEvent,List<object>> itemsToDrop=new(){{EnumDropEvent.Harvest,new()}};
}
public struct BlockValue { public uint rawData;public int type,damage,rotation,meta;public bool isair,ischild;public Block Block; }
public sealed class Chunk {}
public sealed class ChunkCache { public Chunk Current=new(); public Chunk GetChunkFromWorldPos(BlockValueRef p)=>Current; }
public sealed class World
{
    public bool Remote;
    public readonly ChunkCache ChunkCache=new();
    public BlockValue Block;
    public EntityPlayerLocal Primary;
    public bool IsEditor()=>false;
    public bool IsRemote()=>Remote;
    public EntityPlayerLocal GetPrimaryPlayer()=>Primary;
    public EntityAlive Body; public EntityPlayer Other;
    public Entity GetEntity(int id)=>id==Primary?.entityId?Primary:id==Other?.entityId?Other:id==Body?.entityId?Body:null;
    public BlockValue GetBlock(BlockValueRef p)=>Block;
}
public sealed class PlatformUserIdentifierAbs {}
public class GameManager
{
    public static readonly GameManager Instance=new();
    public World World;
    public bool Accept=true;
    public void ChangeBlocks(PlatformUserIdentifierAbs p,List<BlockChangeInfo> changes)
    {if(Accept)foreach(var x in changes)World.Block=x.blockValue;}
}
namespace UnityEngine { public readonly record struct Vector3(float x,float y,float z)
{ public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
  public float sqrMagnitude=>x*x+y*y+z*z; } }
namespace BladeForgeButcherResearch
{
    internal static class ButcherBreathMultiplayer
    {
        internal static Func<Entity,DamageResponse,NetPackageDamageEntity,World,object> CaptureCorpse;
        internal static Action<object> CreditCorpse;
    }
    internal static class NativeLocalHarvestObservation
    {internal readonly record struct Evidence(World World,EntityPlayerLocal Owner,EntityAlive Corpse,int Previous,int Current,int Limit,bool Last,int ActualRawMeat=0,bool ExactRaw=true,bool TrackRaw=false);}
    internal static class ButcherWildOrigin {internal static bool Verified(World w,EntityAlive b)=>b.Wild;}
    internal static class ButcherContinueBleed {internal static void Complete(World w,GameManager m,ClientInfo s,int a,int b,int c,int d){}}
    internal static class ButcherMeal
    {
        internal static bool Advertised=true;
        internal static bool HostEnablesRemote(string marker)=>Advertised;
    }
    internal static class ButcherHarvestInterest {internal const string Book4="IV",Book3="III";}
    internal static class NativeCorpseBlockHarvest
    {
        internal readonly record struct Evidence(World World,EntityPlayerLocal Owner,BlockValueRef At,uint Before,uint Replacement)
        {internal bool StillRemoved()=>true;}
        internal static bool IsStockCorpse(string n)=>n=="goreBlockHumanCorpse";
        internal static bool ToolMatches(List<object> a,object b)=>true;
    }
    internal sealed class CorpseOverflowEvent {}
    internal readonly record struct HarvestReward(int Meat,int Rot,int Fat,int Leather);
    internal static class NativeCorpseBackpack
    {
        internal static int Deliveries;
        internal static HarvestReward Last;
        internal static bool TrySettleRemoteOverflow(CorpseOverflowEvent a,World w,EntityPlayerLocal p,HarvestReward r)
        {Last=r;Deliveries++;return true;}
        internal static bool TrySettleRemoteOverflow(CorpseOverflowEvent a,World w,EntityPlayerLocal p,HarvestReward r,Func<bool> auth)
            =>auth()&&TrySettleRemoteOverflow(a,w,p,r);
    }
}
namespace HarmonyLib
{
    public sealed class Harmony {public Harmony(string id){} public void Patch(MethodInfo target,HarmonyMethod transpiler){} public void UnpatchSelf(){}}
    public sealed class HarmonyMethod {public HarmonyMethod(Type t,string name){}}
    public static class AccessTools {
        public static MethodInfo DeclaredMethod(Type t,string name,Type[] args=null)
            =>t.GetMethod(name,BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
    }
    public sealed class CodeInstruction {
        public System.Reflection.Emit.OpCode opcode; public object operand;
        public readonly List<object> blocks=new();
        public CodeInstruction(System.Reflection.Emit.OpCode opcode,object operand=null){this.opcode=opcode;this.operand=operand;}
    }
}
