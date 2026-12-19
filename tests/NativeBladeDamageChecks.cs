using System;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

static class NativeBladeDamageChecks
{
    enum Band { Before, Peer, After }
    const string Hunter = "meleeWpnBladeT1HuntingKnife";
    const string Machete = "meleeWpnBladeT3Machete";
    static readonly (string Name, Band Band, int Light, int Heavy)[] Profiles = {
        ("maryBladeSeax", Band.Before, 15, 32),
        ("maryBladeTanto", Band.Before, 14, 30),
        ("maryBladeClearingMachete", Band.Before, 19, 37),
        ("maryBladeBowie", Band.Before, 21, 40),
        ("maryBladeKukri", Band.Peer, 24, 48),
        ("maryBladeTang", Band.After, 28, 52),
        ("maryBladeArcback", Band.After, 26, 51),
        ("maryBladeSawback", Band.After, 31, 56),
        ("maryBladeBroadcleaver", Band.After, 36, 66)
    };
    static string Attr(XElement node,string key)=>(string)node.Attribute(key);
    static float Num(string value)=>float.Parse(value,CultureInfo.InvariantCulture);
    static float[] Vector(string value)=>value.Split(',').Select(Num).ToArray();
    static void Apply(XElement node,int quality,ref float damage,ref float percent)
    {
        var op=(PassiveEffect.ValueModifierTypes)Enum.Parse(typeof(PassiveEffect.ValueModifierTypes),Attr(node,"operation"),true);
        var tier=Attr(node,"tier");
        PassiveEffect.ModValue(op,quality,ref damage,ref percent,tier==null?null:Vector(tier),Vector(Attr(node,"value")));
    }
    static bool Matches(XElement row,string phase)
    {
        if(Attr(row,"name")!="EntityDamage" || row.Elements("requirement").Any()) return false;
        var tags=(Attr(row,"tags")??"").Split(',').Select(s=>s.Trim()).ToArray();
        // Native item queries include item tags, and some do not add an action tag.
        return tags.Any(t=>t==""||t=="perkDeepCuts"||t=="knife"||t==phase);
    }
    static float Damage(XElement item,int q,string phase,int roll)
    {
        float b=0,p=1;
        foreach(var group in item.Elements("effect_group").Where(g=>!g.Elements("requirement").Any()))
            foreach(var row in group.Elements("passive_effect").Where(row=>Matches(row,phase)))
                Apply(row,q,ref b,ref p);
        var value=(ItemValue)RuntimeHelpers.GetUninitializedObject(typeof(ItemValue));
        value.InitStats(1);
        value.SetStat(0,PassiveEffects.EntityDamage,roll,0);
        value.StatModifyValue(PassiveEffects.EntityDamage,ref b);
        return b*p;
    }
    static float[][] DamageStats(XElement item) => item.Element("stats").Elements("stat")
        .Where(x=>Attr(x,"name")=="EntityDamage").Select(x=>Vector(Attr(x,"value"))).ToArray();

    static int MaxRoll(float[][] rows,int q)
    {
        // One stat unit is 0.5%. Include the best Q6 row as well as the common roll.
        int Units(int tier) => checked((int)Math.Round(rows.Where(r=>r[0]==tier).Max(r=>r[4])*200d));
        return Units(0)+Units(q);
    }

    public static void Main(string[] args)
    {
        var stock=XDocument.Load(args[0]).Root.Elements("item");
        var hunter=stock.Single(e=>Attr(e,"name")==Hunter);
        var machete=stock.Single(e=>Attr(e,"name")==Machete);
        var blades=XDocument.Load(args[1]).Root.Element("append").Elements("item")
            .Where(e=>e.Elements("property").Any(p=>Attr(p,"name")=="Extends"&&Attr(p,"value")==Hunter))
            .ToDictionary(e=>Attr(e,"name"));
        if(blades.Count!=Profiles.Length) throw new Exception("Expected exactly nine blade profiles");
        var rows=DamageStats(machete);
        foreach(var profile in Profiles)
        {
            var other=DamageStats(blades[profile.Name]);
            if(other.Length!=rows.Length || !other.Zip(rows,(a,b)=>a.SequenceEqual(b)).All(equal=>equal))
                throw new Exception(profile.Name+" does not share the machete damage roll table");
        }

        foreach(var profile in Profiles)
            {
                for(int q=1;q<=6;q++)
                {
                    float generic=Damage(blades[profile.Name],q,"none",0);
                    float light=Damage(blades[profile.Name],q,"primary",0);
                    if(generic!=light||generic<=0)
                        throw new Exception($"Phase-less {profile.Name} Q{q}: {generic}, expected {light}");
                }
            }
        int checks=0,unrolled=0,upper=0;
        for(int q=1;q<=6;q++)
        {
            int max=MaxRoll(rows,q);
            if(max<=0) throw new Exception($"Missing Q{q} damage roll range");
            foreach(string phase in new[]{"primary","secondary"})
            {
                bool light=phase=="primary";
                // Sweep equal stat inputs including both endpoints. This is not a drop-frequency model.
                for(int roll=0;roll<=max;roll++)
                {
                    float hunting=Damage(hunter,q,phase,roll), target=Damage(machete,q,phase,roll);
                    if(!float.IsFinite(hunting)||!float.IsFinite(target)||hunting<=0||target<=hunting)
                        throw new Exception($"Invalid stock references Q{q}/{phase} roll={roll}: {hunting}, {target}");
                    if(q==1&&roll==0&&(hunting!=(light?12:36)||target!=(light?25:50)))
                        throw new Exception($"Stock Q1/{phase} changed: {hunting}, {target}");
                    foreach(var profile in Profiles)
                    {
                        float actual=Damage(blades[profile.Name],q,phase,roll);
                        bool matches=profile.Band switch {
                            Band.Before => actual<target && (!light || actual>hunting),
                            Band.Peer => Math.Abs(actual-target)<=target*.16f,
                            Band.After => actual>target,
                            _ => false
                        };
                        if(!float.IsFinite(actual)||actual<=0||!matches ||
                           (q==1&&roll==0&&actual!=(light?profile.Light:profile.Heavy)))
                            throw new Exception($"{profile.Name} {profile.Band} Q{q}/{phase} roll={roll}/{max}: damage={actual}, hunter={hunting}, machete={target}");
                        checks++;
                        if(roll==0) unrolled++;
                        if(roll==max) upper++;
                    }
                }
            }
        }
        if(unrolled!=108||upper!=108) throw new Exception("Expected 9x6x2 checks at each endpoint");
        Console.WriteLine($"{checks} native damage checks across 4 early, 1 peer and 4 late blades, including {unrolled} zero-roll and {upper} matched upper-roll comparisons.");
    }
}
