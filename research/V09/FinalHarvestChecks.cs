using System;
using System.Threading.Tasks;
using BladeForgeButcherResearch;
static class FinalHarvestChecks {
 static int n;
 static void C(bool a,string label){if(!a)throw new Exception(label);n++;}
 static StockHarvest H(int id=1,long instance=1,long qty=5)=>new(1,id,instance,1,true,true,true,true,true,true,qty);
 static FinalHarvest New(){var x=new FinalHarvest(4);C(x.Start(1,true),"start");return x;}
 static void Main(){
   for(int x=1;x<200;x++){
     var b=New(); long before=x;var r=H(1,1,before);
     C(b.OriginalOrAdjusted(r)==before+Math.Min(3,Math.Max(1,(x*2)/5)),"payout once");
     C(b.OriginalOrAdjusted(r with{FinalPayout=2})==before,"same corpse different callback");
   }
   var p=New();var h=H();
   foreach(var bad in new[]{h with{Confirmed=false},h with{Original=false},h with{Terminal=false},h with{IntactWild=false},
       h with{RawMeat=false},h with{FinalPayout=0},h with{World=2},h with{Instance=0},h with{StockCount=0}})
     C(p.OriginalOrAdjusted(bad)==bad.StockCount,"unknown does not adjust");
   C(p.OriginalOrAdjusted(h)==7,"known payout still works");
   C(p.OriginalOrAdjusted(H(1,2))==7,"reused numeric id new physical instance");
   C(p.OriginalOrAdjusted(H(2,1) with{Learned=false})==5,"unread original only");
   C(p.OriginalOrAdjusted(H(2,1))==5,"later reader can't add to completed payout");
   C(p.OriginalOrAdjusted(H(3,1,long.MaxValue))==long.MaxValue,"overflow no increase");
   C(p.Start(2,true),"reset");C(p.OriginalOrAdjusted(h)==5,"stale world");
   C(p.OriginalOrAdjusted(h with{World=2})==7,"same id new world");
   var r1=New();long outputA=0,outputB=0;
   Parallel.Invoke(()=>outputA=r1.OriginalOrAdjusted(h),()=>outputB=r1.OriginalOrAdjusted(h));
   C((outputA==7 && outputB==5)||(outputA==5 && outputB==7),"overlap at most one bonus");
   for(int j=2;j<=4;j++)C(r1.OriginalOrAdjusted(H(j))==7,"bounded fill");
   C(r1.OriginalOrAdjusted(H(5))==5,"bounded cap returns stock and never forgets earlier corpses");
   Console.WriteLine($"{n} final native-aggregate proposal assertions passed.");
 }
}
