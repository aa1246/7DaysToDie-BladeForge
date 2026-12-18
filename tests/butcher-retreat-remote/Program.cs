using System;
using System.Reflection;
using BladeForgeButcherResearch;
int n=0;
void Check(bool v){if(!v)throw new Exception("Blood Surge native response case "+n);n++;}
typeof(ButcherRetreat).GetProperty(nameof(ButcherRetreat.Enabled),BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,true);
foreach(bool remote in new[]{false,true})
foreach(bool marker in new[]{false,true})
foreach(bool server in new[]{false,true})
foreach(bool editor in new[]{false,true})
foreach(bool learned in new[]{false,true})
foreach(bool owns in new[]{false,true})
foreach(bool dead in new[]{false,true})
foreach(int damage in new[]{0,1,10}) {
    var w=new World{Remote=remote,Editor=editor}; var p=new EntityPlayerLocal{world=w};
    w.P=owns?p:null; p.Progression.Value.Level=learned?1:0;
    GameManager.Instance.World=w; ConnectionManager.Instance.IsServer=server; ButcherMeal.Marker=marker;
    p.Stats.Health.Value=41;
    ButcherRetreat.BeforeDamage(p,new DamageResponse{Strength=damage},out var frame);
    p.Stats.Health.Value=dead?0:41-damage;
    ButcherRetreat.AfterDamage(p,frame);
    bool apply=learned&&owns&&!editor&&!dead&&damage>0&&(remote?marker:server);
    Check(p.Buffs.Applied==(apply?1:0));
    // A second wound below 40% refreshes the same native status.
    if(apply){p.Buffs.Stack.Remove=true; ButcherRetreat.BeforeDamage(p,new DamageResponse{Strength=1},out frame);
      p.Stats.Health.Value-=1; ButcherRetreat.AfterDamage(p,frame); Check(p.Buffs.Applied==2&&!p.Buffs.Stack.Remove);
      ButcherRetreat.BeforeDamage(p,new DamageResponse{Strength=1},out frame);
      ButcherRetreat.AfterDamage(p,frame); Check(p.Buffs.Applied==2);
    }
}
Console.WriteLine($"{n} local/remote Blood Surge response, reapplication and no-HP-loss checks passed.");
namespace HarmonyLib {
 public class Harmony {public Harmony(string x){}public void Patch(MethodInfo m,HarmonyMethod prefix=null,HarmonyMethod postfix=null){}public void UnpatchSelf(){}}
 public class HarmonyMethod {public HarmonyMethod(Type t,string x){}}
 public static class AccessTools {public static MethodInfo DeclaredMethod(Type t,string x,Type[] a)=>t.GetMethod(x,a);}
}
namespace BladeForgeButcherResearch {
 internal static class ButcherMeal {internal static bool Marker;internal static bool HostEnablesRemote(string name)=>Marker&&name==ButcherRetreatRemote.Rules;}
}
public class GameManager {public static GameManager Instance=new();public static bool IsDedicatedServer;public World World;}
public class ConnectionManager {public static ConnectionManager Instance=new();public bool IsServer;}
public class World {public bool Remote,Editor;public EntityPlayerLocal P;public bool IsRemote()=>Remote;public bool IsEditor()=>Editor;public EntityPlayerLocal GetPrimaryPlayer()=>P;public EntityPlayerLocal GetEntity(int id)=>P;}
public class EntityPlayerLocal {public World world;public bool isEntityRemote;public int entityId=1;public bool IsDead()=>Stats.Health.Value<=0; public Stats Stats=new();public PlayerProgression Progression=new(); public EntityBuffs Buffs=new();public void ProcessDamageResponseLocal(DamageResponse d){}}
public class Stats {public HealthStat Health=new();}
public class HealthStat {public float Value=41,ModifiedMax=100;}
public class PlayerProgression {public BookValue Value=new();public BookValue GetProgressionValue(string key)=>key=="perkMaryBladeButcher06"?Value:null;}
public class BookValue {public int Level;}
public class EntityBuffs {public enum BuffStatus{Added};public int Applied;public BuffValue Stack=new();public BuffStatus AddBuff(string n,bool _netSync){if(_netSync)throw new Exception("Unexpected packet");Applied++;return BuffStatus.Added;}public BuffValue GetBuff(string n)=>Stack;}
public class BuffValue {public bool Remove;}
public struct DamageResponse {public int Strength;}
public class NetPackageAddRemoveBuff {public string buffName;public void ProcessPackage(World w,GameManager g){}}
