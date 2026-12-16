using System;
using System.Collections.Generic;

namespace BladeForgeButcherResearch {
    internal sealed class ComboTransaction {
        const long Pair=2500, Follow=2000, Cd=6000;
        const int BonusBp=2000, CapBp=2500;
        readonly Guid world;
        readonly int maxActors, maxTargets;
        readonly object gate=new();
        readonly Dictionary<Guid,Actor> state=new();
        sealed class Actor { internal long Seen, Time=-1; internal Ticket Active; internal readonly Dictionary<Guid,Row> Rows=new(); }
        sealed class Row { internal long First=-1, Second=-1, ReadyAt; }
        internal sealed class Ticket {
            internal readonly Guid ActorId, Target; internal readonly long At;
            internal readonly int Strength, Extra;
            internal readonly bool Heavy;
            internal Ticket(Guid a,Guid z,long time,int strength,int extra,bool heavy) {
                ActorId=a; Target=z; At=time; Strength=strength; Extra=extra; Heavy=heavy;
            }
        }
        internal ComboTransaction(Guid w,int actors,int targets) {
            if(w==Guid.Empty||actors<1||targets<1)throw new ArgumentOutOfRangeException();
            world=w;maxActors=actors;maxTargets=targets;
        }
        internal Ticket Plan(Guid w,Guid actor,Guid zombie,long swing,long now,bool heavy,
            int originalPower,int unmodifiedPower,int appliedConditionalBp,
            bool authority,bool bookRead,bool actualKnife,bool hostileZombie,bool sourceAndPrimary) {
            if(w!=world||actor==Guid.Empty||zombie==Guid.Empty||actor==zombie||swing<=0||now<0||now>long.MaxValue-Cd||
               originalPower<=0||unmodifiedPower<=0||unmodifiedPower>originalPower||appliedConditionalBp<0||
               !authority||!bookRead||!actualKnife||!hostileZombie||!sourceAndPrimary)return null;
            lock(gate) {
                if(!state.TryGetValue(actor,out var a)) {
                    if(state.Count>=maxActors)return null;
                    state.Add(actor,a=new Actor());
                }
                if(swing<=a.Seen||now<a.Time)return null;
                // Reserve the swing even if another primary call reenters this actor.
                a.Seen=swing; a.Time=now;
                if(a.Active!=null)return null;
                if(!a.Rows.TryGetValue(zombie,out var row)) {
                    if(a.Rows.Count>=maxTargets) {
                        var expired=new List<Guid>();
                        foreach(var kv in a.Rows)
                            if(kv.Value.ReadyAt<=now&&(kv.Value.Second<0||now-kv.Value.Second>Pair))expired.Add(kv.Key);
                        foreach(var z in expired)a.Rows.Remove(z);
                    }
                    if(a.Rows.Count>=maxTargets)return null;
                    a.Rows.Add(zombie,row=new Row());
                }
                int extra=0;
                if(heavy&&row.First>=0&&row.Second-row.First<=Pair&&now-row.Second<=Follow&&now>=row.ReadyAt) {
                    long hardCap=(long)unmodifiedPower*CapBp/10000;
                    long headroom=hardCap-Math.Max(0,originalPower-unmodifiedPower);
                    long pct=(long)unmodifiedPower*Math.Max(0,Math.Min(BonusBp,CapBp-appliedConditionalBp))/10000;
                    extra=(int)Math.Min(int.MaxValue-originalPower,Math.Max(0,Math.Min(headroom,pct)));
                }
                return a.Active=new Ticket(actor,zombie,now,originalPower+extra,extra,heavy);
            }
        }
        internal bool Finish(Ticket t,bool sameOriginalNativeCall,int confirmedLoss) {
            if(t==null)return false;
            lock(gate) {
                if(!state.TryGetValue(t.ActorId,out var a)||!ReferenceEquals(a.Active,t))return false;
                a.Active=null;
                if(!sameOriginalNativeCall||confirmedLoss<=0)return false;
                var r=a.Rows[t.Target];
                if(t.Heavy) {
                    r.First=r.Second=-1;
                    if(t.Extra>0)r.ReadyAt=t.At+Cd;
                } else {
                    r.First=r.Second;r.Second=t.At;
                }
                return true;
            }
        }
    }
}
