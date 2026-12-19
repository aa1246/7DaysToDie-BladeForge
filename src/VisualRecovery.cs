using System;

namespace MaryBladeForge {
 // Main-thread visual probes only. A long outage neither wraps the counter
 // nor permanently disables a style. Only two warnings per outage.
 internal struct VisualRetry {
  int attempts;
  double retry;
  internal bool Pending=>attempts!=0;
  internal bool Ready(double now)=>now>=retry;
  internal bool Fail(double now) {
   bool warn=attempts==0||attempts==3;
   attempts=Math.Min(attempts+1,4);
   retry=now+(attempts==1?2:attempts==2?5:attempts==3?15:60);
   return warn;
  }
 }

 // One lifetime per shared design. No reference to items, worlds or players.
 internal struct VisualLifetime {
  internal const double Grace=60;
  double deadline;
  internal void Used(double now)=>deadline=now+Grace;
  internal bool Expired(double now,bool active)=>!active&&deadline!=0&&now>=deadline;
 }
}
