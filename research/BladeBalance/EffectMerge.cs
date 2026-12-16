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
internal static class StockEffectMerge {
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
  static string FullType(MetadataReader r, TypeDefinitionHandle h) {
    var type=r.GetTypeDefinition(h);var parent=type.GetDeclaringType();
    return parent.IsNil?r.GetString(type.Name):FullType(r,parent)+"+"+r.GetString(type.Name);
  }
  static bool Relevance(string name) => Match(name,@"itemclass|itemsfromxml|itemactiondynamic|effectmanager|mineffect|effectgroup|effectsfromxml");
  public static void Main(string[] args) {
    using var file=File.OpenRead(args[0]);using var pe=new PEReader(file);var r=pe.GetMetadataReader();
    var output=new List<object>();int inspect=0;
    foreach(var h in r.TypeDefinitions) {
      var t=r.GetTypeDefinition(h);string type=FullType(r,h);
      if(!Relevance(type))continue;
      foreach(var mh in t.GetMethods()) {
        var m=r.GetMethodDefinition(mh);string name=r.GetString(m.Name);
        if(m.RelativeVirtualAddress==0)continue;
        if(Match(type,@"^ItemActionDynamic(?:Melee)?$")&&!Match(name,@"execute|update|damage|delay|attack|rate|holding"))continue;
        var body=pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes();
        var all=Calls(r,body).ToArray();inspect++;
        var evidence=all.Where(c=>Relevance(c.type)&&Match(c.name,@"parse|read|load|copy|clone|append|merge|extend|inherit|effect|init|value|damage|delay|attack|finalize|group|\.ctor")).ToArray();
        var collections=all.Where(c=>Match(c.type,@"^TypeSpecification$|list|dictionary|collection")&&Match(c.name,@"clone|init|add|insert|clear|remove|group|item|set_")).ToArray();
        if(evidence.Length==0&&collections.Length==0&&!Match(name,@"^Clone$|^Copy$|^GetEffects$|^ParseEffectGroup$|^GetValue$"))continue;
        var parameterNames=m.GetParameters().Select(r.GetParameter).Where(q=>q.SequenceNumber>0).Select(q=>r.GetString(q.Name)).ToArray();
        output.Add(new {type,method=name,parameterNames,token=MetadataTokens.GetToken(mh),bodySha256=Convert.ToHexString(SHA256.HashData(body)).ToLowerInvariant(),
            calls=evidence.Select(c=>new {fromOffset=c.pos,target=c.type+"."+c.name}),
            collectionCalls=collections.Select(c=>new {fromOffset=c.pos,target=c.type+"."+c.name})});
      }
    }
    if(inspect<20||output.Count<8)throw new Exception($"Unexpected stock scope: {inspect}, {output.Count}");
    var report=JsonSerializer.Serialize(new {inspect,methodRows=output.Count,gameplayTested=false,methods=output},
      new JsonSerializerOptions{WriteIndented=true});
    File.WriteAllText(args[1],report+"\n");
    Console.WriteLine($"Examined {inspect} native effect/item methods; {output.Count} relevant method rows.");
  }
}
