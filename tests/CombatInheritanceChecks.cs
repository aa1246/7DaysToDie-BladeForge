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
    Require(mod.Length==6,"exact inventory");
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
      Require(removed.Length==8||removed.Length==9,"only known original rows absent");
      Require(removed.All(x=>x.Item1==CombatInheritance.Stock||x.Item1=="Power Attack"),"do not alter stealth group");
      Require(!v.Descendants("passive_effect").Any(x=>(string)x.Attribute("name")=="AttacksPerMinute"&&(string)x.Attribute("operation")=="base_add"&&(string)x.Attribute("tags")=="secondary"),"no inherited heavy rate addition");
      var sneak=stock.Elements("effect_group").First(x=>x.Elements("requirement").Any());
      Require(v.Elements("effect_group").Any(x=>XNode.DeepEquals(x,sneak)),"conditions and sneak kept");
      Require(stock.Descendants("triggered_effect").Select(x=>x.ToString()).SequenceEqual(v.Descendants("triggered_effect").Select(x=>x.ToString())),"triggered effects unchanged");
      var unknown=new XElement(e);unknown.SetAttributeValue("name","maryBladeOther");
      Require(CombatInheritance.Filter(unknown,stock)==null&&CombatInheritance.Filter(stock,stock)==null,"vanilla/unrelated items unchanged");
      var tagless=new XElement(e);tagless.Descendants("passive_effect").First(x=>(string)x.Attribute("tags")=="secondary").SetAttributeValue("tags","unknown");
      Require(CombatInheritance.Filter(tagless,stock)==null,"missing custom rows early failure");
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
    Console.WriteLine($"Verified {count} read-only exact-stock and rejection assertions (no game runtime).");
  }
}
