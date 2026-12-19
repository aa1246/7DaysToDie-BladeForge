using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
internal static class NativeMapContract {
  private static readonly Dictionary<int,OpCode> Ops=typeof(OpCodes).GetFields(BindingFlags.Public|BindingFlags.Static)
     .Where(f=>f.FieldType==typeof(OpCode)).Select(f=>(OpCode)f.GetValue(null))
     .GroupBy(x=>(int)(ushort)x.Value).ToDictionary(g=>g.Key,g=>g.First());
  private static bool Match(string s,string p)=>Regex.IsMatch(s,p,RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  private static string TypeName(MetadataReader r,EntityHandle h) {
    switch(h.Kind) {
      case HandleKind.TypeDefinition: {var t=r.GetTypeDefinition((TypeDefinitionHandle)h);return r.GetString(t.Name);}
      case HandleKind.TypeReference: {var t=r.GetTypeReference((TypeReferenceHandle)h);return r.GetString(t.Name);}
      case HandleKind.MethodDefinition: {var t=r.GetMethodDefinition((MethodDefinitionHandle)h);return TypeName(r,t.GetDeclaringType());}
      default:return h.Kind.ToString();
    }
  }
  private static (string type,string name) MethodName(MetadataReader r,int token) {
    var h=MetadataTokens.EntityHandle(token);
    if(h.Kind==HandleKind.MethodSpecification) h=r.GetMethodSpecification((MethodSpecificationHandle)h).Method;
    switch(h.Kind) {
      case HandleKind.MethodDefinition: {var m=r.GetMethodDefinition((MethodDefinitionHandle)h);return (TypeName(r,m.GetDeclaringType()),r.GetString(m.Name));}
      case HandleKind.MemberReference: {var m=r.GetMemberReference((MemberReferenceHandle)h);return (TypeName(r,m.Parent),r.GetString(m.Name));}
      default:return (h.Kind.ToString(),"");
    }
  }
  private static IEnumerable<(int pos,string type,string name)> Calls(MetadataReader r,byte[] body,bool levelHints=false) {
    for(int i=0;i<body.Length;){
      int offset=i,opcode=body[i++];if(opcode==254)opcode=0xfe00|body[i++];
      var op=Ops[opcode];
      int k=op.OperandType switch {
        OperandType.InlineNone=>0, OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar=>1,
        OperandType.InlineVar=>2,OperandType.InlineI8 or OperandType.InlineR=>8,
        OperandType.InlineSwitch=>checked(4+4*BitConverter.ToInt32(body,i)),_=>4
      };
      if(k<0||i+k>body.Length)throw new InvalidDataException($"bad opcode/operand {opcode}");
      if(op==OpCodes.Call||op==OpCodes.Callvirt||op==OpCodes.Newobj){
        var (type,name)=MethodName(r,BitConverter.ToInt32(body,i));yield return(offset,type,name);
      } else if(levelHints && (op==OpCodes.Ldfld||op==OpCodes.Ldsfld)) {
        var h=MetadataTokens.EntityHandle(BitConverter.ToInt32(body,i));
        var field=h.Kind==HandleKind.FieldDefinition?r.GetFieldDefinition((FieldDefinitionHandle)h).Name:r.GetMemberReference((MemberReferenceHandle)h).Name;
        if(Match(r.GetString(field),"MaxLevel|LevelMax"))yield return(offset,"read",r.GetString(field));
      } else if(levelHints && op.FlowControl==FlowControl.Cond_Branch)yield return(offset,"","branch");
      i+=k;
    }
  }
  // Diagnostic only. A nearby comparison or maximum does not prove a stat cap.
  static void LevelHints(PEReader pe,MetadataReader r) {
    foreach(string type in new[]{"ProgressionValue","Progression","ProgressionClass"}) {
      foreach(var t in r.TypeDefinitions.Select(r.GetTypeDefinition).Where(t=>r.GetString(t.Name)==type))
      foreach(var m in t.GetMethods().Select(r.GetMethodDefinition)) {
        string method=r.GetString(m.Name);
        if(m.RelativeVirtualAddress==0||!Match(method,"^(get_|Get|Calc).*(Level|Attribute|Value)"))continue;
        var hints=Calls(r,pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes(),true).ToArray();
        int effect=Array.FindIndex(hints,h=>h.type=="EffectManager"&&h.name=="GetValue");
        var cues=hints.Where(h=>Match(h.name,"Clamp|MaxLevel|LevelMax|^Min$|^Max$|AttributeLevel")||h.type=="EffectManager")
            .Select(h=>h.type+"."+h.name).Distinct().Take(6).ToArray();
        if(cues.Length==0&&type!="ProgressionValue")continue;
        string after=effect<0?"n/a":string.Join(",",hints.Skip(effect+1).Where(h=>Match(h.name,"Clamp|MaxLevel|LevelMax|^Min$|^Max$|^branch$")).Select(h=>h.name).Distinct().Take(5));
        Console.WriteLine($"[Level hints only] {type}.{method}: {string.Join(",",cues)}; branches={hints.Count(h=>h.name=="branch")}; after first EffectManager.GetValue=[{after}]");
      }
    }
  }
  static void Check(bool condition,string name) {
    if(!condition)throw new Exception(name);
  }
  static bool Ordered(string[] calls, params string[] required) {
    int i=0; foreach(var call in calls)if(call==required[i]&&++i==required.Length)return true;
    return false;
  }
  static void Main(string[] args) {
    using var file=File.OpenRead(args[0]);
    using var pe=new PEReader(file);
    var r=pe.GetMetadataReader();
    string[] Get(string type,string method,int? parameters=null) {
      var th=r.TypeDefinitions.Single(x=>r.GetString(r.GetTypeDefinition(x).Name)==type);
      var found=r.GetTypeDefinition(th).GetMethods().Select(r.GetMethodDefinition)
          .Where(m=>r.GetString(m.Name)==method && (!parameters.HasValue ||
                  m.GetParameters().Count(p=>r.GetParameter(p).SequenceNumber>0)==parameters.Value)).Single();
      var body=pe.GetMethodBody(found.RelativeVirtualAddress).GetILBytes();
      Console.WriteLine(type+"."+method+" "+Convert.ToHexString(SHA256.HashData(body)).ToLowerInvariant());
      return Calls(r,body).Select(c=>c.type+"."+c.name).ToArray();
    }
    var stock=Get("NetPackageSetBlock","ProcessPackage",2);
    Check(Ordered(stock,"NetPackage.ValidUserIdForSender","NetPackage.ValidEntityIdForSender","GameManager.ChangeBlocks"),
          "original sender gates precede server block mutation");
    Check(stock.Count(c=>c=="GameManager.ChangeBlocks")==1,"one original mutable call");
    Check(!stock.Any(c=>c.Contains("Harvest")),"server sync is not native harvest");
    var rpc=Get("GameManager","SetBlocksRPC",2);
    Check(Ordered(rpc,"GameManager.ChangeBlocks","NetPackageSetBlock.Setup","ConnectionManager.SendToServer"),
          "actual predicted mutation precedes native server message");
    var hit=Get("ItemActionAttack","Hit",26);
    Check(hit.Contains("Block.DamageBlock"),"native tool passes through DamageBlock before terminal");
    Check(hit.Contains("EntityAlive.get_DeathHealth"),"original melee tracks the same entity corpse");
    var damage=Get("EntityAlive","DamageEntity",4);
    Check(Ordered(damage,"EntityAlive.damageEntityLocal","NetPackageDamageEntity.Setup","ConnectionManager.SendToServer"),
          "local prediction precedes the native entity packet");
    var localDamage=Get("EntityAlive","damageEntityLocal",4);
    Check(Ordered(localDamage,"EntityAlive.FireAttackedEvents","EntityAlive.ProcessDamageResponseLocal") || Ordered(localDamage,"Entity.FireAttackedEvents","EntityAlive.ProcessDamageResponseLocal"),
          "owning guest applies original response locally before packaging it");
    var damageIn=Get("NetPackageDamageEntity","ProcessPackage",2);
    Check(damageIn.Any(c=>c.EndsWith(".GetEntity"))&&Ordered(damageIn,"Entity.FireAttackedEvents","Entity.ProcessDamageResponse")&&
          damageIn.Count(c=>c=="Entity.ProcessDamageResponse")==1,"original entity hit boundary");
    var deathHealth=Get("EntityAlive","ProcessDamageResponseLocal",1);
    Check(Ordered(deathHealth,"EntityAlive.get_DeathHealth","EntityAlive.set_DeathHealth"),"stock corpse health setter");
    var death=Get("EntityAlive","OnDeathUpdate",0);
    Check(death.Contains("EntityAlive.get_DeathHealth"),"native retirement uses corpse damage");
    Check(!death.Any(c=>c.Contains("SetBlock")||c.Contains("SpawnEntity")),
          "native threshold does not replace the entity with a corpse block");
    var harvest=Get("GameUtils","HarvestOnAttack",2);
    Check(harvest.Contains("GameUtils.collectHarvestedItem"),"harvest uses its original collection transaction");
    var material=Get("GameUtils","collectHarvestedItem",5);
    Check(Ordered(material,"XUiM_PlayerInventory.AddItem","GameManager.ItemDropServer"),
          "original harvest is client inventory before stock overflow");
    var dynamicMelee=Get("ItemActionDynamicMelee","Raycast",1);
    Check(dynamicMelee.Count(c=>c=="Stat.set_Value")==1 && Ordered(dynamicMelee,"Stat.set_Value","ItemAction.GetExecuteActionTarget"),"dynamic swing has one debit before its first trace");
    var legacyMelee=Get("ItemActionMelee","OnHoldingUpdate",1);
    Check(legacyMelee.Count(c=>c=="EntityAlive.AddStamina")==1 && Ordered(legacyMelee,"EntityAlive.IsAttackValid","EntityAlive.AddStamina","ItemAction.GetExecuteActionTarget"),"legacy swing debit is on the valid action");
    var ranged=Get("ItemActionRanged","TryExecuteAction",1);
    var layer=ranged.Single(c=>c.EndsWith(".GetModelLayer"));
    Check(Ordered(ranged,"ItemActionRanged.checkAmmo","ItemActionRanged.ConsumeAmmo",layer,"ItemActionRanged.fireShot"),"one shot debit after ammo check before the pellet fan");
    var xpAward=Get("EntityAlive","AwardKillXPServer",2);
    var party=Get("EntityAlive","PartyShareKillServer",2);
    Check(xpAward.Count(c=>c=="EntityPlayer.AddKillXP")==1&&!xpAward.Any(c=>c.Contains("SharedKillServer")),
          "one direct killer XP call and no party award in the patched method");
    Check(party.Any(c=>c=="GameManager.SharedKillServer")&&!party.Contains("EntityPlayer.AddKillXP"),
          "party shares XP through a separate untouched path");
    Console.WriteLine("Verified original V3.5.0 packet attribution and native map harvest call boundaries.");
    try { LevelHints(pe,r); } catch(Exception e) { Console.WriteLine("[Level hints unavailable] "+e.GetType().Name); }
  }
}
