using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using BladeForgeButcherResearch;
static class CorpseSettlementChecks
{
    sealed class FakePersistent:ServerCorpseSettlement.IOnce
    {
        public readonly ConcurrentDictionary<CorpseKey,(Guid,HarvestReward)> Journal=new();
        public bool Commit(CorpseKey k,Guid a,HarvestReward v)=>Journal.TryAdd(k,(a,v));
    }
    static void Main()
    {
        int n=0;
        void C(bool value,string why){if(!value)throw new Exception(why);n++;}
        var w=Guid.NewGuid();var a=Guid.NewGuid();var b=Guid.NewGuid();var j=new FakePersistent();
        var service=new ServerCorpseSettlement(w,96);
        CorpseKey Register(bool wild){
            var k=new CorpseKey(w,Guid.NewGuid());C(service.ObserveNewCorpse(k,true,true,wild),"register");return k;
        }
        var k=Register(true);
        C(!service.ObserveNewCorpse(k,true,true,true),"same corpse cannot restart");
        C(!service.ObserveStockAction(k,1,a,100,false),"client input ignored");
        C(service.ObserveStockAction(k,1,a,2,true),"first action counted");
        C(!service.ObserveStockAction(k,1,a,2,true),"replay not counted");
        C(!service.Finish(k,1,a,true,false,true,true,()=>1,j),"not a terminal action");
        C(service.ObserveStockAction(k,2,a,4,true),"multiple payouts aggregated");
        int index=0;var rolls=new[]{1,5,10};
        C(service.Finish(k,2,a,true,true,true,true,()=>rolls[index++],j),"both rewards in one transaction");
        C(j.Journal[k]==(a,new HarvestReward(2,1,5,10)),"real aggregate matches independent rolls");
        C(!service.Finish(k,2,b,true,true,true,true,()=>9,j),"second player cannot replay");
        var reload=new ServerCorpseSettlement(w,2);
        C(reload.ObserveNewCorpse(k,true,true,true)&&reload.ObserveStockAction(k,1,b,8,true),"simulate process reload");
        C(!reload.Finish(k,1,b,true,true,true,true,()=>10,j),"durable unique claim wins despite recreated process");
        k=Register(false);C(service.ObserveStockAction(k,1,b,0,true),"no vanilla payout yet");
        C(service.Finish(k,1,b,true,true,true,true,()=>10,j),"fresh zombie with no vanilla meat");
        C(j.Journal[k]==(b,new HarvestReward(0,10,10,10)),"fresh zombie material caps");
        k=Register(true);C(service.ObserveStockAction(k,1,a,6,true)&&service.ObserveStockAction(k,2,b,6,true),"shared corpse");
        C(service.Finish(k,2,b,true,true,true,true,()=>1,j),"shared corpse only Vol.4");
        C(j.Journal[k]==(b,new HarvestReward(0,1,1,1)),"intact attribution not invented");
        k=Register(true);C(!service.ObserveStockAction(k,2,a,8,true),"lost actor event");
        C(!service.Finish(k,2,a,true,true,true,false,()=>2,j),"missing stock history blocks Vol.3");
        k=Register(false);C(service.ObserveStockAction(k,1,b,0,true),"stock or zero");
        C(!service.Finish(k,1,b,true,true,false,true,()=>11,j)&&!j.Journal.ContainsKey(k),"invalid RNG rejects entire material batch");
        for(int i=0;i<32;i++){
            k=Register(false);C(service.ObserveStockAction(k,1,b,0,true),"race preparation");
            int[] wins=new int[16];
            Parallel.For(0,wins.Length,s=>wins[s]=service.Finish(k,1,b,true,true,false,true,()=>1,j)?1:0);
            int total=0;foreach(var x in wins)total+=x;C(total==1,"exactly one concurrent settlement");
        }
        Console.WriteLine($"{n} corpse transaction assertions passed.");
    }
}
