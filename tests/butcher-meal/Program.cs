using System;
using System.Collections.Generic;
using System.Reflection;
using BladeForgeButcherResearch;

static class Checks
{
    static int tested;
    static void Check(bool cond,string name)
    { if(!cond)throw new Exception(name); tested++; }
    static bool Same(float a,float b)=>Math.Abs(a-b)<.001f;
    static readonly ItemActionEat action=new() {Consume=true};
    static (EntityPlayerLocal,ItemActionEat.MyInventoryData) Setup(string item="foodGrilledMeat", int count=2)
    {
        var p=new EntityPlayerLocal(); var w=new World{Player=p}; p.world=w;
        GameManager.Instance.World=w; GameManager.IsDedicatedServer=false;ConnectionManager.Instance.IsServer=true;
        ConnectionManager.Instance.IsClient=false;ConnectionManager.Instance.IsConnected=false;
        WorldStaticData.Done=false;WorldStaticData.BuffOrigin.WasReceivedFromServer=WorldStaticData.EClientFileState.None;
        BuffManager.Buffs.Clear();
        p.inventory.Stack=new ItemStack{count=count,itemValue=new ItemValue{type=81,ItemClass=new ItemClass{Name=item}}};
        var data=new ItemActionEat.MyInventoryData{bEatingStarted=true,invData=new ItemInventoryData{holdingEntity=p,itemStack=p.inventory.Stack}};
        return (p,data);
    }
    static void Eat(EntityPlayerLocal p,ItemActionEat.MyInventoryData d,int basePoints,bool consume=true,bool digest=true)
    {
        var w=default(ButcherMeal.Witness);ButcherMeal.BeforeHeld(action,d,ref w);
        p.Buffs.Pending+=basePoints; p.Buffs.Digest=digest;
        if(consume)p.inventory.Stack.count--;
        ButcherMeal.AfterHeld(ref w);
    }
    static void Join(World world,WorldStaticData.EClientFileState source, bool ready,bool marker)
    {
        world.Remote=true;
        ConnectionManager.Instance.IsServer=false;
        ConnectionManager.Instance.IsClient=true;
        ConnectionManager.Instance.IsConnected=true;
        WorldStaticData.Done=ready;
        WorldStaticData.BuffOrigin.WasReceivedFromServer=source;
        if(marker)BuffManager.Buffs[ButcherMeal.RemoteRules]=new object();
    }
    sealed class PathStub : ButcherMeal.IMealPath
    {
        internal bool Reject, FailRollback;
        internal int Calls,Rollbacks;
        public void Install(){Calls++;if(Reject)throw new InvalidOperationException();}
        public void Rollback(){Rollbacks++;if(FailRollback)throw new InvalidOperationException();}
    }
    static void Main()
    {
        typeof(ButcherMeal).GetField("gameThread",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Environment.CurrentManagedThreadId);
        var heldPath=new PathStub();
        var inventoryPath=new PathStub {Reject=true, FailRollback=true};
        Check(!ButcherMeal.InstallVerifiedPath(false,inventoryPath)&&inventoryPath.Calls==0&&inventoryPath.Rollbacks==0,"unknown stock signature never installs");
        Check(ButcherMeal.InstallVerifiedPath(true,heldPath)&&heldPath.Calls==1&&heldPath.Rollbacks==0,"verified held path installs");
        Check(!ButcherMeal.InstallVerifiedPath(true,inventoryPath)&&inventoryPath.Calls==1&&inventoryPath.Rollbacks==1,"failed inventory hook rolls back itself");
        Check(heldPath.Rollbacks==0,"inventory failure cannot remove held hook");
        Check(ButcherMealRules.Books.Length==7 && new HashSet<string>(ButcherMealRules.Books).Count==7,"seven distinct books");
        var (p,d)=Setup();
        Eat(p,d,10);Check(Same(p.Buffs.Pending,11) && p.inventory.Stack.count==1,"grilled held +1 native queue, removes only stock item");
        Eat(p,d,10);Check(Same(p.Buffs.Pending,22),"consecutive meals have no cooldown");
        (p,d)=Setup("foodMeatStew");Eat(p,d,50);Check(Same(p.Buffs.Pending,55),"stew +10% without former cap");
        (p,d)=Setup("foodVegetableStew");Eat(p,d,20);Check(Same(p.Buffs.Pending,22),"non-meat nutrition qualifies");
        (p,d)=Setup("drinkJarBeer");Eat(p,d,20);Check(Same(p.Buffs.Pending,20),"drink is not native food");
        (p,d)=Setup();p.Stats.Food.ModifiedMax=200;Eat(p,d,110);Check(Same(p.Buffs.Pending,121),"no +8 cap");
        (p,d)=Setup("foodBaconAndEggs");p.Stats.Food.Value=59;p.Buffs.Pending=2;
        Eat(p,d,36);Check(Same(p.Buffs.Pending,41),"space subtracts existing digestion and original food");
        (p,d)=Setup();p.Stats.Food.Value=95;Eat(p,d,10);
        Check(Same(p.Buffs.Pending,10),"full after base, no bonus or cooldown");
        foreach(var book in ButcherMealRules.Books)
        {
            (p,d)=Setup();p.Progression.Missing=book;Eat(p,d,10);
            Check(Same(p.Buffs.Pending,10),"missing "+book);
        }
        (p,d)=Setup("foodRawMeat");Eat(p,d,2);Check(Same(p.Buffs.Pending,2.2f),"any positive native nutrition qualifies");
        (p,d)=Setup();Eat(p,d,10,false);Check(Same(p.Buffs.Pending,10),"unconsumed stack rejected");
        (p,d)=Setup();Eat(p,d,9);Check(Same(p.Buffs.Pending,9.9f),"uses actual points, even if native recipe values change");
        (p,d)=Setup();Eat(p,d,0);Check(Same(p.Buffs.Pending,0),"no queue increase does not award bonus");
        (p,d)=Setup();Eat(p,d,10,digest:false);Check(Same(p.Buffs.Pending,10),"cannot create a new digester");
        (p,d)=Setup();p.Buffs.Processor=new BuffValue();
        Eat(p,d,10,digest:false);Check(Same(p.Buffs.Pending,11),"first meal digests when stock processor starts next tick");
        (p,d)=Setup();p.Buffs.Processor=new BuffValue{Started=true};
        Eat(p,d,10,digest:false);Check(Same(p.Buffs.Pending,10),"already-started processor with no digester is not restarted");
        (p,d)=Setup();p.Buffs.Processor=new BuffValue{Remove=true};
        Eat(p,d,10,digest:false);Check(Same(p.Buffs.Pending,10),"dying processor ignored");
        (p,d)=Setup();d.bEatingStarted=false;Eat(p,d,10);Check(Same(p.Buffs.Pending,10),"cancelled/native duplicate completion ignored");
        (p,d)=Setup();d.indexInEntityOfAction=1;Eat(p,d,10);Check(Same(p.Buffs.Pending,10),"not a primary food action");
        (p,d)=Setup();p.world.Remote=true;Eat(p,d,10);Check(Same(p.Buffs.Pending,10),"remote world without client connection is vanilla");
        foreach(var source in Enum.GetValues<WorldStaticData.EClientFileState>())
        foreach(var ready in new[]{false,true})
        foreach(var marker in new[]{false,true})
        {
            (p,d)=Setup();Join(p.world,source,ready,marker);
            Eat(p,d,10);
            bool allowed=source==WorldStaticData.EClientFileState.Received && ready && marker;
            Check(Same(p.Buffs.Pending,allowed?11:10),"new host XML + completed sync only "+source);
        }
        (p,d)=Setup();Join(p.world,WorldStaticData.EClientFileState.Received,true,true);
        p.isEntityRemote=true;Eat(p,d,10);Check(Same(p.Buffs.Pending,10),"never apply to a remote actor");
        (p,d)=Setup();Join(p.world,WorldStaticData.EClientFileState.Received,true,true);
        p.world.Player=new EntityPlayerLocal();Eat(p,d,10);Check(Same(p.Buffs.Pending,10),"never apply to a non-owning player");
        (p,d)=Setup();Join(p.world,WorldStaticData.EClientFileState.Received,true,true);
        var inFlight=default(ButcherMeal.Witness);ButcherMeal.BeforeHeld(action,d,ref inFlight);
        ConnectionManager.Instance.IsConnected=false;p.Buffs.Digest=true;p.Buffs.Pending=10;p.inventory.Stack.count--;
        ButcherMeal.AfterHeld(ref inFlight);
        Check(Same(p.Buffs.Pending,10),"disconnect during stock action denies bonus");
        (p,d)=Setup();GameManager.IsDedicatedServer=true;Eat(p,d,10);Check(Same(p.Buffs.Pending,10),"dedicated is vanilla");
        (p,d)=Setup();p.world.Editor=true;Eat(p,d,10);Check(Same(p.Buffs.Pending,10),"editor is vanilla");
        (p,d)=Setup();p.Buffs.RejectCooldown=true;Eat(p,d,10);Check(Same(p.Buffs.Pending,11),"cooldown no longer relevant");
        (p,d)=Setup();var ctl=new XUiC_ItemStack{ItemStack=new ItemStack{count=1,itemValue=p.inventory.Stack.itemValue}};
        var witness=default(ButcherMeal.Witness);ButcherMeal.BeforeInstant(action,p,p.inventory.Stack,false,ctl,ref witness);
        ctl.ItemStack=new ItemStack();p.Buffs.Pending=10;p.Buffs.Digest=true;
        ButcherMeal.AfterInstant(true,ctl,ref witness);
        Check(Same(p.Buffs.Pending,11),"instant inventory consume on last stack");
        ButcherMeal.AfterInstant(true,ctl,ref witness);
        Check(Same(p.Buffs.Pending,11),"no double award on re-entry");
        Check(ButcherMealRules.Bonus(float.NaN,10,5,100)==0&&ButcherMealRules.Bonus(0,float.PositiveInfinity,5,100)==0,"bad floats fail closed");
        var rand=new Random(703);
        for(int i=0;i<10000;i++)
        {
            int stock=1+rand.Next(125);float before=(float)rand.NextDouble()*150f;
            float after=before+stock, cap=100+rand.Next(100), food=(float)rand.NextDouble()*cap;
            float extra=ButcherMealRules.Bonus(before,after,food,cap);
            Check(extra>=0&&extra<=.10f*(after-before)&&
                (extra==0||food+after+extra<=cap+.001f),"bonus bounds and no added overflow");
        }
        Console.WriteLine(tested+" meal scope, two native transactions and nutrition checks passed.");
    }
}

