using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using HarmonyLib;

namespace BladeForgeButcherResearch
{
    // The authenticated host must credit this exact native damage transaction.
    // Transport is the stock server-issued buff; its definition is inert and never
    // grants stamina on save/load. No client request or historical kill list.
    internal static class ButcherBreathMultiplayer
    {
        const string HookId="aa1246.mary.bladeforge.butcher.breath.multiplayer";
        internal const string Credit="buffMaryBladeButcherBreathAwardV2";
        const string Book="perkMaryBladeButcher05";
        static readonly MethodInfo Native=AccessTools.DeclaredMethod(typeof(Entity),nameof(Entity.ProcessDamageResponse),new[]{typeof(DamageResponse)});
        static readonly MethodInfo Wrapped=AccessTools.DeclaredMethod(typeof(ButcherBreathMultiplayer),nameof(ObserveNative));
        static int thread;
        static bool rewritten,enabled;
        internal static Func<Entity,DamageResponse,NetPackageDamageEntity,World,object> CaptureCorpse;
        internal static Action<object> CreditCorpse,CreditBleed;
        internal static Func<Entity,DamageResponse,NetPackageDamageEntity,World,object> CaptureBleed;

        internal sealed class Witness
        {
            internal World World;
            internal EntityZombie Target;
            internal EntityPlayer Player;
            internal DamageSource Source;
            internal ClientInfo Sender;
            internal int Before,Credits;
        }
        [ThreadStatic] static Witness active;

