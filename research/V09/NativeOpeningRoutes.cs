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
internal static class NativeOpeningRoutes {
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
  static int Main(string[] args)
  {
    using var f=File.OpenRead(args[0]);using var pe=new PEReader(f);var r=pe.GetMetadataReader();
    var review=new List<object>();int caps=0;
    foreach(var h in r.TypeDefinitions){
      var t=r.GetTypeDefinition(h);var type=r.GetString(t.Name);
      if(!Match(type,@"^(World|EntityAlive|Entity|EntityFactory|EntityPlayer(?:Local)?|DamageSourceEntity|ItemAction(?:Attack|Dynamic|DynamicMelee|Ranged)|EntityProjectile|GameEventManager|NetPackage(?:RangeCheckDamage|DamageEntity|EntityDamage))$"))continue;
      foreach(var mh in t.GetMethods()){
        var m=r.GetMethodDefinition(mh);string name=r.GetString(m.Name);
        if(!Match(name,@"Damage|Health|Spawn|Despawn|Unload|LoadEntity|RemoveEntity|AddEntity|GetEntity$|^Hit$|^hitTarget$|attack|^ExecuteAction$|ProcessPackage|OnCollision|^Fire|^SetDead"))continue;
        if(m.RelativeVirtualAddress==0)continue;
        var ps=m.GetParameters().Select(r.GetParameter).Where(p=>p.SequenceNumber>0).Select(p=>r.GetString(p.Name)).ToArray();
        byte[] il=pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes();
        var calls=Calls(r,il).Where(c=>Match(c.name,@"Damage|Health|Spawn|Despawn|Loaded|Unloaded|LoadEntity|RemoveEntity|AddEntity|GetEntity|Kill|SetDead|Hit|attack|^CreateEntity|Impact|FireEvent|^set_Value$|GetPosition")).Take(100)
          .Select(c=>new {offset=c.pos,target=c.type+"."+c.name}).ToArray();
        if(calls.Length==0&&!Match(name,@"^DamageEntity$|^get_Health$|^set_Health$|^OnEntityLoaded"))continue;
        review.Add(new{type,method=name,parameters=ps,methodToken=MetadataTokens.GetToken(mh),calls});caps++;
      }
    }
    if(caps<12)throw new Exception("Lifecycle proof scan did not observe enough native routes");
    var json=JsonSerializer.Serialize(new{scope="Metadata only; callbacks are not guaranteed actual combat, authority, eligible spawn or positive HP change.",review},new JsonSerializerOptions{WriteIndented=true});
    File.WriteAllText(args[1],json+"\n"); return 0;
  }
}
