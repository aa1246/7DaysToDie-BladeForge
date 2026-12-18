using System;
using System.Globalization;
using HarmonyLib;

namespace MaryBladeForge.Gameplay
{
    // Only fills the secondary workstation-magazine row in the existing
    // unlock table. Craft eligibility, progression and skills are untouched.
    internal static class RecipeUnlockPresentation
    {
        internal static bool TryInstall()
        {
            var original=AccessTools.DeclaredMethod(typeof(RecipeUnlockData),nameof(RecipeUnlockData.GetLevel),
                new[]{typeof(EntityPlayerLocal),typeof(string)});
            if(original==null)return false;
            var h=new Harmony("aa1246.mary.bladeforge.recipe.unlockrow");
            try {
                h.Patch(original,postfix:new HarmonyMethod(typeof(RecipeUnlockPresentation),nameof(FillWorkstationRow)));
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

        // Display mirrors progression.xml; release tests enforce parity.
        internal static int Workstations(string id)=>id switch {
            "maryBladeSeax"=>10,
            "maryBladeTanto"=>15,
            "maryBladeClearingMachete"=>25,
            "maryBladeBowie"=>40,
            "maryBladeKukri"=>55,
            "maryBladeTang"=>75,
            _=>0
        };
    }
}
