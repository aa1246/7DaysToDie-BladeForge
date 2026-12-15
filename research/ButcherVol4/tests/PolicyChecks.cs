using System;
using System.Collections.Generic;
using MaryBladeForge.CorpseRewards;

public static class PolicyChecks
{
    static int checks;
    static void Check(bool ok){if(!ok)throw new Exception("Check "+checks);checks++;}
    sealed class Ledger:IClaimOutbox{
        public readonly Dictionary<CorpseKey,Claim> Pending=new Dictionary<CorpseKey,Claim>();
        public readonly HashSet<CorpseKey> Done=new HashSet<CorpseKey>();
        public bool FailAck;
        public bool TryStage(Claim c){if(Pending.ContainsKey(c.Key)||Done.Contains(c.Key))return false;Pending.Add(c.Key,c);return true;}
        public Claim GetPending(CorpseKey k)=>Pending.TryGetValue(k,out var c)?c:null;
        public void MarkGranted(CorpseKey k,string receipt){
            if(FailAck)throw new Exception("simulated process stop between grant and acknowledgment");
            if(GetPending(k)?.Receipt==receipt){Pending.Remove(k);Done.Add(k);}
        }
    }
    sealed class Sink:IIdempotentGrant{
        readonly HashSet<string> Receipts=new HashSet<string>();
        public int Grants, Meat, Fat, Leather;
        public bool Busy;
        public GrantResult CommitOnce(Claim c){
            if(Busy)return GrantResult.Deferred;
            if(!Receipts.Add(c.Receipt))return GrantResult.AlreadyApplied;
            Grants++;Meat+=c.Bonus.RottenMeat;Fat+=c.Bonus.AnimalFat;Leather+=c.Bonus.Leather;
            return GrantResult.Applied;
        }
    }
    public static void Main(){
        Check(BonusRoller.SelectBandValue(0,0)==1);Check(BonusRoller.SelectBandValue(79,2)==3);
        Check(BonusRoller.SelectBandValue(80,0)==4);Check(BonusRoller.SelectBandValue(96,2)==6);
        Check(BonusRoller.SelectBandValue(97,0)==7);Check(BonusRoller.SelectBandValue(99,3)==10);
        var save=Guid.Parse("00000000-0000-0000-0000-000000000001");
        var corpse=Guid.Parse("00000000-0000-0000-0000-000000000002");
        var k=new CorpseKey(save,corpse);
        var secret=new byte[32]; for(int i=0;i<secret.Length;i++)secret[i]=(byte)(i+7);
        using var roll=new BonusRoller(secret);
        using var again=new BonusRoller(secret);
        var fixedRoll=roll.Roll(k);var b2=again.Roll(k);
        Check(fixedRoll.IsValid && fixedRoll.RottenMeat==b2.RottenMeat && fixedRoll.AnimalFat==b2.AnimalFat && fixedRoll.Leather==b2.Leather);
        var ledger=new Ledger();var sink=new Sink();
        var kill=new VerifiedEvent(k,"player-1",HostEvent.ConfirmedFreshCorpseSalvage,true);
        var harvest=new VerifiedEvent(k,"player-2",HostEvent.ConfirmedOrdinaryHarvest,true);
        Check(!new RewardService(save,roll,ledger,sink).Stage(kill));
        var host=new RewardService(save,roll,ledger,sink,true);
        Check(!host.Stage(new VerifiedEvent(k,"player-1",HostEvent.ConfirmedFreshCorpseSalvage,false)));
        Check(!host.Stage(new VerifiedEvent(new CorpseKey(Guid.NewGuid(),corpse),"player-1",HostEvent.ConfirmedFreshCorpseSalvage,true)));
        Check(!host.Stage(new VerifiedEvent(k,"",HostEvent.ConfirmedFreshCorpseSalvage,true)));
        Check(!host.Stage(new VerifiedEvent(k,"player-1",(HostEvent)0,true)));
        Check(host.Stage(kill) && !host.Stage(harvest) && ledger.GetPending(k).Recipient=="player-1");
        sink.Busy=true;Check(!host.Deliver(k) && sink.Grants==0 && ledger.GetPending(k)!=null);
        sink.Busy=false;ledger.FailAck=true;try{host.Deliver(k);throw new InvalidOperationException();}catch(Exception e){Check(e.Message.StartsWith("simulated"));}
        Check(sink.Grants==1 && ledger.GetPending(k)!=null);
        ledger.FailAck=false;
        var restarted=new RewardService(save,again,ledger,sink,true);
        Check(restarted.Deliver(k) && !restarted.Deliver(k) && !restarted.Stage(harvest));
        Check(sink.Grants==1 && sink.Meat==fixedRoll.RottenMeat && sink.Fat==fixedRoll.AnimalFat && sink.Leather==fixedRoll.Leather);
        var aged=new CorpseKey(save,Guid.Parse("00000000-0000-0000-0000-000000000003"));
        Check(host.Stage(new VerifiedEvent(aged,"player-2",HostEvent.ConfirmedOrdinaryHarvest,true)));
        Check(!host.Stage(new VerifiedEvent(aged,"player-3",HostEvent.ConfirmedFreshCorpseSalvage,true)));
        Check(host.Deliver(aged) && sink.Grants==2);
        int [,] bands=new int[3,3];
        int distinct=0; const int n=10000;
        for(int i=1;i<=n;i++){
            var x=roll.Roll(new CorpseKey(save,new Guid(i,0,0,new byte[8])));
            if(!x.IsValid)throw new Exception("outside band");
            int[] values={x.RottenMeat,x.AnimalFat,x.Leather};
            if(values[0]!=values[1] || values[1]!=values[2])distinct++;
            for(int m=0;m<3;m++)bands[m,values[m]<=3?0:values[m]<=6?1:2]++;
        }
        Check(distinct>8000);
        for(int m=0;m<3;m++){Check(Math.Abs(bands[m,0]-.80*n)<250);Check(Math.Abs(bands[m,1]-.17*n)<250);Check(Math.Abs(bands[m,2]-.03*n)<100);}
        Console.WriteLine(checks+" reward-policy and outbox simulation assertions passed; 30,000 deterministic samples."); 
    }
}
