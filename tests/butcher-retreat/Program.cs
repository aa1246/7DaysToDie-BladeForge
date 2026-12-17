using System;
using BladeForgeButcherResearch;
int assertions=0;
void Check(bool b){if(!b)throw new Exception("Retreat check "+assertions);assertions++;}
bool Cross(float a=40,float b=39,float m=100,float m2=100,long now=25000,long next=25000)
    =>ButcherRetreatRules.Crossed(a,b,m,m2,now,next);
Check(Cross());Check(Cross(a:41));Check(!Cross(a:39,b:38));Check(!Cross(a:60,b:40));
Check(!Cross(b:0));Check(!Cross(now:24999));Check(!Cross(m2:101));Check(!Cross(a:float.NaN));
Check(!Cross(b:float.NegativeInfinity));Check(!Cross(m:float.PositiveInfinity,m2:float.PositiveInfinity));
Check(ButcherRetreatRules.DurationMs==3000&&ButcherRetreatRules.CooldownMs==25000);
Check(ButcherRetreatRules.ExtraRunSpeed(float.NaN)==0);
for(int pct=-30;pct<=90;pct++){
    float hb=pct/100f;
    float extra=ButcherRetreatRules.ExtraRunSpeed(hb);
    Check(Math.Abs((Math.Max(0,hb)+extra)-Math.Max(Math.Max(0,hb),.12f))<.000001f);
    Check(extra>=0 && extra<=.12f);
}
Console.WriteLine($"{assertions} retreat threshold and Heartbeat arbitration checks passed.");
int old=assertions;
for(uint ticks=0;ticks<=120;ticks++)
 foreach(bool removed in new[]{false,true})
 foreach(bool paused in new[]{false,true})
    Check(ButcherRetreatRules.StatusActive(ticks,removed,paused)==(ticks<60&&!removed&&!paused));
for(int i=-25;i<75;i++)Check(ButcherRetreatRules.PositivePulseBand("hbBandP"+i)==(i>=1&&i<=20));
foreach(var name in new[]{null,"","hbBandP01","hbBandP10test","hbBandN12","hbPulseHighBoost","hbBandp1"})
 Check(!ButcherRetreatRules.PositivePulseBand(name));
Console.WriteLine($"{assertions-old} native status and Heartbeat band identity checks passed.");
