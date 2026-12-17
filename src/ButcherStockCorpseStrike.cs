using System;

namespace BladeForgeButcherResearch
{
    // One native melee invocation may contain one direct strike and one
    // HarvestOnAttack call. Never infer the original strike from recycled details.
    internal static class ButcherStockCorpseStrike
    {
        internal sealed class Trace
        {
            internal EntityPlayerLocal Player;
            internal EntityAlive Body;
            internal DamageSource Source;
            internal ItemActionData Action;
            internal ItemActionAttack.AttackHitInfo Details;
            internal int OldHealth,NewHealth,Calls;
            internal bool Valid,Deferred,NaturalAtHit;
        }

        internal static Trace Start(EntityPlayerLocal player,ItemActionData action,Entity victim,DamageSource source,
            ItemActionAttack.AttackHitInfo details)
        {
            if(player==null||action==null||details==null||!ReferenceEquals(action.attackDetails,details)||
               victim is not EntityAlive body||body is EntityPlayer||!body.IsDead()||(!player.world.IsRemote()&&body.isEntityRemote)||
               body.Health>0||source?.GetType()!=typeof(DamageSourceEntity)||source.BuffClass!=null||
               source.CreatorEntityId>=0||source.GetSource()!=EnumDamageSource.External||source.getEntityId()!=player.entityId||
               !ReferenceEquals(action.invData?.world,player.world)||
               !ReferenceEquals(player.world?.GetEntity(body.entityId),body))return null;
            if(player.Progression?.GetProgressionValue(ButcherHarvestInterest.Book3)?.Level!=1&&
               player.Progression?.GetProgressionValue(ButcherHarvestInterest.Book4)?.Level!=1)return null;
            return new Trace{Player=player,Action=action,Body=body,Details=details,Source=source,OldHealth=body.DeathHealth,
                NaturalAtHit=body.EntityClass?.bIsAnimalEntity==true&&ButcherWildOrigin.Verified(player.world,body)};
        }

        internal static void Observe(Trace t,EntityAlive body,DamageSource source)
        {
            if(t==null||!ReferenceEquals(t.Body,body))return;
            if(++t.Calls!=1||!ReferenceEquals(t.Source,source))t.Calls=-100;
        }

        internal static void Finish(Trace t,bool completed)
        {
            if(t==null||!completed||t.Calls!=1||!t.Body.IsDead()||t.Body.Health>0)return;
            t.NewHealth=t.Body.DeathHealth;
            t.Valid=t.NewHealth<t.OldHealth;
        }

        internal static bool Match(Trace t,EntityPlayerLocal player,ItemActionData action,EntityAlive body,int max,int before,int after)
            =>t!=null&&t.Valid&&ReferenceEquals(t.Player,player)&&ReferenceEquals(t.Action,action)&&
                ReferenceEquals(t.Details,action.attackDetails)&&ReferenceEquals(t.Body,body)&&
                body.DeathHealth==t.NewHealth&&ButcherStockCorpseRules.SameAction(t.OldHealth,t.NewHealth,max,before,after);
    }
}
