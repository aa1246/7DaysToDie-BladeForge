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
internal static class CorpseTerminalProof {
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
  static string Fn(MetadataReader r,TypeDefinitionHandle h) {
    var x=r.GetTypeDefinition(h);var parent=x.GetDeclaringType();
    return parent.IsNil?r.GetString(x.Name):Fn(r,parent)+"+"+r.GetString(x.Name);
  }
  static int Main(string[] args) {
    using var input=File.OpenRead(args[0]);using var pe=new PEReader(input);var r=pe.GetMetadataReader();
    var report=new List<object>();int bodies=0,parseErrors=0;
    foreach(var h in r.TypeDefinitions) {
      var t=r.GetTypeDefinition(h);string type=Fn(r,h);
      
      foreach(var mh in t.GetMethods()) {
        var m=r.GetMethodDefinition(mh);if(m.RelativeVirtualAddress==0)continue;
        string name=r.GetString(m.Name);
        byte[] code=pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes();
        bool named=Match(type,@"^(GameUtils|GameManager|World|Chunk|Block.*|EntityAlive|NetPackage[A-Za-z]+)$")
            &&Match(name,@"Harvest|Corpse|ItemDrop|DamageBlock|ChangeBlocks|OnBlockDestroyedBy|SetBlock|RemoveBlock|^SetDead$|^SetBlockRPC$");
        try {
          var traces=Calls(r,code).ToArray();bodies++;
          if(!named&&!traces.Any(s=>Match(s.name,@"^(HarvestOnAttack|collectHarvestedItem|harvestOnCompletion|ItemDropServer|DamageBlock|SetBlockRPC|SetBlocksRPC|ChangeBlocks|OnBlockDestroyedBy)$")))continue;
          var related=traces.Where(s=>Match(s.name,@"^(get_.*[Ss]erver|.*[Cc]lient.*|.*[Ss]ender.*|.*[Ee]ntity.*|.*[Bb]lock.*|.*[Hh]arvest.*|.*[Cc]orpse.*|.*[Ii]tem.*|.*[Cc]hunk.*|.*[Dd]amage.*)$"))
            .Select(s=>new{offset=s.pos,target=s.type+"."+s.name}).ToArray();
          if(related.Length==0&&!named)continue;
          var ps=m.GetParameters().Select(r.GetParameter).Where(x=>x.SequenceNumber>0).OrderBy(x=>x.SequenceNumber).Select(x=>r.GetString(x.Name)).ToArray();
          report.Add(new{type,name,ps,token=MetadataTokens.GetToken(mh),ilSha=Convert.ToHexString(SHA256.HashData(code)).ToLowerInvariant(),calls=related});
        } catch (Exception ex) when (ex is BadImageFormatException or ArgumentException or InvalidDataException or KeyNotFoundException) {parseErrors++;}
      }
    }
    if(bodies<4||parseErrors!=0)throw new Exception($"incomplete metadata scan {bodies}, {parseErrors}");
    File.WriteAllText(args[1],JsonSerializer.Serialize(new{bodies,report,note="Only static symbols and signatures; callbacks do not by themselves prove completion, ownership, availability or server authority."},new JsonSerializerOptions{WriteIndented=true})+"\n");
    return 0;
  }
}
