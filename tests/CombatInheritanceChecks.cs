using System;
using System.Linq;
using System.Xml.Linq;
using MaryBladeForge.Gameplay;

static class CombatInheritanceChecks
{
  static int count;
  static void Require(bool ok,string msg){count++;if(!ok)throw new Exception(msg);}
  static XElement P(XElement root)=>root.Elements("item").Single(x=>(string)x.Attribute("name")==CombatInheritance.Stock);
  static XElement Base(XElement x)=>x.Elements("effect_group").Single(g=>(string)g.Attribute("name")==CombatInheritance.Stock);
  static XElement Heavy(XElement x)=>x.Elements("effect_group").Single(g=>(string)g.Attribute("name")=="Power Attack");
  static (string,string,string,string,string) Signature(XElement x)=>
    ((string)x.Parent.Attribute("name"),(string)x.Attribute("name"),(string)x.Attribute("operation"),(string)x.Attribute("value"),(string)x.Attribute("tags"));
  static void Main(string[] args)
  {
    var stock = P(XDocument.Load(args[0]).Root);
    var untouched = new XElement(stock);
    var mod = XDocument.Load(args[1]).Root.Element("append").Elements("item").Where(CombatInheritance.IsManaged).ToArray();
    Require(mod.Length==9,"exact inventory");
    foreach(var e in mod)
    {
      var old=new XElement(e);
      var v=CombatInheritance.Filter(e,stock);
      Require(v!=null,"stock match");
      Require(!ReferenceEquals(stock,v)&&XNode.DeepEquals(stock,untouched)&&XNode.DeepEquals(e,old),"read only parent and child");
      Require(XNode.DeepEquals(v,CombatInheritance.Filter(e,stock)),"deterministic");
      Require(XNode.DeepEquals(stock.Elements("property").First(),v.Elements("property").First()),"native action metadata kept");
      Require(stock.Elements("property").Select(x=>x.ToString()).SequenceEqual(v.Elements("property").Select(x=>x.ToString())),"no native action starts or timers changed");
      var before=stock.Descendants("passive_effect").Select(Signature).ToArray();
      var after=v.Descendants("passive_effect").Select(Signature).ToArray();
      var removed=before.Where(x=>!after.Contains(x)).ToArray();
      bool hasOwnRange=e.Descendants("passive_effect").Any(x=>(string)x.Attribute("name")=="MaxRange");
      var ownOrganic=e.Descendants("passive_effect").SingleOrDefault(x=>(string)x.Attribute("tags")=="organic");
      bool hasOwnBlockRange=e.Descendants("passive_effect").Any(x=>(string)x.Attribute("name")=="BlockRange");
      Require(removed.Length==8+(hasOwnRange?1:0)+(hasOwnBlockRange?1:0)+(ownOrganic!=null?1:0),"only known original rows absent");
      foreach(string material in new[]{"earth","stone","metal","organic"})
      {
        var effective=e.Descendants("passive_effect").Concat(v.Descendants("passive_effect"))
          .Where(x=>(string)x.Attribute("name")=="DamageModifier"&&(string)x.Attribute("tags")==material).ToArray();
        Require(effective.Length==1,"one resolved material modifier per class "+material);
        string expected=material=="organic"?((string)ownOrganic?.Attribute("value")??".6"):"-.8";
        Require((string)effective[0].Attribute("value")==expected,"material value does not stack");
      }
      foreach(string stat in new[]{"ModSlots","DegradationPerUse","HarvestCount","MaxRange","BlockRange"})
      {
        var stockRow=stock.Descendants("passive_effect").Single(x=>(string)x.Attribute("name")==stat);
        var rows=e.Descendants("passive_effect").Where(x=>(string)x.Attribute("name")==stat).ToArray();
        Require(!rows.Any(x=>XNode.DeepEquals(x,stockRow)),"no copy of stock default "+stat);
        Require(rows.Length!=0||v.Descendants("passive_effect").Any(x=>XNode.DeepEquals(x,stockRow)),
          "default is still inherited "+stat);
      }
      if(ownOrganic!=null)
      {
        var moddedParent=new XElement(stock);
        var changed=Base(moddedParent).Elements("passive_effect").Single(x=>(string)x.Attribute("tags")=="organic");
        changed.SetAttributeValue("value",".7");
        Require(CombatInheritance.Filter(e,moddedParent).Descendants("passive_effect").Any(x=>XNode.DeepEquals(x,changed)),
          "do not remove a changed parent organic balance");
      }
      Require(removed.All(x=>x.Item1==CombatInheritance.Stock||x.Item1=="Power Attack"),"do not alter stealth group");
      Require(!v.Descendants("passive_effect").Any(x=>(string)x.Attribute("name")=="AttacksPerMinute"&&(string)x.Attribute("operation")=="base_add"&&(string)x.Attribute("tags")=="secondary"),"no inherited heavy rate addition");
      var sneak=stock.Elements("effect_group").First(x=>x.Elements("requirement").Any());
      Require(v.Elements("effect_group").Any(x=>XNode.DeepEquals(x,sneak)),"conditions and sneak kept");
      Require(stock.Descendants("triggered_effect").Select(x=>x.ToString()).SequenceEqual(v.Descendants("triggered_effect").Select(x=>x.ToString())),"triggered effects unchanged");
      var unknown=new XElement(e);unknown.SetAttributeValue("name","maryBladeOther");
      Require(CombatInheritance.Filter(unknown,stock)==null&&CombatInheritance.Filter(stock,stock)==null,"vanilla/unrelated items unchanged");
      var tagless=new XElement(e);tagless.Descendants("passive_effect").First(x=>(string)x.Attribute("tags")=="secondary").SetAttributeValue("tags","unknown");
      Require(CombatInheritance.Filter(tagless,stock)==null,"missing custom rows early failure");
      var collision=new XElement(e);
      collision.Elements("effect_group").First().Add(new XElement("passive_effect",new XAttribute("name","EntityDamage"),new XAttribute("operation","base_set"),new XAttribute("tags","primary,secondary"),new XAttribute("value","2")));
      Require(CombatInheritance.Filter(collision,stock)==null,"overlapping base phase must retain native fallback");
      var nonPositive=new XElement(e);
      nonPositive.Elements("effect_group").First().Add(new XElement("passive_effect",new XAttribute("name","StaminaLoss"),new XAttribute("operation","base_set"),new XAttribute("tags","secondary"),new XAttribute("value","0")));
      Require(CombatInheritance.Filter(nonPositive,stock)==null,"non-positive duplicate is still an ambiguity");
      var secondParent=new XElement(e);
      secondParent.Add(new XElement("property",new XAttribute("name","Extends"),new XAttribute("value","unknownParent")));
      Require(CombatInheritance.Filter(secondParent,stock)==null,"do not accept two extends declarations");
      var wrong=new XElement(stock);wrong.SetAttributeValue("name","stockOther");
      Require(CombatInheritance.Filter(e,wrong)==null,"no arbitrary parent rewriting");
      var nested=new XElement(stock);nested.SetAttributeValue("extends","other");
      Require(CombatInheritance.Filter(e,nested)==null,"no detached parent chain");
      var duplicate=new XElement(stock);Heavy(duplicate).Add(new XElement(Heavy(duplicate).Elements("passive_effect").First()));
      Require(CombatInheritance.Filter(e,duplicate)==null,"ambiguous match not changed");
      var addon=new XElement(stock);
      addon.Add(new XElement("effect_group",new XAttribute("name","modded harvest"),new XElement("passive_effect",new XAttribute("name","HarvestCount"),new XAttribute("operation","perc_add"),new XAttribute("value",".1"))));
      Require(CombatInheritance.Filter(e,addon).Elements("effect_group").Any(x=>(string)x.Attribute("name")=="modded harvest"),"third-party group retained");
      Base(addon).Add(new XElement("requirement",new XAttribute("name","ModAdded")));
      Require(CombatInheritance.Filter(e,addon)==null,"conditional changes fail closed");
    }
    var report=new CombatProfileStatus();
    Require(report.Snapshot()==(0,0),"no claims before loading");
    Require(report.Report("blade1",true)&&!report.Report("blade1",true),"same successful callback counted once");
    Require(report.Report("blade2",false)&&report.Snapshot()==(1,1),"independent fallback logged");
    Require(report.Report("blade1",false)&&report.Snapshot()==(0,2),"later reload state replaces previous status");
    Require(!report.Report("",true),"missing item never counted");
    Console.WriteLine($"Verified {count} read-only exact-stock and rejection assertions (no game runtime).");
  }
}
