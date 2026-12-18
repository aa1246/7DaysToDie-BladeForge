using System;
using System.Numerics;

namespace MaryBladeForge {
 // Draw-only fixed step rope; graph belongs to the visible prop, never the item or save.
 internal sealed class TasselDynamics {
  internal const int Count=5;
  internal const float Tick=1f/120;
  readonly Vector3[] p=new Vector3[Count],older=new Vector3[Count];
  float debt,segment;
  Vector3 anchor,goal;
  internal Vector3 this[int i]=>p[i];
  internal void Reset(Vector3 origin,float length) {
   debt=0;anchor=goal=origin;segment=length/(Count-1);
   for(int i=0;i<Count;i++)p[i]=older[i]=origin-Vector3.UnitY*(i*segment);
  }
  internal void Advance(Vector3 root,float length,float dt,float damping) {
   if(!(length>0)||float.IsNaN(dt)||!(dt>0))return;
   if(dt>.12f||segment<=0||Math.Abs(segment-length/(Count-1))>segment*.07f||
     Vector3.DistanceSquared(root,goal)>length*length*36) { Reset(root,length);return; }
   goal=root;
   debt+=dt;
   int steps=Math.Min(15,(int)(debt/Tick));
   if(steps==0)return;
   debt-=steps*Tick;
   Vector3 oldAnchor=anchor;
   for(int s=1;s<=steps;s++) {
    var next=Vector3.Lerp(oldAnchor,root,s/(float)steps);
    p[0]=next;
    for(int i=1;i<Count;i++) {
     var now=p[i];
     var momentum=(now-older[i])*damping;
     var speed2=momentum.LengthSquared();
     if(speed2>segment*segment*.50f)momentum*=segment*.7071f/(float)Math.Sqrt(speed2);
     p[i]=now+momentum-new Vector3(0,9.81f*Tick*Tick,0);
     older[i]=now;
    }
    // Relax the link lengths, then pin every segment outward for bounded stretch.
    for(int c=0;c<5;c++)for(int i=1;i<Count;i++) {
     var d=p[i]-p[i-1];float r=d.Length();
     if(r<1e-7f){p[i]=p[i-1]-Vector3.UnitY*segment;continue;}
     float w=i==1?1f:.5f;
     var adjustment=d*(1f-segment/r);
     p[i]-=adjustment*w;
     if(i>1)p[i-1]+=adjustment*(1f-w);
    }
    for(int i=1;i<Count;i++){
     var d=p[i]-p[i-1];float r=d.Length();
     p[i]=p[i-1]+(r<1e-7f?-Vector3.UnitY*segment:d*(segment/r));
    }
    anchor=next;
   }
  }
 }
}
