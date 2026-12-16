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
internal static class StockCombatTagGate {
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
  static int Main(string[] args) {
    using var f=File.OpenRead(args[0]);using var pe=new PEReader(f);var r=pe.GetMetadataReader();
    var report=new List<object>();var sourceCalls=0;var tagHits=0;
    foreach (var h in r.TypeDefinitions) {
      var def=r.GetTypeDefinition(h);var type=r.GetString(def.Name);
      if (type is not ("ItemActionDynamic" or "ItemActionDynamicMelee" or "ItemActionData" or "MinEffectGroup" or "MinEffectController" or "PassiveEffect" or "ItemValue"))continue;
      foreach (var method in def.GetMethods()) {
        var m=r.GetMethodDefinition(method);var name=r.GetString(m.Name);
        bool wanted=type switch {
          "ItemActionDynamic"=>name=="GetDamageEntity",
          "ItemActionDynamicMelee"=>name is "canStartAttack" or "OnHoldingUpdate",
          "ItemActionData"=>name is ".ctor" or "get_ActionTags",
          _=>Match(name,@"Modify|Requirement|Compare|Passiv|Match|Test|Add|GetValue|GetLevel")};
        if(!wanted||m.RelativeVirtualAddress==0)continue;
        var logs=new List<object>();var b=pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes();
        for(int i=0;i<b.Length;) {
          int offset=i,opid=b[i++];if(opid==254)opid=0xfe00|b[i++];
          var op=Ops[opid];var kind=op.OperandType;
          int n=kind switch {
            OperandType.InlineNone=>0,OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar=>1,
            OperandType.InlineVar=>2,OperandType.InlineI8 or OperandType.InlineR=>8,
            OperandType.InlineSwitch=>checked(4+4*BitConverter.ToInt32(b,i)),_=>4
          };
          if(n<0||i+n>b.Length)throw new InvalidDataException("invalid code length");
          string detail=null;
          if(op==OpCodes.Ldstr) {
            var value=r.GetUserString(MetadataTokens.UserStringHandle(BitConverter.ToInt32(b,i)&0x00ffffff));
            if(value is "primary" or "secondary"){detail="action tag literal: "+value;tagHits++;}
          } else if(kind==OperandType.InlineField) {
            var (t,mn)=Field(r,BitConverter.ToInt32(b,i));if(Match(mn,@"tag|modifier|base_value|perc_value|requirement|effect|actionindex|indexInEntityOfAction"))detail=t+"."+mn;
          } else if(kind==OperandType.InlineMethod) {
            var (t,mn)=MethodName(r,BitConverter.ToInt32(b,i));if(Match(mn,@"GetValue|GetHolding|Modify|Requirement|AnySet|AllSet|Bitwise|Parse|IsEmpty|Apply|GetAction"))detail=t+"."+mn;
            if(t=="EffectManager"&&mn=="GetValue")sourceCalls++;
          } else if(kind==OperandType.InlineBrTarget)detail="jump="+(i+n+BitConverter.ToInt32(b,i));
          else if(kind==OperandType.ShortInlineBrTarget)detail="jump="+(i+n+(sbyte)b[i]);
          if(detail!=null) logs.Add(new {offset,opcode=op.Name,detail});
          i+=n;
        }
        if(logs.Count>0)report.Add(new {type,method=name,parameters=m.GetParameters().Select(r.GetParameter).Where(x=>x.SequenceNumber>0).Select(x=>r.GetString(x.Name)).ToArray(),evidence=logs});
      }
    }
    if(sourceCalls<3||tagHits<2)throw new Exception($"Incomplete evidence: {sourceCalls} stat calls and {tagHits} action tags.");
    var result=JsonSerializer.Serialize(new {scope="Metadata and allowlisted action tags only; no game launched",sourceCalls,tagHits,report},new JsonSerializerOptions{WriteIndented=true});
    File.WriteAllText(args[1],result+"\n");
    return 0;
  }
}
