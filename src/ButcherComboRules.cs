using System;

namespace BladeForgeButcherResearch
{
    // One short combo lane per local player. No per-target collection or scan.
    internal sealed class ButcherComboRules
    {
        internal static bool OwnsTarget(bool localHost,bool optedInGuest,bool remoteZombie)
            =>localHost!=optedInGuest&&optedInGuest==remoteZombie;

        internal const long PairMs=2500, FollowMs=2000, CooldownMs=6000;
        private WeakReference<object> target;
        internal readonly record struct Weapon(int Type,int Slot,ushort Seed,ushort Quality)
        {
            internal bool Valid=>Type>0&&Slot>=0;
        }
        private Weapon weapon;
        private long first=-1,second=-1,lastSwing;
        private long cooldown;
        internal long SlotRevision{get;private set;}
        internal bool InvalidateForSlotChange(int before,int requested,int actual)
        {
            if(before==actual||requested!=actual)return false;
            SlotRevision++;
            Broken();
            return true;
        }

        internal void Broken(){target=null;weapon=default;first=second=-1;}
        internal bool Begin(object candidate,Weapon held,long swing,long now,bool heavy,int power,int baseline,out int extra)
        {
            extra=0;
            if(candidate==null||!held.Valid||swing<=lastSwing||now<0||power<=0||baseline<=0)return false;
            lastSwing=swing;
            if(target==null||!target.TryGetTarget(out var original)||!ReferenceEquals(candidate,original)||weapon!=held){
                Broken();target=new WeakReference<object>(candidate);weapon=held;
            }
            if(heavy&&first>=0&&second>=first&&second-first<=PairMs&&now>=second&&now-second<=FollowMs&&now>=cooldown){
                int basis=Math.Min(power,baseline);
                long already=Math.Max(0,(long)power-basis);
                long room=(long)basis*25/100-already;
                extra=(int)Math.Max(0,Math.Min(Math.Min(room,(long)power*20/100),int.MaxValue-(long)power));
            }
            return true;
        }
        internal void Finish(bool heavy,long now,int extra,bool sameNativeConfirmed)
        {
            if(!sameNativeConfirmed) {Broken();return;}
            if(heavy){
                Broken();
                if(extra>0)cooldown=now+CooldownMs;
            }
            else {
                if(second<0||now<second||now-second>PairMs)first=-1;
                else first=second;
                second=now;
            }
        }
    }
}
