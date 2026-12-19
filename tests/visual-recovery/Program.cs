using MaryBladeForge;
using System.Numerics;
using System.Runtime.CompilerServices;

static void Check(bool condition,string why) {
 if(!condition)throw new InvalidOperationException(why);
}
var bad=new VisualRetry();var other=new VisualRetry();
double now=0;int warnings=0;
for(int i=0;i<100_000;i++) {
 Check(bad.Ready(now),"retry expired");
 if(bad.Fail(now))warnings++;
 now+=i==0?2:i==1?5:i==2?15:60;
 Check(!bad.Ready(now-.001)&&other.Ready(now-.001),"isolation and throttling");
}
Check(warnings==2&&bad.Pending,"bounded warnings");
bad=default;Check(!bad.Pending&&bad.Ready(0),"recovered");
var leases=new VisualLifetime[9];
for(int i=0;i<1_000_000;i++){
 int id=i%9;leases[id].Used(i);
 Check(!leases[id].Expired(i+59,false)&&!leases[id].Expired(i+900,true),"still in use");
 Check(leases[id].Expired(i+60,false),"idle eviction");
 leases[id]=default;
 Check(!leases[id].Expired(i+100,false),"released once");
}
var chain=new TasselDynamics();chain.Reset(Vector3.Zero,.15f);
void Simulate(int frames) {
 for(int i=0;i<frames;i++)chain.Advance(new Vector3((i%36)*.002f,0,0),.15f,1f/60,.985f);
}
Simulate(3000);
long allocated=GC.GetAllocatedBytesForCurrentThread();
Simulate(1_000_000);
allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;
Check(allocated==0,"tassel simulation allocated managed objects");

[MethodImpl(MethodImplOptions.NoInlining)]
static int Load(string[] files) {
 int triangles=0;
 foreach(var file in files){
  using var stream=File.OpenRead(file);
  var art=SeaxAsset.Read(stream);
  triangles+=art.Vertices.Length/24;
 }
 return triangles;
}
var files=Directory.GetFiles(args[0],"*.mse");
Check(files.Length==9&&Load(files)==52_812,"unexpected art");
long baseline=GC.GetTotalMemory(true);
for(int pass=0;pass<64;pass++)Check(Load(files)==52_812,"failed reload");
long retained=GC.GetTotalMemory(true)-baseline;
Check(retained<2*1024*1024,"mesh reader retained more than 2 MiB after GC");
Console.WriteLine($"100000 retry cycles; 1000000 lease cycles; 1000000 rope updates allocated {allocated} bytes; 576 mesh reads retained delta {retained} bytes after GC. Offline managed checks only, no Unity renderer or GPU.");
