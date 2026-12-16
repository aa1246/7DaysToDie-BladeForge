using System;
using System.Collections.Generic;
namespace BladeForgeButcherResearch
{
    // Offline reference only. Requires authoritative explicit start/end/application,
    // not a timer, a client-declared attacker, or a debuff label.
    internal sealed class BleedAttributionFence
    {
        readonly Guid world;
        readonly int capacity;
        readonly object gate=new();
        readonly Dictionary<Guid,Episode> targets=new();
        long seen;
        sealed class Episode { internal long ID;internal Guid Source;internal bool Open;internal bool Unknown; }
        internal BleedAttributionFence(Guid world,int capacity)
        {
            if(world==Guid.Empty||capacity<1)throw new ArgumentException();
            this.world=world;this.capacity=capacity;
        }
        bool Accept(Guid target,Guid current,long serial,bool trusted)
        {
            if(!trusted||current!=world||target==Guid.Empty||serial<1||serial<=seen)return false;
            seen=serial;return true;
        }
        internal bool Start(Guid target,Guid current,long serial,Guid source,bool trusted,bool noPreexistingBuff)
        {
            lock(gate) {
                if(!Accept(target,current,serial,trusted))return false;
                if(targets.TryGetValue(target,out var episode)&&episode.Open)return false;
                if(episode==null&&targets.Count>=capacity)return false;
                targets[target]=new Episode{ID=serial,Source=source,Open=true,Unknown=source==Guid.Empty||!noPreexistingBuff};
                return true;
            }
        }
        internal bool Refresh(Guid target,Guid current,long serial,long episode,Guid source,bool trusted)
        {
            lock(gate){
                if(!Accept(target,current,serial,trusted)||!targets.TryGetValue(target,out var old)||!old.Open||old.ID!=episode)return false;
                if(source!=old.Source||source==Guid.Empty)old.Unknown=true;
                return true;
            }
        }
        internal bool ConfirmEnd(Guid target,Guid current,long serial,long episode,bool trusted,bool nativeBuffAbsent)
        {
            lock(gate){
                if(!Accept(target,current,serial,trusted)||!nativeBuffAbsent||!targets.TryGetValue(target,out var old)||
                   !old.Open||old.ID!=episode)return false;
                old.Open=false;return true;
            }
        }
        internal bool TryRead(Guid target,Guid current,long episode,Guid observedSource,bool trusted,out CutKey key)
        {
            key=default;
            lock(gate){
                if(!trusted||current!=world||observedSource==Guid.Empty||!targets.TryGetValue(target,out var old)||
                   !old.Open||old.Unknown||old.Source!=observedSource||old.ID!=episode)return false;
                key=new CutKey(world,old.Source,target,old.ID);
                return true;
            }
        }
    }
}
