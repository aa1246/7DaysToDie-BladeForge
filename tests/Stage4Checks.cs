using System;
using System.IO;
using System.Linq;
using MaryBladeForge;
internal static class Stage4Checks {
    static int count;
    static void Need(bool pass) {
        if(!pass) throw new InvalidOperationException("Stage 4 assertion " + (count+1));
        count++;
    }
    static void Main(string[] args) {
        using var model=File.OpenRead(args[0]);
        var art=SeaxAsset.Read(model);
        Need(art.Surfaces.Length==8);
        Need(art.Surfaces.Sum(s=>s.Indices.Length)==820*3);
        foreach(var heavy in new[]{false,true}) {
            var period=SeaxPose.Duration(heavy,false,false,true);
            Need(period>SeaxPose.Duration(heavy) && period<SeaxPose.Duration(heavy,false,true));
            Need(SeaxPose.Evaluate(heavy,-.2,false,false,true).Roll==0);
            Need(SeaxPose.Evaluate(heavy,period,false,false,true).Roll==0);
            Need(SeaxPose.Evaluate(heavy,double.NaN,false,false,true).Tilt==0);
            double min=0,max=0;
            for(int i=0;i<=500;i++){
                var sample=SeaxPose.Evaluate(heavy,period*i/500,false,false,true);
                Need(Math.Abs(sample.Roll)<7 && Math.Abs(sample.Tilt)<3 && sample.T>=0 && sample.T<=1);
                min=Math.Min(min,sample.Roll); max=Math.Max(max,sample.Roll);
            }
            Need(min<-1 && max>3);
        }
        Console.WriteLine(count+" Stage 4 geometry and visual-motion assertions (no Unity runtime).");
    }
}
