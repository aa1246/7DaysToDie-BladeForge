using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BladeForgeButcherResearch;
using HarmonyLib;

static class Checks
{
    static int n;
    static void Assert(bool value,string why){if(!value)throw new Exception(why);n++;}
    static (World,EntityPlayerLocal,EntityZombie,DamageSourceEntity,NetPackageRangeCheckDamageEntity) Fixture()
    {
        var w=new World();var p=new EntityPlayerLocal{entityId=42,world=w};
        var z=new EntityZombie{entityId=891,isEntityRemote=true};w.p=p;w.z=z;
        GameManager.Instance.World=w;GameManager.IsDedicatedServer=false;ButcherMeal.HasRules=true;ButcherRetreat.Awards=0;
        var s=new DamageSourceEntity{Id=z.entityId};
        var native=new NetPackageRangeCheckDamageEntity{entityId=p.entityId,attackerEntityId=z.entityId,strength=4};
        return(w,p,z,s,native);
    }
    static void Main()
    {
        typeof(ButcherRetreatRemote).GetField("gameThread",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Environment.CurrentManagedThreadId);
        var (w,p,z,s,native)=Fixture();
        var move=ButcherRetreatRemote.ObserveStrike(p,s,4,true,.4f,native,w);
        Assert(move==4&&p.Hits==1&&p.Strength==4&&p.Critical&&p.Impulse==.4f&&p.Stats.Health.Value==36&&ButcherRetreat.Awards==1,
           "observes only the single original accepted native strike and the true threshold");
        Assert(Math.Abs(ButcherRetreatRules.ExtraRunSpeed(.09f)-.03f)<.0001f&&ButcherRetreatRules.ExtraRunSpeed(.15f)==0,
            "heart beat receives only the greater positive bonus");
        foreach(var entry in new[]{
            ("no host rules",(Action<World,EntityPlayerLocal,EntityZombie,DamageSourceEntity,NetPackageRangeCheckDamageEntity>)((_,_,_,_,_)=>ButcherMeal.HasRules=false)),
            ("server instead of guest",(w,p,z,s,b)=>w.Remote=false),
            ("wrong installed world",(w,p,z,s,b)=>GameManager.Instance.World=new World()),
            ("dedicated runtime",(w,p,z,s,b)=>GameManager.IsDedicatedServer=true),
            ("editor",(w,p,z,s,b)=>w.Editor=true),
            ("remote body",(w,p,z,s,b)=>p.isEntityRemote=true),
            ("different target",(w,p,z,s,b)=>b.entityId=17),
            ("different attacker",(w,p,z,s,b)=>s.Id=900),
            ("unknown packet attacker",(w,p,z,s,b)=>w.z=null),
            ("allied or nonhostile",(w,p,z,s,b)=>z.EntityClass.bIsEnemyEntity=false),
            ("vanished zombie",(w,p,z,s,b)=>z.Dead=true),
            ("not authoritative NPC copy",(w,p,z,s,b)=>z.isEntityRemote=false),
            ("foreign special item",(w,p,z,s,b)=>z.inventory.holdingItemItemValue.ItemClass.Name="meleeHandZombieOtherMod"),
            ("owner hasn't learned it",(w,p,z,s,b)=>p.Progression.Value.Level=0),
            ("bleeding or periodic",(w,p,z,s,b)=>s.BuffClass=new object()),
            ("fall or alien class",(w,p,z,s,b)=>s.Damage=EnumDamageTypes.Falling),
            ("not external",(w,p,z,s,b)=>s.Source=EnumDamageSource.Internal),
            ("trap credit",(w,p,z,s,b)=>s.CreatorEntityId=7),
            ("transferred damage",(w,p,z,s,b)=>b.bIsDamageTransfer=true),
            ("different raw strength",(w,p,z,s,b)=>b.strength=17),
            ("blocked native hit",(w,p,z,s,b)=>p.Block=true),
            ("no HP loss",(w,p,z,s,b)=>p.NoLoss=true),
            ("nested unrelated damage",(w,p,z,s,b)=>p.ForeignResponse=true),
            ("death",(w,p,z,s,b)=>p.Stats.Health.Value=2),
            ("does not cross",(w,p,z,s,b)=>p.Stats.Health.Value=68),
            ("already under",(w,p,z,s,b)=>p.Stats.Health.Value=38),
            ("max changes during hit",(w,p,z,s,b)=>p.ChangeMax=true)
        }){
            (w,p,z,s,native)=Fixture();entry.Item2(w,p,z,s,native);
            ButcherRetreatRemote.ObserveStrike(p,s,4,false,1,native,w);
            Assert(ButcherRetreat.Awards==0&&p.Hits==1,entry.Item1);
        }

        var method=typeof(Entity).GetMethod(nameof(Entity.DamageEntity));
        var label=new DynamicMethod("label",typeof(void),Type.EmptyTypes).GetILGenerator().DefineLabel();
        var hit=new CodeInstruction(OpCodes.Callvirt,method);hit.labels.Add(label);
        var patched=ButcherRetreatRemote.Rewrite(new[]{new CodeInstruction(OpCodes.Nop),hit,new CodeInstruction(OpCodes.Pop)}).ToArray();
        Assert(patched.Length==5&&patched[1].opcode==OpCodes.Ldarg_0&&patched[1].labels.Contains(label)&&
            patched[2].opcode==OpCodes.Ldarg_1&&patched[3].opcode==OpCodes.Call&&
            ((MethodInfo)patched[3].operand).Name=="ObserveStrike"&&patched[4].opcode==OpCodes.Pop,"one narrow witness, same native IL labels and return path");
        Assert(ButcherRetreatRemote.Rewrite(new[]{new CodeInstruction(OpCodes.Callvirt,method),new CodeInstruction(OpCodes.Callvirt,method)})
              .All(c=>c.opcode==OpCodes.Callvirt),"ambiguous native shape is not modified");
        Console.WriteLine(n+" checks for remote retreat, native damage preservation and eligibility passed.");
    }
}

