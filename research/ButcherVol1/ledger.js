"use strict";
// Standalone ledger model; no native entity API or networking.
function verifyLedger(){
  function ledger(capacity) {
    const positive=n=>Number.isSafeInteger(n)&&n>0;
    if(!positive(capacity))throw new RangeError("capacity");
    let current=0, latest=0;
    const live=new Map(), world=w=>current!==0&&w===current;
    function enter(w,ok){if(ok!==true||!positive(w)||w<=current)return false;current=w;latest=0;live.clear();return true;}
    function spawn(w,id,serial,ok){
      if(ok!==true||!world(w)||!positive(id)||!positive(serial)||serial<=latest)return false;
      latest=serial;
      if(live.has(id)||live.size>=capacity)return false;
      live.set(id,{serial,opened:false});return true;
    }
    function match(w,id,serial,ok){
      if(ok!==true||!world(w)||!positive(id)||!positive(serial))return undefined;
      const a=live.get(id);return a?.serial===serial?a:undefined;
    }
    function opening(w,id,serial,ok){
      const a=match(w,id,serial,ok);if(!a||a.opened)return false;a.opened=true;return true;
    }
    function retire(w,id,serial,ok){if(!match(w,id,serial,ok))return false;live.delete(id);return true;}
    return {enter,spawn,opening,retire,size:()=>live.size};
  }
  const T=true,F=false,e="enter",s="spawn",o="opening",r="retire",n="size";
  const cases=[
    [[s,1,4,1,T,F],[e,1,F,F],[e,1,T,T]],
    [[e,1,T,T],[s,1,4,1,T,T],[o,1,4,1,T,T],[o,1,4,1,T,F]],
    [[e,1,T,T],[s,1,4,1,T,T],[o,1,4,1,"true",F],[o,1,4,1,T,T]],
    [[e,1,T,T],[s,1,4,1,T,T],[o,1,4,1,T,T],[s,1,4,1,T,F],[o,1,4,1,T,F]],
    [[e,1,T,T],[s,1,4,1,T,T],[s,1,4,2,T,F],[o,1,4,2,T,F],[o,1,4,1,T,T]],
    [[e,1,T,T],[s,1,4,7,T,T],[s,1,5,7,T,F],[o,1,5,7,T,F]],
    [[e,1,T,T],[s,1,4,1,T,T],[o,1,4,1,T,T],[s,1,5,2,T,F],[s,1,6,3,T,F],[n,1],[o,1,4,1,T,F]],
    [[e,1,T,T],[s,1,4,1,T,T],[s,1,5,2,T,F],[o,1,4,1,T,T]],
    [[e,1,T,T],[s,1,4,1,T,T],[r,1,4,1,T,T],[n,0],[s,1,5,2,T,T],[o,1,5,2,T,T]],
    [[e,1,T,T],[s,1,4,1,T,T],[r,1,4,1,F,F],[s,1,5,2,T,F],[n,1]],
    [[e,1,T,T],[s,1,4,1,T,T],[r,1,4,1,T,T],[s,1,4,2,T,T],[r,1,4,1,T,F],[o,1,4,1,T,F],[o,1,4,2,T,T]],
    [[e,1,T,T],[s,1,4,1,T,T],[r,1,4,1,T,T],[s,1,4,1,T,F],[n,0]],
    [[e,1,T,T],[s,1,4,1,T,T],[s,1,5,2,T,F],[r,1,4,1,T,T],[s,1,5,2,T,F],[s,1,5,3,T,T]],
    [[e,1,T,T],[s,1,4,1,T,T],[s,1,4,2,T,F],[r,1,4,1,T,T],[s,1,4,2,T,F],[s,1,4,3,T,T]],
    [[e,1,T,T],[s,1,4,1,T,T],[o,1,4,1,T,T],[e,2,T,T],[n,0],[o,1,4,1,T,F],[s,1,5,8,T,F],[s,2,4,1,T,T],[r,1,4,1,T,F],[o,2,4,1,T,T]],
    [[e,3,T,T],[s,3,4,1,T,T],[o,3,4,1,T,T],[e,2,T,F],[e,3,T,F],[e,4,F,F],[o,3,4,1,T,F]],
    [[e,1,T,T],[s,1,4,-1,T,F],[s,1,4,9007199254740992,T,F],[s,1,4,1,T,T]],
    [[e,1,T,T],[s,1,4,99,F,F],[s,1,4,1,T,T]]
  ];
  let count=0;
  for(const [i,steps] of cases.entries()){
    const l=ledger(1);
    for(const [method,...args] of steps){
      const want=args.pop(),actual=l[method](...args);
      if(actual!==want)throw Error(i+" "+method+": wanted "+want+" got "+actual);
      count++;
    }
  }
  return {cases:cases.length,assertions:count};
}
console.log(verifyLedger());
