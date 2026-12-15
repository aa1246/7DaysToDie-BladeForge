using System;
using System.IO;
using System.Linq;
using MaryBladeForge;

static class SeaxAssetTests {
 static int checks;
 static void Ok(bool ok) {
  if(!ok)throw new Exception("Failed asset validation at check "+checks);
  checks++;
 }
 static bool Fails(byte[] data) {
  try{using(var stream=new MemoryStream(data))SeaxAsset.Read(stream);return false;}
  catch(InvalidDataException){return true;}catch(EndOfStreamException){return true;}
 }
 static void Main(string[] args) {
  byte[] bytes=File.ReadAllBytes(args[0]);
  SeaxAsset asset;
  using(var stream=new MemoryStream(bytes))asset=SeaxAsset.Read(stream);
  Ok(asset.Surfaces.Length==8);
  Ok(asset.Vertices.Length/8==3336);
  Ok(asset.Surfaces.Sum(s=>s.Indices.Length)==3336);
  Ok(asset.Length>1f&&asset.Length<1.1f);
  foreach(var v in asset.Vertices)Ok(!float.IsNaN(v)&&!float.IsInfinity(v));
  foreach(var s in asset.Surfaces)Ok(s.Indices.Length>=3 && s.Indices.Length%3==0);
  Ok(Fails(Array.Empty<byte>()));
  Ok(Fails(bytes.Take(bytes.Length-1).ToArray()));
  Ok(Fails(bytes.Concat(new[]{(byte)0}).ToArray()));
  var broken=(byte[])bytes.Clone();broken[0]=42;Ok(Fails(broken));
  broken=(byte[])bytes.Clone();Buffer.BlockCopy(BitConverter.GetBytes(float.NaN),0,broken,12,4);Ok(Fails(broken));
  broken=(byte[])bytes.Clone();broken[broken.Length-1]=255;Ok(Fails(broken));
  broken=(byte[])bytes.Clone();broken[broken.Length-2]=broken[broken.Length-4];broken[broken.Length-1]=broken[broken.Length-3];Ok(Fails(broken));
  Ok(SeaxMountFit.LongestAxis(1,3,2)==1);
  Ok(SeaxMountFit.BroadAxis(1,1,3,2)==2);
  Ok(SeaxMountFit.Grip(1f,.25f,.1f,.22f,1.03f,out float low,out float fy,out float scale)&&fy==1&&low<.5f&&scale<1f);
  Ok(SeaxMountFit.Grip(1f,.25f,.1f,.77f,1.03f,out float high,out float by,out _)&&by==-1&&high>.5f);
  Ok(!SeaxMountFit.Grip(1f,.25f,.1f,.50f,1.03f,out _,out _,out _));
  Ok(!SeaxMountFit.Grip(1f,.75f,.1f,.22f,1.03f,out _,out _,out _));
  Ok(!SeaxMountFit.Grip(1f,.25f,.24f,.22f,1.03f,out _,out _,out _));
  Ok(!SeaxMountFit.Grip(1f,.25f,.1f,1.8f,1.03f,out _,out _,out _));
  Ok(!SeaxMountFit.Grip(1f,.25f,.1f,float.NaN,1.03f,out _,out _,out _));
  Console.WriteLine("Seax art data and game-space fit: "+checks+" assertions.");
 }
}
