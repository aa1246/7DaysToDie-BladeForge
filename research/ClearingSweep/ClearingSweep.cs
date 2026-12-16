using System;
using System.Collections.Generic;
internal readonly record struct SwingKey(Guid World,string Actor,long Serial);
internal readonly record struct NativeGraze(SwingKey Swing,Guid Victim,bool NativeAccepted,bool HostLocal,bool Primary,
    bool HostileZombie,bool ReachAndLineVerified,bool UnmodifiedHitContext,int NativeDamage,int PrimaryBaseDamage);
internal enum Reject { None, Ineligible, MissingPrimary, Duplicate, NoDamage }
internal readonly record struct GrazeDecision(Reject Rejected,int DirectDamage,bool Headshot,bool Bleed);
internal sealed class ClearingSweep
{
    private readonly Guid world;
    private readonly object gate=new();
    private readonly Dictionary<string,(long serial,Guid primary,bool consumed)> uses=new(StringComparer.Ordinal);
    internal ClearingSweep(Guid save)=>world=save!=Guid.Empty?save:throw new ArgumentException(nameof(save));
    private bool IsWorld(SwingKey k)=>k.World==world&&!string.IsNullOrWhiteSpace(k.Actor)&&k.Serial>0;
    internal bool MarkPrimary(SwingKey s,Guid target,bool verifiedHeavyClearing,bool authoritative,bool stockAccepted)
    {
        if(!IsWorld(s)||target==Guid.Empty||!verifiedHeavyClearing||!authoritative||!stockAccepted)return false;
        lock(gate){
            if(uses.TryGetValue(s.Actor,out var prev)&&prev.serial>=s.Serial)return false;
            uses[s.Actor]=(s.Serial,target,false);
            return true;
        }
    }
    internal GrazeDecision Next(NativeGraze g)
    {
        // Passive filter for the original hit, not a damage dispatcher; no synthetic damage, packets or range query.
        if(!IsWorld(g.Swing)||g.Victim==Guid.Empty||!g.NativeAccepted||!g.HostLocal||g.Primary||!g.HostileZombie||
           !g.ReachAndLineVerified||!g.UnmodifiedHitContext)
            return new(Reject.Ineligible,0,false,false);
        lock(gate){
            if(!uses.TryGetValue(g.Swing.Actor,out var prev)||prev.serial!=g.Swing.Serial)
                return new(Reject.MissingPrimary,0,false,false);
            if(prev.consumed||prev.primary==g.Victim)return new(Reject.Duplicate,0,false,false);
            int safe=Math.Min(g.NativeDamage,g.PrimaryBaseDamage/4);
            if(safe<=0)return new(Reject.NoDamage,0,false,false);
            uses[g.Swing.Actor]=(prev.serial,prev.primary,true);
            return new(Reject.None,safe,false,false);
        }
    }
}
