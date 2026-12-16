using System;
using BladeForgeButcherResearch;
static class BleedDamageBoundaryChecks {
    public static int Run() {
        var k=new CutKey(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),1);
        int n=0;
        void C(bool same,string reason) {if(!same)throw new Exception(reason);n++;}
        BleedDamageBoundary Arm() {
            var p=new BleedFollowUp(k.World,32);
            p.ObserveHit(k,0,1,true,true,true,true);
            p.ObserveHit(k,1800,2,true,true,true,true);
            return new BleedDamageBoundary(p);
        }
        for(int power=1;power<=64;power++) {
            var expected=power+Math.Min(power/2,6);
            C(Arm().ComputeNativeStrength(k,2000,1,power,true,true,0f,power+.25f,false)==expected,"no incoming remainder");
            C(Arm().ComputeNativeStrength(k,2000,1,power,true,true,.75f,power-.5f,true)==expected,"same episode carry");
            var denied=Arm();
            C(denied.ComputeNativeStrength(k,2000,1,power,true,true,.75f,power-.5f,false)==power,"unproven carry");
            C(denied.ComputeNativeStrength(k,2001,2,power,true,true,0,power,false)==power,"no second tick compensation");
        }
        foreach (var carry in new[]{float.NaN,float.NegativeInfinity,float.PositiveInfinity,-.5f,1f}) {
            C(Arm().ComputeNativeStrength(k,2000,1,12,true,true,carry,12f,true)==12,"invalid remainder");
        }
        foreach (var component in new[]{float.NaN,float.NegativeInfinity,float.PositiveInfinity,-.5f,0f,13.3f}) {
            C(Arm().ComputeNativeStrength(k,2000,1,12,true,true,0,component,false)==12,"no exact stock amount");
        }
        var obj=Arm();
        C(obj.ComputeNativeStrength(k,2000,1,12,false,true,0,12f,false)==12,"remote replay");
        C(obj.ComputeNativeStrength(k,2000,1,12,true,false,0,12f,false)==12,"not current native object");
        C(obj.ComputeNativeStrength(k,2000,1,0,true,true,0,.99f,false)==0,"still not a positive tick");
        C(obj.ComputeNativeStrength(k,2000,1,12,true,true,0,12f,false)==18,"legitimate tick");
        C(obj.ComputeNativeStrength(k,2000,1,12,true,true,0,12f,false)==12,"duplicate");
        C(Arm().ComputeNativeStrength(k,2000,1,int.MaxValue,true,true,0,int.MaxValue,false)==int.MaxValue,"overflow blocked");
        return n;
    }
}
