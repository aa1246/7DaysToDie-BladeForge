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
   internal Texture2D[] Textures, NormalTextures, FinishTextures;
   internal readonly int Style;
   internal readonly System.Collections.Generic.HashSet<BlockShape.MeshPurpose> Seen=new();
   internal bool Warned, Failed;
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
  static Profile FindProfile(string id) {
   foreach(var profile in Profiles)if(string.Equals(id,profile.Id,StringComparison.Ordinal))return profile;
   return null;
  }
  internal static void Initialize(Mod owner) {
   if(GameManager.IsDedicatedServer||active||owner==null)return;
   foreach(var profile in Profiles) {
    try { using(var stream=File.OpenRead(Path.Combine(owner.Path,"Resources",profile.File)))profile.Asset=SeaxAsset.Read(stream); }
    catch(Exception e) { Warn(profile,e.Message); }
   }
   try {
    var target=AccessTools.Method(typeof(ItemClass),"InitializeModel",
      new[]{typeof(GameObject),typeof(ItemValue),typeof(Transform),typeof(BlockShape.MeshPurpose)});
    if(target==null||target.ReturnType!=typeof(bool))throw new MissingMethodException("ItemClass.InitializeModel");
    new Harmony("aa1246.MaryBladeForge.SeaxAppearance").Patch(target,
      postfix:new HarmonyMethod(typeof(SeaxAppearance),nameof(DecorateHeldModel)){priority=Priority.Last});
    active=true;
   } catch(Exception e) { foreach(var profile in Profiles)Warn(profile,e.Message); }
  }
  static void Warn(Profile profile,string reason) {
   if(profile.Warned)return;profile.Warned=true;
   Debug.LogError("[MaryBladeForge] "+profile.Id+" custom visual unavailable: "+reason);
  }
  static void DecorateHeldModel(ItemClass __instance,GameObject _instance,BlockShape.MeshPurpose _purpose,bool __result) {
   if(!__result||!_instance||_purpose==BlockShape.MeshPurpose.SimplifiedCollisionOnly)return;
   var profile=FindProfile(__instance?.GetItemName());
   if(profile==null)return;
   if(profile.Asset==null||profile.Failed){SuppressStockItemVisual(_instance);return;}
   GameObject mount=null;MeshRenderer stock=null;
   try {
    // Held instances may be revived or inspected again; never duplicate a marker.
    foreach(var child in _instance.GetComponentsInChildren<Transform>(true)) {
     if(child.name!=profile.Mount)continue;
     var decoration=child.Find(profile.Marker);
     if(decoration){
      if(_purpose==BlockShape.MeshPurpose.Hold)SeaxHeldMotion.Bind(_instance,decoration.gameObject);
      BladeTassel.Add(decoration.gameObject,decoration.GetComponent<MeshRenderer>(),profile.Style,
       profile.Materials[0].shader,profile.Model.bounds,_purpose==BlockShape.MeshPurpose.Hold);
      return;
     }
    }
    if(!FindStockVisual(_instance,profile,out stock,out var position,out var rotation,out float scale)) {
     SuppressStockItemVisual(_instance);
     Warn(profile,"The original item mount could not be identified; its visuals were suppressed without changing the collider.");
     return;
    }
    // Build shared resources before touching any stock renderers.
    if(!EnsureAssets(profile)){SuppressStockItemVisual(_instance);return;}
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
    if(_purpose==BlockShape.MeshPurpose.Hold)SeaxHeldMotion.Bind(_instance,art);
    BladeTassel.Add(art,render,profile.Style,profile.Materials[0].shader,profile.Model.bounds,
      _purpose==BlockShape.MeshPurpose.Hold);
    mount.SetActive(true);
    // MeshRenderer disabling can affect animator-controlled components; use
    // only the drawing opt-out flag and leave all stock objects intact.
    stock.forceRenderingOff=true;
    if(profile.Seen.Add(_purpose))
     Debug.Log("[MaryBladeForge] custom visual mounted item="+profile.Id+" purpose="+_purpose+
       " materials="+profile.Materials.Length+" textures="+profile.Textures.Length+" shader="+profile.Materials[0].shader.name);

   } catch(Exception e) {
    if(mount) {
     mount.SetActive(false);
     UnityEngine.Object.Destroy(mount);
    }
    SuppressStockItemVisual(_instance);
    Warn(profile,e.Message);
   }
  }

  static void SuppressStockItemVisual(GameObject privateItemClone)
  {
   // The native item clone owns these renderers; never touch its outer
   // hands, animator, physics, or collider. In particular do not return
   // a null item model: vanilla dropped-item code dereferences it.
   foreach(var r in privateItemClone.GetComponentsInChildren<Renderer>(true))
    if(r)r.forceRenderingOff=true;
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
   if(profile.Model&&profile.Materials!=null&&profile.Textures!=null)return true;
   if(profile.Failed)return false;
   try {
    var shader=Shader.Find("Standard");
    if(!shader||!shader.isSupported)shader=Shader.Find("Universal Render Pipeline/Lit");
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
    profile.Model.RecalculateTangents();
    profile.Model.RecalculateBounds();
    profile.Model.UploadMeshData(true);
    profile.Textures=new Texture2D[profile.Asset.Surfaces.Length];
    profile.Materials=new Material[profile.Textures.Length];
    profile.NormalTextures=new Texture2D[profile.Textures.Length];
    profile.FinishTextures=new Texture2D[profile.Textures.Length];
    for(int i=0;i<profile.Materials.Length;i++) {
     var surface=profile.Asset.Surfaces[i];
     var m=new Material(shader){name="Mary BladeForge surface "+i};
     profile.Materials[i]=m;
     bool urp=m.HasProperty("_BaseMap"), standard=m.HasProperty("_MainTex");
     if(!urp&&!standard)throw new InvalidOperationException("Material has no supported base texture slot.");
     var bytes=BladeSurfaceArt.Albedo(profile.Style,i,surface.Metal,surface.R,surface.G,surface.B);
     var texture=new Texture2D(BladeSurfaceArt.Size,BladeSurfaceArt.Size,TextureFormat.RGBA32,true,false) {
      name=profile.Id+" custom albedo "+i,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4
     };
     profile.Textures[i]=texture;
     texture.LoadRawTextureData(bytes);texture.Apply(true,true);
     if(m.HasProperty("_Color"))m.SetColor("_Color",Color.white);
     if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",Color.white);
     if(standard)m.SetTexture("_MainTex",texture);
     if(urp)m.SetTexture("_BaseMap",texture);
     if(m.GetTexture(urp?"_BaseMap":"_MainTex")!=texture)throw new InvalidOperationException("Custom base texture binding failed.");
     if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",surface.Metal*.52f);
     if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",1f-surface.Rough);
     if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",1f-surface.Rough);
     if(m.HasProperty("_BumpMap")) {
      var n=MakeLinear(profile.Id+" intrinsic normal "+i,BladeSurfaceArt.Normal(profile.Style,i,surface.Metal));
      profile.NormalTextures[i]=n;
      m.SetTexture("_BumpMap",n);
      if(m.HasProperty("_BumpScale"))m.SetFloat("_BumpScale",1f);
      m.EnableKeyword("_NORMALMAP");
     }
     if(m.HasProperty("_MetallicGlossMap")) {
      var finish=MakeLinear(profile.Id+" intrinsic finish "+i,BladeSurfaceArt.Finish(profile.Style,i,surface.Metal,surface.Rough));
      profile.FinishTextures[i]=finish;
      m.SetTexture("_MetallicGlossMap",finish);
      if(standard&&!urp) m.EnableKeyword("_METALLICGLOSSMAP");
      if(urp) {
       if(m.HasProperty("_WorkflowMode"))m.SetFloat("_WorkflowMode",1f);
       m.EnableKeyword("_METALLICSPECGLOSSMAP");
       if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",1f);
      }
     }
    }
    return true;
   } catch(Exception e) {
    profile.Failed=true;
    if(profile.Model)UnityEngine.Object.Destroy(profile.Model);
    DropTextures(profile.Textures);
    DropTextures(profile.NormalTextures);
    DropTextures(profile.FinishTextures);
    if(profile.Materials!=null)foreach(var m in profile.Materials)if(m)UnityEngine.Object.Destroy(m);
    profile.Model=null;profile.Textures=null;profile.Materials=null;profile.NormalTextures=null;profile.FinishTextures=null;
    Warn(profile,e.Message);
    return false;
   }
  }
  static Texture2D MakeLinear(string name,byte[] bytes) {
   var tex=new Texture2D(BladeSurfaceArt.DetailSize,BladeSurfaceArt.DetailSize,TextureFormat.RGBA32,true,true) {
    name=name,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4
   };
   tex.LoadRawTextureData(bytes);tex.Apply(true,true);
   return tex;
  }
  static void DropTextures(Texture2D[] textures) {
   if(textures!=null)foreach(var t in textures)if(t)UnityEngine.Object.Destroy(t);
  }

 }
}
