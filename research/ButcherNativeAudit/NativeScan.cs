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
internal static class NativeScan {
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
  public static void Main(string[] args) {
    using var file=File.OpenRead(args[0]);using var pe=new PEReader(file);var r=pe.GetMetadataReader();
    var list=new List<object>();var parsed=0;var errors=0;
    foreach(var h in r.TypeDefinitions) {
      var t=r.GetTypeDefinition(h);string type=r.GetString(t.Name);
      if(!Match(type,@"^ItemAction|^Entity(?:Alive|Player|Zombie|Animal)|^World|^GameUtils$|^GameManager$|^NetPackage(?:Damage|Entity|Player|Inventory)|^PlayerData|^Progression|^MinEventAction|Corpse|Harvest"))continue;
      foreach(var mh in t.GetMethods()) {
        var m=r.GetMethodDefinition(mh);var name=r.GetString(m.Name);
        if(!Match(name,@"Harvest|Butcher|Dead|Death|DeathUpdate|Corpse|ActiveItem|Hit$|HitTarget|DamageEntity|Save|Load|ProcessPackage|OnUpdate|Progression|ExecuteAction|AddItem|TryAdd|Write$|Read$|Serialize|onkill|EntityKilled|AddLoot")) continue;
        if(m.RelativeVirtualAddress==0)continue;
        byte[] body=pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes();
        object[] relevant;
        try {relevant=Calls(r,body).Where(x=>Match(x.type+"."+x.name,@"Harvest|Butcher|Corpse|Killed|Death|DamageEntity|Hit$|PlayerData|Inventory|AddItem|ItemDrop|DropItem|Save|World|IsRemote|IsDedicated|Progression|Loot|ItemStack|AddLevel"))
                .Take(45).Select(x=>(object)new {offset=x.pos,type=x.type,method=x.name}).ToArray();parsed++;}
        catch(Exception err) when(err is KeyNotFoundException||err is BadImageFormatException||err is ArgumentException||err is InvalidDataException){errors++;continue;}
        if(relevant.Length==0&&!Match(name,"Harvest|Corpse|Butcher"))continue;
        list.Add(new {type,method=name, methodToken=MetadataTokens.GetToken(mh),ilSha256=Convert.ToHexString(SHA256.HashData(body)).ToLowerInvariant(),calls=relevant});
      }
    }
    if(parsed<10||errors!=0||list.Count<4)throw new Exception($"unexpected metadata collection: parsed={parsed}, errors={errors}, rows={list.Count}");
    File.WriteAllText(args[1],JsonSerializer.Serialize(new { inspectedMethods=parsed,relevantRows=list.Count,ilParserErrors=errors,gameplayTested=false,methods=list },
      new JsonSerializerOptions{WriteIndented=true})+"\n");
    Console.WriteLine($"Metadata-only scan: {parsed} methods, {list.Count} relevant; no assertions of host atomicity.");
  }
}
