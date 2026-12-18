using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // Observe the original committed swing or shot once, before target/pellet processing.
    // The attack itself and its original stamina debit stay native.
    internal static class ButcherAttackCost
    {
        const string Owner="aa1246.mary.bladeforge.butcher.attackcost";
        static readonly MethodInfo AddStamina=AccessTools.Method(typeof(EntityAlive),"AddStamina",new[]{typeof(float)});
        static readonly MethodInfo GetLayer=AccessTools.Method(typeof(EntityAlive),"GetModelLayer",Type.EmptyTypes);
        static readonly MethodInfo RangedMethod=AccessTools.Method(typeof(ButcherAttackCost),nameof(ObserveAttack));
        static readonly MethodInfo SetStat=AccessTools.PropertySetter(typeof(Stat),nameof(Stat.Value));
        static readonly FastTags<TagGroup.Global> MeleeWeapon=FastTags<TagGroup.Global>.Parse("melee,weapon");
        static readonly FastTags<TagGroup.Global> Excluded=FastTags<TagGroup.Global>.Parse("tool,turretMelee,ranged");
        static readonly MethodInfo ChargeMethod=AccessTools.Method(typeof(ButcherAttackCost),nameof(Charge));
        internal static int TryInstall()
        {
            int n=0;
            n+=Patch(typeof(ItemActionDynamicMelee),nameof(ItemActionDynamicMelee.Raycast),typeof(ItemActionDynamic.ItemActionDynamicData),"dynamic","560fb7da971442ce7803424ea7c718ecea3429d22f2499536e2b94c4c589b17c");
            n+=Patch(typeof(ItemActionMelee),nameof(ItemActionMelee.OnHoldingUpdate),typeof(ItemActionData),"legacy","829da04961ac9caf8960dad5f111ef84273fad9d715bfb3d92bcafa82a700e45");
            n+=Patch(typeof(ItemActionRanged),nameof(ItemActionRanged.TryExecuteAction),typeof(ItemActionData),"ranged-observer","ffae6016031000b18d921b46e853bf50373191104aa5e5310ede287919d27d20");
            return n;
        }
        static int Patch(Type type,string method,Type parameter,string lane,string expected)
        {
            var h=new Harmony(Owner+"."+lane);
            try
            {
                var m=AccessTools.DeclaredMethod(type,method,new[]{parameter});
                var il=m?.GetMethodBody()?.GetILAsByteArray();
                if(il==null)return 0;
                using var guard=SHA256.Create();
                if(!string.Equals(BitConverter.ToString(guard.ComputeHash(il)).Replace("-",""),expected,StringComparison.OrdinalIgnoreCase))return 0;
                h.Patch(m,transpiler:new HarmonyMethod(typeof(ButcherAttackCost),nameof(Insert)));
                return 1;
            }
            catch{try{h.UnpatchSelf();}catch{} return 0;}
        }
        internal static IEnumerable<CodeInstruction> Insert(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            MethodInfo anchor=__originalMethod.DeclaringType==typeof(ItemActionDynamicMelee)?SetStat:
                __originalMethod.DeclaringType==typeof(ItemActionMelee)?AddStamina:GetLayer;
            var callback=__originalMethod.DeclaringType==typeof(ItemActionRanged)?RangedMethod:ChargeMethod;
            var list=instructions.ToList();
            if(anchor==null || callback==null || list.Count(i=>i.Calls(anchor))!=1)
                throw new InvalidOperationException("Unverified native attack cost site "+__originalMethod.Name);
            foreach(var i in list)
            {
                yield return i;
                if(!i.Calls(anchor))continue;
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return new CodeInstruction(OpCodes.Call,callback);
            }
        }
        static void ObserveAttack(ItemActionData data)
        {
            // Independent of the set’s nutrition charge; ranged calls only this.
            try { if(data?.invData?.holdingEntity is EntityPlayerLocal p)ButcherOpening.Attack(p); }
            catch{ /* do not change original attacks */ }
        }
        static void Charge(ItemActionData data)
        {
            try
            {
                if(data?.invData?.holdingEntity is not EntityPlayerLocal p)return;
                ObserveAttack(data);
                if(data.invData.itemValue?.ItemClass is not ItemClass weapon ||
                   !weapon.HasAllTags(MeleeWeapon) || weapon.HasAnyTags(Excluded) ||
                   !ButcherMeal.Local(p) || !ButcherMeal.HasSet(p))return;
                var food=p.Stats?.Food;
                if(food==null || food.GodModeEntity())return;
                float value=food.Value;
                if(value>0f && !float.IsInfinity(value))food.Value=Math.Max(0f,value-1f);
            }
            catch{ /* keep the original swing or shot if an optional stat is unavailable */ }
        }
    }
}
