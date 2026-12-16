using System;
using System.Threading.Tasks;
using BladeForgeButcherResearch;

static class OpeningChecks
{
    static int count;
    static readonly Guid A=Guid.Parse("10000000-0000-0000-0000-000000000001"),B=Guid.Parse("10000000-0000-0000-0000-000000000002");
    static Life p=new(1,1,1),q=new(1,2,2),u=new(1,21,1),v=new(1,22,2),w=new(1,23,3);
    static void Check(bool ok,string m){count++;if(!ok)throw new Exception(m);}
    static Opening Setup(){var x=new Opening(4,4);Check(x.EnterWorld(1,true),"world");
      Check(x.JoinPlayer(p,A,true)&&x.JoinPlayer(q,B,true),"players");
      Check(x.SpawnAnimal(u,true)&&x.SpawnAnimal(v,true)&&x.SpawnAnimal(w,true),"animals");return x;}
    static Contact Hit(Life a,Life h,long serial=1,long time=0,bool learned=true) =>
       new(a,h,serial,time,DirectKind.Melee,true,true,true,true,learned,15);
    static bool Finish(Opening o,Claim c,int hp=4)=>o.Finish(c,true,true,hp);
    static void Main()
    {
      foreach(var x in new[]{false,true})for(int start=0;start<180;start++) {
        var o=Setup();
        var first=o.Begin(Hit(u,p,1,start,learned:x));Check(first.Id!=0,"first reserve");
        Check(first.BonusBasisPoints==(x?2500:0),"book gate");
        Check(Finish(o,first),"first commits");
        Check(o.Begin(Hit(u,q,1,start+1)).Id==0,"same animal cannot be claimed by teammate");
        var solo=o.Begin(Hit(v,p,2,start+7999));
        Check(solo.Id!=0&&solo.BonusBasisPoints==(x?0:2500),"cooldown end and non-reader do not lock bonus");
        Check(Finish(o,solo),"cooldown animal used");
        var after=o.Begin(Hit(w,p,3,start+8000));
        Check(after.Id!=0&&after.BonusBasisPoints==(x?2500:0),"exact cooldown");
      }
      var k=Setup();var c=k.Begin(Hit(u,p));
      Check(!k.Finish(c,true,false,5),"untrusted finish denied");
      Check(!Finish(k,c,0),"immunity doesn't consume");
      Check(!Finish(k,c),"claim consumed exactly once");
      Check(k.Begin(Hit(u,p)).Id==0,"duplicate action not reissued");
      c=k.Begin(Hit(u,p,2));
      Check(c.BonusBasisPoints==2500&&Finish(k,c),"new real hit after immune");
      var s=Setup();var invalid=Hit(u,p);
      foreach(var a in new[]{invalid with{Authoritative=false},invalid with{Wild=false},invalid with{Main=false},
          invalid with{Direct=false},invalid with{Kind=DirectKind.None},invalid with{DamageBeforeBonus=0},
          invalid with{Animal=u with{World=2}},invalid with{Player=p with{Spawn=4}},invalid with{AtMs=long.MaxValue}})
        Check(s.Begin(a).Id==0,"ineligible");
      Check(s.Begin(invalid with{Kind=DirectKind.Ranged}).BonusBasisPoints==2500,"valid direct ranged policy");
      var f=Setup();c=f.Begin(Hit(u,p));var next=f.Begin(Hit(v,p,2,10));
      Check(c.BonusBasisPoints==2500&&next.Id!=0&&next.BonusBasisPoints==0,"only one pending bonus per player");
      Check(Finish(f,next)&&Finish(f,c),"independent animals settle");
      Check(f.LeavePlayer(p,true),"disconnect");
      var pr=new Life(1,12,3);
      Check(f.JoinPlayer(pr,A,true),"same account rebinds");
      Check(f.Begin(Hit(w,pr,1,7999)).BonusBasisPoints==0,"rejoin no cooldown reset");
      var y=Setup();c=y.Begin(Hit(u,p));Check(y.RetireAnimal(u,true),"correct entity retires");
      var replacement=new Life(1,u.Id,4);
      Check(y.SpawnAnimal(replacement,true),"new entity incarnation");
      Check(!Finish(y,c)&&y.Begin(Hit(u,q)).Id==0,"late old entity event denied");
      Check(y.Begin(Hit(replacement,q)).BonusBasisPoints==2500,"new legitimate animal");
      var z=Setup();c=z.Begin(Hit(u,p));Check(z.EnterWorld(2,true),"world change");
      Check(!Finish(z,c)&&z.Begin(Hit(u,p)).Id==0,"old world rejected");
      var full=new Opening(1,1);
      Check(full.EnterWorld(1,true)&&full.JoinPlayer(p,A,true)&&full.SpawnAnimal(u,true),"bounded baseline");
      Check(!full.JoinPlayer(q,B,true)&&!full.SpawnAnimal(v,true),"full capacity fail-closed");
      Check(full.RetireAnimal(u,true)&&!full.SpawnAnimal(v,true)&&full.SpawnAnimal(w,true),"replay blocked, newer spawn admitted");
      var t=Setup();Claim l=default,r=default;
      Parallel.Invoke(()=>l=t.Begin(Hit(u,p)),()=>r=t.Begin(Hit(u,q)));
      Check((l.BonusBasisPoints==2500)^(r.BonusBasisPoints==2500),"no simultaneous double benefit");
      var overlap=Setup();c=overlap.Begin(Hit(u,p));
      Check(c.BonusBasisPoints==2500,"first overlap candidate");
      Check(overlap.Begin(Hit(u,q)).Id==0,"ambiguous nested attempt gets no bonus");
      Check(!Finish(overlap,c,0),"first overlap confirmed immune");
      Check(overlap.Begin(Hit(u,p,2,20)).Id==0,"ambiguous damage never reopens later");
      var duplicate=Setup();c=duplicate.Begin(Hit(u,p));
      Check(duplicate.Begin(Hit(u,p)).Id==0,"exact repeat is not another attack");
      Check(!Finish(duplicate,c,0),"immune exact repeat case");
      Check(duplicate.Begin(Hit(u,p,2,20)).BonusBasisPoints==2500,"exact replay does not eat later legitimate opening");
      Console.WriteLine($"{count} opening claim, lifecycle, provenance and cooldown assertions passed.");
    }
}
