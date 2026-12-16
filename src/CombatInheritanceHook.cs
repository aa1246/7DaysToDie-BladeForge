using System;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using HarmonyLib;
using UnityEngine;

namespace MaryBladeForge.Gameplay
{
    internal static class CombatInheritanceHook
    {
        private static readonly CombatProfileStatus Status = new CombatProfileStatus();
        internal static (int isolated,int fallback) ReadStatus()=>Status.Snapshot();
        internal static void Install()
        {
            var type=AccessTools.TypeByName("MinEffectController");
            var method=type?.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static)
                .SingleOrDefault(m=>m.Name=="ParseXml" && m.ReturnType==type && HasShape(m));
            if(method==null)throw new MissingMethodException("MinEffectController","ParseXml");
            new Harmony("aa1246.mary.bladeforge.combat").Patch(method,
                prefix:new HarmonyMethod(typeof(CombatInheritanceHook),nameof(Before)));
        }
        private static bool HasShape(MethodInfo m)
        {
            var p=m.GetParameters();
            return p.Length==4&&p[0].Name=="_element"&&p[1].Name=="_elementToExtend"&&
                   p[0].ParameterType==typeof(XElement)&&p[1].ParameterType==typeof(XElement);
        }
        private static void Before(XElement __0,ref XElement __1)
        {
            if(!CombatInheritance.IsManaged(__0))return;
            try
            {
                // Only the effect parser sees a private copy. Keep native item/action XML intact.
                var adjusted=CombatInheritance.Filter(__0,__1);
                if(adjusted!=null)__1=adjusted;
                LogState(__0,adjusted!=null);
            }
            catch(Exception){LogState(__0,false);}
        }
        private static void LogState(XElement item,bool isolated)
        {
            string name=(string)item.Attribute("name");
            if(!Status.Report(name,isolated))return;
            if(isolated)Debug.Log("[MaryBladeForge] combat profile "+name+": isolated");
            else Debug.LogWarning("[MaryBladeForge] combat profile "+name+": compatibility fallback; original inheritance retained");
        }
    }
}
