using System;
using System.Collections.Generic;

namespace BladeForgeButcherResearch
{
    internal enum DirectKind { None, Melee, Ranged }
    internal readonly record struct Life(long World, int Id, long Spawn);
    internal readonly record struct Contact(
        Life Animal, Life Player, long Action, long AtMs, DirectKind Kind,
        bool Authoritative, bool Wild, bool Main, bool Direct, bool Learned, int DamageBeforeBonus);
    internal readonly record struct Claim(long World,long Id,int BonusBasisPoints);

    // Host-neutral state machine. Do not install/patch this into the game without
    // verified engine provenance for positive real damage, identities and attribution.
    internal sealed class Opening
    {
        internal const int BonusBp=2500;
        internal const long CooldownMs=8000;
        private readonly object gate=new();
        private readonly int animalCap, playerCap;
        private readonly Dictionary<int,Animal> animals=new();
        private readonly Dictionary<int,Player> players=new();
        private readonly Dictionary<Guid,Player> accounts=new();
        private readonly Dictionary<long,Pending> pending=new();
        private long world, nextClaim, previousAnimal, previousPlayer, clock=-1;
        sealed class Animal { internal long Serial; internal bool Opened; internal long Reservation; }
        sealed class Player { internal long Serial,LastAction,NextBonusAt,HeldBonus; internal int ActiveId; }
        sealed record Pending(Contact Contact,Animal Target,Player Actor,int BasisPoints);
        internal Opening(int animals,int players)
        {
            if (animals<1||players<1) throw new ArgumentOutOfRangeException();
            animalCap=animals;playerCap=players;
        }
        internal bool EnterWorld(long epoch,bool trusted)
        {
            lock(gate)
            {
                if(!trusted||epoch<1||epoch<=world)return false;
                world=epoch;nextClaim=previousAnimal=previousPlayer=0;clock=-1;
                animals.Clear();players.Clear();accounts.Clear();pending.Clear();return true;
            }
        }
        bool Valid(Life l) => world>0&&l.World==world&&l.Id>0&&l.Spawn>0;
        internal bool SpawnAnimal(Life l,bool trusted)
        {
            lock(gate)
            {
                if(!trusted||!Valid(l)||l.Spawn<=previousAnimal)return false;
                previousAnimal=l.Spawn;
                if(animals.Count>=animalCap||animals.ContainsKey(l.Id))return false;
                animals.Add(l.Id,new Animal{Serial=l.Spawn});return true;
            }
        }
        internal bool JoinPlayer(Life l,Guid account,bool trusted)
        {
            lock(gate)
            {
                if(!trusted||!Valid(l)||account==Guid.Empty||l.Spawn<=previousPlayer)return false;
                previousPlayer=l.Spawn;
                if(players.ContainsKey(l.Id))return false;
                if(!accounts.TryGetValue(account,out var p)) {
                    if(accounts.Count>=playerCap)return false;
                    accounts.Add(account,p=new Player());
                }
                if(p.ActiveId!=0)return false;
                p.ActiveId=l.Id;p.Serial=l.Spawn;p.LastAction=0;
                players.Add(l.Id,p);return true;
            }
        }
        internal bool RetireAnimal(Life l,bool trusted)
        {
            lock(gate)
            {
                if(!trusted||!Valid(l)||!animals.TryGetValue(l.Id,out var a)||a.Serial!=l.Spawn)return false;
                if(a.Reservation!=0&&pending.TryGetValue(a.Reservation,out var p)) Cancel(p,a.Reservation);
                return animals.Remove(l.Id);
            }
        }
        internal bool LeavePlayer(Life l,bool trusted)
        {
            lock(gate)
            {
                if(!trusted||!Valid(l)||!players.TryGetValue(l.Id,out var p)||p.Serial!=l.Spawn)return false;
                // Keep cooldown by trusted stable account, even if its entity ID changes.
                // Do not discard account state on disconnect or accept an unverified identity.
                p.Serial=0;p.ActiveId=0;players.Remove(l.Id);
                var cancelled=new List<long>();
                foreach(var x in pending)if(x.Value.Actor==p)cancelled.Add(x.Key);
                foreach(long id in cancelled)Cancel(pending[id],id);
                return true;
            }
        }
        internal Claim Begin(Contact hit)
        {
            lock(gate){
                if(!hit.Authoritative||!hit.Wild||!hit.Main||!hit.Direct||
                   hit.Kind is not (DirectKind.Melee or DirectKind.Ranged)||
                   !Valid(hit.Animal)||!Valid(hit.Player)||hit.AtMs<0||hit.AtMs<clock||
                   hit.AtMs>long.MaxValue-CooldownMs||hit.Action<1||hit.DamageBeforeBonus<=0||
                   !animals.TryGetValue(hit.Animal.Id,out var a)||a.Serial!=hit.Animal.Spawn||
                   !players.TryGetValue(hit.Player.Id,out var p)||p.Serial!=hit.Player.Spawn||
                   p.LastAction>=hit.Action||nextClaim==long.MaxValue)return default;
                clock=hit.AtMs;p.LastAction=hit.Action;
                if(a.Opened)return default;
                if(a.Reservation!=0){
                    // Another independently attributed hit arrived before the native outcome.
                    // Never infer a later first hit from an unobservable overlap. The
                    // engine adapter must additionally prove target-serial application.
                    a.Opened=true;return default;
                }
                long id=++nextClaim;
                int bp=hit.Learned&&hit.AtMs>=p.NextBonusAt&&p.HeldBonus==0?BonusBp:0;
                if(bp!=0)p.HeldBonus=id;
                a.Reservation=id;pending.Add(id,new Pending(hit,a,p,bp));
                return new Claim(world,id,bp);
            }
        }
        private void Cancel(Pending p,long claim)
        {
            pending.Remove(claim);
            p.Target.Reservation=0;
            if(p.Actor.HeldBonus==claim)p.Actor.HeldBonus=0;
        }
        internal bool Finish(Claim c,bool proofDirect,bool trusted,int actualHealthLost)
        {
            lock(gate){
                if(!trusted||c.World!=world||c.Id==0||!pending.TryGetValue(c.Id,out var p)||
                   c.BonusBasisPoints!=p.BasisPoints) return false;
                Cancel(p,c.Id);
                if(!proofDirect||actualHealthLost<=0)return false;
                p.Target.Opened=true;
                if(p.BasisPoints!=0)p.Actor.NextBonusAt=p.Contact.AtMs+CooldownMs;
                return true;
            }
        }
    }
}