        internal static bool TryInstall()
        {
            var intake=AccessTools.DeclaredMethod(typeof(NetPackageDamageEntity),nameof(NetPackageDamageEntity.ProcessPackage),new[]{typeof(World),typeof(GameManager)});
            var award=AccessTools.DeclaredMethod(typeof(GameManager),nameof(GameManager.AwardKill),new[]{typeof(EntityAlive),typeof(EntityAlive)});
            var buff=AccessTools.DeclaredMethod(typeof(NetPackageAddRemoveBuff),nameof(NetPackageAddRemoveBuff.ProcessPackage),new[]{typeof(World),typeof(GameManager)});
            if(Native==null||Wrapped==null||
               !Matches(intake,"330dd41fc737da06aaf04220a77ff5613e1dcba06fb5baf6c5385c632f662dbb")||
               !Matches(award,"b86effdf86bfb7bc60709966c319f4539b538e784de8879ab73b3dcdb6b25cce")||
               !Matches(buff,"df683594be904bde069cd849c38c0307fbe5a1634cb4e5eae39c99bfdf336242"))return false;
            var h=new Harmony(HookId);
            HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(ButcherBreathMultiplayer),name);
            try
            {
                thread=Environment.CurrentManagedThreadId;
                h.Patch(buff,prefix:Hook(nameof(BeforeBuff)),postfix:Hook(nameof(AfterBuff)));
                h.Patch(award,postfix:Hook(nameof(StockCredit)));
                h.Patch(intake,transpiler:Hook(nameof(Rewrite)));
                if(rewritten)return enabled=true;
            }
            catch {}
            h.UnpatchSelf();
            return false;
        }
        static bool Matches(MethodInfo method,string expected)
        {
            var il=method?.GetMethodBody()?.GetILAsByteArray();
            if(il==null)return false;
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(il)).Replace("-","").ToLowerInvariant()==expected;
        }
        internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> input)
        {
            var code=input.ToList();
            var sites=code.Select((c,i)=>(c,i)).Where(x=>x.c.opcode==OpCodes.Callvirt&&Equals(x.c.operand,Native)).ToArray();
            rewritten=false;
            if(sites.Length!=1||sites[0].c.blocks.Count!=0)return code;
            var call=sites[0];
            call.c.opcode=OpCodes.Ldarg_0; call.c.operand=null;
            code.Insert(call.i+1,new CodeInstruction(OpCodes.Ldarg_1));
            code.Insert(call.i+2,new CodeInstruction(OpCodes.Call,Wrapped));
            rewritten=true;
            return code;
        }
        static bool InCurrentWorld(World w)=>
            enabled&&Environment.CurrentManagedThreadId==thread&&w!=null&&!w.IsEditor()&&ReferenceEquals(w,GameManager.Instance?.World);

        internal static bool NativeMelee(ItemValue item)
        {
            var actions=item?.ItemClass?.Actions;
            if(actions==null || actions.Length==0 || !Melee(actions[0]))return false;
            // Ambiguous dual-use weapons are excluded. No guessed modes.
            return actions.Length<2 || actions[1]==null || Melee(actions[1]);
        }
        static bool Melee(ItemAction action)=>action is ItemActionMelee || action is ItemActionDynamicMelee;

        // Use the host-visible original player progression, with no new
        // client request, before issuing a private immediate notification.
        static bool HasReadBook(EntityPlayer player)=>
            player?.Progression?.GetProgressionValue(Book)?.Level==1;

        static Witness Begin(Entity victim,DamageResponse result,NetPackageDamageEntity packet,World w)
        {
            var connection=ConnectionManager.Instance;
            if(!InCurrentWorld(w)||w.IsRemote()||connection?.IsServer!=true||packet?.Sender is not ClientInfo sender||
                !sender.loginDone||!sender.bAttachedToEntity||sender.entityId<=0||!ReferenceEquals(sender,connection.Clients.ForEntityId(sender.entityId))||
                victim is not EntityZombie z||z.isEntityRemote||z.IsDead()||z.Health<=0||z.EntityClass?.bIsEnemyEntity!=true||
                !ReferenceEquals(w.GetEntity(z.entityId),z)||packet.entityId!=z.entityId||
                result.Strength<z.Health||result.Source is not DamageSourceEntity src||src.BuffClass!=null||src.bTrapKillXP||
                src.CreatorEntityId>=0||src.GetSource()!=EnumDamageSource.External||
                (src.GetDamageType()!=EnumDamageTypes.Bashing&&src.GetDamageType()!=EnumDamageTypes.Piercing)||
                packet.attackerEntityId!=sender.entityId||src.getEntityId()!=sender.entityId||
                w.GetEntity(sender.entityId) is not EntityPlayer p||!p.isEntityRemote||p.IsDead()||!HasReadBook(p))return null;
            var incoming=src.AttackingItem;
            var held=p.inventory?.holdingItemItemValue;
            if(incoming==null||held==null||incoming.type<=0||incoming.type!=held.type||!NativeMelee(held)||
                !((p.GetPosition()-z.GetPosition()).sqrMagnitude<=25f))return null;
            return new Witness{World=w,Target=z,Player=p,Source=src,Sender=sender,Before=z.Health};
        }
        static EntityPlayer OpeningAttacker(Entity victim,DamageResponse result,NetPackageDamageEntity packet,World w)
        {
            var connection=ConnectionManager.Instance;
            if(!InCurrentWorld(w)||w.IsRemote()||connection?.IsServer!=true||packet?.Sender is not ClientInfo sender||
               !sender.loginDone||!sender.bAttachedToEntity||sender.entityId<=0||!ReferenceEquals(sender,connection.Clients.ForEntityId(sender.entityId))||
               victim is not EntityAlive living||living.isEntityRemote||living.IsDead()||living.Health<=0||
               !ReferenceEquals(w.GetEntity(living.entityId),living)||packet.entityId!=living.entityId||
               result.Strength<=0||result.Source is not DamageSourceEntity src||src.BuffClass!=null||src.bTrapKillXP||
               src.CreatorEntityId>=0||src.GetSource()!=EnumDamageSource.External||
               packet.attackerEntityId!=sender.entityId||src.getEntityId()!=sender.entityId||
               w.GetEntity(sender.entityId) is not EntityPlayer p||p==living||!p.isEntityRemote||p.IsDead()||
               !ButcherOpening.Learned(p)||!((p.GetPosition()-living.GetPosition()).sqrMagnitude<=25f))return null;
            var incoming=src.AttackingItem;
            var held=p.inventory?.holdingItemItemValue;
            return ButcherWeaponTags.SameStrike(incoming,held)&&NativeMelee(held)?p:null;
        }

        internal static void ObserveNative(Entity victim,DamageResponse response,NetPackageDamageEntity packet,World w)
        {
            if(active!=null)
            {
                // A nested damage transaction on the same target makes attribution ambiguous.
                if(ReferenceEquals(active.Target,victim))active.Credits=-100;
                victim.ProcessDamageResponse(response);
                return;
            }
            object corpse=null,bleed=null;
            try {bleed=CaptureBleed?.Invoke(victim,response,packet,w);}catch(Exception){}
            try {corpse=CaptureCorpse?.Invoke(victim,response,packet,w);}catch(Exception){}
            EntityPlayer opening=null; int beforeOpening=0;
            try {opening=OpeningAttacker(victim,response,packet,w);if(opening!=null)beforeOpening=((EntityAlive)victim).Health;}catch{}
            Witness frame=null;
            try { frame=Begin(victim,response,packet,w); }
            catch {}
            try
            {
                active=frame;
                victim.ProcessDamageResponse(response);
            }
            finally { active=null; }
            if(opening!=null)ButcherOpening.ConfirmRemoteHit(packet.Sender,opening,(EntityAlive)victim,beforeOpening);
            if(bleed!=null)try {CreditBleed?.Invoke(bleed);}catch(Exception){}
            if(corpse!=null)try {CreditCorpse?.Invoke(corpse);}catch(Exception){}
            try
            {
                if(frame==null||frame.Credits!=1||!InCurrentWorld(w)||frame.Before<=0||
                    !frame.Target.IsDead()||frame.Target.Health>0||frame.Player.IsDead()||
                    !ReferenceEquals(w.GetEntity(frame.Player.entityId),frame.Player)||!HasReadBook(frame.Player)||frame.Player.Buffs==null||
                    BuffManager.Buffs==null||BuffManager.GetBuff(Credit)==null)return;
                var recipient=ConnectionManager.Instance?.Clients.ForEntityId(frame.Player.entityId);
                if(!ReferenceEquals(recipient,frame.Sender)||!recipient.loginDone||!recipient.bAttachedToEntity)return;
                if(frame.Player.Buffs.AddBuff(Credit,_netSync:false)!=EntityBuffs.BuffStatus.Added)return;
                recipient.SendPackage(NetPackageManager.GetPackage<NetPackageAddRemoveBuff>()
                    .Setup(frame.Player.entityId,Credit,-1f,true,-1,Vector3i.zero));
            }
            catch { /* Vanilla still awards its original kill. */ }
        }
        internal static void StockCredit(EntityAlive __0,EntityAlive __1)
        {
            var f=active;
            if(f!=null&&ReferenceEquals(f.Player,__0)&&ReferenceEquals(f.Target,__1)&&
                ReferenceEquals(f.Target.lastDamageResponse.Source,f.Source)&&f.Target.IsDead())
                f.Credits++;
        }
        internal static bool BeforeBuff(NetPackageAddRemoveBuff __instance,World __0,out EntityPlayerLocal __state)
        {
            __state=null;
            if(!string.Equals(__instance.buffName,Credit,StringComparison.OrdinalIgnoreCase))return true;
            // Only the host's own stock AddBuff may produce this credit.
            if(ConnectionManager.Instance?.IsServer==true)return false;
            try
            {
                if(__instance.adding&&Guest(__0,__instance.entityId) is EntityPlayerLocal p)
                    __state=p;
            }
            catch {}
            return true;
        }
        static EntityPlayerLocal Guest(World w,int id)
        {
            if(!InCurrentWorld(w)||!w.IsRemote()||!ButcherMeal.HostEnablesRemote(Credit)||
                w.GetPrimaryPlayer() is not EntityPlayerLocal p||p.entityId!=id||
                p.isEntityRemote||p.IsDead()||p.Buffs==null)return null;
            return p;
        }
        internal static void AfterBuff(World __0,EntityPlayerLocal __state,bool __runOriginal=true)
        {
            try
            {
                if(!__runOriginal||__state==null||!ReferenceEquals(Guest(__0,__state.entityId),__state)||
                    !__state.Buffs.HasBuff(Credit)||
                    !HasReadBook(__state))return;
                if(ButcherBreathRules.TryGain(__state.Stamina,__state.GetMaxStamina(),out var newStamina))
                    __state.Stamina=newStamina;
            }
            catch {}
        }
    }
}
