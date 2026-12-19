using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MaryBladeForge {
 // Belongs to the private item clone. Inactive items perform no work, and are
 // rebound to the current shared meshes/materials as soon as they wake up.
 public sealed class SeaxVisualBinding : MonoBehaviour {
  [SerializeField] internal int Style=-1;
  [SerializeField] internal BlockShape.MeshPurpose Purpose;
  [SerializeField] internal Renderer Stock;
  [SerializeField] internal MeshRenderer Art;
  [SerializeField] internal MeshFilter Filter;
  [SerializeField] internal Transform Mount;
  [SerializeField] internal BladeTassel Tassel;
  internal int Revision;
  internal Material[] RenderMaterials;
  internal VisualRetry MountRetry, MotionRetry, TasselRetry;
  void OnEnable(){
   SeaxAppearance.Activate(this);
   InvokeRepeating(nameof(Check),2f,2f);
  }
  void Check(){SeaxAppearance.Refresh(this,false);}
  void OnDisable(){CancelInvoke(nameof(Check));SeaxAppearance.Deactivate(this);}
  void OnDestroy(){SeaxAppearance.Deactivate(this);SeaxAppearance.ReleaseRenderMaterials(this);}
 }

 // Decorate only the already-cloned visual. Leave the prefab, generated hand
 // attachment, animator, colliders and native item instance intact.
 internal static class SeaxAppearance {
  internal const string ItemName="maryBladeSeax";
  internal const string TangName="maryBladeTang";
  internal const string TangMarker="MaryTangVisual";
  internal const string KukriName="maryBladeKukri";
  internal const string KukriMarker="MaryKukriVisual";
  internal const string BowieName="maryBladeBowie";
  internal const string BowieMarker="MaryBowieVisual";
  internal const string ClearingName="maryBladeClearingMachete";
  internal const string ClearingMarker="MaryClearingMacheteVisual";
  internal const string TantoName="maryBladeTanto";
  internal const string Marker="MarySeaxVisual";
  internal const string TantoMarker="MaryTantoVisual";
  const int SurfaceCount=8;
  // Headerless RGBA32. The blade has a 512 base and two 256 detail maps.
  // Seven smaller surfaces each use a 256 base and two 128 detail maps.
  internal const int TextureBytes=4325376;
  static byte[] channelBuffer;
  static string resourceDir;
  static readonly HashSet<SeaxVisualBinding> Active=new();
  static readonly List<Material> MaterialCheck=new(SurfaceCount);

  sealed class Skin {
   internal readonly Material[] Materials=new Material[SurfaceCount];
   internal readonly Texture2D[] Maps;
   internal readonly Shader Shader;
   internal readonly string BaseSlot;
   internal Skin(Shader shader,bool textured) {
    Shader=shader;
    BaseSlot=shader.name=="Universal Render Pipeline/Lit"?"_BaseMap":"_MainTex";
    if(textured)Maps=new Texture2D[SurfaceCount*3];
   }
   internal bool Valid() {
    if(!Shader||!Shader.isSupported)return false;
    for(int i=0;i<Materials.Length;i++) {
     var m=Materials[i];
     if(!m||m.shader!=Shader)return false;
     if(Maps==null)continue;
     int k=3*i;
     if(!Maps[k]||!Maps[k+1]||!Maps[k+2]||m.GetTexture(BaseSlot)!=Maps[k]||
        m.GetTexture("_BumpMap")!=Maps[k+1]||m.GetTexture("_MetallicGlossMap")!=Maps[k+2])return false;
    }
    return true;
   }
   internal void Dispose() {
    foreach(var m in Materials)if(m)Object.Destroy(m);
    if(Maps!=null)foreach(var t in Maps)if(t)Object.Destroy(t);
   }
  }
  sealed class Profile {
   internal readonly string Id, File, Marker, Mount;
   internal readonly float Size;
   internal readonly int Style;
   internal readonly HashSet<BlockShape.MeshPurpose> Seen=new();
   internal Mesh Model;
   internal float Length;
   internal Vector3 Support;
   internal SeaxAsset.Surface[] Finishes;
   internal Skin Surface;
   internal int Revision;
   internal float CheckAt;
   internal VisualRetry Retry;
   internal VisualLifetime Lifetime;
   internal bool Healthy, Warned;
   internal Profile(string id,string file,string marker,float size,int style) {
    Id=id;File=file;Marker=marker;Mount=marker+"Mount";Size=size;Style=style;
   }
  }
  static readonly Profile Seax=new Profile(ItemName,"Seax.mse",Marker,1f,0);
  static readonly Profile Tanto=new Profile(TantoName,"Tanto.mse",TantoMarker,.87f,1);
  static readonly Profile Clearing=new Profile(ClearingName,"ClearingMachete.mse",ClearingMarker,1.13f,2);
  static readonly Profile Bowie=new Profile(BowieName,"Bowie.mse",BowieMarker,1.02f,3);
  static readonly Profile Kukri=new Profile(KukriName,"Kukri.mse",KukriMarker,1.07f,4);
  static readonly Profile Tang=new Profile(TangName,"Tang.mse",TangMarker,1.18f,5);
  static readonly Profile Arcback=new Profile("maryBladeArcback","Arcback.mse","MaryArcbackVisual",1.04f,6);
  static readonly Profile Sawback=new Profile("maryBladeSawback","Sawback.mse","MarySawbackVisual",1.10f,7);
  static readonly Profile Broadcleaver=new Profile("maryBladeBroadcleaver","Broadcleaver.mse","MaryBroadcleaverVisual",1.12f,8);
  static readonly Profile[] Profiles={Seax,Tanto,Clearing,Bowie,Kukri,Tang,Arcback,Sawback,Broadcleaver};
  static bool active;
  internal static int StyleOf(string id) {
   foreach(var profile in Profiles)if(string.Equals(id,profile.Id,StringComparison.Ordinal))return profile.Style;
   return -1;
  }
  internal static void Initialize(Mod owner) {
   if(GameManager.IsDedicatedServer||active||owner==null)return;
   try {
    resourceDir=Path.Combine(owner.Path,"Resources");
    var target=AccessTools.Method(typeof(ItemClass),"InitializeModel",
      new[]{typeof(GameObject),typeof(ItemValue),typeof(Transform),typeof(BlockShape.MeshPurpose)});
    if(target==null||target.ReturnType!=typeof(bool))throw new MissingMethodException("ItemClass.InitializeModel");
    new Harmony("aa1246.MaryBladeForge.SeaxAppearance").Patch(target,
      postfix:new HarmonyMethod(typeof(SeaxAppearance),nameof(DecorateHeldModel)){priority=Priority.Last});
    active=true;
    ModEvents.GameUpdate.RegisterHandler(Trim);
    ModEvents.GameShutdown.RegisterHandler(Shutdown);
   }catch(Exception e){Debug.LogError("[MaryBladeForge] Could not install visual hook: "+e.Message);}
  }
  static float trimAt;
  static void Trim(ref ModEvents.SGameUpdateData _) {
   float now=Time.realtimeSinceStartup;
   if(now<trimAt)return;
   trimAt=now+10f;
   Active.RemoveWhere(view=>!view);
   int activeStyles=0;
   foreach(var view in Active)
    if((uint)view.Style<(uint)Profiles.Length)activeStyles|=1<<view.Style;
   bool any=false;
   foreach(var p in Profiles) {
    if(p.Lifetime.Expired(now,(activeStyles&(1<<p.Style))!=0))Release(p);
    any|=p.Model!=null;
   }
   if(!any)channelBuffer=null;
  }
  static void Shutdown(ref ModEvents.SGameShutdownData _) {
   foreach(var p in Profiles)Release(p);
   Active.Clear();MaterialCheck.Clear();channelBuffer=null;trimAt=0;
  }
  static void Release(Profile p) {
   p.Surface?.Dispose();p.Surface=null;
   if(p.Model)Object.Destroy(p.Model);
   p.Model=null;p.Finishes=null;p.Healthy=p.Warned=false;
   p.CheckAt=0;p.Retry=default;p.Lifetime=default;
   BladeTassel.Release(p.Style);
  }
  static void Warn(Profile profile,string reason) {
   if(profile.Warned)return;profile.Warned=true;
   Debug.LogError("[MaryBladeForge] "+profile.Id+" custom visual unavailable: "+reason);
  }
  internal static void Activate(SeaxVisualBinding view) {
   Active.Add(view);
   Refresh(view,true);
  }
  internal static void Deactivate(SeaxVisualBinding view){Active.Remove(view);}
  static void DecorateHeldModel(ItemClass __instance,GameObject _instance,BlockShape.MeshPurpose _purpose,bool __result) {
   if(!__result||!_instance||_purpose==BlockShape.MeshPurpose.SimplifiedCollisionOnly)return;
   int id=StyleOf(__instance?.GetItemName());
   if(id<0)return;
   var profile=Profiles[id];
   try {
    var view=_instance.GetComponent<SeaxVisualBinding>();
    if(!view||!view.Stock) {
     if(!profile.Model)BuildMesh(profile);
     if(!FindStockVisual(_instance,profile.Length,out var stock)) {
      SuppressStockItemVisual(_instance);
      Warn(profile,"No unambiguous item mount. Native item visuals suppressed, collider retained.");
      return;
     }
     if(!view)view=_instance.AddComponent<SeaxVisualBinding>();
     view.Stock=stock;
    }
    if(view.Style!=id&&view.Mount) {
     view.Mount.gameObject.SetActive(false);
     Object.Destroy(view.Mount.gameObject);
     ReleaseRenderMaterials(view);
     view.Mount=null;view.Art=null;view.Filter=null;view.Tassel=null;
    }
    if(view.Style!=id)view.MountRetry=view.MotionRetry=view.TasselRetry=default;
    view.Style=id;view.Purpose=_purpose;
    Refresh(view,true);
   }catch(Exception e){SuppressStockItemVisual(_instance);Warn(profile,e.Message);}
  }
  internal static void Refresh(SeaxVisualBinding view,bool force) {
   if((uint)view.Style>=(uint)Profiles.Length||!view.Stock||!view.MountRetry.Ready(Time.realtimeSinceStartup))return;
   var p=Profiles[view.Style];
   try {
    p.Lifetime.Used(Time.realtimeSinceStartup);
    view.Stock.forceRenderingOff=true;
    if(!EnsureAssets(p,force)) {
     if(view.Mount)view.Mount.gameObject.SetActive(false);
     return;
    }
    bool mobile=view.Purpose==BlockShape.MeshPurpose.Hold;
    if(!view.Mount||!view.Filter||!view.Art) {
     if(!Mount(view,p)) {
      view.MountRetry.Fail(Time.realtimeSinceStartup);
      Warn(p,"Native grip could not be fitted. Collider retained.");
      return;
     }
     force=true;
    }
    if(view.Revision!=p.Revision||!Bound(view,p))BindSurface(view,p);
    if(!view.Mount.gameObject.activeSelf)view.Mount.gameObject.SetActive(true);
    view.MountRetry=default;
    // Neither optional decoration can suppress the blade or block the other.
    float now=Time.realtimeSinceStartup;
    if(mobile&&view.MotionRetry.Ready(now)) {
     try {
      var held=view.GetComponent<SeaxHeldMotion>();
      if(force||!held||!held.Player)SeaxHeldMotion.Bind(view.gameObject,view.Art.gameObject);
      view.MotionRetry=default;
     }catch(Exception e){if(view.MotionRetry.Fail(now))SeaxMotion.Report(e);}
    }
    if(view.TasselRetry.Ready(now)) {
     try {
      if(force||!view.Tassel||!view.Tassel.Current(p.Style,p.Surface.Shader))
       view.Tassel=BladeTassel.Add(view.Art.gameObject,view.Art,p.Style,p.Surface.Shader,p.Support,mobile);
      view.TasselRetry=default;
     }catch(Exception e){
      if(view.TasselRetry.Fail(now))Debug.LogWarning("[MaryBladeForge] Tassel binding will retry. "+e.Message);
     }
    }
    if(p.Seen.Add(view.Purpose))Debug.Log("[MaryBladeForge] custom visual mounted item="+p.Id+" purpose="+view.Purpose+
      " materials="+p.Surface.Materials.Length+" textures="+(p.Surface.Maps?.Length??0)+" shader="+p.Surface.Shader.name);
   }catch(Exception e){
    view.MountRetry.Fail(Time.realtimeSinceStartup);
    if(view.Mount)view.Mount.gameObject.SetActive(false);
    Warn(p,e.Message);
   }
  }
  static bool Bound(SeaxVisualBinding view,Profile p) {
   if(view.Art.forceRenderingOff||view.Filter.sharedMesh!=p.Model)return false;
   MaterialCheck.Clear();
   try {
    view.Art.GetSharedMaterials(MaterialCheck);
    if(MaterialCheck.Count!=SurfaceCount)return false;
    if(view.RenderMaterials==null)return false;
    for(int i=0;i<SurfaceCount;i++)if(!MaterialCheck[i]||MaterialCheck[i]!=view.RenderMaterials[i])return false;
    return true;
   }finally{MaterialCheck.Clear();}
  }
  internal static void ReleaseRenderMaterials(SeaxVisualBinding view) {
   if(view.RenderMaterials==null)return;
   foreach(var material in view.RenderMaterials)if(material)Object.Destroy(material);
   view.RenderMaterials=null;
  }
  static void BindSurface(SeaxVisualBinding view,Profile p) {
   // The native pool may destroy the renderer's material instances. The
   // profile owns untouched texture/material prototypes, never renderer members.
   var next=new Material[SurfaceCount];
   try {
    for(int i=0;i<next.Length;i++)next[i]=new Material(p.Surface.Materials[i]);
    view.Filter.sharedMesh=p.Model;
    view.Art.sharedMaterials=next;
   }catch{foreach(var material in next)if(material)Object.Destroy(material);throw;}
   ReleaseRenderMaterials(view);
   view.RenderMaterials=next;
   view.Art.forceRenderingOff=false;
   view.Revision=p.Revision;
  }
  static void Publish(Profile p,Skin next) {
   var old=p.Surface;
   p.Surface=next;p.Revision++;p.Healthy=true;
   // Move all visible instances before releasing any resources shared by them.
   // Disabled instances are rebound synchronously in OnEnable.
   try {
    foreach(var view in Active) {
     if(!view||view.Style!=p.Style||!view.Filter||!view.Art)continue;
     try {BindSurface(view,p);}
     catch(Exception e){Warn(p,e.Message);} // A stale clone can rebind on its next check.
    }
   }finally{old?.Dispose();}
  }
  static bool Mount(SeaxVisualBinding view,Profile p) {
   var stock=view.Stock;
   if(!Fit(view.gameObject,stock,p.Length,out var position,out var rotation,out var scale))return false;
   var mount=stock.transform.Find(p.Mount);
   if(!mount) {
    mount=new GameObject(p.Mount){layer=stock.gameObject.layer}.transform;
    mount.gameObject.SetActive(false);
    mount.SetParent(stock.transform,false);
   }
   view.Mount=mount;
   mount.SetLocalPositionAndRotation(position,rotation);
   mount.localScale=Vector3.one*(scale*p.Size);
   var art=mount.Find(p.Marker);
   if(!art){art=new GameObject(p.Marker){layer=stock.gameObject.layer}.transform;art.SetParent(mount,false);}
   view.Filter=art.GetComponent<MeshFilter>();
   if(!view.Filter)view.Filter=art.gameObject.AddComponent<MeshFilter>();
   var render=art.GetComponent<MeshRenderer>();
   if(!render)render=art.gameObject.AddComponent<MeshRenderer>();
   render.shadowCastingMode=stock.shadowCastingMode;
   render.receiveShadows=stock.receiveShadows;
   render.sortingLayerID=stock.sortingLayerID;
   render.sortingOrder=stock.sortingOrder;
   view.Art=render;
   foreach(var native in view.GetComponentsInChildren<Renderer>(true))
    if(native&&!native.transform.IsChildOf(view.Mount)&&(native is MeshRenderer||native is SkinnedMeshRenderer))native.forceRenderingOff=true;
   return true;
  }
  static void SuppressStockItemVisual(GameObject privateItemClone) {
   foreach(var r in privateItemClone.GetComponentsInChildren<Renderer>(true))if(r)r.forceRenderingOff=true;
  }
  static Mesh NativeMesh(Renderer renderer) {
   if(renderer is SkinnedMeshRenderer skin)return skin.sharedMesh;
   if(!(renderer is MeshRenderer))return null;
   var filter=renderer.GetComponent<MeshFilter>();
   return filter?filter.sharedMesh:null;
  }
  static bool FindStockVisual(GameObject root,float assetLength,out Renderer stock) {
   stock=null;
   float longest=0;
   foreach(var r in root.GetComponentsInChildren<Renderer>(true)) {
    if(!r||!r.enabled||r.forceRenderingOff)continue;
    var mesh=NativeMesh(r);
    if(!mesh||mesh.vertexCount<3||!Fit(root,r,assetLength,out _,out _,out _))continue;
    // Prefer the largest grip-fit mesh: LOD/secondary renderers or
    // a skinned item must not invalidate the whole native model.
    var span=Vector3.Scale(mesh.bounds.size,r.transform.lossyScale);
    float length=Mathf.Max(Mathf.Abs(span.x),Mathf.Abs(span.y),Mathf.Abs(span.z));
    if(length>longest){longest=length;stock=r;}
   }
   return stock;
  }
  static bool Fit(GameObject root,Renderer stock,float assetLength,out Vector3 position,out Quaternion rotation,out float scale) {
   position=Vector3.zero;rotation=Quaternion.identity;scale=0;
   var mesh=NativeMesh(stock);
   if(!mesh)return false;
   var bounds=mesh.bounds;
   Vector3 native=stock.transform.InverseTransformPoint(root.transform.position);
   Vector3 sizes=bounds.size;
   int y=SeaxMountFit.LongestAxis(sizes.x,sizes.y,sizes.z);
   int x=SeaxMountFit.BroadAxis(y,sizes.x,sizes.y,sizes.z), z=3-x-y;
   float length=sizes[y], broad=sizes[x], depth=sizes[z];
   if(length<=0)return false;
   if(Mathf.Abs(native[x]-bounds.center[x])>broad||Mathf.Abs(native[z]-bounds.center[z])>depth*2f)return false;
   var min=bounds.min;
   float pivot=(native[y]-min[y])/length;
   if(!SeaxMountFit.Grip(length,broad,depth,pivot,assetLength,out float fraction,out float direction,out scale))return false;
   position=bounds.center;position[y]=min[y]+length*fraction;
   Vector3 vertical=Vector3.zero,horizontal=Vector3.zero;
   vertical[y]=direction;horizontal[x]=1;
   rotation=Quaternion.LookRotation(Vector3.Cross(horizontal,vertical),vertical);
   return true;
  }
  static void BuildMesh(Profile p) {
   SeaxAsset asset;
   using(var stream=File.OpenRead(Path.Combine(resourceDir,p.File)))asset=SeaxAsset.Read(stream);
   var source=asset.Vertices;int count=source.Length/8;
   var positions=new Vector3[count];var norms=new Vector3[count];var uv=new Vector2[count];
   for(int i=0;i<count;i++) {
    int j=i*8;
    positions[i]=new Vector3(source[j],source[j+1],source[j+2]);
    norms[i]=new Vector3(source[j+3],source[j+4],source[j+5]);
    uv[i]=new Vector2(source[j+6],source[j+7]);
   }
   var model=new Mesh{name="Mary BladeForge – "+p.Id};
   try {
    model.vertices=positions;model.normals=norms;model.uv=uv;model.subMeshCount=SurfaceCount;
    for(int i=0;i<SurfaceCount;i++) {
     model.SetTriangles(asset.Surfaces[i].Indices,i,false);
     asset.Surfaces[i].Indices=null;
    }
    model.RecalculateTangents();model.RecalculateBounds();
    p.Support=BladeTassel.Support(positions,model.bounds.min.y);
    model.UploadMeshData(true);
    p.Finishes=asset.Surfaces;p.Length=asset.Length;p.Model=model;
   }catch{Object.Destroy(model);throw;}
  }
  static void Retry(Profile p,Exception error,bool solid) {
   if(p.Retry.Fail(Time.realtimeSinceStartup))Debug.LogWarning("[MaryBladeForge] "+p.Id+" will retry. "+error.Message+
    (solid?" Using solid custom surfaces.":" Custom model pending."));
  }
  static bool EnsureAssets(Profile p,bool force) {
   float now=Time.realtimeSinceStartup;
   bool valid=p.Healthy&&p.Model&&p.Surface!=null;
   if(valid&&(force||now>=p.CheckAt)) {
    valid=p.Surface.Valid();p.CheckAt=now+1.5f;
   }
   if(!valid&&p.Healthy) {
    // A previously good Unity object was unloaded. Start one new retry cycle.
    p.Healthy=false;p.Retry=default;
   }
   if(valid&&p.Surface.Maps!=null)return true;
   if(!p.Retry.Ready(now))return valid;
   try {
    if(!p.Model)BuildMesh(p);
    bool srp=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null;
    var shader=Shader.Find(srp?"Universal Render Pipeline/Lit":"Standard");
    Skin next;
    try {
     if(!shader||!shader.isSupported)throw new InvalidOperationException("Lit item shader unavailable.");
     next=BuildSkin(p,shader,true);
    }catch(Exception textureError){
     if(!valid) {
      if(!shader||!shader.isSupported)shader=Shader.Find(srp?"Universal Render Pipeline/Unlit":"Unlit/Color");
      if(!shader||!shader.isSupported)throw new InvalidOperationException("No supported item shader.");
      Publish(p,BuildSkin(p,shader,false));
     }
     Retry(p,textureError,true);
     return true;
    }
    Publish(p,next);
    if(p.Retry.Pending)Debug.Log("[MaryBladeForge] Restored textured custom model "+p.Id);
    p.Retry=default;p.CheckAt=now+1.5f;
    return true;
   }catch(Exception error){Retry(p,error,valid);return valid;}
  }
  static Skin BuildSkin(Profile p,Shader shader,bool textured) {
   var skin=new Skin(shader,textured);
   try {
    using(var stream=textured?File.OpenRead(Path.Combine(resourceDir,Path.ChangeExtension(p.File,".rgba"))):null) {
     if(stream!=null&&stream.Length!=TextureBytes)
      throw new InvalidDataException("Expected "+TextureBytes+" RGBA bytes, got "+stream.Length+".");
     for(int i=0;i<SurfaceCount;i++) {
      var surface=p.Finishes[i];
      var m=skin.Materials[i]=new Material(shader){name=p.Id+" surface "+i};
      if(!m.HasProperty("_BaseColor")&&!m.HasProperty("_Color"))throw new InvalidOperationException("Missing blade tint slot.");
      Color tint=textured?Color.white:(Color)new Color32(surface.R,surface.G,surface.B,255);
      if(m.HasProperty("_Color"))m.SetColor("_Color",tint);
      if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",tint);
      if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",surface.Metal*.52f);
      if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",1f-surface.Rough);
      if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",1f-surface.Rough);
      if(stream==null)continue;
      if(!m.HasProperty(skin.BaseSlot)||!m.HasProperty("_BumpMap")||!m.HasProperty("_MetallicGlossMap"))
       throw new InvalidOperationException("Missing base, normal or finish texture slot.");
      int size=i==0?512:256,detail=size/2,k=3*i;
      skin.Maps[k]=ReadChannel(stream,size,false,p.Id+" albedo "+i);
      skin.Maps[k+1]=ReadChannel(stream,detail,true,p.Id+" normal "+i);
      skin.Maps[k+2]=ReadChannel(stream,detail,true,p.Id+" finish "+i);
      m.SetTexture(skin.BaseSlot,skin.Maps[k]);
      m.SetTexture("_BumpMap",skin.Maps[k+1]);
      m.SetTexture("_MetallicGlossMap",skin.Maps[k+2]);
      if(m.HasProperty("_BumpScale"))m.SetFloat("_BumpScale",1f);
      m.EnableKeyword("_NORMALMAP");
      if(skin.BaseSlot=="_BaseMap") {
       if(m.HasProperty("_WorkflowMode"))m.SetFloat("_WorkflowMode",1f);
       if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",1f);
       m.EnableKeyword("_METALLICSPECGLOSSMAP");
      }else{
       if(m.HasProperty("_GlossMapScale"))m.SetFloat("_GlossMapScale",1f);
       m.EnableKeyword("_METALLICGLOSSMAP");
      }
     }
     if(stream!=null&&stream.Position!=stream.Length)throw new InvalidDataException("Trailing blade texture data.");
    }
    if(!skin.Valid())throw new InvalidOperationException("Blade material validation failed.");
    return skin;
   }catch{skin.Dispose();throw;}
  }
  static Texture2D ReadChannel(Stream stream,int size,bool linear,string label) {
   // Shared main-thread staging for a single map. Write into the end of the
   // array so the bytes remaining after the source offset match mip zero.
   var buffer=channelBuffer??=new byte[512*512*4];
   int start=buffer.Length-size*size*4;
   for(int pos=start;pos<buffer.Length;) {
    int count=stream.Read(buffer,pos,buffer.Length-pos);
    if(count<=0)throw new EndOfStreamException(label);
    pos+=count;
   }
   var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,linear);
   try {
    tex.name=label;tex.wrapMode=TextureWrapMode.Repeat;tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=4;
    tex.SetPixelData<byte>(buffer,0,start);
    tex.Apply(true,true);
    return tex;
   }catch{Object.Destroy(tex);throw;}
  }
 }
}
