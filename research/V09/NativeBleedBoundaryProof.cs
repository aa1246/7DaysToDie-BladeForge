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
internal static class NativeBleedBoundaryProof {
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
    var report=new List<object>();var declared=new List<object>();int count=0;
    foreach(var h in r.TypeDefinitions){
      var t=r.GetTypeDefinition(h);string type=r.GetString(t.Name);
      if(!Match(type,@"^(EntityBuffs?|Buff(?:Value|Class|Manager|Instance|Data)|MinEventAction(?:AddBuff|RemoveBuff|[^+]*(?:Health|Damage|Buff))|MinEventParams|DamageSourceBuff|EntityStats|Stat|EffectManager|MinEffectController)$"))continue;
      declared.Add(new {type,fields=t.GetFields().Select(r.GetFieldDefinition).Select(x=>r.GetString(x.Name)).ToArray()});
      foreach(var mh in t.GetMethods()){
        var m=r.GetMethodDefinition(mh);var name=r.GetString(m.Name);
        if(m.RelativeVirtualAddress==0||!Match(name,@"^(AddBuff|RemoveBuff|Update|Tick|Copy|Apply|Execute|PostLoad|Read|Write|FindBuff|GetBuff|Restart|Refresh|OnBuff|Reset|OnUpdate|\.ctor)"))continue;
        if(type!="EntityStats"||name!="UpdateNPCStatsOverTime")continue;
        var ps=m.GetParameters().Select(r.GetParameter).Where(x=>x.SequenceNumber>0).OrderBy(x=>x.SequenceNumber).Select(x=>r.GetString(x.Name)).ToArray();
        var il=pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes();var evidence=new List<object>();var boundary=new List<(int off,string op,string ident,int? arg)>();
        for(int i=0;i<il.Length;){
          int off=i,x=il[i++];if(x==254)x=0xfe00|il[i++];var op=Ops[x];var kind=op.OperandType;
          int n=kind switch{
            OperandType.InlineNone=>0,OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar=>1,
            OperandType.InlineVar=>2,OperandType.InlineI8 or OperandType.InlineR=>8,
            OperandType.InlineSwitch=>checked(4+4*BitConverter.ToInt32(il,i)),_=>4
          };
          if(n<0||i+n>il.Length)throw new InvalidDataException("Bad evidence op length");
          string ident=null;
          if(kind==OperandType.InlineField){var fref=Field(r,BitConverter.ToInt32(il,i)); if(Match(fref.Item2,@"instig|cast|owner|buff|creator|other|entity|source|cvar|damage|time|health|change"))ident=fref.Item1+"."+fref.Item2;}
          if(kind==OperandType.InlineMethod){var call=MethodName(r,BitConverter.ToInt32(il,i));if(Match(call.name,@"Buff|Damage|CVar|Health|Stat|Update|Event|Target|Read|Write|Instig|Spawn|GetValue|ModifyValue|^\.ctor$"))ident=call.type+"."+call.name;}
          int? arg=kind switch {
            OperandType.ShortInlineBrTarget => i+n+(sbyte)il[i],
            OperandType.InlineBrTarget => i+n+BitConverter.ToInt32(il,i),
            OperandType.ShortInlineVar => il[i],
            OperandType.InlineVar => BitConverter.ToUInt16(il,i),
            _=>null
          };
          if(kind==OperandType.InlineType)ident=TypeName(r,MetadataTokens.EntityHandle(BitConverter.ToInt32(il,i)));
          boundary.Add((off,op.Name,ident,arg));
          if(ident!=null) evidence.Add(new {off,opcode=op.Name,ident});
          i+=n;
        }
        count++;
        void Unique(string symbol,string opcode,int offset) {
          var seen=boundary.Where(x=>x.ident==symbol&&x.op==opcode).ToArray();
          if(seen.Length!=1||seen[0].off!=offset)throw new InvalidDataException("Unexpected native boundary: "+symbol+" "+opcode);
        }
        Unique("ModifierValuesAndSources.Source","ldfld",71);
        Unique("BuffClass.ModifyValue","callvirt",151);
        Unique("EntityStats.buffDamageRemainder","ldfld",178);
        Unique("EntityStats.buffDamageRemainder","stfld",198);
        Unique("DamageSource.BuffClass","stfld",233);
        Unique("Entity.DamageEntity","callvirt",254);
        Console.WriteLine("Verified six unique native anchors in NPC stat update.");
        Console.WriteLine("Body digest: "+Convert.ToHexString(SHA256.HashData(il)).ToLowerInvariant());
        foreach(var x in boundary.Where(x=>x.off>=145&&x.off<=260))
          Console.WriteLine($"NPC {x.off}: {x.op} {x.ident} {x.arg}");
        report.Add(new {type,method=name,parameters=ps,symbols=evidence});
      }
    }
    if(count!=1||declared.Count<3)throw new InvalidDataException("Native buff scan insufficient");
    File.WriteAllText(args[1],JsonSerializer.Serialize(new {count,declared,report,note="Metadata only, not source ownership in actual game."},new JsonSerializerOptions{WriteIndented=true})+"\n");
    return 0;
  }
}
