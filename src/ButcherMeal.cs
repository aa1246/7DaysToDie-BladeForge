using System;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // Only the two verified consumption transactions; no Update hook or custom meal history.
    internal static class ButcherMeal
    {
        const string Owner = "aa1246.mary.bladeforge.butcher.meal";
        internal const string RemoteRules = "buffMaryBladeButcherMealRemoteV2";
        const string PendingFood = "$foodAmountAdd";
        static readonly FastTags<TagGroup.Global> FoodTag=FastTags<TagGroup.Global>.Parse("food");
        static int gameThread;
        internal struct Witness
        {
            internal EntityPlayerLocal Player;
            internal Inventory Belt;
            internal int Slot, Count, Type;
            internal float Before;
        }
        internal static bool HeldHook{get;private set;}
        internal static bool InstantHook{get;private set;}
        internal static bool TryInstall()
        {
            gameThread=Thread.CurrentThread.ManagedThreadId;
            // Independent transactions. An incompatible UI transaction cannot
            // disable stock held eating, and vice versa. Each keeps its own pin.
            HeldHook=TryPath("held",()=>AccessTools.DeclaredMethod(typeof(ItemActionEat),"consume",new[]{typeof(ItemActionData)}),"bfda55180fc7bfb513387be0f6f5e1c8e93926015cb8a225a2a7720779ca37f9",
                nameof(BeforeHeld),nameof(AfterHeld));
            InstantHook=TryPath("instant",()=>AccessTools.DeclaredMethod(typeof(ItemActionEat),
                nameof(ItemActionEat.ExecuteInstantAction),new[]{typeof(EntityAlive),typeof(ItemStack),typeof(bool),typeof(XUiC_ItemStack)}),"4b3f8aabe551e0142a6f8c9035b72e65e5db555f4c65702e1f7b340d9ec6d557",
                nameof(BeforeInstant),nameof(AfterInstant));
            return HeldHook||InstantHook;
        }
        static bool TryPath(string path,Func<MethodInfo> resolve,string signature,string before,string after)
        {
            try {
                var method=resolve();
                return InstallVerifiedPath(Matches(method,signature),new HarmonyMealPath(path,method,before,after));
            }catch{return false;}
        }
        internal interface IMealPath
        {
            void Install();
            void Rollback();
        }
        internal static bool InstallVerifiedPath(bool matching, IMealPath path)
        {
            if(!matching)return false;
            try {path.Install();return true;}
            catch {try {path.Rollback();}catch {} return false;}
        }

        sealed class HarmonyMealPath : IMealPath
        {
            readonly string path,before,after;
            readonly MethodInfo method;
            Harmony harmony;
            internal HarmonyMealPath(string path,MethodInfo method,string before,string after)
            {this.path=path;this.method=method;this.before=before;this.after=after;}
            public void Install()
            {
                harmony=new Harmony(Owner+"."+path);
                harmony.Patch(method,prefix:new HarmonyMethod(typeof(ButcherMeal),before),
                    postfix:new HarmonyMethod(typeof(ButcherMeal),after));
            }
            public void Rollback()=>harmony?.UnpatchSelf();
        }
        static bool Matches(MethodInfo method,string signature)
        {
            var il=method?.GetMethodBody()?.GetILAsByteArray();
            if(il==null)return false;
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(il)).Replace("-","").ToLowerInvariant()==signature;
        }
        internal static bool Local(EntityPlayerLocal p)
        {
            var world=p?.world;
            if(p==null || p.isEntityRemote || p.IsDead() || GameManager.IsDedicatedServer ||
                Thread.CurrentThread.ManagedThreadId!=gameThread || world==null || world.IsEditor() ||
                !ReferenceEquals(GameManager.Instance?.World,world) ||
                !ReferenceEquals(world.GetPrimaryPlayer(),p))return false;
            var connection=ConnectionManager.Instance;
            if (!world.IsRemote())return connection?.IsServer==true;
            return HostEnablesRemote(RemoteRules);
        }
        internal static bool HostEnablesRemote(string marker)
        {
            var connection=ConnectionManager.Instance;
            if (connection?.IsClient!=true || !connection.IsConnected ||
                !WorldStaticData.AllConfigsReceivedAndLoaded()) return false;

            // V3.5 replaces BuffManager with the authenticated world's actual
            // buffs XML on join. A local or previous-session definition alone
            // is not sufficient; the current config must have come from the host.
            var origin=WorldStaticData.getLoadInfoForName("buffs",out _);
            return origin?.WasReceivedFromServer==WorldStaticData.EClientFileState.Received &&
                BuffManager.Buffs!=null && BuffManager.GetBuff(marker)!=null;
        }
        internal static bool HasSet(EntityPlayerLocal p)
        {
            var progression=p?.Progression;
            if(progression==null)return false;
            foreach(var entry in ButcherMealRules.Books)
                if(progression.GetProgressionValue(entry)?.Level!=1)return false;
            return true;
        }
        static Witness Capture(ItemActionEat action,EntityPlayerLocal p,ItemStack lookup)
        {
            if (action?.Consume!=true || lookup==null || lookup.count<=0 || lookup.itemValue==null ||
                lookup.itemValue.type<=0 || lookup.itemValue.MaxUseTimes>0) return default;
            if (!Local(p) || !HasSet(p) || p.Buffs==null) return default;
            if(lookup.itemValue.ItemClass==null || !lookup.itemValue.ItemClass.ItemTags.Test_AnySet(FoodTag))return default;
            return new Witness {Player=p,Count=lookup.count,Type=lookup.itemValue.type,
                Before=p.Buffs.GetCustomVar(PendingFood)};
        }
        internal static void BeforeHeld(ItemActionEat __instance,ItemActionData __0,ref Witness __state)
        {
            __state=default;
            try
            {
                if (__0 is not ItemActionEat.MyInventoryData {bEatingStarted:true,indexInEntityOfAction:0} ||
                    __0.invData?.holdingEntity is not EntityPlayerLocal player) return;
                var belt=player.inventory; int slot=__0.invData.slotIdx;
                if(belt==null || slot<0 || slot!=belt.holdingItemIdx) return;
                var held=belt.GetItem(slot);
                if(!ReferenceEquals(held,__0.invData.itemStack))return;
                __state=Capture(__instance,player,held);
                __state.Belt=belt; __state.Slot=slot;
            }
            catch { __state=default; }
        }
        internal static void AfterHeld(ref Witness __state)
        {
            var state=__state; __state=default;
            try
            {
                if(state.Player==null || !ReferenceEquals(state.Belt,state.Player.inventory))return;
                Stabilize(state,state.Belt.GetItem(state.Slot));
            }
            catch { /* fail closed: native meal already completed */ }
        }
        internal static void BeforeInstant(ItemActionEat __instance,EntityAlive __0,ItemStack __1,
            bool __2,XUiC_ItemStack __3,ref Witness __state)
        {
            __state=default;
            try
            {
                if(__3==null || __0 is not EntityPlayerLocal player) return;
                var slot=__3.ItemStack;
                if(slot?.itemValue==null || __1?.itemValue==null || slot.itemValue.type!=__1.itemValue.type ||
                    slot.count<=0 || __1.count<=0) return;
                __state=Capture(__instance,player,__1);
                __state.Count=slot.count;
            }
            catch { __state=default; }
        }
        internal static void AfterInstant(bool __result,XUiC_ItemStack __3,ref Witness __state)
        {
            var state=__state; __state=default;
            try { if(__result && __3!=null && state.Player!=null)Stabilize(state,__3.ItemStack); }
            catch { /* fail closed: native meal already completed */ }
        }
        static bool Live(BuffValue v) => v!=null && !v.Invalid && !v.Remove && !v.Finished && !v.Paused;
        static bool UsesNativeDigestion(EntityBuffs buffs)
        {
            if(Live(buffs.GetBuff("buffHealFood")))return true;
            // AddBuff registers stock consumable processing immediately, but its
            // onSelfBuffStart creates buffHealFood at the next native buff tick.
            var process=buffs.GetBuff("buffProcessConsumables");
            return Live(process) && !process.Started;
        }
        static void Stabilize(Witness state,ItemStack after)
        {
            var p=state.Player;
            if(!Local(p) || !ButcherMealRules.ConsumedOne(state.Count,state.Type,after?.count??0,after?.itemValue?.type??0))return;
            var buffs=p.Buffs; var food=p.Stats?.Food;
            if(buffs==null || food==null || !UsesNativeDigestion(buffs))return;
            // The matched stock call consumed exactly one eligible item on the main thread.
            // Use its net digestion-queue increase, not a copy of vanilla item values.
            float extra=ButcherMealRules.Bonus(state.Before,buffs.GetCustomVar(PendingFood),food.Value,food.ModifiedMax);
            if(extra>0)
                buffs.SetCustomVar(PendingFood,extra,_netSync:false,_operation:CVarOperation.add);
        }
    }
}
