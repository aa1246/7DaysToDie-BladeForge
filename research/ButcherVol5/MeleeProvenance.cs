using System;

internal sealed class MeleeProvenance
{
    // Initial candidate intentionally has no Unity/Harmony/game callback registration.
    // Only a future host-side adapter can observe these stock object references.
    private readonly int gameThread=Environment.CurrentManagedThreadId;
    private Frame active;
    internal sealed class Frame
    {
        internal object Actor,Victim,Attack,Source;
        internal bool WasAlive,Noise,Closed,SourceObserved;
    }

    public Frame Open(object actor,object victim,object stockAction,bool ownedLocal,
        bool nativeMelee,bool hostileZombie,bool replay,bool victimAlive)
    {
        if(Environment.CurrentManagedThreadId!=gameThread) return null;
        if(active!=null) {
            // Nested stock init, damage effects, bleed, trap or callbacks invalidate
            // the uniqueness of the outer observation.
            active.Noise=true;
            return null;
        }
        if(actor==null||victim==null||stockAction==null||ReferenceEquals(actor,victim)||
           !ownedLocal||!nativeMelee||!hostileZombie||replay||!victimAlive) return null;
        var frame=new Frame{Actor=actor,Victim=victim,Attack=stockAction,WasAlive=true};
        active=frame;
        return frame;
    }

    public bool ObserveDamage(Frame f,object actor,object victim,object stockAction,object source,
                              bool fromExpectedNativeCall)
    {
        if(Environment.CurrentManagedThreadId!=gameThread || f==null ||
           !ReferenceEquals(f,active)||f.Closed) return false;
        if(f.SourceObserved||source==null||!fromExpectedNativeCall||
           !ReferenceEquals(f.Actor,actor)||!ReferenceEquals(f.Victim,victim)||!ReferenceEquals(f.Attack,stockAction))
        { f.Noise=true; return false; }
        f.SourceObserved=true; f.Source=source;
        return !f.Noise;
    }

    public bool Close(Frame f,object actor,object victim,object source,
                      bool transitionToDead,bool returnedSynchronously)
    {
        if(Environment.CurrentManagedThreadId!=gameThread||f==null||
           !ReferenceEquals(f,active)||f.Closed) return false;
        f.Closed=true; active=null;
        return !f.Noise && f.WasAlive && f.SourceObserved && transitionToDead &&
            returnedSynchronously && ReferenceEquals(f.Actor,actor) &&
            ReferenceEquals(f.Victim,victim) && ReferenceEquals(f.Source,source);
    }
    public void Abort(Frame f){
        if(Environment.CurrentManagedThreadId==gameThread&&f!=null&&ReferenceEquals(f,active)){
            f.Closed=true;active=null;
        }
    }
}
