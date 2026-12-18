using System;
using System.Collections.Generic;
using UnityEngine;
using N=System.Numerics.Vector3;

namespace MaryBladeForge {
 [DefaultExecutionOrder(120)]
 public sealed class BladeTassel : MonoBehaviour {
  sealed class Design {
   internal readonly string Name;
   internal readonly int Thread, Accent, Metal, Bead, Sides, Tails;
   internal readonly float Length, Fringe, Damping;
   internal Design(string name,int thread,int accent,int metal,int bead,int sides,int tails,float length,float fringe,float damping) {
    Name=name;Thread=thread;Accent=accent;Metal=metal;Bead=bead;Sides=sides;Tails=tails;
    Length=length;Fringe=fringe;Damping=damping;
   }
  }
  static readonly Design[] Designs={
   new("Amber braid",0x873330,0xD0A564,0xB28342,0xAB6C25,8,6,.138f,.073f,.985f),
   new("Crimson blossom",0x801D3F,0xE0C9A8,0xC89F55,0x973851,5,9,.176f,.080f,.984f),
   new("Olive twin cord",0x526947,0xCC9A52,0x92816D,0x789169,6,4,.116f,.058f,.979f),
   new("Burgundy silver",0x612438,0xBDABC3,0xC5C8CD,0x6F3557,8,7,.166f,.066f,.989f),
   new("Copper sun",0xA44624,0xE09E3F,0xAC6441,0xBF7139,10,8,.149f,.076f,.983f),
   new("Jade cloud",0x20645D,0xDEC791,0xD2A84F,0x75A884,8,11,.191f,.100f,.988f),
   new("Indigo pearl",0x2D426C,0xC7D7E6,0xBAB7B7,0xB5C4D5,12,7,.158f,.086f,.986f),
   new("Smoke brass",0x413748,0xBF9C54,0x9A7842,0x6F6175,6,5,.121f,.062f,.980f),
   new("Oxblood knot",0x78251F,0xCA8B55,0xAD784C,0x8E3C2A,7,10,.151f,.063f,.981f),
  };
  sealed class Art {
   internal Mesh Link, Eye, Beads, Fringe;
   internal Material[] Paint;
  }
  static readonly Art[] Shared=new Art[Designs.Length];
  static readonly bool[] Failed=new bool[Designs.Length];
  readonly TasselDynamics rope=new();
  readonly Transform[] links=new Transform[TasselDynamics.Count-1];
  Transform fringe;
  MeshRenderer carrier;
  Design style;
  bool ready;
  const string Marker="MaryBladeForgeTassel";
  static N V(Vector3 v)=>new N(v.x,v.y,v.z);
  static Vector3 U(N v)=>new Vector3(v.X,v.Y,v.Z);
  internal static void Add(GameObject prop,MeshRenderer renderer,int id,Shader shader,Bounds limits,bool mobile) {
   if(Failed[id])return;
   if(prop.transform.Find(Marker) is Transform existing&&existing) {
    var attached=existing.GetComponent<BladeTassel>();
    if(attached&&attached.enabled!=mobile){
     if(!mobile)attached.Rest();
     attached.enabled=mobile;
    }
    return;
   }
   GameObject go=null;
   try{
    var style=Designs[id];
    var assets=Shared[id]??=Build(style,shader);
    go=new GameObject(Marker){layer=prop.layer};
    go.SetActive(false);
    var root=go.transform;root.SetParent(prop.transform,false);
    root.localPosition=new Vector3(0,limits.min.y+.017f,.036f);
    var self=go.AddComponent<BladeTassel>();self.carrier=renderer;self.style=style;
    self.Piece("Eyelet and knot",assets.Eye,assets.Paint);
    for(int i=0;i<self.links.Length;i++)self.links[i]=self.Piece("Braided link "+i,assets.Link,assets.Paint);
    self.fringe=self.Piece("Beaded tie",assets.Beads,assets.Paint);
    var tails=self.Piece("Silk split ends",assets.Fringe,assets.Paint);
    tails.SetParent(self.fringe,false);
    go.SetActive(true);
    self.Rest();
    if(!mobile)self.enabled=false;
   }catch(Exception ex){
    if(go){go.SetActive(false);UnityEngine.Object.Destroy(go);}
    Failed[id]=true;
    Debug.LogWarning("[MaryBladeForge] Optional tassel "+id+" skipped: "+ex.Message);
   }
  }
  Transform Piece(string label,Mesh mesh,Material[] paint){
   var go=new GameObject(label){layer=gameObject.layer};
   go.transform.SetParent(transform,false);
   go.AddComponent<MeshFilter>().sharedMesh=mesh;
   var r=go.AddComponent<MeshRenderer>();
   r.sharedMaterials=paint;
   r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
   r.receiveShadows=false;
   return go.transform;
  }
  float Scale=>transform.TransformVector(Vector3.up).magnitude;
  Vector3 Origin=>transform.TransformPoint(new Vector3(0,-.010f,.010f));
  void Rest(){
   float scale=Scale;
   if(scale<.0001f)return;
   rope.Reset(V(Origin),style.Length*scale);
   Draw();
   ready=true;
  }
  void OnDisable(){ready=false;}
  void LateUpdate(){
   if(style==null)return;
   if(!carrier||!carrier.isVisible){ready=false;return;}
   if(!ready)Rest();
   float scale=Scale;
   if(scale<.0001f||!ready)return;
   rope.Advance(V(Origin),style.Length*scale,Time.deltaTime,style.Damping);
   Draw();
  }
  void Draw(){
   for(int i=0;i<links.Length;i++){
    Vector3 a=transform.InverseTransformPoint(U(rope[i]));
    Vector3 b=transform.InverseTransformPoint(U(rope[i+1]));
    var v=b-a;
    links[i].SetLocalPositionAndRotation(a,Quaternion.FromToRotation(Vector3.down,v));
    links[i].localScale=new Vector3(1,v.magnitude,1);
    if(i==links.Length-1)fringe.SetLocalPositionAndRotation(b,Quaternion.FromToRotation(Vector3.down,v));
   }
  }
  static Material Paint(Shader shader,string label,int rgb,float metal,float smooth) {
   var m=new Material(shader){name="Mary tassel · "+label};
   var c=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
   if(m.HasProperty("_Color"))m.SetColor("_Color",c);
   if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",c);
   if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metal);
   if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",smooth);
   if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",smooth);
   return m;
  }
  static Art Build(Design d,Shader shader) {
   var r=new Art{Paint=new[]{Paint(shader,d.Name+" cord",d.Thread,.03f,.37f),
    Paint(shader,d.Name+" contrasting weave",d.Accent,.07f,.46f),Paint(shader,d.Name+" clasp",d.Metal,.82f,.50f),
    Paint(shader,d.Name+" bead",d.Bead,.17f,.62f)}};
   var m=new SmallMesh();
   m.Ring(.014f,.003f,2);
   m.Drop(0,-.008f,.008f,.009f,.021f,d.Sides,1,0);
   r.Eye=m.Finish(d.Name+" eye");
   m=new SmallMesh();
   m.Drop(0,-.5f,0,.0060f,1.16f,8,0,1);
   r.Link=m.Finish(d.Name+" rope link");
   m=new SmallMesh();
   m.Drop(0,.004f,0,.010f,.013f,10,2,2);
   m.Drop(0,-.009f,0,.012f,.020f,d.Sides,3,2);
   m.Drop(0,-.020f,0,.013f,.011f,10,2,2);
   if(d.Tails%2==1){
    m.Drop(.015f,-.010f,.002f,.0038f,.021f,6,1,3);
    m.Drop(-.015f,-.010f,-.002f,.0038f,.015f,6,1,3);
   }
   r.Beads=m.Finish(d.Name+" pendant");
   m=new SmallMesh();
   for(int i=0;i<d.Tails;i++){
    float a=i*2.3999632f;
    float q=.0065f+(i%3)*.003f;
    float l=d.Fringe*(.67f+(i%4)*.105f);
    m.Drop(Mathf.Cos(a)*q,-.024f-l*.46f,Mathf.Sin(a)*q,.0028f+(i%2)*.0012f,l,5,i%3==0?1:0,i%3==0?1:0);
   }
   r.Fringe=m.Finish(d.Name+" silk fringe");
   return r;
  }
  sealed class SmallMesh {
   readonly List<Vector3> v=new();
   readonly List<int>[] tri={new(),new(),new(),new()};
   void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int color){
    int i=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(d);
    var t=tri[color];t.Add(i);t.Add(i+1);t.Add(i+2);t.Add(i);t.Add(i+2);t.Add(i+3);
   }
   internal void Drop(float x,float y,float z,float radius,float length,int sides,int body,int rim){
    float[] rings={.06f,.72f,1f,.83f,.17f,.035f};
    Vector3 P(int i,int j) {
     float a=j*Mathf.PI*2/sides;
     return new Vector3(x+Mathf.Cos(a)*radius*rings[i],y+(.5f-i/5f)*length,z+Mathf.Sin(a)*radius*rings[i]);
    }
    for(int i=0;i<5;i++)for(int j=0;j<sides;j++)
     Quad(P(i,j),P(i,j+1),P(i+1,j+1),P(i+1,j),i==1&&j%3==0?rim:body);
   }
   internal void Ring(float radius,float tube,int color){
    Vector3 P(int i,int j) {
     float a=i*Mathf.PI/8,b=j*Mathf.PI/3;
     float r=radius+tube*Mathf.Cos(b);
     return new Vector3(r*Mathf.Cos(a),r*Mathf.Sin(a),tube*Mathf.Sin(b));
    }
    for(int i=0;i<16;i++)for(int j=0;j<6;j++)Quad(P(i,j),P(i+1,j),P(i+1,j+1),P(i,j+1),color);
   }
   internal Mesh Finish(string name){
    var m=new Mesh{name=name};m.SetVertices(v);m.subMeshCount=tri.Length;
    for(int i=0;i<tri.Length;i++)m.SetTriangles(tri[i],i,false);
    m.RecalculateNormals();m.RecalculateBounds();m.UploadMeshData(true);return m;
   }
  }
 }
}
