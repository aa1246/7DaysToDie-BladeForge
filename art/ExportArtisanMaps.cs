using System;
using System.IO;
using MaryBladeForge;
static class ExportArtisanMaps
{
    static void Main(string[] args)
    {
        string[] names={"Seax","Tanto","ClearingMachete","Bowie","Kukri","Tang","Arcback","Sawback","Broadcleaver"};
        Directory.CreateDirectory(args[1]);
        for(int k=0;k<names.Length;k++)
        {
            using var stream=File.OpenRead(Path.Combine(args[0],names[k]+".mse"));
            var mesh=SeaxAsset.Read(stream);
            for(int p=0;p<mesh.Surfaces.Length;p++)
            {
                var surf=mesh.Surfaces[p];var file=Path.Combine(args[1],names[k]+"_"+p+"_");
                File.WriteAllBytes(file+"albedo.rgba",BladeSurfaceArt.Albedo(k,p,surf.Metal,surf.R,surf.G,surf.B));
                File.WriteAllBytes(file+"normal.rgba",BladeSurfaceArt.Normal(k,p,surf.Metal));
                File.WriteAllBytes(file+"finish.rgba",BladeSurfaceArt.Finish(k,p,surf.Metal,surf.Rough));
            }
        }
    }
}
