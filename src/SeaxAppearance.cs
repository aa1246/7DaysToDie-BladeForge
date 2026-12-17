using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace MaryBladeForge {
 // Decoration of the already-cloned stock visual only. Do not replace the
 // prefab, game-generated hand attachment, animator, collider, or item data.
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
  sealed class Profile {
   internal readonly string Id, File, Marker, Mount;
   internal readonly float Size;
   internal SeaxAsset Asset;
   internal Mesh Model;
   internal Material[] Materials;
   internal Texture2D Weather;
   internal bool Warned, Failed;
   internal Profile(string id,string file,string marker,float size) {
    Id=id;File=file;Marker=marker;Mount=marker+"Mount";Size=size;
   }
  }
  static readonly Profile Seax=new Profile(ItemName,"Seax.mse",Marker,1f);
  static readonly Profile Tanto=new Profile(TantoName,"Tanto.mse",TantoMarker,.87f);
  static readonly Profile Clearing=new Profile(ClearingName,"ClearingMachete.mse",ClearingMarker,1.13f);
  static readonly Profile Bowie=new Profile(BowieName,"Bowie.mse",BowieMarker,1.02f);
  static readonly Profile Kukri=new Profile(KukriName,"Kukri.mse",KukriMarker,1.07f);
  static readonly Profile Tang=new Profile(TangName,"Tang.mse",TangMarker,1.18f);
  static bool active;
  static Profile FindProfile(string id) {
   if(string.Equals(id,ItemName,StringComparison.Ordinal))return Seax;
   if(string.Equals(id,TantoName,StringComparison.Ordinal))return Tanto;
   if(string.Equals(id,ClearingName,StringComparison.Ordinal))return Clearing;
   if(string.Equals(id,BowieName,StringComparison.Ordinal))return Bowie;
   if(string.Equals(id,KukriName,StringComparison.Ordinal))return Kukri;
   return string.Equals(id,TangName,StringComparison.Ordinal)?Tang:null;
  }
  internal static void Initialize(Mod owner) {
   if(GameManager.IsDedicatedServer||active||owner==null)return;
   foreach(var profile in new[]{Seax,Tanto,Clearing,Bowie,Kukri,Tang}) {
    try { using(var stream=File.OpenRead(Path.Combine(owner.Path,"Resources",profile.File)))profile.Asset=SeaxAsset.Read(stream); }
    catch(Exception e) { Warn(profile,e.Message); }
   }
   if(Seax.Asset==null&&Tanto.Asset==null&&Clearing.Asset==null&&Bowie.Asset==null&&Kukri.Asset==null&&Tang.Asset==null)return;
   try {
    var target=AccessTools.Method(typeof(ItemClass),"InitializeModel",
      new[]{typeof(GameObject),typeof(ItemValue),typeof(Transform),typeof(BlockShape.MeshPurpose)});
    if(target==null||target.ReturnType!=typeof(bool))throw new MissingMethodException("ItemClass.InitializeModel");
    new Harmony("aa1246.MaryBladeForge.SeaxAppearance").Patch(target,
      postfix:new HarmonyMethod(typeof(SeaxAppearance),nameof(DecorateHeldModel)){priority=Priority.Last});
    active=true;
   } catch(Exception e) { Warn(Seax,e.Message); Warn(Tanto,e.Message); Warn(Clearing,e.Message); Warn(Bowie,e.Message); Warn(Kukri,e.Message); Warn(Tang,e.Message); }
  }
  static void Warn(Profile profile,string reason) {
   if(profile.Warned)return;profile.Warned=true;
   Debug.LogWarning("[MaryBladeForge] "+profile.Id+" custom held visual unavailable; kept the stock model. "+reason);
  }
  static void DecorateHeldModel(ItemClass __instance,GameObject _instance,BlockShape.MeshPurpose _purpose,bool __result) {
   if(!__result||!_instance||_purpose!=BlockShape.MeshPurpose.Hold)return;
   var profile=FindProfile(__instance?.GetItemName());
   if(profile==null||profile.Asset==null||profile.Failed)return;
   GameObject mount=null;MeshRenderer stock=null;bool wasHidden=false;
   try {
    // Held instances may be revived or inspected again; never duplicate a marker.
    foreach(var child in _instance.GetComponentsInChildren<Transform>(true)) {
     if(child.name!=profile.Mount)continue;
     var decoration=child.Find(profile.Marker);
     if(decoration)SeaxHeldMotion.Bind(_instance,decoration.gameObject);
     return;
    }
    if(!FindStockVisual(_instance,profile,out stock,out var position,out var rotation,out float scale)) {
     Warn(profile,"The inherited held prefab did not expose a safely identifiable rigid visual.");
     return;
    }
    wasHidden=stock.forceRenderingOff;
    // Build shared resources before touching any stock renderers.
    if(!EnsureAssets(profile))return;
    mount=new GameObject(profile.Mount){layer=stock.gameObject.layer};
    mount.SetActive(false);
    mount.transform.SetParent(stock.transform,false);
    mount.transform.SetLocalPositionAndRotation(position,rotation);
    mount.transform.localScale=Vector3.one*(scale*profile.Size);
    var art=new GameObject(profile.Marker){layer=stock.gameObject.layer};
    art.transform.SetParent(mount.transform,false);
    art.AddComponent<MeshFilter>().sharedMesh=profile.Model;
    var render=art.AddComponent<MeshRenderer>();
    render.sharedMaterials=profile.Materials;
    render.shadowCastingMode=stock.shadowCastingMode;
    render.receiveShadows=stock.receiveShadows;
    render.sortingLayerID=stock.sortingLayerID;
    render.sortingOrder=stock.sortingOrder;
    SeaxHeldMotion.Bind(_instance,art);
    mount.SetActive(true);
    // MeshRenderer disabling can affect animator-controlled components; use
    // only the drawing opt-out flag and leave all stock objects intact.
    stock.forceRenderingOff=true;
   } catch(Exception e) {
    if(mount) {
     mount.SetActive(false);
     UnityEngine.Object.Destroy(mount);
    }
    if(stock)stock.forceRenderingOff=wasHidden;
    Warn(profile,e.Message);
   }
  }

  static bool FindStockVisual(GameObject root,Profile profile,out MeshRenderer stock,out Vector3 position,out Quaternion rotation,out float scale) {
   stock=null;position=Vector3.zero;rotation=Quaternion.identity;scale=0;
   if(root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length!=0)return false;
   Bounds bounds=default;
   foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)) {
    if(!r||!r.enabled||r.forceRenderingOff)continue;
    // Only choose a single unambiguous native mesh. Do not turn off first-
    // person arms, LOD variants, attachments, effects, or multi-part meshes.
    var mf=r.GetComponent<MeshFilter>();var m=mf?mf.sharedMesh:null;
    if(!m||m.vertexCount<3)continue;
    if(stock)return false;
    stock=r;bounds=m.bounds;
   }
   if(!stock)return false;
   for(var n=stock.transform;n!=null;n=n.parent) {
    if(n.GetComponent<LODGroup>()!=null)return false;
    if(n==root.transform)break;
   }
   Vector3 native=stock.transform.InverseTransformPoint(root.transform.position);
   Vector3 sizes=bounds.size;
   int y=SeaxMountFit.LongestAxis(sizes.x,sizes.y,sizes.z);
   int x=SeaxMountFit.BroadAxis(y,sizes.x,sizes.y,sizes.z), z=3-x-y;
   float length=sizes[y], broad=sizes[x], depth=sizes[z];
   if(length<=0)return false;
   if(Mathf.Abs(native[x]-bounds.center[x])>broad||Mathf.Abs(native[z]-bounds.center[z])>depth*2f)
    return false;
   var min=bounds.min;
   float pivot=(native[y]-min[y])/length;
   if(!SeaxMountFit.Grip(length,broad,depth,pivot,profile.Asset.Length,out float fraction,out float direction,out scale))
    return false;
   position=bounds.center;
   position[y]=min[y]+length*fraction;
   Vector3 vertical=Vector3.zero,horizontal=Vector3.zero;
   vertical[y]=direction;horizontal[x]=1;
   rotation=Quaternion.LookRotation(Vector3.Cross(horizontal,vertical),vertical);
   return true;
  }

  static bool EnsureAssets(Profile profile) {
   if(profile.Model&&profile.Materials!=null&&profile.Weather)return true;
   if(profile.Failed)return false;
   try {
    var shader=Shader.Find("Standard");
    if(!shader||!shader.isSupported)shader=Shader.Find("Universal Render Pipeline/Lit");
    if(!shader||!shader.isSupported)shader=Shader.Find("Legacy Shaders/Diffuse");
    if(!shader||!shader.isSupported)throw new InvalidOperationException("No compatible held-item shader.");
    var source=profile.Asset.Vertices;int count=source.Length/8;
    var p=new Vector3[count];var norms=new Vector3[count];var uv=new Vector2[count];
    for(int i=0;i<count;i++) {
     int j=i*8;
     p[i]=new Vector3(source[j],source[j+1],source[j+2]);
     norms[i]=new Vector3(source[j+3],source[j+4],source[j+5]);
     uv[i]=new Vector2(source[j+6],source[j+7]);
    }
    profile.Model=new Mesh{name="Mary BladeForge – "+profile.Id};
    profile.Model.vertices=p;profile.Model.normals=norms;profile.Model.uv=uv;profile.Model.subMeshCount=profile.Asset.Surfaces.Length;
    for(int i=0;i<profile.Asset.Surfaces.Length;i++)profile.Model.SetTriangles(profile.Asset.Surfaces[i].Indices,i,false);
    profile.Model.RecalculateBounds();
    profile.Model.UploadMeshData(true);
    profile.Weather=MakeWeathering();profile.Materials=new Material[profile.Asset.Surfaces.Length];
    for(int i=0;i<profile.Materials.Length;i++) {
     var surface=profile.Asset.Surfaces[i];
     var m=new Material(shader){name="Mary BladeForge surface "+i};
     profile.Materials[i]=m;
     var color=(Color)new Color32(surface.R,surface.G,surface.B,255);
     if(m.HasProperty("_Color"))m.SetColor("_Color",color);
     if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",color);
     if(m.HasProperty("_MainTex"))m.SetTexture("_MainTex",profile.Weather);
     if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",profile.Weather);
     if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",surface.Metal*.52f);
     if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",1f-surface.Rough);
     if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",1f-surface.Rough);
    }
    return true;
   } catch(Exception e) {
    profile.Failed=true;
    if(profile.Model)UnityEngine.Object.Destroy(profile.Model);
    if(profile.Weather)UnityEngine.Object.Destroy(profile.Weather);
    if(profile.Materials!=null)foreach(var m in profile.Materials)if(m)UnityEngine.Object.Destroy(m);
    profile.Model=null;profile.Weather=null;profile.Materials=null;
    Warn(profile,e.Message);
    return false;
   }
  }
  static Texture2D MakeWeathering() {
   const int size=64;
   var texture=new Texture2D(size,size,TextureFormat.RGBA32,true,false) {
    name="Mary Seax procedural wear",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=2
   };
   var tint=new Color32[size*size];
   for(int y=0;y<size;y++)for(int x=0;x<size;x++) {
    uint hash=unchecked((uint)(x*374761393+y*668265263));
    hash=(hash^(hash>>13))*1274126177u;
    float a=x*(2f*Mathf.PI/size), b=y*(2f*Mathf.PI/size);
    float waves=Mathf.Sin(3*a-2*b)*13f+Mathf.Sin(2*a+3*b)*10f;
    int brush=(x+(int)(hash&3))%17==0?9:0;
    byte n=(byte)Mathf.Clamp(208+(hash&31)+waves+brush,0,255);
    tint[y*size+x]=new Color32(n,n,n,255);
   }
   texture.SetPixels32(tint);texture.Apply(true,true);
   return texture;
  }
 }
}
