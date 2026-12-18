using System;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

static class NativeBladeDamageChecks
{
    static string Attr(XElement node,string key)=>(string)node.Attribute(key);
    static float Num(string value)=>float.Parse(value,CultureInfo.InvariantCulture);
    static float[] Vector(string value)=>value.Split(',').Select(Num).ToArray();
    static void Apply(XElement node,int quality,ref float damage,ref float percent)
    {
        var op=(PassiveEffect.ValueModifierTypes)Enum.Parse(typeof(PassiveEffect.ValueModifierTypes),Attr(node,"operation"),true);
        var tier=Attr(node,"tier");
        PassiveEffect.ModValue(op,quality,ref damage,ref percent,tier==null?null:Vector(tier),Vector(Attr(node,"value")));
    }
    static float Damage(XElement item,int q,string phase,int roll)
    {
        float b=0,p=1;
        foreach(var group in item.Elements("effect_group").Where(g=>!g.Elements("requirement").Any()))
            foreach(var row in group.Elements("passive_effect").Where(e=>Attr(e,"name")=="EntityDamage"&&
                (Attr(e,"tags")=="perkDeepCuts"||Attr(e,"tags")==phase)))
                Apply(row,q,ref b,ref p);
        var value=(ItemValue)RuntimeHelpers.GetUninitializedObject(typeof(ItemValue));
        value.InitStats(1);
        value.SetStat(0,PassiveEffects.EntityDamage,roll,0);
        value.StatModifyValue(PassiveEffects.EntityDamage,ref b);
        return b*p;
    }
    public static void Main(string[] args)
    {
        var target=XDocument.Load(args[0]).Root.Elements("item").Single(e=>Attr(e,"name")=="meleeWpnBladeT3Machete");
        var blades=XDocument.Load(args[1]).Root.Element("append").Elements("item")
            .Where(e=>e.Elements("property").Any(p=>Attr(p,"name")=="Extends"&&Attr(p,"value")=="meleeWpnBladeT1HuntingKnife")).ToArray();
        var rows=target.Element("stats").Elements("stat").Where(x=>Attr(x,"name")=="EntityDamage").Select(x=>Vector(Attr(x,"value"))).ToArray();
        int checks=0;
        foreach(var item in blades)
            for(int q=1;q<=6;q++)
                foreach(string phase in new[]{"primary","secondary"}){
                    int max=(int)(rows.Where(x=>x[0]==0).Max(x=>x[4])/.005f)
                           +(int)(rows.Where(x=>x[0]==q).Max(x=>x[4])/.005f);
                    float floor=Damage(item,q,phase,0),vanillaMax=Damage(target,q,phase,max);
                    if(floor+0.0001f<vanillaMax) throw new Exception(Attr(item,"name")+$" Q{q}/{phase}: {floor} < {vanillaMax}");
                    checks++;
                }
        if(checks!=108)throw new Exception("Expected 9x6x2 combinations");
        Console.WriteLine($"{checks} native damage checks: no unrolled mod weapon falls below the maximum unmodified stock machete of the same quality.");
    }
}
