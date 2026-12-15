using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using MaryBladeForge.Gameplay;

public static class VerifyNative
{
    private static int checks;
    private static void Check(bool ok)
    {
        if (!ok) throw new InvalidOperationException("Failed check " + checks);
        checks++;
    }

    private static string Name(MetadataReader md, int token)
    {
        var h = MetadataTokens.Handle(token);
        return h.Kind switch {
            HandleKind.MemberReference => md.GetString(md.GetMemberReference((MemberReferenceHandle)h).Name),
            HandleKind.MethodDefinition => md.GetString(md.GetMethodDefinition((MethodDefinitionHandle)h).Name),
            HandleKind.FieldDefinition => md.GetString(md.GetFieldDefinition((FieldDefinitionHandle)h).Name),
            _ => ""
        };
    }

    private static readonly Dictionary<short,OpCode> Codes = typeof(OpCodes)
        .GetFields(BindingFlags.Public|BindingFlags.Static)
        .Where(x=>x.FieldType==typeof(OpCode)).Select(x=>(OpCode)x.GetValue(null))
        .GroupBy(op=>op.Value).ToDictionary(group=>group.Key,group=>group.First());

    private static List<(OpCode op, int token, int offset)> ReadIL(byte[] il, out HashSet<int> branchTargets)
    {
        int i=0;
        var output=new List<(OpCode,int,int)>();
        branchTargets=new HashSet<int>();
        while (i<il.Length)
        {
            int offset=i, token=0;
            short key=il[i++];
            if (key==0xfe) key=unchecked((short)(0xfe00|il[i++]));
            OpCode op=Codes[key];
            switch (op.OperandType)
            {
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget:
                    branchTargets.Add(i+1+unchecked((sbyte)il[i]));
                    i++;
                    break;
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar: i++; break;
                case OperandType.InlineVar: i+=2; break;
                case OperandType.InlineI8:
                case OperandType.InlineR: i+=8; break;
                case OperandType.InlineSwitch:
                    int n=BitConverter.ToInt32(il,i); i+=4;
                    for(int j=0;j<n;j++)branchTargets.Add(i+4*n+BitConverter.ToInt32(il,i+4*j));
                    i+=4*n; break;
                default:
                    token=BitConverter.ToInt32(il,i); i+=4;
                    if(op.OperandType==OperandType.InlineBrTarget)branchTargets.Add(i+token);
                    break;
            }
            output.Add((op,token,offset));
        }
        return output;
    }

    private static MethodBodyBlock Method(PEReader pe, MetadataReader md, string type, string method)
    {
        var t=md.TypeDefinitions.Select(md.GetTypeDefinition).Single(td=>md.GetString(td.Name)==type);
        var m=t.GetMethods().Select(md.GetMethodDefinition).Single(d=>md.GetString(d.Name)==method);
        return pe.GetMethodBody(m.RelativeVirtualAddress);
    }

    public static void Main(string[] args)
    {
        var input=1.35f;
        Check(Math.Abs(Rules.ApplyWear(input,true,true,true)-input*.85f)<1e-6f);
        Check(Rules.ApplyWear(input,false,true,true)==input);
        Check(Rules.ApplyWear(input,true,false,true)==input);
        Check(Rules.ApplyWear(input,true,true,false)==input);
        Check(Rules.ApplyWear(0f,true,true,true)==0f);
        Check(Rules.ApplyWear(-1f,true,true,true)==-1f);
        Check(float.IsNaN(Rules.ApplyWear(float.NaN,true,true,true)));
        Check(float.IsPositiveInfinity(Rules.ApplyWear(float.PositiveInfinity,true,true,true)));

        using var pe=new PEReader(File.OpenRead(args[0]));
        var md=pe.GetMetadataReader();
        var hit=Method(pe,md,"ItemActionDynamic","hitTarget");
        var il=ReadIL(hit.GetILBytes(),out var labels);
        var matches=Enumerable.Range(1,il.Count-4).Where(i =>
            il[i-1].op==OpCodes.Call && Name(md,il[i-1].token)=="GetValue" &&
            il[i].op==OpCodes.Ldsfld && Name(md,il[i].token)=="ItemDegradationModifier" &&
            il[i+1].op==OpCodes.Mul && il[i+2].op==OpCodes.Add &&
            il[i+3].op==OpCodes.Callvirt && Name(md,il[i+3].token)=="set_UseTimes").ToArray();
        Check(matches.Length==1);
        int j=matches[0];
        Check(!labels.Contains(il[j].offset));
        Check(il.Skip(j).Take(12).Any(x=> Name(md,x.token)=="HandleItemBreak"));
        Check(!hit.ExceptionRegions.Any(r=>r.TryOffset==il[j].offset || r.HandlerOffset==il[j].offset));
        var strike=ReadIL(Method(pe,md,"ItemActionDynamicMelee","canStartAttack").GetILBytes(),out _);
        Check(strike.Any(x=>x.op==OpCodes.Call && Name(md,x.token)=="GetValue"));
        Check(strike.Any(x=>x.op==OpCodes.Ldc_R4 && Math.Abs(BitConverter.Int32BitsToSingle(x.token)-.1f)<1e-6f));
        Console.WriteLine(checks+" wear-policy/native IL checks passed.");
    }
}
