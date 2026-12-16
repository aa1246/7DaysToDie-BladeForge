using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // V3.5.0 exact method only. This research implementation is not auto-registered.
    // The owner adapter (including trusted direct hit identification, learned volume,
    // dedicated-server authority, and episode identity) must be wired before enabling.
    internal static class NativeBleedRewrite
    {
        internal delegate int StoreObserver(EntityStats stats, BuffValue buff, float magnitude,
            int stockDamage, float before, float after);
        internal static StoreObserver Observer;
        internal static bool Installed;
        static bool HasLabels(CodeInstruction c) =>
            typeof(CodeInstruction).GetField("labels")?.GetValue(c) is not System.Collections.ICollection list || list.Count!=0;
        static readonly string ExpectedHash="603c87e6c4cdd60e38e40ce9bb946a96b2d37d483dfb1e050287a834f11b88d5";
        static readonly Dictionary<int,OpCode> Opcodes=typeof(OpCodes).GetFields(BindingFlags.Static|BindingFlags.Public)
            .Where(x=>x.FieldType==typeof(OpCode)).Select(x=>(OpCode)x.GetValue(null))
            .GroupBy(x=>(int)(ushort)x.Value).ToDictionary(x=>x.Key,x=>x.First());
        static readonly MethodInfo AtStoreMethod=typeof(NativeBleedRewrite).GetMethod(nameof(AtStore),
            BindingFlags.Static|BindingFlags.NonPublic);

        static int AtStore(EntityStats stats,BuffValue buff,float magnitude,int strength,float before,float after)
        {
            try {
                var observe=Observer;
                if(observe==null)return strength;
                int proposed=observe(stats,buff,magnitude,strength,before,after);
                // Nonpositive values never become positive. No new native call,
                // no direct health write, no modification of the stored remainder.
                if(strength<=0||proposed<strength||(long)proposed-strength>Math.Min(6,strength/2))return strength;
                return proposed;
            }catch (Exception) { return strength; }
        }

        internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> source,ILGenerator il,MethodBase original)
        {
            var codes=source.ToList();
            Installed=false;
            if(original?.DeclaringType!=typeof(EntityStats)||original.Name!="UpdateNPCStatsOverTime")return codes;
            var body=original.GetMethodBody();
            var bytes=body?.GetILAsByteArray();
            if(bytes==null||il==null)return codes;
            using(var sha=SHA256.Create()) {
                if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()!=ExpectedHash)return codes;
            }
            try {
                var map=new Dictionary<int,int>();
                for(int i=0,n=0;i<bytes.Length;n++){
                    int offset=i,raw=bytes[i++];if(raw==0xfe)raw=0xfe00|bytes[i++];
                    var opcode=Opcodes[raw];
                    // If another patch inserted/reordered IL, leave the original calculation.
                    if(n>=codes.Count||codes[n].opcode!=opcode)return codes;
                    map.Add(offset,n);
                    i+=opcode.OperandType switch{
                        OperandType.InlineNone=>0,
                        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar=>1,
                        OperandType.InlineVar=>2,
                        OperandType.InlineI8 or OperandType.InlineR=>8,
                        OperandType.InlineSwitch=>checked(4+4*BitConverter.ToInt32(bytes,i)),
                        _=>4
                    };
                    if(i>bytes.Length)return codes;
                }
                if(map.Count!=codes.Count)return codes;
                var load=map[177]; var store=map[203]; var strength=map[246];
                var rem=codes[map[178]].operand as FieldInfo;
                if(rem==null||rem.DeclaringType!=typeof(EntityStats)||rem.Name!="buffDamageRemainder"||
                    rem.FieldType!=typeof(float)||!Equals(codes[map[198]].operand,rem))return codes;
                if(codes[map[254]].operand is not MethodInfo originalCall||
                    originalCall.DeclaringType!=typeof(Entity)||originalCall.Name!="DamageEntity")return codes;
                if(codes[map[109]].operand is not MethodInfo buffAccessor||buffAccessor.DeclaringType!=typeof(BuffValue)||
                    buffAccessor.Name!="get_BuffClass")return codes;
                var buffLoad=codes[map[109]-1];
                int slot=LocalIndex(buffLoad);
                if(slot<0||slot>=body.LocalVariables.Count||body.LocalVariables[slot].LocalType!=typeof(BuffValue))return codes;
                if(LocalIndex(codes[map[174]])!=8||LocalIndex(codes[store])!=10||LocalIndex(codes[strength])!=10||
                    body.LocalVariables.Count<11||body.LocalVariables[8].LocalType!=typeof(float)||
                    body.LocalVariables[10].LocalType!=typeof(int))return codes;
                if(new[]{load,store,strength}.Any(i=>HasLabels(codes[i])||codes[i].blocks.Count!=0))return codes;
                var remainderBefore=il.DeclareLocal(typeof(float));
                var checkedStrength=il.DeclareLocal(typeof(int));
                var output=new List<CodeInstruction>(codes.Count+12);
                for(int i=0;i<codes.Count;i++) {
                    if(i==load)output.AddRange(new[]{
                        new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld,rem),
                        new CodeInstruction(OpCodes.Stloc,remainderBefore)
                    });
                    if(i==store)output.AddRange(new[]{
                        new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(buffLoad.opcode,buffLoad.operand),
                        new CodeInstruction(OpCodes.Ldloc_S,codes[map[174]].operand),new CodeInstruction(OpCodes.Neg),
                        new CodeInstruction(OpCodes.Ldloc_S,codes[store].operand),new CodeInstruction(OpCodes.Ldloc,remainderBefore),
                        new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,rem),
                        new CodeInstruction(OpCodes.Call,AtStoreMethod),new CodeInstruction(OpCodes.Stloc,checkedStrength)
                    });
                    output.Add(i==strength?new CodeInstruction(OpCodes.Ldloc,checkedStrength):codes[i]);
                }
                Installed=true;
                return output;
            }catch(Exception) {return codes;}
        }

        static int LocalIndex(CodeInstruction c) {
            if(c.opcode==OpCodes.Ldloc_0)return 0;if(c.opcode==OpCodes.Ldloc_1)return 1;
            if(c.opcode==OpCodes.Ldloc_2)return 2;if(c.opcode==OpCodes.Ldloc_3)return 3;
            if(c.opcode!=OpCodes.Ldloc&&c.opcode!=OpCodes.Ldloc_S)return -1;
            return c.operand switch{ LocalVariableInfo l=>l.LocalIndex, byte n=>n, int n=>n, short n=>n,
                ushort n=>n, sbyte n=>n, _=>-1 };
        }
    }
}
