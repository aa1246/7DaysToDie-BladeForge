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
Console.WriteLine($"{total} paired native-map and bounded wire/delivery checks passed.");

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
    public bool Read;
    public Rank GetProgressionValue(string s)=>new(Read?1:0);
    public record Rank(int Level);
}
public class EntityPlayer
{
    public Progression Progression;
    public int entityId;
    public bool isEntityRemote;
    public Inventory inventory=new();
    public bool IsDead()=>false;
    public Vector3 GetPosition()=>new(12,50,15);
}
public class EntityPlayerLocal:EntityPlayer { public World world; }
public class Inventory {public ItemValue holdingItemItemValue=new();}
public class ItemValue {public ItemClass ItemClass=new();}
public class ItemClass {public ItemActionAttack[] Actions={new ItemActionMelee()};}
public class ItemActionAttack {public object ToolBonuses=new();}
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
    public EntityPlayer GetEntity(int id)=>id==Primary?.entityId?Primary:null;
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
namespace UnityEngine { public readonly record struct Vector3(float x,float y,float z); }
namespace BladeForgeButcherResearch
{
    internal static class ButcherMeal
    {
        internal static bool Advertised=true;
        internal static bool HostEnablesRemote(string marker)=>Advertised;
    }
    internal static class ButcherHarvestInterest {internal const string Book4="IV";}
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
        internal static bool TrySettleRemoteOverflow(CorpseOverflowEvent a,World w,EntityPlayerLocal p,HarvestReward r)
        {Deliveries++;return true;}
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
