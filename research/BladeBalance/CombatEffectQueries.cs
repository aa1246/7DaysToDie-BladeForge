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
internal static class CombatEffectQueries {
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
  private static IEnumerable<(int pos,string type,string name)> Calls(MetadataReader r,byte[] body) {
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
      }
      i+=k;
    }
  }
  static (string,string) Field(MetadataReader r,int token) {
    var h=MetadataTokens.EntityHandle(token);
    return h.Kind switch {
      HandleKind.FieldDefinition => Fd(r,r.GetFieldDefinition((FieldDefinitionHandle)h)),
      HandleKind.MemberReference => Mr(r,r.GetMemberReference((MemberReferenceHandle)h)),
      _ => (h.Kind.ToString(),"")
    };
  }
  static (string,string) Fd(MetadataReader r,FieldDefinition f) => (TypeName(r,f.GetDeclaringType()),r.GetString(f.Name));
  static (string,string) Mr(MetadataReader r,MemberReference m) => (TypeName(r,m.Parent),r.GetString(m.Name));
  record Event(int Offset,string Kind,string Detail,int? Literal);
  static List<Event> Decode(MetadataReader r,byte[] il) {
    var rows=new List<Event>();
    for(int i=0;i<il.Length;) {
      int offset=i,code=il[i++];if(code==254)code=0xfe00|il[i++];
      var op=Ops[code];var kind=op.OperandType;
      int n=kind switch {
        OperandType.InlineNone=>0, OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar=>1,
        OperandType.InlineVar=>2,OperandType.InlineI8 or OperandType.InlineR=>8,
        OperandType.InlineSwitch=>checked(4+4*BitConverter.ToInt32(il,i)),_=>4
      };
      if(n<0||i+n>il.Length)throw new InvalidDataException("invalid instruction operand");
      string detail="";int? literal=null;
      if(kind==OperandType.InlineField) {
        var (t,f)=Field(r,BitConverter.ToInt32(il,i)); detail=t+"."+f;
      } else if(kind==OperandType.InlineMethod) {
        var (t,f)=MethodName(r,BitConverter.ToInt32(il,i));detail=t+"."+f;
      } else if(kind==OperandType.InlineBrTarget)detail="target="+(i+n+BitConverter.ToInt32(il,i));
      else if(kind==OperandType.ShortInlineBrTarget)detail="target="+(i+n+(sbyte)il[i]);
      else if(op==OpCodes.Ldc_I4)literal=BitConverter.ToInt32(il,i);
      else if(op==OpCodes.Ldc_I4_S)literal=(sbyte)il[i];
      else if(op==OpCodes.Ldc_I4_M1)literal=-1;
      else if(op.Name.StartsWith("ldc.i4.")&&int.TryParse(op.Name.Split('.').Last(),out var l))literal=l;
      i+=n; rows.Add(new(offset,op.Name,detail,literal));
    }
    return rows;
  }
  static void Main(string[] args) {
    using var file=File.OpenRead(args[0]);using var pe=new PEReader(file);var r=pe.GetMetadataReader();
    var passive=r.TypeDefinitions.Single(h=>r.GetString(r.GetTypeDefinition(h).Name)=="PassiveEffects");
    var idMap=new Dictionary<int,string>();
    var signatures=new List<object>();
    foreach(var f in r.GetTypeDefinition(passive).GetFields().Select(r.GetFieldDefinition)) {
      var name=r.GetString(f.Name);var h=f.GetDefaultValue();if(h.IsNil)continue;
      if(name is not ("AttacksPerMinute" or "EntityDamage" or "StaminaLoss" or "MaxRange"))continue;
      var blob=r.GetBlobBytes(r.GetConstant(h).Value);
      var num=blob.Length switch {1=>blob[0],2=>BitConverter.ToUInt16(blob),4=>BitConverter.ToInt32(blob),_=>throw new Exception("unexpected enum width")};
      idMap.Add(num,name);
    }
    if(idMap.Count!=4)throw new Exception("incomplete combat enum");
    var reports=new List<object>();
    foreach(var h in r.TypeDefinitions) {
      var t=r.GetTypeDefinition(h);string type=r.GetString(t.Name);
      if(type is not ("ItemActionDynamic" or "ItemActionDynamicMelee" or "EffectManager" or "MinEffectController"))continue;
      foreach(var mh in t.GetMethods()) {
        var m=r.GetMethodDefinition(mh);var name=r.GetString(m.Name);
        if(m.RelativeVirtualAddress==0)continue;
        if(type.StartsWith("ItemAction")&&!Match(name,@"GetDamageEntity|canStartAttack|OnHoldingUpdate|GetExecuteActionTarget|GetExecuteActionGrazeTarget"))continue;
        if(type=="EffectManager"&&name!="GetValue")continue;
        if(type=="MinEffectController"&&!Match(name,@"Value|Modify|Apply|Passiv"))continue;
        var ps=m.GetParameters().Select(r.GetParameter).Where(q=>q.SequenceNumber>0).Select(q=>r.GetString(q.Name)).ToArray();
        var il=Decode(r,pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes());
        if(type=="EffectManager")signatures.Add(new {type,method=name,parameters=ps,dispatch=il.Where(x=>Match(x.Detail,@"MinEffect|PassiveEffect|ItemValue|ItemClass")).Select(x=>new {x.Offset,x.Detail}).ToArray()});
        if(type=="MinEffectController"){signatures.Add(new {type,method=name,parameters=ps,dispatch=il.Where(x=>Match(x.Detail,@"Tags|PassiveEffect|Math|Modifier|Requirement")).Select(x=>new {x.Offset,x.Detail}).ToArray()});continue;}
        if(!type.StartsWith("ItemAction"))continue;
        for(int i=0;i<il.Count;i++) {
          if(il[i].Detail!="EffectManager.GetValue")continue;
          var context=il.Skip(Math.Max(0,i-38)).Take(Math.Min(38,i)).ToArray();
          reports.Add(new {type,method=name,parameters=ps,queryOffset=il[i].Offset,
            candidateEnums=context.Where(x=>x.Literal.HasValue&&idMap.ContainsKey(x.Literal.Value)).Select(x=>new {x.Offset,value=x.Literal.Value,stat=idMap[x.Literal.Value]}),
            tagFields=context.Where(x=>Match(x.Detail,@"primary|secondary|actionindex|indexInEntityOfAction|tags|tag")).Select(x=>new{x.Offset,x.Detail}),
            namedContext=context.Where(x=>x.Detail.Length>0).Select(x=>new{x.Offset,x.Detail})});
        }
      }
    }
    if(reports.Count<5||signatures.Count<2)throw new Exception("unverified coverage");
    var result=new{ note="Enum literals near calls must be traced in context; no runtime or resulting value claim.", passiveIds=idMap, queries=reports,dispatch=signatures };
    File.WriteAllText(args[1],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true})+"\n");
    Console.WriteLine($"Found {reports.Count} candidate stock combat query sites and {signatures.Count} dispatch methods.");
  }
}
