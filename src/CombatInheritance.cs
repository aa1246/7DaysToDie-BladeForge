using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace MaryBladeForge.Gameplay
{
    internal static class CombatInheritance
    {
        internal const string Stock = "meleeWpnBladeT1HuntingKnife";
        private const string HeavyGroup = "Power Attack";
        private static readonly HashSet<string> Names = new HashSet<string>(StringComparer.Ordinal) {
            "maryBladeSeax", "maryBladeTanto", "maryBladeClearingMachete",
            "maryBladeBowie", "maryBladeKukri", "maryBladeTang",
            "maryBladeArcback", "maryBladeSawback", "maryBladeBroadcleaver"
        };
        private static readonly string[] PhaseStats = {"EntityDamage","AttacksPerMinute","StaminaLoss"};
        private static readonly (string group,string stat,string modifier,string tags,string tier)[] StockRows = {
            (Stock,"AttacksPerMinute","base_set","perkDeepCuts,perkFlurryOfAgility",""),
            (Stock,"EntityDamage","base_set","perkDeepCuts,knife",""),
            (Stock,"EntityDamage","perc_add","perkDeepCuts","2,6"),
            (Stock,"StaminaLoss","base_set","primary",""),
            (HeavyGroup,"EntityDamage","base_add","secondary",""),
            (HeavyGroup,"EntityDamage","perc_add","secondary",""),
            (HeavyGroup,"AttacksPerMinute","base_add","secondary",""),
            (HeavyGroup,"StaminaLoss","base_set","secondary","")
        };
        private static string A(XElement e,string key) => (string)e.Attribute(key) ?? "";
        internal static bool IsManaged(XElement e) => e != null && e.Name=="item" && Names.Contains(A(e,"name"));

        internal static XElement Filter(XElement child,XElement parent)
        {
            if(!IsManaged(child)||parent==null||parent.Name!="item"||A(parent,"name")!=Stock||
               parent.Attribute("extends")!=null||parent.Elements("property").Any(x=>A(x,"name")=="Extends")||
               !HasOnlyExpectedParent(child)) return null;
            var groups=child.Elements("effect_group").Where(g=>!g.Elements("requirement").Any()).ToArray();
            var rows=groups.SelectMany(g=>g.Elements("passive_effect")).ToArray();
            foreach(var phase in new[]{"primary","secondary"})
              foreach(var stat in PhaseStats)
                if(!SingleCanonicalBase(rows,stat,phase))return null;
            var locations=rows.Where(x=>A(x,"name")=="MaxRange"&&A(x,"operation")=="base_set").ToArray();
            if(locations.Length>1 || (locations.Length==1 &&
                (A(locations[0],"tags")!="perkDeepCuts"||!IsPositive(locations[0]))))return null;
            var organic=rows.Where(x=>A(x,"name")=="DamageModifier"&&A(x,"operation")=="perc_add"&&
                A(x,"tags").Split(',').Any(t=>t.Trim()=="organic")).ToArray();
            if(organic.Length>1 || (organic.Length==1 &&
                (!Exact(organic[0],"DamageModifier","perc_add","organic","")||!IsPositive(organic[0]))))return null;

            var copy=new XElement(parent);
            var removals=new List<XElement>();
            foreach(var row in StockRows)
            {
                var group=copy.Elements("effect_group").Where(g=>A(g,"name")==row.group).ToArray();
                if(group.Length!=1||group[0].Elements("requirement").Any()) return null;
                var matches=group[0].Elements("passive_effect").Where(e=>Exact(e,row.stat,row.modifier,row.tags,row.tier)).ToArray();
                if(matches.Length!=1) return null;
                removals.Add(matches[0]);
            }
            var stockBase=copy.Elements("effect_group").Single(g=>A(g,"name")==Stock);
            // Match the same single native block-range row when the child supplies its own reach.
            var childBlockRange=rows.Where(x=>A(x,"name")=="BlockRange"&&A(x,"operation")=="base_set").ToArray();
            if(childBlockRange.Length>1 || (childBlockRange.Length==1 && !IsPositive(childBlockRange[0])))return null;
            if(childBlockRange.Length==1)removals.AddRange(stockBase.Elements("passive_effect").Where(e=>Exact(e,"BlockRange","base_set","perkDeepCuts","")));
            var stockRange=stockBase.Elements("passive_effect").Where(e=>Exact(e,"MaxRange","base_set","perkDeepCuts","")).ToArray();
            if(stockRange.Length>1 || (locations.Length==0 && (stockRange.Length!=1 || !IsPositive(stockRange[0]))))return null;
            // A default-range blade inherits the single original range.
            if(locations.Length==1)removals.AddRange(stockRange);
            if(organic.Length==1)
            {
                // Replace only the exact V3.5 hunting-knife row, not other mods' groups.
                // Material modifiers are additive in the native evaluator.
                var stockOrganic=stockBase.Elements("passive_effect").Where(e=>Exact(e,"DamageModifier","perc_add","organic","")).ToArray();
                if(stockOrganic.Length==1 && float.TryParse(A(stockOrganic[0],"value"),NumberStyles.Float,
                    CultureInfo.InvariantCulture,out float value) && value==.6f)removals.Add(stockOrganic[0]);
            }
            var affected=removals.Select(x=>x.Parent).Distinct().ToArray();
            foreach(var row in removals)row.Remove();
            foreach(var empty in affected)if(!empty.Elements().Any())empty.Remove();
            return copy;
        }

        private static bool HasOnlyExpectedParent(XElement child)
        {
            var parents=child.Elements("property").Where(x=>A(x,"name")=="Extends").ToArray();
            return parents.Length==1&&A(parents[0],"value")==Stock;
        }

        private static bool SingleCanonicalBase(XElement[] rows,string stat,string phase)
        {
            bool CanSupplyPhase(XElement x)
            {
                var tags=A(x,"tags").Split(',').Select(t=>t.Trim()).ToArray();
                return tags.Contains(phase,StringComparer.Ordinal)||
                       (!tags.Contains("primary",StringComparer.Ordinal)&&!tags.Contains("secondary",StringComparer.Ordinal));
            }
            var matching=rows.Where(x=>A(x,"name")==stat&&A(x,"operation")=="base_set"&&CanSupplyPhase(x)).ToArray();
            // The primary fallback must also match native stat queries that
            // supply the item's tags without an explicit attack phase.
            string expected=phase=="primary" ? stat switch {
              "EntityDamage"=>"primary,perkDeepCuts,knife",
              "AttacksPerMinute"=>"primary,perkDeepCuts,perkFlurryOfAgility",
              _=>"primary"
            } : "secondary";
            if(matching.Length!=1||!TagSet(A(matching[0],"tags"),expected)||!IsPositive(matching[0]))return false;
            if(phase!="secondary")return true;
            int secondaryIndex=Array.IndexOf(rows,matching[0]);
            // A full native heavy-attack query carries both phase and item tags:
            // the explicit heavy default must win after the base item row.
            return !rows.Skip(secondaryIndex+1).Any(x=>A(x,"name")==stat&&A(x,"operation")=="base_set");
        }

        private static bool Exact(XElement e,string stat,string modifier,string tags,string tier) =>
            A(e,"name")==stat && A(e,"operation")==modifier && TagSet(A(e,"tags"),tags)
                && A(e,"tier")==tier && A(e,"level")=="" && e.Attribute("value")!=null && !e.Elements().Any();
        private static bool TagSet(string x,string y) => x.Split(',').Select(t=>t.Trim()).OrderBy(t=>t,StringComparer.Ordinal)
            .SequenceEqual(y.Split(',').OrderBy(t=>t,StringComparer.Ordinal),StringComparer.Ordinal);
        private static bool IsPositive(XElement e) => !e.Elements().Any()&&A(e,"tier")==""&&A(e,"level")==""&&
            float.TryParse(A(e,"value"),NumberStyles.Float,CultureInfo.InvariantCulture,out float value)
            &&value>0&&!float.IsInfinity(value);
    }
}
