using System;
using BladeForgeButcherResearch;
int n=0;
void C(bool b){if(!b)throw new Exception("Combo assertion "+n);n++;}
var a=new object();var b=new object();
var rules=new ButcherComboRules();
long count=0;
int Hit(long at,bool heavy,bool confirmed=true,object target=null,int type=1,int power=100,int basis=100){
    C(rules.Begin(target??a,type,++count,at,heavy,power,basis,out int extra));
    rules.Finish(heavy,at,extra,confirmed);
    return extra;
}
C(Hit(0,false)==0);C(!rules.Begin(a,1,count,100,false,100,100,out _));
C(Hit(2500,false)==0);C(Hit(4500,true)==20);
C(Hit(5000,false)==0);C(Hit(6000,false)==0);C(Hit(6500,true)==0);
C(Hit(11000,false)==0);C(Hit(12000,false)==0);C(Hit(13000,true,power:115)==10);
C(Hit(20000,false)==0);C(Hit(21000,false,target:b)==0);C(Hit(22000,true)==0);
C(Hit(23000,false)==0);C(Hit(24000,false,type:2)==0);C(Hit(25000,true,type:2)==0);
C(Hit(26000,false)==0);C(Hit(28501,false)==0);C(Hit(29000,true)==0);
C(Hit(30000,false)==0);C(Hit(31000,false)==0);C(Hit(33001,true)==0);
C(Hit(34000,false)==0);C(Hit(35000,false,confirmed:false)==0);C(Hit(36000,true)==0);
for(int basis=1;basis<=400;basis++) for(int ext=0;ext<=140;ext+=4){
    rules=new();count=0;
    Hit(1,false);Hit(500,false);
    int bonus=Hit(1000,true,power:basis+ext,basis:basis);
    C(bonus>=0&&bonus<=(basis+ext)*20/100);
    C(bonus==0||ext+bonus<=basis*25/100);
}
Console.WriteLine($"{n} combo, swing deduplication and cap checks passed.");
