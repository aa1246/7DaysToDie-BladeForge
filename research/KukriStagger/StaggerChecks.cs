using System;
using MaryBladeForge.Research;
internal static class StaggerChecks {
    static int count;
    static void Eq(int a,int b) {if(a!=b)throw new Exception("Stagger test "+count);count++;}
    static void Main(){
        var p=new StaggerPolicy();
        Eq(p.ConfirmedNpcHit(1,0,false,true,true,false,0),0);
        Eq(p.ConfirmedNpcHit(1,0,true,true,true,false,0),0);
        Eq(p.ConfirmedNpcHit(2,0,true,false,true,false,0),0);
        Eq(p.ConfirmedNpcHit(3,0,true,true,false,false,0),0);
        Eq(p.ConfirmedNpcHit(4,0,true,true,true,true,0),0);
        Eq(p.ConfirmedNpcHit(5,0,true,true,true,false,1),0);
        Eq(p.ConfirmedNpcHit(6,0,true,true,true,false,0),5);
        Eq(p.ConfirmedNpcHit(7,99,true,true,true,false,0),0);
        Eq(p.ConfirmedNpcHit(7,100,true,true,true,false,0),0);
        Eq(p.ConfirmedNpcHit(8,100,true,true,true,false,0),5);
        Eq(p.ConfirmedNpcHit(9,long.MaxValue,true,true,true,false,0),0);
        Eq(p.ConfirmedNpcHit(10,-1,true,true,true,false,0),0);
        Eq(new StaggerPolicy().ConfirmedNpcHit(1,101,true,true,true,false,0),5);
        Console.WriteLine(count+" isolated stagger checks (no live hook).");
    }
}
