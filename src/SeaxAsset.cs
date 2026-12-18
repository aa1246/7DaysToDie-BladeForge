using System;
using System.IO;
using System.Text;

namespace MaryBladeForge {
 internal sealed class SeaxAsset {
  internal sealed class Surface {
   internal byte R,G,B;
   internal float Metal,Rough;
   internal int[] Indices;
  }
  internal const int MaxVertices=24000;
  internal readonly float[] Vertices;
  internal readonly Surface[] Surfaces;
  internal readonly float Length;
  SeaxAsset(float[] vertices,Surface[] surfaces,float length) {
   Vertices=vertices;Surfaces=surfaces;Length=length;
  }
  internal static SeaxAsset Read(Stream stream) {
   if(stream==null||!stream.CanRead||!stream.CanSeek||stream.Length>12L+34L*MaxVertices+15L*8)
    throw new InvalidDataException("Fictional Seax art size.");
   using(var reader=new BinaryReader(stream,Encoding.UTF8,true)) {
    if(reader.ReadUInt32()!=0x3145534du)throw new InvalidDataException("Fictional Seax art header.");
    int count=reader.ReadInt32(), surfaces=reader.ReadInt32();
    if(count<3||count>MaxVertices||count%3!=0||surfaces!=8||
       stream.Length!=12L+34L*count+15L*surfaces)throw new InvalidDataException("Fictional Seax art counts.");
    var vertices=new float[count*8];
    float ymin=float.PositiveInfinity,ymax=float.NegativeInfinity;
    for(int v=0;v<count;v++) {
     int o=v*8;
     for(int k=0;k<8;k++) {
      float n=reader.ReadSingle();
      if(float.IsNaN(n)||float.IsInfinity(n)||Math.Abs(n)>8f)
       throw new InvalidDataException("Fictional Seax art coordinate.");
      vertices[o+k]=n;
     }
     ymin=Math.Min(ymin,vertices[o+1]);ymax=Math.Max(ymax,vertices[o+1]);
     float sq=vertices[o+3]*vertices[o+3]+vertices[o+4]*vertices[o+4]+vertices[o+5]*vertices[o+5];
     if(sq<.95f||sq>1.05f)throw new InvalidDataException("Fictional Seax art normal.");
    }
    if(ymin>=-.19f||ymax<=.45f||ymax-ymin>1.35f)throw new InvalidDataException("Fictional Seax art pivot.");
    var groups=new Surface[surfaces];
    var seen=new bool[count];int total=0;
    for(int i=0;i<surfaces;i++) {
     var s=new Surface{R=reader.ReadByte(),G=reader.ReadByte(),B=reader.ReadByte(),Metal=reader.ReadSingle(),Rough=reader.ReadSingle()};
     int n=reader.ReadInt32();
     if(n<3||n%3!=0||n>count-total||stream.Length-stream.Position<2L*n||
        !(s.Metal>=0&&s.Metal<=1&&s.Rough>=0&&s.Rough<=1))throw new InvalidDataException("Fictional Seax art surface.");
     s.Indices=new int[n];total+=n;
     for(int j=0;j<n;j++) {
      int v=reader.ReadUInt16();
      if(v>=count||seen[v])throw new InvalidDataException("Fictional Seax art index.");
      seen[v]=true;s.Indices[j]=v;
     }
     groups[i]=s;
    }
    if(total!=count||stream.Position!=stream.Length)throw new InvalidDataException("Fictional Seax art trailing data.");
    return new SeaxAsset(vertices,groups,ymax-ymin);
   }
  }
 }

 // Pure game-space framing rules for an existing visual mesh. No item,
 // controller, hitbox, hand, animation, or physics state enters this fitter.
 internal static class SeaxMountFit {
  internal static int LongestAxis(float x,float y,float z)=>x>=y&&x>=z?0:y>=z?1:2;
  internal static int BroadAxis(int along,float x,float y,float z)=>
   along==0?(y>=z?1:2):along==1?(x>=z?0:2):(x>=y?0:1);
  internal static bool Grip(float length,float broad,float depth,float pivot,float assetLength,out float fraction,out float direction,out float size) {
   fraction=direction=size=0;
   if(!(length>0&&broad>0&&depth>0&&length>=broad*2.5f&&broad>=depth*1.13f&&
        pivot>=-.18f&&pivot<=1.18f&&assetLength>=.64f&&assetLength<=1.35f))
    return false;
   // A central native pivot cannot tell us which way to face. Keep stock.
   if(pivot>.43f&&pivot<.57f)return false;
   direction=pivot<=.43f?1f:-1f;
   // The center of the graphic grip sits roughly a third of the way across the art.
   fraction=direction>0?.34f:.66f;
   size=length*.96f/assetLength;
   return true;
  }
 }
}
