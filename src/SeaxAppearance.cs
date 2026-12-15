using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace MaryBladeForge {
 // Decoration of the already-cloned stock visual only. Do not replace the
 // prefab, game-generated hand attachment, animator, collider, or item data.
 internal static class SeaxAppearance {
  internal const string ItemName="maryBladeSeax";
  internal const string Marker="MarySeaxVisual";
  const string MountName="MarySeaxVisualMount";
  static SeaxAsset asset;
  static Mesh mesh; static Material[] materials; static Texture2D weather;
  static bool warned, builtFailed, active;
  internal static void Initialize(Mod owner) {
   if(GameManager.IsDedicatedServer||active||owner==null)return;
   try {
    using(var stream=File.OpenRead(Path.Combine(owner.Path,"Resources","Seax.mse")))asset=SeaxAsset.Read(stream);
    var target=AccessTools.Method(typeof(ItemClass),"InitializeModel",
      new[]{typeof(GameObject),typeof(ItemValue),typeof(Transform),typeof(BlockShape.MeshPurpose)});
    if(target==null||target.ReturnType!=typeof(bool))throw new MissingMethodException("ItemClass.InitializeModel");
    new Harmony("aa1246.MaryBladeForge.SeaxAppearance").Patch(target,
      postfix:new HarmonyMethod(typeof(SeaxAppearance),nameof(DecorateHeldModel)){priority=Priority.Last});
    active=true;
   } catch(Exception e) {
    asset=null;
    Warn(e.Message);
   }
  }
  static void Warn(string reason) {
   if(warned)return;warned=true;
   Debug.LogWarning("[MaryBladeForge] Seax custom held visual unavailable; kept the stock model. "+reason);
  }
  static void DecorateHeldModel(ItemClass __instance,GameObject _instance,BlockShape.MeshPurpose _purpose,bool __result) {
   if(!__result||!_instance||asset==null||builtFailed||_purpose!=BlockShape.MeshPurpose.Hold||
      !string.Equals(__instance?.GetItemName(),ItemName,StringComparison.Ordinal))return;
   GameObject mount=null;MeshRenderer stock=null;bool wasHidden=false;
   try {
    // Held instances may be revived or inspected again; never duplicate a marker.
    foreach(var child in _instance.GetComponentsInChildren<Transform>(true))if(child.name==MountName)return;
    if(!FindStockVisual(_instance,out stock,out var position,out var rotation,out float scale)) {
     Warn("The inherited held prefab did not expose a safely identifiable rigid visual.");
     return;
    }
    wasHidden=stock.forceRenderingOff;
    // Build shared resources before touching any stock renderers.
    if(!EnsureAssets())return;
    mount=new GameObject(MountName){layer=stock.gameObject.layer};
    mount.SetActive(false);
    mount.transform.SetParent(stock.transform,false);
    mount.transform.SetLocalPositionAndRotation(position,rotation);
    mount.transform.localScale=Vector3.one*scale;
    var art=new GameObject(Marker){layer=stock.gameObject.layer};
    art.transform.SetParent(mount.transform,false);
    art.AddComponent<MeshFilter>().sharedMesh=mesh;
    var render=art.AddComponent<MeshRenderer>();
    render.sharedMaterials=materials;
    render.shadowCastingMode=stock.shadowCastingMode;
    render.receiveShadows=stock.receiveShadows;
    render.sortingLayerID=stock.sortingLayerID;
    render.sortingOrder=stock.sortingOrder;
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
    Warn(e.Message);
   }
  }

  static bool FindStockVisual(GameObject root,out MeshRenderer stock,out Vector3 position,out Quaternion rotation,out float scale) {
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
   if(!SeaxMountFit.Grip(length,broad,depth,pivot,asset.Length,out float fraction,out float direction,out scale))
    return false;
   position=bounds.center;
   position[y]=min[y]+length*fraction;
   Vector3 vertical=Vector3.zero,horizontal=Vector3.zero;
   vertical[y]=direction;horizontal[x]=1;
   rotation=Quaternion.LookRotation(Vector3.Cross(horizontal,vertical),vertical);
   return true;
  }

  static bool EnsureAssets() {
   if(mesh&&materials!=null&&weather)return true;
   if(builtFailed)return false;
   try {
    var shader=Shader.Find("Standard");
    if(!shader||!shader.isSupported)shader=Shader.Find("Universal Render Pipeline/Lit");
    if(!shader||!shader.isSupported)shader=Shader.Find("Legacy Shaders/Diffuse");
    if(!shader||!shader.isSupported)throw new InvalidOperationException("No compatible held-item shader.");
    var source=asset.Vertices;int count=source.Length/8;
    var p=new Vector3[count];var norms=new Vector3[count];var uv=new Vector2[count];
    for(int i=0;i<count;i++) {
     int j=i*8;
     p[i]=new Vector3(source[j],source[j+1],source[j+2]);
     norms[i]=new Vector3(source[j+3],source[j+4],source[j+5]);
     uv[i]=new Vector2(source[j+6],source[j+7]);
    }
    mesh=new Mesh{name="Mary BladeForge – Seax"};
    mesh.vertices=p;mesh.normals=norms;mesh.uv=uv;mesh.subMeshCount=asset.Surfaces.Length;
    for(int i=0;i<asset.Surfaces.Length;i++)mesh.SetTriangles(asset.Surfaces[i].Indices,i,false);
    mesh.RecalculateBounds();
    mesh.UploadMeshData(true);
    weather=MakeWeathering();materials=new Material[asset.Surfaces.Length];
    for(int i=0;i<materials.Length;i++) {
     var surface=asset.Surfaces[i];
     var m=new Material(shader){name="Mary Seax surface "+i};
     materials[i]=m;
     var color=(Color)new Color32(surface.R,surface.G,surface.B,255);
     if(m.HasProperty("_Color"))m.SetColor("_Color",color);
     if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",color);
     if(m.HasProperty("_MainTex"))m.SetTexture("_MainTex",weather);
     if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",weather);
     if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",surface.Metal*.52f);
     if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",1f-surface.Rough);
     if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",1f-surface.Rough);
    }
    return true;
   } catch(Exception e) {
    builtFailed=true;
    if(mesh)UnityEngine.Object.Destroy(mesh);
    if(weather)UnityEngine.Object.Destroy(weather);
    if(materials!=null)foreach(var m in materials)if(m)UnityEngine.Object.Destroy(m);
    mesh=null;weather=null;materials=null;
    Warn(e.Message);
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
