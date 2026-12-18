using MaryBladeForge;
using System.Numerics;
int assertions=0;
void Check(bool condition,string note){if(!condition)throw new InvalidDataException(note);assertions++;}
void Rope(TasselDynamics chain,float len){
 for(int i=1;i<TasselDynamics.Count;i++){
  var p=chain[i];var step=Vector3.Distance(chain[i-1],p);
  Check(float.IsFinite(p.X)&&float.IsFinite(p.Y)&&float.IsFinite(p.Z),"finite rope");
  Check(Math.Abs(step-len/(TasselDynamics.Count-1))<.0002f,"segment length");
 }
}
foreach(int rate in new[]{30,48,60,120,144,240})foreach(float len in new[]{.055f,.11f,.19f,.33f}) {
 var chain=new TasselDynamics();chain.Reset(Vector3.Zero,len);
 for(int i=1;i<=rate*2;i++)chain.Advance(Vector3.Zero,len,1f/rate,.985f);
 Check(Vector3.Distance(chain[4],new(0,-len,0))<.0001f,"static gravity drop");
 float trailing=0,peak=0;
 for(int i=1;i<=rate*2;i++) {
  float t=(float)i/rate;
  var c=new Vector3(.25f*MathF.Sin(t*5),.07f*MathF.Cos(t*6)-.07f,.16f*MathF.Sin(t*8));
  chain.Advance(c,len,1f/rate,.985f);
  var end=chain[4]-chain[0];
  trailing=Math.Max(trailing,Math.Abs(end.X));peak=Math.Max(peak,Math.Abs(end.Z));
  Rope(chain,len);
 }
 Check(trailing>len*.21f&&peak>len*.21f,"swing in independent axes");
 var stop=chain[0];
 float stopLag=(chain[4]-stop).X;
 for(int i=1;i<=rate*12;i++)chain.Advance(stop,len,1f/rate,.985f);
 Check(Math.Abs(stopLag)>.002f,"momentum after stop");
 Check(Vector3.Distance(chain[4]-stop,new(0,-len,0))<.002f,"damped return");
 var dest=new Vector3(80,38,14);chain.Advance(dest,len,1f/rate,.985f);
 Check(chain[0]==dest&&Vector3.Distance(chain[4]-dest,new(0,-len,0))<.0001f,"teleport reset");
 chain.Advance(dest,len,.21f,.985f);
 Check(Vector3.Distance(chain[4]-dest,new(0,-len,0))<.0001f,"long frame safe reset");
 chain.Advance(dest,len*1.7f,1f/rate,.985f);
 Rope(chain,len*1.7f);
 var stable=chain[4];chain.Advance(Vector3.Zero,len,0,.985f);
 Check(stable==chain[4],"paused gameplay");
}
Console.WriteLine($"{assertions} fixed-step tassel assertions: gravity, motion, settling, exact segment lengths, pause and teleports across 30–240 FPS.");
if(args.Length==1){
 using var output=new StreamWriter(args[0]);
 var chain=new TasselDynamics();const float len=.19f;
 chain.Reset(Vector3.Zero,len);
 for(int k=0;k<108;k++){
  float t=k/30f;
  float q=t<.36f?0:t<.76f?(t-.36f)/.40f:1; q=q*q*(3-2*q);
  var pos=new Vector3(q*.25f,q*.08f,0);
  chain.Advance(pos,len,1f/30,.984f);
  output.WriteLine(string.Join(",",Enumerable.Range(0,TasselDynamics.Count).SelectMany(i=>new[]{chain[i].X,chain[i].Y}).Select(n=>n.ToString("R",System.Globalization.CultureInfo.InvariantCulture))));
 }
}
