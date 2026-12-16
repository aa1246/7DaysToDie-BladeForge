using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.Loader;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using BladeForgeButcherResearch;

internal static class NativeBleedRewriteFixture
{
    static int Main()
    {
        AssemblyLoadContext.Default.Resolving+=(context,name)=>{
            if(!name.Name.StartsWith("MonoMod.",StringComparison.Ordinal)&&!name.Name.StartsWith("Mono.Cecil",StringComparison.Ordinal))
                return null;
            var file=Path.Combine(AppContext.BaseDirectory,name.Name+".dll");
            return File.Exists(file)?context.LoadFromAssemblyPath(file):null;
        };
        var target=typeof(EntityStats).GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance)
            .Single(x=>x.Name=="UpdateNPCStatsOverTime"&&x.GetParameters().Length==1&&x.GetParameters()[0].ParameterType==typeof(float));
        var il=new DynamicMethod("V09Fixture",typeof(void),Type.EmptyTypes,typeof(NativeBleedRewriteFixture).Module).GetILGenerator();
        var getOriginal=typeof(PatchProcessor).GetMethods(BindingFlags.Public|BindingFlags.Static)
            .Where(x=>x.Name=="GetOriginalInstructions").ToArray();
        var get=getOriginal.FirstOrDefault(x=>x.GetParameters().Length==2&&x.GetParameters()[1].ParameterType==typeof(ILGenerator))
           ??getOriginal.FirstOrDefault(x=>x.GetParameters().Length==2&&x.GetParameters()[1].ParameterType==typeof(ILGenerator).MakeByRefType())
           ??getOriginal.FirstOrDefault(x=>x.GetParameters().Length==1)
           ??throw new Exception("Missing original Harmony IL read API");
        var type=get.GetParameters().Length==1?null:get.GetParameters()[1].ParameterType;
        var args=type==null?new object[]{target}:new object[]{target,type.IsByRef?null:il};
        var stock=((IEnumerable<CodeInstruction>)get.Invoke(null,args)).ToArray();
        if(type?.IsByRef==true&&args[1] is ILGenerator gen)il=gen;
        var actual=NativeBleedRewrite.Rewrite(stock,il,target).ToArray();
        bool Calls(CodeInstruction c,Type owner,string name)=>c.operand is MethodInfo m&&m.DeclaringType==owner&&m.Name==name;
        if(stock.Count(c=>Calls(c,typeof(Entity),"DamageEntity"))!=1)throw new Exception("Ambiguous stock damage call");
        if(actual.Count(c=>Calls(c,typeof(Entity),"DamageEntity"))!=1||
           actual.Count(c=>Calls(c,typeof(NativeBleedRewrite),"AtStore"))!=1||
           actual.Length!=stock.Length+13)throw new Exception("Exact pinned rewrite did not apply with the expected shape");
        if(NativeBleedRewrite.Rewrite(stock.Take(stock.Length-1),il,target).Count()!=stock.Length-1)
            throw new Exception("Unexpected shape did not fall back");
        Console.WriteLine("Official original instructions accept one guarded rewrite and still contain one original DamageEntity call.");
        return 0;
    }
}
