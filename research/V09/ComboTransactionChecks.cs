using System;
using BladeForgeButcherResearch;
internal static class ComboTransactionChecks {
    static readonly Guid W=Guid.NewGuid(),A=Guid.NewGuid(), Z=Guid.NewGuid(), Other=Guid.NewGuid();
    static int n;
    static void C(bool b,string s){if(!b)throw new Exception(s);n++;}
    static ComboTransaction.Ticket Plan(ComboTransaction p,long i,long t,bool heavy=false,int power=30,
        int b=30,int bp=0,Guid? target=null,bool primary=true,bool authority=true)=>
        p.Plan(W,A,target??Z,i,t,heavy,power,b,bp,authority,true,true,true,primary);
    static ComboTransaction Ready(long gap=2500) {
        var p=new ComboTransaction(W,4,10);
        C(p.Finish(Plan(p,1,0),true,3),"first");
        C(p.Finish(Plan(p,2,gap),true,3),"second");
        return p;
    }
    static void Main() {
        C(Plan(Ready(),3,4500,true).Strength==36,"inclusive windows");
        C(Plan(Ready(),3,4501,true).Strength==30,"follow expired");
        C(Plan(Ready(2501),3,3500,true).Strength==30,"pair expired");
        C(Plan(Ready(),3,3500,true,target:Other).Strength==30,"not another target");
        C(Plan(Ready(),3,3500,true,33,30,1000).Strength==37,"stacked cap");
        C(Plan(Ready(),3,3500,true,40,30,0).Strength==40,"do not extend an already exceeded cap");
        C(Plan(Ready(),3,3500,true,2,3)==null,"invalid base");
        var p=Ready();
        C(Plan(p,3,3000,true,primary:false)==null,"graze/sweep");
        C(Plan(p,3,3000,true,authority:false)==null,"client replay");
        var first=Plan(p,3,3000,true);C(first.Strength==36,"one preview");
        C(Plan(p,3,3000,true)==null,"same serial");
        C(Plan(p,4,3000,true)==null,"nested call cannot share transaction");
        C(!p.Finish(first,true,0),"immune does not consume pair");
        var second=Plan(p,5,3100,true);C(second.Strength==36&&p.Finish(second,true,1),"confirmed original call consumes pair");
        C(!p.Finish(second,true,1),"cannot finish twice");
        C(p.Finish(Plan(p,6,8500),true,1)&&p.Finish(Plan(p,7,8999),true,1),"rearm during cooldown");
        C(p.Finish(Plan(p,8,9000,true),true,1),"normal heavy");
        C(p.Finish(Plan(p,9,9001),true,1)&&p.Finish(Plan(p,10,9100),true,1),"new pair");
        C(Plan(p,11,9100,true).Strength==36,"cooldown inclusive");
        for(int b=1;b<=100;b++)for(int conditional=0;conditional<=30;conditional++){
            int existing=b*conditional/100;
            var t=Plan(Ready(),3,3000,true,b+existing,b,conditional*100);
            int expected=Math.Max(0,Math.Min(b*(Math.Max(0,Math.Min(20,25-conditional)))/100,b/4-existing));
            C(t.Extra==expected,"integer cap "+b+"/"+conditional);
        }
        Console.WriteLine("Completed "+n+" combo transaction assertions.");
    }
}
