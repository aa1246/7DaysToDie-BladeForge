using System;
using MaryBladeForge.Research;
internal static class SplitChecks {
    private static int count;
    static void Need(bool v) {if(!v)throw new Exception("Split check "+count); count++;}
    static void Main() {
        var a=new SplitPolicy();
        Need(a.TryPlan(1,false,true,60)==(0,0,0));
        Need(a.TryPlan(2,true,false,60)==(0,0,0));
        Need(a.TryPlan(2,true,true,60)==(0,0,0));
        Need(a.TryPlan(3,true,true,0)==(0,0,0));
        Need(a.TryPlan(4,true,true,60)==(42,18,1));
        Need(a.TryPlan(4,true,true,60)==(0,0,0));
        for(int i=1;i<=512;i++) {
            var v=a.TryPlan(4+i,true,true,i);
            Need(v.first+v.visualSecond==i && v.nativeTriggers==1 && v.visualSecond<=i);
        }
        var max=a.TryPlan(519,true,true,int.MaxValue);
        Need((long)max.first+max.visualSecond==int.MaxValue);
        Need(a.TryPlan(520,true,true,-1)==(0,0,0));
        Console.WriteLine(count+" isolated split assertions; production executes a single stock hit.");
    }
}
