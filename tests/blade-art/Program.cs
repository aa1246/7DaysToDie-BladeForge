using MaryBladeForge;
using System.Security.Cryptography;
var models=new HashSet<string>();
var geometry=new HashSet<string>();
var textures=new HashSet<string>();
var poses=new HashSet<string>();
var normals=new HashSet<string>();
var finishes=new HashSet<string>();
int n=0;
void Check(bool condition){if(!condition)throw new InvalidDataException("Art check "+n);n++;}
string[] work={"Seax","Tanto","ClearingMachete","Bowie","Kukri","Tang","Arcback","Sawback","Broadcleaver"};
for(int k=0;k<work.Length;k++)
{
    var file=Path.Combine(args[0],work[k]+".mse");
    byte[] bytes=File.ReadAllBytes(file);
    Check(models.Add(Convert.ToHexString(SHA256.HashData(bytes))));
    using var content=new MemoryStream(bytes);var art=SeaxAsset.Read(content);
    Check(art.Surfaces.Length==8);Check(art.Length>=.64f&&art.Length<=1.35f);
    var vertexCount=art.Vertices.Length/8;
    Check(vertexCount>=8000&&vertexCount<=SeaxAsset.MaxVertices);
    Check(art.Surfaces.Sum(x=>x.Indices.Length)==vertexCount);
    var positions=art.Vertices.Where((_,index)=>index%8<3).ToArray();
    byte[] coordinates=new byte[positions.Length*sizeof(float)];
    Buffer.BlockCopy(positions,0,coordinates,0,coordinates.Length);
    Check(geometry.Add(Convert.ToHexString(SHA256.HashData(coordinates))));
    for(int i=0;i<8;i++)
    {
        var a=art.Surfaces[i];var map=BladeSurfaceArt.Albedo(k,i,a.Metal,a.R,a.G,a.B);
        Check(map.Length==256*256*4);
        Check(textures.Add(Convert.ToHexString(SHA256.HashData(map))));
        int nonOpaque=0,variation=0;
        for(int px=0;px<map.Length;px+=4){if(map[px+3]!=255)nonOpaque++;if(map[px]!=map[0])variation++;}
        Check(nonOpaque==0&&variation>4000);
        Check(map.SequenceEqual(BladeSurfaceArt.Albedo(k,i,a.Metal,a.R,a.G,a.B)));
        var normal=BladeSurfaceArt.Normal(k,i,a.Metal);
        var finish=BladeSurfaceArt.Finish(k,i,a.Metal,a.Rough);
        Check(normal.Length==128*128*4&&finish.Length==128*128*4);
        Check(normal.Where((_,j)=>j%4==3).All(x=>x==255));
        Check(normal.Where((_,j)=>j%4==2).All(x=>x>196));
        Check(normals.Add(Convert.ToHexString(SHA256.HashData(normal))));
        Check(finish.Where((_,j)=>j%4==3).Distinct().Count()>3);
        // Finish maps are allowed to agree on surfaces with the same physical settings.
        finishes.Add(Convert.ToHexString(SHA256.HashData(finish)));
    }
    foreach(var heavy in new[]{false,true})
    {
        double duration=SeaxPose.Duration(heavy,k);
        string marker="";
        for(int j=0;j<=1000;j++)
        {
            var key=SeaxPose.Evaluate(heavy,j*duration/1000,k);
            if(k<6) {
                var legacy=SeaxPose.Evaluate(heavy,j*duration/1000,k==1,k==2,k==3,k==4,k==5);
                Check(legacy.Roll==key.Roll && legacy.Tilt==key.Tilt);
            }
            Check(Math.Abs(key.Roll)<7&&Math.Abs(key.Tilt)<3);
            if(j==0||j==1000)Check(Math.Abs(key.Roll)+Math.Abs(key.Tilt)<.0000001);
            marker+=key.Roll.ToString("f3",System.Globalization.CultureInfo.InvariantCulture)+",";
        }
        Check(poses.Add(marker));
    }
    foreach(int mode in new[]{0,1,2})
    {
        var invalid=(byte[])bytes.Clone();
        if(mode==0)invalid[0]^=255;
        else if(mode==1)BitConverter.GetBytes(int.MaxValue).CopyTo(invalid,4);
        else BitConverter.GetBytes(float.NaN).CopyTo(invalid,12);
        try{SeaxAsset.Read(new MemoryStream(invalid));Check(false);}
        catch(InvalidDataException){n++;}
    }
}
Check(models.Count==9&&geometry.Count==9&&textures.Count==72&&poses.Count==18&&normals.Count==72&&finishes.Count>=60);
Console.WriteLine($"{n} offline art assertions: nine distinct meshes, legacy generator regression, eighteen light/heavy pose curves. Unity was not started.");
