using System;
using System.IO;
using System.Linq;
using MaryBladeForge;

internal static class Stage2ArtChecks {
    private static int checks;
    private static void Need(bool pass) {
        if (!pass) throw new InvalidOperationException("Failure at check " + (checks + 1));
        checks++;
    }
    private static void Main(string[] paths) {
        using var a=File.OpenRead(paths[0]);
        using var b=File.OpenRead(paths[1]);
        var seax=SeaxAsset.Read(a);
        var tanto=SeaxAsset.Read(b);
        Need(seax.Vertices.Length/8==3336);
        Need(tanto.Vertices.Length/8==3234);
        Need(tanto.Surfaces.Length==8 && seax.Surfaces.Length==8);
        Need(tanto.Surfaces.Sum(x=>x.Indices.Length)==3234);
        Need(SeaxPose.Duration(false)==.29 && SeaxPose.Duration(true)==.54);
        Need(SeaxPose.Duration(false,true)<SeaxPose.Duration(false));
        Need(SeaxPose.Duration(true,true)<SeaxPose.Duration(true));
        var seaxFirst=SeaxPose.Evaluate(false,.29*.20);
        Need(Math.Abs(seaxFirst.Roll+1.8)<1e-8 && Math.Abs(seaxFirst.Tilt-.6)<1e-8);
        foreach(bool shortKnife in new[]{false,true})
        foreach(bool heavy in new[]{false,true}) {
            var duration=SeaxPose.Duration(heavy,shortKnife);
            Need(SeaxPose.Evaluate(heavy,0,shortKnife).Roll==0);
            Need(SeaxPose.Evaluate(heavy,duration,shortKnife).Tilt==0);
            Need(SeaxPose.Evaluate(heavy,-1,shortKnife).Roll==0);
            Need(SeaxPose.Evaluate(heavy,double.NaN,shortKnife).Roll==0);
            Need(SeaxPose.Evaluate(heavy,double.PositiveInfinity,shortKnife).Roll==0);
            var sawNeg=false; var sawPos=false;
            for(int i=0;i<=500;i++) {
                var pose=SeaxPose.Evaluate(heavy,duration*i/500,shortKnife);
                Need(Math.Abs(pose.Roll)<7 && Math.Abs(pose.Tilt)<3 && pose.T>=0 && pose.T<=1);
                sawNeg|=pose.Roll<-.1;sawPos|=pose.Roll>.1;
            }
            Need(sawNeg&&sawPos);
        }
        Console.WriteLine(checks+" Stage 2 geometry/pose assertions (no Unity runtime).");
    }
}
