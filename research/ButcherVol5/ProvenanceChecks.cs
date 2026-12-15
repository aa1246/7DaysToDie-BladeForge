using System;
using System.Threading;
internal static class ProvenanceChecks
{
    static void Must(bool v,string label){if(!v)throw new Exception(label);}
    static void Main(){
        int checkedCases=0;
        var p=new MeleeProvenance();
        object actor=new(), victim=new(), attack=new(), source=new(), other=new();
        for(int mask=0;mask<8192;mask++){
            bool B(int i)=>(mask&(1<<i))!=0;
            var f=p.Open(actor,victim,attack,B(0),B(1),B(2),!B(3),B(4));
            if(f!=null){
                if(!B(5))p.Open(actor,victim,attack,true,true,true,false,true);
                p.ObserveDamage(f,B(6)?actor:other,B(7)?victim:other,B(8)?attack:other,
                    source,B(9));
                if(!B(10))p.ObserveDamage(f,actor,victim,attack,source,true);
            }
            bool resolved=p.Close(f,actor,victim,B(11)?source:other,B(12),true);
            Must(resolved==(mask==8191),"correlation matrix "+mask);
            Must(!p.Close(f,actor,victim,source,true,true),"no duplicate");
            checkedCases++;
        }
        var x=p.Open(actor,victim,attack,true,true,true,false,true);
        Must(p.ObserveDamage(x,actor,victim,attack,source,true),"native source");
        Must(!p.Close(x,actor,victim,source,true,false),"callback must finish synchronously");
        x=p.Open(actor,victim,attack,true,true,true,false,true);p.Abort(x);
        Must(!p.Close(x,actor,victim,source,true,true),"exception clears scope");
        bool accepted=true;
        var thread=new Thread(()=>accepted=p.Open(actor,victim,attack,true,true,true,false,true)!=null);
        thread.Start();thread.Join();Must(!accepted,"off main thread");
        x=p.Open(actor,victim,attack,true,true,true,false,true);
        Must(!p.ObserveDamage(x,actor,victim,attack,null,true),"no source token");
        Must(!p.Close(x,actor,victim,source,true,true),"unproved source never pays");
        Console.WriteLine($"Passed {checkedCases} causal-provenance combinations and explicit repeat/async/abort/thread cases.");
    }
}
