using System;
using BladeForgeButcherResearch;
int n=0;
void C(bool b){if(!b)throw new Exception("Combo assertion "+n);n++;}
var a=new object();var b=new object();
var rules=new ButcherComboRules();
long count=0;
int Hit(long at,bool heavy,bool confirmed=true,object target=null,int type=1,int power=100,int basis=100,int slot=0,ushort seed=16,ushort quality=1){
    C(rules.Begin(target??a,new(type,slot,seed,quality),++count,at,heavy,power,basis,out int extra));
    rules.Finish(heavy,at,extra,confirmed);
    return extra;
}
C(Hit(0,false)==0);C(!rules.Begin(a,new(1,0,16,1),count,100,false,100,100,out _));
C(Hit(2500,false)==0);C(Hit(4500,true)==20);
C(Hit(5000,false)==0);C(Hit(6000,false)==0);C(Hit(6500,true)==0);
C(Hit(11000,false)==0);C(Hit(12000,false)==0);C(Hit(13000,true,power:115)==10);
C(Hit(20000,false)==0);C(Hit(21000,false,target:b)==0);C(Hit(22000,true)==0);
C(Hit(23000,false)==0);C(Hit(24000,false,type:2)==0);C(Hit(25000,true,type:2)==0);
C(Hit(26000,false)==0);C(Hit(28501,false)==0);C(Hit(29000,true)==0);
C(Hit(30000,false)==0);C(Hit(31000,false)==0);C(Hit(33001,true)==0);
C(Hit(34000,false)==0);C(Hit(35000,false,confirmed:false)==0);C(Hit(36000,true)==0);
rules=new();count=0;
C(Hit(1,false)==0);C(Hit(100,false)==0);C(Hit(200,true,slot:1)==0);
C(Hit(300,false)==0);C(Hit(400,false)==0);C(Hit(500,true,seed:17)==0);
C(Hit(600,false)==0);C(Hit(700,false)==0);C(Hit(800,true,quality:2)==0);
C(!rules.Begin(a,new(1,-1,16,1),count+1,850,true,100,100,out _));
C(Hit(900,false)==0);C(Hit(1000,false)==0);C(Hit(1100,true)==20);
for(int basis=1;basis<=400;basis++) for(int ext=0;ext<=140;ext+=4){
    rules=new();count=0;
    Hit(1,false);Hit(500,false);
    int bonus=Hit(1000,true,power:basis+ext,basis:basis);
    C(bonus>=0&&bonus<=(basis+ext)*20/100);
    C(bonus==0||ext+bonus<=basis*25/100);
}
// Ownership of a native target is distinct in host and authorized guest modes.
for(int mask=0;mask<8;mask++)
{
    bool host=(mask&1)!=0, guest=(mask&2)!=0, remote=(mask&4)!=0;
    C(ButcherComboRules.OwnsTarget(host,guest,remote)==(mask==1||mask==6));
}
rules=new(); count=0;
int Play(bool host,bool guest,bool remote,long at,bool heavy)=>
    ButcherComboRules.OwnsTarget(host,guest,remote)?Hit(at,heavy):0;
C(Play(false,false,true,0,false)==0);
C(Play(false,false,true,100,false)==0);
C(Play(false,true,true,200,true)==0); // old-host strokes did not prime it
C(Play(false,true,true,300,false)==0);
C(Play(false,true,true,400,false)==0);
C(Play(false,true,true,500,true)==20);
C(Play(false,true,true,600,false)==0);
C(Play(false,true,true,700,false)==0);
C(Play(false,true,true,800,true)==0);
// Native selection does not change on a no-op or an unaccepted request.
rules=new();count=0;
Hit(1,false);Hit(500,false);
long revision=rules.SlotRevision;
C(!rules.InvalidateForSlotChange(0,0,0));
C(!rules.InvalidateForSlotChange(0,1,0));
C(rules.SlotRevision==revision);
C(Hit(800,true)==20);
rules=new();count=0;
Hit(1,false);Hit(500,false);
revision=rules.SlotRevision;
C(rules.InvalidateForSlotChange(0,1,1));
C(rules.InvalidateForSlotChange(1,0,0));
C(rules.SlotRevision==revision+2);
C(Hit(800,true)==0);
Console.WriteLine($"{n} combo, swing deduplication and cap checks passed.");
