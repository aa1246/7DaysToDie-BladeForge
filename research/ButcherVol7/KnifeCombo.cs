using System;
using System.Collections.Generic;

internal enum KnifeStroke { Light, Heavy }
internal readonly record struct KnifeHit(
    Guid World, string Player, Guid Zombie, long Swing, long NowMs, KnifeStroke Stroke,
    bool Confirmed, bool Read, bool Knife, bool HostileNpcZombie, bool Primary, bool Direct,
    int AppliedConditionalBp);

internal sealed class KnifeCombo
{
    // Integer basis points let this share a deterministic cap with knife-specific conditional perks.
    const int ComboBp=2000, SharedCapBp=2500;
    const long PairMs=2500, FollowUpMs=2000, CooldownMs=6000;
    private readonly Guid world;
    private long clock=-1;
    private readonly object gate=new();
    private readonly Dictionary<string,PlayerState> players=new(StringComparer.Ordinal);
    private sealed class PlayerState
    {
        internal long LastSwing;
        internal Dictionary<Guid,TargetState> Targets=new();
    }
    private sealed class TargetState
    {
        internal long PreviousLight=-1, LastLight=-1, NextBonusAt;
    }
    public KnifeCombo(Guid authorityWorld)=>world=authorityWorld!=Guid.Empty ?
        authorityWorld : throw new ArgumentException("Need host world identity");
    // Called only on a validated stock primary damage path. Never accept these fields from a client.
    // Returns an additive percentage of base direct damage, not a second damage event.
    public int OnPrimaryHit(KnifeHit h)
    {
        if(h.World!=world || string.IsNullOrWhiteSpace(h.Player) || h.Zombie==Guid.Empty ||
           h.Swing<1 || h.NowMs<0 || h.NowMs>long.MaxValue-CooldownMs ||
           (h.Stroke!=KnifeStroke.Light && h.Stroke!=KnifeStroke.Heavy) ||
           !h.Confirmed || !h.Read || !h.Knife || !h.HostileNpcZombie || !h.Primary || !h.Direct ||
           h.AppliedConditionalBp<0) return 0;
        lock(gate)
        {
            if(h.NowMs<clock)return 0;
            clock=h.NowMs;
            if(!players.TryGetValue(h.Player,out var p))players[h.Player]=p=new PlayerState();
            if(h.Swing<=p.LastSwing)return 0;
            p.LastSwing=h.Swing;
            // Keep history only until the target can no longer qualify for any existing timer.
            var expired=new List<Guid>();
            foreach(var z in p.Targets)
                if(z.Value.NextBonusAt<=clock && (z.Value.LastLight<0 || clock-z.Value.LastLight>PairMs))
                    expired.Add(z.Key);
            foreach(var id in expired)p.Targets.Remove(id);
            if(!p.Targets.TryGetValue(h.Zombie,out var s))p.Targets[h.Zombie]=s=new TargetState();
            if(h.Stroke==KnifeStroke.Light)
            {
                s.PreviousLight=s.LastLight;
                s.LastLight=clock;
                return 0;
            }
            var matched=s.PreviousLight>=0 && s.LastLight-s.PreviousLight<=PairMs && clock-s.LastLight<=FollowUpMs;
            s.PreviousLight=s.LastLight=-1;
            if(!matched || clock<s.NextBonusAt || h.AppliedConditionalBp>=SharedCapBp)return 0;
            var bonus=Math.Min(ComboBp,SharedCapBp-h.AppliedConditionalBp);
            s.NextBonusAt=clock+CooldownMs;
            return bonus;
        }
    }
}
