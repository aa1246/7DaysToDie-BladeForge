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
  sealed class Part {
   internal Mesh Shape;
   internal Material[] Paint;
  }
  sealed class Art {
   internal Part Link, Eye, Beads;
   internal Material[] Paint;
   internal Texture2D Tint, Finish;
   internal string BaseSlot;
   internal bool Valid(Shader shader) {
    if(!shader||!shader.isSupported||!Link.Shape||!Eye.Shape||!Beads.Shape)return false;
    foreach(var p in Paint)if(!p||p.shader!=shader)return false;
    return BaseSlot==null||Tint&&Finish&&Paint[0].GetTexture(BaseSlot)==Tint&&
     Paint[0].GetTexture("_MetallicGlossMap")==Finish;
   }
   internal void Dispose() {
    if(Link!=null&&Link.Shape)UnityEngine.Object.Destroy(Link.Shape);
    if(Eye!=null&&Eye.Shape)UnityEngine.Object.Destroy(Eye.Shape);
    if(Beads!=null&&Beads.Shape)UnityEngine.Object.Destroy(Beads.Shape);
    if(Paint!=null)foreach(var p in Paint)if(p)UnityEngine.Object.Destroy(p);
    if(Tint)UnityEngine.Object.Destroy(Tint);
    if(Finish)UnityEngine.Object.Destroy(Finish);
   }
  }
  static readonly Art[] Shared=new Art[Designs.Length];
  static readonly VisualRetry[] Retry=new VisualRetry[Designs.Length];
  internal static void Release(int id) {
   var art=Shared[id];
   Shared[id]=null;Retry[id]=default;
   art?.Dispose();
  }
  readonly TasselDynamics rope=new();
  readonly Transform[] links=new Transform[TasselDynamics.Count-1];
  Transform fringe;
  MeshRenderer carrier;
  Design style;
  Art art;
  bool ready,broken;
  const string Marker="MaryBladeForgeTassel";
  static readonly Vector3 Knot=new Vector3(0,-.032f,.002f);
  static N V(Vector3 v)=>new N(v.x,v.y,v.z);
  static Vector3 U(N v)=>new Vector3(v.X,v.Y,v.Z);

  // Sample the actual pommel once, before the mesh drops its CPU copy. Include
  // nearby vertices on both faces and choose the outward (+Z) support surface.
  internal static Vector3 Support(Vector3[] vertices,float minY) {
   float y=minY+.018f, nearest=float.PositiveInfinity;
   foreach(var p in vertices) {
    float dy=p.y-y;
    nearest=Mathf.Min(nearest,p.x*p.x+dy*dy);
   }
   float radius=Mathf.Sqrt(nearest)+.003f, front=float.NegativeInfinity;
   foreach(var p in vertices) {
    float dy=p.y-y;
    if(p.x*p.x+dy*dy<=radius*radius)front=Mathf.Max(front,p.z);
   }
   return new Vector3(0,y,front);
  }
  internal static void Add(GameObject prop,MeshRenderer renderer,int id,Shader shader,Bounds limits,bool mobile) {
   Add(prop,renderer,id,shader,new Vector3(0,limits.min.y+.018f,limits.max.z),mobile);
  }
  internal bool Current(int id,Shader shader) => !broken&&art!=null&&art==Shared[id]&&art.Valid(shader);
  internal static BladeTassel Add(GameObject prop,MeshRenderer renderer,int id,Shader shader,Vector3 support,bool mobile) {
   if((uint)id>=(uint)Designs.Length||!prop||!renderer||!shader)return null;
   var existing=prop.transform.Find(Marker);
   var attached=existing?existing.GetComponent<BladeTassel>():null;
   var seat=support+new Vector3(0,0,.010f);
   if(attached&&attached.Current(id,shader)) {
    existing.localPosition=seat;
    attached.carrier=renderer;
    if(attached.enabled!=mobile){
     if(!mobile)attached.Rest();
     attached.enabled=mobile;
    }
    return attached;
   }
   var design=Designs[id];
   var assets=Shared[id];
   if(assets==null||!assets.Valid(shader)) {
    if(!Retry[id].Ready(Time.realtimeSinceStartup))return null;
    try {
     var next=Build(design,shader);
     // One owner per style. Disabled clones rebind in OnEnable, even if they
     // never ran OnDestroy (Unity can discard a never-enabled clone directly).
     Shared[id]=next;Retry[id]=default;
     assets?.Dispose();assets=next;
    }catch(Exception ex){
     if(Retry[id].Fail(Time.realtimeSinceStartup))
      Debug.LogWarning("[MaryBladeForge] Tassel art "+id+" will retry. "+ex.Message);
     return null;
    }
   }
   GameObject go=null;
   try{
    go=new GameObject(Marker){layer=prop.layer};
    go.SetActive(false);
    var root=go.transform;root.SetParent(prop.transform,false);
    root.localPosition=seat;
    var self=go.AddComponent<BladeTassel>();self.carrier=renderer;self.style=design;
    self.Piece("Eyelet and knot",assets.Eye);
    for(int i=0;i<self.links.Length;i++)self.links[i]=self.Piece("Braided link "+i,assets.Link);
    self.fringe=self.Piece("Beaded tie and fringe",assets.Beads);
    self.Rest();
    self.enabled=mobile;
    if(existing){existing.name=Marker+" old";existing.gameObject.SetActive(false);UnityEngine.Object.Destroy(existing.gameObject);}
    self.art=assets;
    go.SetActive(true);
    return self;
   }catch{
    if(go){go.name=Marker+" incomplete";go.SetActive(false);UnityEngine.Object.Destroy(go);}
    throw; // Cool down this individual binding, never another clone of the same knife.
   }
  }
  Transform Piece(string label,Part part){
   var go=new GameObject(label){layer=gameObject.layer};
   go.transform.SetParent(transform,false);
   go.AddComponent<MeshFilter>().sharedMesh=part.Shape;
   var r=go.AddComponent<MeshRenderer>();
   r.sharedMaterials=part.Paint;
   r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
   r.receiveShadows=false;
   return go.transform;
  }
  float Scale=>transform.TransformVector(Vector3.up).magnitude;
  Vector3 Origin=>transform.TransformPoint(Knot);
  void Rest(){
   float scale=Scale;
   if(scale<.0001f)return;
   rope.Reset(V(Origin),style.Length*scale);
   Draw();
   ready=true;
  }
  void OnDisable(){ready=false;}
  void LateUpdate(){
   try {Animate();}
   catch(Exception e){
    broken=true;enabled=false;
    Debug.LogWarning("[MaryBladeForge] Rebuilding damaged tassel. "+e.Message);
   }
  }
  void Animate(){
   if(style==null)return;
   if(!carrier||!carrier.isVisible){ready=false;return;}
   if(!ready)Rest();
   float scale=Scale;
   if(scale<.0001f||!ready)return;
   rope.Advance(V(Origin),style.Length*scale,Time.deltaTime,style.Damping);
   Draw();
  }
  void Draw(){
   // Anchor the visible rope even on frames shorter than one physics step.
   Vector3 a=Knot;
   for(int i=0;i<links.Length;i++){
    Vector3 b=transform.InverseTransformPoint(U(rope[i+1]));
    var v=b-a;
    var rotation=v.sqrMagnitude>1e-12f?Quaternion.FromToRotation(Vector3.down,v):Quaternion.identity;
    links[i].SetLocalPositionAndRotation(a,rotation);
    links[i].localScale=new Vector3(1,v.magnitude,1);
    if(i==links.Length-1)fringe.SetLocalPositionAndRotation(b,rotation);
    a=b;
   }
  }
  static Material Paint(Shader shader,string label,int rgb,float metal,float smooth) {
   var m=new Material(shader){name="Mary tassel · "+label};
   try {
    var c=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
    if(m.HasProperty("_Color"))m.SetColor("_Color",c);
    if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",c);
    if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metal);
    if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",smooth);
    if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",smooth);
    return m;
   }catch{UnityEngine.Object.Destroy(m);throw;}
  }
  static Texture2D Palette(string name,bool linear,Color32[] values) {
   var tex=new Texture2D(4,1,TextureFormat.RGBA32,false,linear);
   try {
    tex.name=name;tex.filterMode=FilterMode.Point;tex.wrapMode=TextureWrapMode.Clamp;
    tex.SetPixelData<Color32>(values,0,0);
    tex.Apply(false,true);
    return tex;
   }catch{UnityEngine.Object.Destroy(tex);throw;}
  }
  static Color32 Tint(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
  static Color32 Properties(float metal,float gloss)=>new Color32((byte)(255*metal+.5f),0,0,(byte)(255*gloss+.5f));
  static void PaintParts(Design d,Shader shader,Art r) {
   bool urp=shader.name=="Universal Render Pipeline/Lit";
   if(!urp&&shader.name!="Standard") {
    // Fallback shaders lack metallic textures. Preserve the original flat colours.
    r.Paint=new Material[4];
    r.Paint[0]=Paint(shader,d.Name+" cord",d.Thread,.03f,.37f);
    r.Paint[1]=Paint(shader,d.Name+" contrasting weave",d.Accent,.07f,.46f);
    r.Paint[2]=Paint(shader,d.Name+" clasp",d.Metal,.82f,.50f);
    r.Paint[3]=Paint(shader,d.Name+" bead",d.Bead,.17f,.62f);
    return;
   }
   // One tiny point-sampled texture pair. Vertices on each flat face all use
   // the same texel centre, preserving the four colours and material finishes.
   r.Paint=new Material[1];
   var material=r.Paint[0]=Paint(shader,d.Name,0xFFFFFF,1,1);
   r.BaseSlot=urp?"_BaseMap":"_MainTex";
   r.Tint=Palette(d.Name+" albedo",false,new[]{Tint(d.Thread),Tint(d.Accent),Tint(d.Metal),Tint(d.Bead)});
   r.Finish=Palette(d.Name+" metal/gloss",true,new[]{Properties(.03f,.37f),Properties(.07f,.46f),Properties(.82f,.50f),Properties(.17f,.62f)});
   material.SetTexture(r.BaseSlot,r.Tint);
   material.SetTexture("_MetallicGlossMap",r.Finish);
   if(urp){
    if(material.HasProperty("_WorkflowMode"))material.SetFloat("_WorkflowMode",1f);
    material.EnableKeyword("_METALLICSPECGLOSSMAP");
   }else{
    if(material.HasProperty("_GlossMapScale"))material.SetFloat("_GlossMapScale",1f);
    material.EnableKeyword("_METALLICGLOSSMAP");
   }
  }
  static Art Build(Design d,Shader shader) {
   var r=new Art();
   try {
    PaintParts(d,shader,r);
    var m=new SmallMesh();
    // The clasp enters the handle by .008. The top of the ring runs through
    // the clasp axis, and the bottom passes through the body of the knot.
    m.Clasp(.0055f,-.018f,.003f,2);
    m.Ring(-.014f,.014f,.003f,2);
    m.Drop(0,-.028f,.002f,.009f,.021f,d.Sides,1,0);
    r.Eye=m.Finish(d.Name+" eye",r.Paint);
    m=new SmallMesh();
    m.Drop(0,-.5f,0,.0060f,1.16f,8,0,1);
    r.Link=m.Finish(d.Name+" rope link",r.Paint);
    m=new SmallMesh();
    m.Drop(0,.004f,0,.010f,.013f,10,2,2);
    m.Drop(0,-.009f,0,.012f,.020f,d.Sides,3,2);
    m.Drop(0,-.020f,0,.013f,.011f,10,2,2);
    if(d.Tails%2==1){
     m.Drop(.015f,-.010f,.002f,.0038f,.021f,6,1,3);
     m.Drop(-.015f,-.010f,-.002f,.0038f,.015f,6,1,3);
    }
    // The pendant and tails share a transform and never move independently.
    for(int i=0;i<d.Tails;i++){
     float a=i*2.3999632f;
     float q=.0065f+(i%3)*.003f;
     float l=d.Fringe*(.67f+(i%4)*.105f);
     m.Drop(Mathf.Cos(a)*q,-.024f-l*.46f,Mathf.Sin(a)*q,.0028f+(i%2)*.0012f,l,5,i%3==0?1:0,i%3==0?1:0);
    }
    r.Beads=m.Finish(d.Name+" pendant and silk fringe",r.Paint);
    if(!r.Valid(shader))throw new InvalidOperationException("Incomplete tassel geometry or materials.");
    return r;
   }catch{r.Dispose();throw;}
  }
  sealed class SmallMesh {
   readonly List<Vector3> v=new();
   readonly List<int>[] tri={new(),new(),new(),new()};
   void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int color){
    int i=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(d);
    var t=tri[color];t.Add(i);t.Add(i+1);t.Add(i+2);t.Add(i);t.Add(i+2);t.Add(i+3);
   }
   void Triangle(Vector3 a,Vector3 b,Vector3 c,int color){
    int i=v.Count;v.Add(a);v.Add(b);v.Add(c);
    var t=tri[color];t.Add(i);t.Add(i+1);t.Add(i+2);
   }
   internal void Clasp(float radius,float back,float front,int color){
    const int sides=12;
    Vector3 P(int i,float z) {
     float a=i*Mathf.PI*2/sides;
     return new Vector3(radius*Mathf.Cos(a),radius*Mathf.Sin(a),z);
    }
    for(int i=0;i<sides;i++){
     Quad(P(i,back),P(i+1,back),P(i+1,front),P(i,front),color);
     Triangle(new Vector3(0,0,front),P(i,front),P(i+1,front),color);
     Triangle(new Vector3(0,0,back),P(i+1,back),P(i,back),color);
    }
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
   internal void Ring(float centerY,float radius,float tube,int color){
    Vector3 P(int i,int j) {
     float a=i*Mathf.PI/8,b=j*Mathf.PI/3;
     float r=radius+tube*Mathf.Cos(b);
     return new Vector3(r*Mathf.Cos(a),centerY+r*Mathf.Sin(a),tube*Mathf.Sin(b));
    }
    for(int i=0;i<16;i++)for(int j=0;j<6;j++)Quad(P(i,j),P(i+1,j),P(i+1,j+1),P(i,j+1),color);
   }
   internal Part Finish(string name,Material[] paint){
    var m=new Mesh{name=name};
    try {
     m.SetVertices(v);
     Material[] used=paint;
     if(paint.Length==1){
      var uv=new Vector2[v.Count];
      var all=new List<int>();
      for(int i=0;i<tri.Length;i++){
       var centre=new Vector2((i+.5f)/4f,.5f);
       foreach(int index in tri[i])uv[index]=centre;
       all.AddRange(tri[i]);
      }
      m.uv=uv;m.subMeshCount=1;m.SetTriangles(all,0,false);
     }else{
      int count=0;
      foreach(var group in tri)if(group.Count!=0)count++;
      used=new Material[count];m.subMeshCount=count;
      int slot=0;
      for(int i=0;i<tri.Length;i++)if(tri[i].Count!=0){
       used[slot]=paint[i];m.SetTriangles(tri[i],slot++,false);
      }
     }
     m.RecalculateNormals();m.RecalculateBounds();m.UploadMeshData(true);
     return new Part{Shape=m,Paint=used};
    }catch{UnityEngine.Object.Destroy(m);throw;}
   }
  }
 }
}
