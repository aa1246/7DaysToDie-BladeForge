using System;
using System.Globalization;
using HarmonyLib;

namespace MaryBladeForge.Gameplay
{
    // Shows the two magazine titles and progress in the existing unlock table.
    // Craft eligibility, progression and skills are untouched.
    internal static class RecipeUnlockPresentation
    {
        internal static bool TryInstall()
        {
            var original=AccessTools.DeclaredMethod(typeof(RecipeUnlockData),nameof(RecipeUnlockData.GetLevel),
                new[]{typeof(EntityPlayerLocal),typeof(string)});
            var binding=AccessTools.DeclaredMethod(typeof(XUiC_UnlockByEntry),"GetBindingValueInternal",
                new[]{typeof(string).MakeByRefType(),typeof(string)});
            if(original==null||binding==null)return false;
            var h=new Harmony("aa1246.mary.bladeforge.recipe.unlockrow");
            try {
                h.Patch(original,postfix:new HarmonyMethod(typeof(RecipeUnlockPresentation),nameof(FillWorkstationRow)));
                h.Patch(binding,postfix:new HarmonyMethod(typeof(RecipeUnlockPresentation),nameof(NameMagazineRow)));
                return true;
            }catch{h.UnpatchSelf();return false;}
        }

        static void FillWorkstationRow(RecipeUnlockData __instance,EntityPlayerLocal __0,string __1,ref string __result)
        {
            if(__result!="--"||__instance?.Perk?.Name!="craftingWorkstations"||__0?.Progression==null)return;
            int required=Workstations(__1);
            if(required==0)return;
            var skill=__0.Progression.GetProgressionValue("craftingWorkstations");
            if(skill!=null)
                __result=skill.Level.ToString(CultureInfo.InvariantCulture)+"/"+required.ToString(CultureInfo.InvariantCulture);
        }

        static void NameMagazineRow(XUiC_UnlockByEntry __instance,ref string __0,string __1,bool __result)
        {
            if(!__result||__1!="name"||__instance?.Recipe==null||__instance.UnlockData==null)return;
            var output=__instance.Recipe.GetOutputItemClass();
            if(output==null||Workstations(output.Name)==0)return;
            string itemKey=__instance.UnlockData.Perk?.Name switch {
                "craftingBlades"=>"bladesSkillMagazine",
                "craftingWorkstations"=>"workstationSkillMagazine",
                _=>null
            };
            if(itemKey==null)return;
            var label=Localization.Get(itemKey);
            if(!string.IsNullOrEmpty(label)&&label!=itemKey)__0=label;
        }

        // Display mirrors progression.xml; release tests enforce parity.
        internal static int Workstations(string id)=>id switch {
            "maryBladeSeax"=>25,
            "maryBladeTanto"=>30,
            "maryBladeClearingMachete"=>35,
            "maryBladeBowie"=>40,
            "maryBladeKukri"=>45,
            "maryBladeTang"=>50,
            "maryBladeArcback"=>55,
            "maryBladeSawback"=>60,
            "maryBladeBroadcleaver"=>65,
            "meleeWpnBladeT3MacheteParts"=>25,
            _=>0
        };
    }
}
