using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
static class Check
{
    static float[] Parse(string s)=>s.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
    static string Get(XElement e,string a)=>(string)e.Attribute(a);
    static float Evaluate(XElement effect,float start,float level)
    {
        var op=(PassiveEffect.ValueModifierTypes)Enum.Parse(typeof(PassiveEffect.ValueModifierTypes), Get(effect,"operation"),true);
        float baseValue=start, multiplier=1;
        PassiveEffect.ModValue(op,level,ref baseValue,ref multiplier,Parse(Get(effect,"level")),Parse(Get(effect,"value")));
        return baseValue*multiplier;
    }
    public static void Main(string[] args) {
        var prog=XDocument.Load(args[0]).Root.Element("append");
        var rec=XDocument.Load(args[1]).Root.Descendants("recipe").ToDictionary(x=>Get(x,"name"));
        int n=0;
        foreach(var group in prog.Elements("effect_group")) {
            var unlock=group.Elements("passive_effect").Single(x=>Get(x,"name")=="RecipeTagUnlocked");
            var tier=group.Elements("passive_effect").SingleOrDefault(x=>Get(x,"name")=="CraftingTier");
            var id=Get(unlock,"tags");
            var required=(int)group.Element("requirement").Attribute("value");
            // Derive expected unlocks from the visible six thresholds, independently of
            // the passive effects. The cap point on early blades must never unlock Q7.
            var display=prog.Elements("display_entry").Single(x=>Get(x,"item")==id);
            var levels=Parse(Get(display,"unlock_level"));
            if(levels.Length!=(tier==null?1:6)) throw new Exception(id+" wrong thresholds");
            var first=levels[0];
            var tierGate=levels.Skip(1).ToArray();
            foreach(int forge in Enumerable.Range(0,76))
                foreach(int blades in Enumerable.Range(0,76)) {
                    bool ready=forge>=required&&Evaluate(unlock,0,blades)>0;
                    if(ready!=(forge>=required&&blades>=first)) throw new Exception(id+" wrong unlock");
                    int quality=forge>=required&&tier!=null?(int)Evaluate(tier,1,blades):1;
                    if(quality!=1+(forge>=required?tierGate.Count(x=>blades>=x):0))
                        throw new Exception(id+" wrong quality "+quality+" at "+forge+"/"+blades);
                    ++n;
                }
            if(tier==null)continue;
            var values=rec[id].Element("effect_group").Elements("passive_effect").ToArray();
            foreach(var ingredient in rec[id].Elements("ingredient").Where(i=>Get(values[0],"tags").Split(',').Contains(Get(i,"name")))) {
                var count=(int)ingredient.Attribute("count");
                for(int q=1;q<=6;q++) if((int)Evaluate(values[0],count,q)!=(int)(count*q))
                    throw new Exception(id+" wrong ingredient quantity");
            }
            for(int q=1;q<=6;q++) if((int)Evaluate(values[1],0,q)!=(q==6?1:0))
                throw new Exception(id+" wrong parts");
        }
        Console.WriteLine($"{n} native passive-effect combinations validated across the weapons and shared parts; all tier ingredient rules passed.");
    }
}
