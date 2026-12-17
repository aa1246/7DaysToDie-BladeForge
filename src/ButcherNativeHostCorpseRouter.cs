using System;
using System.Runtime.CompilerServices;

namespace BladeForgeButcherResearch
{
    // Explicit module registration for V3.5.0. No IModApi here: the full
    // module must supply its verified wild-spawn witness and random source.
    // The original harvest callback is the only entry, with no Tick/update.
    internal static class NativeHostCorpseRouter
    {
        sealed class Session
        {
            internal EntityPlayerLocal Player;
            internal NativeHostHarvestLedger Ledger;
        }

        internal static (bool entity,bool block,bool receipt) TryInstall(bool entityReady,bool wildReady,
            Func<World,EntityAlive,bool> confirmedWildSpawn,Func<int> rollMaterial)
        {
            if(confirmedWildSpawn==null||rollMaterial==null)return default;
            var sessions=new ConditionalWeakTable<World,Session>();
            Action<NativeLocalHarvestObservation.Evidence> entity=entityReady?e=>{
                if(GameManager.IsDedicatedServer||ConnectionManager.Instance?.IsServer!=true||
                    e.World==null||e.Owner==null||!ReferenceEquals(GameManager.Instance?.World,e.World)||
                    !ReferenceEquals(e.World.GetPrimaryPlayer(),e.Owner))return;
                var session=sessions.GetValue(e.World,_=>new Session());
                if(!ReferenceEquals(session.Player,e.Owner))
                {
                    var world=e.World;
                    var player=e.Owner;
                    session.Ledger=new NativeHostHarvestLedger(world,player,body=> {
                        // Type is not evidence of wild provenance. Fail closed
                        // for Vol.3 if the ecology adapter cannot certify origin.
                        bool wild=false;
                        if(EntityClass.list[body.entityClass].bIsAnimalEntity)
                        {
                            try {wild=confirmedWildSpawn(world,body);}
                            catch(Exception){/* Vol.4 does not depend on wild provenance. */}
                        }
                        return new NativeHostHarvestLedger.Eligibility(wild,true);
                    },rollMaterial);
                    session.Player=player;
                }
                session.Ledger.Observe(e);
            }:null;
            return NativeLocalHarvestObservation.TryInstall(entity,block=>{
                if(block.World.IsRemote()){ButcherMapMultiplayer.Report(block);return;}
                if(block.Owner.Progression?.GetProgressionValue(ButcherHarvestInterest.Book4)?.Level!=1)return;
                int rot=rollMaterial(),fat=rollMaterial(),leather=rollMaterial();
                if(rot is <1 or >10||fat is <1 or >10||leather is <1 or >10)return;
                NativeCorpseBackpack.TrySettleHostOverflow(new CorpseOverflowEvent(),block.World,block.Owner,
                    new HarvestReward(0,rot,fat,leather));
            },wildReady);
        }
    }
}
