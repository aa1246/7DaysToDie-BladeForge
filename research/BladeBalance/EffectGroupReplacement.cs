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
internal static class EffectGroupReplacement {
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
  static void Trace(MetadataReader r,byte[] il,string name) {
    var last=new Queue<string>();int removals=0,names=0,compares=0;
    for(int i=0;i<il.Length;) {
      int offset=i,code=il[i++];if(code==254)code=0xfe00|il[i++];
      var op=Ops[code];var kind=op.OperandType;
      int n=kind switch {
        OperandType.InlineNone=>0, OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar=>1,
        OperandType.InlineVar=>2,OperandType.InlineI8 or OperandType.InlineR=>8,
        OperandType.InlineSwitch=>checked(4+4*BitConverter.ToInt32(il,i)),_=>4
      };
      if(n<0||i+n>il.Length)throw new InvalidDataException("bad method operand");
      string detail="";
      if(kind==OperandType.InlineField) {
        var (t,f)=Field(r,BitConverter.ToInt32(il,i));
        detail=t+"."+f;
        if(Match(f,"name"))names++;
      } else if(kind==OperandType.InlineMethod) {
        var (t,f)=MethodName(r,BitConverter.ToInt32(il,i));
        detail=t+"."+f;
        if(Match(f,"Equals|Equality|Compare"))compares++;
        if(f=="RemoveAt")removals++;
      } else if(kind==OperandType.InlineBrTarget) detail="jump="+(i+n+BitConverter.ToInt32(il,i));
      else if(kind==OperandType.ShortInlineBrTarget) detail="jump="+(i+n+(sbyte)il[i]);
      else if(kind==OperandType.ShortInlineVar) detail="slot="+il[i];
      else if(kind==OperandType.InlineVar) detail="slot="+BitConverter.ToUInt16(il,i);
      i+=n;
      // Evidence list contains named field reads, comparison and branch links only.
      // No raw bytes, strings, constants or stock assemblies are exported.
      if(kind is OperandType.InlineField or OperandType.InlineMethod or OperandType.InlineBrTarget or OperandType.ShortInlineBrTarget
         || op.Name.StartsWith("ldarg") || op.Name.StartsWith("ldloc") || op.Name.StartsWith("stloc") || op.Name=="ceq") {
         Console.WriteLine($"{name} @{offset} {op.Name} {detail}");
      }
    }
    if(name=="AddEffectGroup"&&removals==0)throw new Exception("No original remove path found");
    Console.WriteLine($"{name} names={names} compares={compares} removes={removals}");
  }
  public static void Main(string[] args) {
    using var file=File.OpenRead(args[0]); using var pe=new PEReader(file); var r=pe.GetMetadataReader();
    var h=r.TypeDefinitions.Single(h=>r.GetString(r.GetTypeDefinition(h).Name)=="MinEffectController");
    var t=r.GetTypeDefinition(h);
    foreach(string name in new[]{"ParseXml","AddEffectGroup"}) {
      var m=t.GetMethods().Select(r.GetMethodDefinition).Single(m=>r.GetString(m.Name)==name);
      Trace(r,pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes(),name);
    }
  }
}
