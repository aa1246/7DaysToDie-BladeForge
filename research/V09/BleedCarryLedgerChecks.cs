using System;
using BladeForgeButcherResearch;
static class BleedCarryLedgerChecks
{
    internal static int Run()
    {
        int n=0;
        void C(bool value,string name){if(!value)throw new Exception(name);n++;}
        var cut=new CutKey(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),1);
        var next=cut with{BleedInstance=2};
        var ledger=new BleedCarryLedger();
        var stats=new object();
        C(ledger.Observe(stats,1,0f,.5f,.5f,0,cut)==true,"own fractional non-damage store");
        C(ledger.Observe(stats,2,.5f,.25f,.75f,1,cut)==true,"same source across two frames");
        C(ledger.Observe(stats,3,.25f,.5f,.25f,0,null)!=true,"non-bleed write invalidates owner");
        C(ledger.Observe(stats,4,.5f,.25f,.75f,1,cut)!=true,"do not inherit an unknown source");
        C(ledger.Observe(stats,5,0,.75f,1.75f,1,cut)==true,"native zero remainder resets");
        C(ledger.Observe(stats,6,.75f,.25f,.5f,1,next)!=true,"new BuffValue episode is not previous owner");
        C(ledger.Observe(stats,6,0,.5f,.5f,0,cut)==null,"duplicate cannot reset guard");
        C(ledger.Observe(stats,7,.25f,0,.75f,1,next)!=true,"uncertain old remainder consumed without award");
        C(ledger.Observe(stats,8,0,.5f,.5f,0,next)==true,"new episode now starts clean");
        C(ledger.Observe(stats,10,.5f,.25f,.75f,1,next)!=true,"missed writer between stamps");
        C(ledger.Observe(new object(),11,.5f,.25f,.75f,1,next)!=true,"other stat instance never inherits carry");
        C(ledger.Observe(stats,11,0,.125f,.75f,0,next)!=true,"observed field doesn't match stock arithmetic");
        C(ledger.Observe(stats,12,float.NaN,.5f,1.5f,1,cut)!=true,"invalid incoming float");
        C(ledger.Observe(stats,13,0,float.PositiveInfinity,float.MaxValue,1,cut)!=true,"invalid output float");
        var target=new object();
        var planner=new BleedFollowUp(cut.World,8);
        var coupled=new BleedStoreAdapter(planner);
        void Arm(long t,long id) {
            planner.ObserveHit(cut,t,id,true,true,true,true);
            planner.ObserveHit(cut,t+1,id+1,true,true,true,true);
        }
        Arm(100,1);
        C(coupled.ArgumentAtNativeStore(target,1,cut,104,0,0,.75f,.75f,true)==0,"track native fraction before a positive tick");
        C(coupled.ArgumentAtNativeStore(target,2,cut,105,6,.75f,.25f,5.5f,true)==9,"single original argument receives bonus");
        Arm(4200,3);
        C(coupled.ArgumentAtNativeStore(target,3,null,4205,0,.25f,.75f,.5f,true)==0,"foreign native writer");
        C(coupled.ArgumentAtNativeStore(target,4,cut,4206,6,.75f,.25f,5.5f,true)==6,"mixed native write does not enhance damage");
        C(coupled.ArgumentAtNativeStore(target,5,cut,4207,6,0,.25f,6.25f,true)==6,"no delayed compensation");
        return n;
    }
}
