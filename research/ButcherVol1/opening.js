"use strict";
// Simulation-only defaults. Never register with the game or use native-side.
function run(){
 const make=(mode)=>{
  const seen=new Set(),opened=new Set(),cooldown=new Map(); let clock=-1;
  return ({world="world",actor="p1",animal="deer#spawn21",attack="1",t=0,read=true,confirmed=true,direct=true,wild=true,main=true,damage=24,source="melee"}={})=>{
    if(world!=="world" || ![actor,animal,attack].every(x=>typeof x==="string"&&x.trim()) || !Number.isSafeInteger(t)||t<0||t>Number.MAX_SAFE_INTEGER-8000||t<clock||confirmed!==true||direct!==true||wild!==true||main!==true||!Number.isFinite(damage)||damage<=0||!["melee","ranged"].includes(source))return 0;
    const event=JSON.stringify([actor,attack,animal]); if(seen.has(event))return 0;
    seen.add(event);clock=t; const key=mode==="global"?animal:JSON.stringify([actor,animal]);
    if(opened.has(key))return 0;opened.add(key);
    if(read!==true||t<(cooldown.get(actor)??0))return 0;
    cooldown.set(actor,t+8000);return 2500;
  };
 };
 const cases=[
 ["solo opening",[{},{attack:"2",t:9000}],[2500,0],[2500,0]],
 ["teammate first",[{actor:"ally",read:false},{t:1}],[0,0],[0,2500]],
 ["two readers",[{},{actor:"p2",t:1}],[2500,0],[2500,2500]],
 ["cooldown edge",[{},{animal:"B",attack:"2",t:7999},{animal:"C",attack:"3",t:8000}],[2500,0,2500],[2500,0,2500]],
 ["cooldown cannot retry",[{},{animal:"B",attack:"2",t:7999},{animal:"B",attack:"3",t:8000},{animal:"C",attack:"4",t:8001}],[2500,0,0,2500],[2500,0,0,2500]],
 ["cooldown denied then teammate",[{},{animal:"B",attack:"2",t:7999},{animal:"B",actor:"p2",t:8000}],[2500,0,0],[2500,0,2500]],
 ["no readers cannot sell an opening back",[{read:false},{t:9000,attack:"2"}],[0,0],[0,0]],
 ["DoT",[{source:"dot"},{t:1}],[0,2500],[0,2500]],
 ["primary only",[{main:false},{t:1}],[0,2500],[0,2500]],
 ["immune",[{damage:0},{t:1}],[0,2500],[0,2500]],
 ["unconfirmed",[{confirmed:false},{t:1}],[0,2500],[0,2500]],
 ["not wild",[{wild:false},{t:1}],[0,2500],[0,2500]],
 ["ranged",[{source:"ranged"},{source:"ranged",attack:"2",t:9999}],[2500,0],[2500,0]],
 ["duplicate and next animal",[{},{t:10000},{animal:"B",t:10001}],[2500,0,2500],[2500,0,2500]],
 ["other world",[{world:"bad"},{t:1}],[0,2500],[0,2500]],
 ["backdated distinct",[{t:1000},{animal:"B",t:999,attack:"2"},{animal:"B",t:9000,attack:"2"}],[2500,0,2500],[2500,0,2500]],
 ["party split",[{actor:"A",animal:"X"},{actor:"B",animal:"Y",t:5}],[2500,2500],[2500,2500]],
 ["guard invalid ids",[{actor:" "},{actor:null},{animal:" "},{attack:" "},{}],[0,0,0,0,2500],[0,0,0,0,2500]],
 ["staggered readers farming same animal",[{actor:"A"},{actor:"B",t:9000},{actor:"C",t:19000}],[2500,0,0],[2500,2500,2500]]
 ];
 let n=0;
 for(const [name,seq,g,p] of cases)for(const [mode,want] of [["global",g],["personal",p]]){
   const fn=make(mode), actual=seq.map(x=>fn(x));
   if(JSON.stringify(actual)!==JSON.stringify(want))throw Error(name+mode+JSON.stringify(actual));n++;
 }
 return {cases:cases.length,modes:2,assertions:n};
}
console.log(run());