public struct Vector3i {}
public class GameManager { public static readonly GameManager Instance=new(); public static bool IsDedicatedServer;public World World; }
public class World { public bool Remote,Editor;public EntityPlayerLocal Player;
    public bool IsRemote()=>Remote;public bool IsEditor()=>Editor;public EntityPlayerLocal GetPrimaryPlayer()=>Player; }
public class ConnectionManager {public static ConnectionManager Instance=new();public bool IsServer=true,IsClient,IsConnected;}
public static class WorldStaticData {
    public enum EClientFileState {None,Received,LoadLocal}
    public class Info {public EClientFileState WasReceivedFromServer;}
    public static readonly Info BuffOrigin=new();
    public static bool Done;
    public static bool AllConfigsReceivedAndLoaded()=>Done;
    public static Info getLoadInfoForName(string name,out int idx){idx=0;return name=="buffs"?BuffOrigin:null;}
}
public static class BuffManager {
    public static readonly Dictionary<string,object> Buffs=new();
    public static object GetBuff(string key)=>Buffs.TryGetValue(key,out var value)?value:null;
}
public struct FastTags<T> { public bool IsFood;public static FastTags<T> Parse(string tag)=>new(){IsFood=tag=="food"};public bool Test_AnySet(FastTags<T> tag)=>IsFood&&tag.IsFood;}
public static class TagGroup{public struct Global{}}
public class ItemClass {public string Name;public FastTags<TagGroup.Global> ItemTags=>new(){IsFood=Name?.StartsWith("food")==true};}
public class ItemValue {public int type,MaxUseTimes; public ItemClass ItemClass;}
public class ItemStack {public int count; public ItemValue itemValue;}
public class ItemInventoryData {public EntityAlive holdingEntity; public int slotIdx; public ItemStack itemStack;}
public class ItemActionData {public ItemInventoryData invData; public int indexInEntityOfAction;}
public class ItemActionEat {
    public bool Consume;
    public class MyInventoryData:ItemActionData {public bool bEatingStarted;}
    public bool ExecuteInstantAction(EntityAlive p,ItemStack s,bool h,XUiC_ItemStack x)=>false;
}
public class Inventory {public ItemStack Stack;public int holdingItemIdx;public ItemStack GetItem(int slot)=>Stack;}
public class XUiC_ItemStack {public ItemStack ItemStack;}
public class EntityAlive {}
public class EntityPlayerLocal:EntityAlive {
    public World world;public bool isEntityRemote,Dead;public bool IsDead()=>Dead;
    public readonly Inventory inventory=new();public readonly Progression Progression=new();public readonly EntityBuffs Buffs=new();
    public readonly Stats Stats=new();
}
public class Progression {public string Missing;public Prog GetProgressionValue(string s)=>new(){Level=s==Missing?0:1};}
public class Prog {public int Level;}
public class Stats {public readonly Stat Food=new();}
public class Stat {public float Value,ModifiedMax=100;}
public enum CVarOperation {add}
public class BuffValue {public bool Invalid,Remove,Finished,Paused,Started;}
public class EntityBuffs {
    public enum BuffStatus {Added,Failed}
    public BuffValue Processor;
    public BuffValue GetBuff(string name)=>name=="buffHealFood"&&Digest?new BuffValue():name=="buffProcessConsumables"?Processor:null;
    public bool Digest,Cool,RejectCooldown;public float Pending;
    public bool HasBuff(string name)=>name=="buffHealFood"?Digest:Cool;
    public float GetCustomVar(string name)=>Pending;
    public void SetCustomVar(string _name,float value,bool _netSync,CVarOperation _operation)=>Pending+=value;
    public BuffStatus AddBuff(string name,bool _netSync) {
        if(RejectCooldown)return BuffStatus.Failed;
        Cool=true;return BuffStatus.Added;
    }
}
namespace HarmonyLib {
 public class Harmony {public Harmony(string id){} public void UnpatchSelf(){}
    public void Patch(MethodInfo m,HarmonyMethod prefix,HarmonyMethod postfix){}}
 public class HarmonyMethod {public HarmonyMethod(Type type,string name){}}
 public static class AccessTools {public static MethodInfo DeclaredMethod(Type type,string name,Type[] args)=>null;}
}
