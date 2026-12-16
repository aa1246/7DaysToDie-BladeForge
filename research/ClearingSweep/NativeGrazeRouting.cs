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
internal static class NativeGrazeRouting {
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
  record Il(int Offset, OpCode Op, int Operand, int Next);
  static List<Il> Read(byte[] b) {
    List<Il> rows=new();
    for(int i=0;i<b.Length;) {
      int offset=i,code=b[i++]; if(code==254)code=0xfe00|b[i++];
      var op=Ops[code];
      int n=op.OperandType switch {
        OperandType.InlineNone=>0, OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar=>1,
        OperandType.InlineVar=>2, OperandType.InlineI8 or OperandType.InlineR=>8,
        OperandType.InlineSwitch=>checked(4+4*BitConverter.ToInt32(b,i)),_=>4
      };
      if(n<0||i+n>b.Length)throw new InvalidDataException("Invalid IL instruction bounds");
      int data=n switch {1=>op.OperandType==OperandType.ShortInlineBrTarget?(sbyte)b[i]:b[i],
        2=>BitConverter.ToUInt16(b,i),4=>BitConverter.ToInt32(b,i),_=>0};
      i+=n;rows.Add(new(offset,op,data,i));
    }
    return rows;
  }
  static bool IsCall(Il a) => a.Op==OpCodes.Call||a.Op==OpCodes.Callvirt;
  static bool IsBoolBranch(OpCode op) => op==OpCodes.Brtrue||op==OpCodes.Brtrue_S||op==OpCodes.Brfalse||op==OpCodes.Brfalse_S;
  static int? LiteralBool(Il prior) => prior.Op==OpCodes.Ldc_I4_0 ? 0 : prior.Op==OpCodes.Ldc_I4_1 ? 1 :
      (prior.Op==OpCodes.Ldc_I4||prior.Op==OpCodes.Ldc_I4_S)&&prior.Operand is 0 or 1 ? prior.Operand : null;
  static int? Arg(Il a) => a.Op==OpCodes.Ldarg_0?0:a.Op==OpCodes.Ldarg_1?1:a.Op==OpCodes.Ldarg_2?2:a.Op==OpCodes.Ldarg_3?3:
      a.Op==OpCodes.Ldarg||a.Op==OpCodes.Ldarg_S ? a.Operand : null;
  static string Qualified(MetadataReader r,TypeDefinitionHandle h) {
    var t=r.GetTypeDefinition(h);var p=t.GetDeclaringType();string name=r.GetString(t.Name);
    return p.IsNil?name:Qualified(r,p)+"+"+name;
  }
  public static void Main(string[] args) {
    using var file=File.OpenRead(args[0]);using var pe=new PEReader(file);var r=pe.GetMetadataReader();
    var calls=new List<object>();var branches=new List<object>(); int literals=0,downstream=0;
    foreach(var h in r.TypeDefinitions) {
      var type=Qualified(r,h);
      if(!type.StartsWith("ItemAction",StringComparison.Ordinal))continue;
      foreach(var mh in r.GetTypeDefinition(h).GetMethods()) {
        var m=r.GetMethodDefinition(mh);if(m.RelativeVirtualAddress==0)continue;
        var name=r.GetString(m.Name);
        var ps=m.GetParameters().Select(r.GetParameter).Where(p=>p.SequenceNumber>0).OrderBy(p=>p.SequenceNumber).Select(p=>r.GetString(p.Name)).ToArray();
        int grazing=Array.IndexOf(ps,"_isGrazingHit");
        int arg=grazing<0?-1:grazing+((m.Attributes&MethodAttributes.Static)==0?1:0);
        var il=Read(pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes());
        for(int i=0;i<il.Count;i++) {
          var x=il[i];
          if(arg>=0 && i>0 && Arg(il[i-1])==arg && IsBoolBranch(x.Op))
            branches.Add(new {type,method=name,flag=ps[grazing],branchOffset=x.Offset,whenTrue=x.Op==OpCodes.Brtrue||x.Op==OpCodes.Brtrue_S,
              jump=x.Next+x.Operand,fallThrough=x.Next});
          if(!IsCall(x))continue;
          var (dt,dn)=MethodName(r,x.Operand);
          bool hit=dt=="ItemActionDynamic" && dn=="hitTarget";
          bool handoff=type=="ItemActionDynamic"&&name=="hitTarget"&&dt=="ItemActionAttack"&&dn=="Hit";
          bool graze=(dt is "ItemActionDynamic" or "ItemActionDynamicMelee") && (dn is "GrazeCast" or "GetExecuteActionGrazeTarget");
          if(!hit&&!handoff&&!graze)continue;
          int j=i-1;while(j>=0&&il[j].Op==OpCodes.Nop)j--;
          int? flag=hit&&j>=0?LiteralBool(il[j]):null;
          // Only immediate constants are proven. Computed values remain unknown;
          // if another control-flow edge targets the call, do not infer a constant.
          if(flag.HasValue && il.Any(a=>(a.Op.OperandType==OperandType.InlineBrTarget||a.Op.OperandType==OperandType.ShortInlineBrTarget)&&a.Next+a.Operand==x.Offset))flag=null;
          if(flag.HasValue)literals++;if(handoff)downstream++;
          calls.Add(new {type,method=name,callOffset=x.Offset,target=dt+"."+dn,
            literalGrazeFlag=flag,parameters=ps});
        }
      }
    }
    if(downstream!=1||calls.Count<4)throw new InvalidDataException($"Observed {downstream} stock handoffs and {calls.Count} related call sites");
    var result=new {gameplayTested=false,literalCallSites=literals,callSites=calls,grazingBranches=branches};
    var report=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});
    File.WriteAllText(args[1],report+"\n");Console.WriteLine(report);
  }
}