namespace HarmonyLib {
 public class CodeInstruction {public OpCode opcode;public object operand;public List<Label> labels=new();public List<object> blocks=new();public CodeInstruction(OpCode code,object o=null){opcode=code;operand=o;}}
 public class Harmony {public Harmony(string id){} public void UnpatchSelf(){} public void Patch(MethodInfo m,HarmonyMethod transpiler){}}
 public class HarmonyMethod {public HarmonyMethod(Type type,string name){}}
 public static class AccessTools {public static MethodInfo DeclaredMethod(Type type,string name,Type[] args=null)=>args==null?type.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance):type.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance,null,args,null);}
}
namespace BladeForgeButcherResearch {
 internal static class ButcherMeal {internal static bool HasRules;internal static bool HostEnablesRemote(string marker)=>HasRules&&marker==ButcherRetreatRemote.Rules;}
 internal static class ButcherRetreat {
  internal static int Awards;
  internal static void StartWindow(EntityPlayerLocal p,float before,float maxBefore) {
   if(ButcherRetreatRules.Crossed(before,p.Stats.Health.Value,maxBefore,p.Stats.Health.ModifiedMax,0,0))Awards++;
  }
 }
}
public class GameManager {public static GameManager Instance=new();public static bool IsDedicatedServer;public World World;}
public class World {public EntityPlayerLocal p;public EntityZombie z;public bool Remote=true,Editor;
 public bool IsRemote()=>Remote;public bool IsEditor()=>Editor;public EntityPlayerLocal GetPrimaryPlayer()=>p;
 public Entity GetEntity(int id)=>id==p?.entityId?p:id==z?.entityId?z:null;
}
public enum EnumDamageTypes {Bashing,Falling}
public enum EnumDamageSource {External,Internal}
public class DamageSource {public int CreatorEntityId=-1,Id;public object BuffClass;public EnumDamageTypes Damage;public EnumDamageSource Source;
 public int getEntityId()=>Id;public EnumDamageTypes GetDamageType()=>Damage;public EnumDamageSource GetSource()=>Source;
}
public class DamageSourceEntity:DamageSource {}
public struct DamageResponse {public DamageSource Source;}
public class Entity {public int entityId;public bool isEntityRemote,Dead;public virtual bool IsDead()=>Dead;
 public virtual int DamageEntity(DamageSource s,int amount,bool crit,float impulse=1)=>amount;
}
public class EntityPlayerLocal:Entity {
 public World world;public Stats Stats=new();public Progression Progression=new();public int Hits,Strength;public bool Block,NoLoss,ChangeMax,Critical,ForeignResponse;public DamageResponse RecordedDamage;public float Impulse;
 public override int DamageEntity(DamageSource s,int amount,bool crit,float impulse=1){Hits++;Strength=amount;Critical=crit;Impulse=impulse;if(Block)return -1;RecordedDamage=new DamageResponse{Source=ForeignResponse?new DamageSource():s};if(!NoLoss)Stats.Health.Value-=amount;Dead=Stats.Health.Value<=0;if(ChangeMax)Stats.Health.ModifiedMax-=10;return amount;}
}
public class EntityZombie:Entity {public EC EntityClass=new();public Inventory inventory=new();}
public class EC {public bool bIsEnemyEntity=true;}
public class Inventory {public ItemValue holdingItemItemValue=new();}
public class ItemValue {public ItemClass ItemClass=new();}
public class ItemClass {public string Name="meleeHandZombie01";public string GetItemName()=>Name;}
public class Stats {public Stat Health=new();}
public class Stat {public float Value=40,ModifiedMax=100;}
public class Progression {public Val Value=new();public Val GetProgressionValue(string s)=>s=="perkMaryBladeButcher06"?Value:null;}
public class Val {public int Level=1;}
public class NetPackageRangeCheckDamageEntity {public bool bIsDamageTransfer;public int entityId,attackerEntityId,strength;
 public EnumDamageTypes damageTyp;public EnumDamageSource damageStr;public void ProcessPackage(World w,GameManager g){}
}
