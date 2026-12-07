// level 4 traffic generator. node game/tools/level4/gen.js [seeds]  (the installed level is seed 44 plus one extra runner at tick 49, see docs/HANDOFF.md)
// generate candidate scripted traffic for the new level 4 and score them
const C=require('../../core.js');
const LEN=84;
function rng(seed){let s=seed>>>0;return()=>{s=(s*1664525+1013904223)>>>0;return s/4294967296;}}
function gaps(R,lo,hi,ch='1',offset=0){const a=Array(LEN).fill('0');let t=offset+Math.floor(R()*lo);while(t<LEN){a[t]=ch;t+=lo+Math.floor(R()*(hi-lo+1));}return a;}
function make(seed){const R=rng(seed);
 const south=gaps(R,10,18);
 // red-light runners on their own fast lane: they blow through a couple of turns into the cross street's green
 const run=Array(LEN).fill('0');for(let c=0;c<6;c++)if(R()<.45){R();run[(c*14+7)%LEN]='r';}
 const npcA=Array(LEN).fill('0'),npcB=Array(LEN).fill('0');
 for(let c=0;c<6;c++){ // left-turning riders arrive during the north-south green; how many varies per cycle
  const n=Math.floor(R()*3); const base=c*14; const t1=base+(10+Math.floor(R()*4))%14; // reach stop line in time
  if(n>=1)npcA[(t1)%LEN]='1'; if(n>=2)npcB[(t1+1+Math.floor(R()*2))%LEN]='1';}
 const truck=Array(LEN).fill('0');for(let c=0;c<6;c++)if(R()<.5)truck[c*14+Math.floor(R()*14)]='1';
 const door=(n)=>{const a=Array(LEN).fill('0');let t=Math.floor(R()*12);while(t<LEN){const d=2+Math.floor(R()*2);for(let i=0;i<d&&t+i<LEN;i++)a[t+i]='1';t+=d+8+Math.floor(R()*14);}return a.join('');};
 const clear=(a)=>{for(const t of [24,25,26])a[t]='0';return a;};
 return {id:4,who:'rider',name:'二段式左轉',goal:'家',facing:'up',preview:1,
 map:['####.rXrr.####','####.rXrr.####','#G##.rXrr.####','rrrrrIIIIWWrrr','rrrrrIIIIIrrrr','####.rXrrr.###','####.rXrrc.###','####.rXrrc.###','####.rXrrc.###','####.rXrrr.###','####.rXrrc.###','####.rXrrc.###','####.rX@rc.###'],
 box:{dir:'left',axis:'h'},light:{g:6,r:1},
 doors:[{x:8,y:8,open:door()},{x:8,y:11,open:door()}],
 lanes:[
  {path:[[5,0],[5,12]],spawn:south.join(''),msg:'oncoming'},
  {path:[[5,0],[5,12]],spawn:run.join(''),msg:'oncoming',msgJunction:'runner'},
  {path:[[6,12],[6,0]],spawn:gaps(R,5,10).join(''),speed:2},
  {path:[[7,12],[7,0]],spawn:clear(gaps(R,4,9)).join(''),speed:2,msg:'behind'},
  {path:[[7,12],[7,4],[13,4]],spawn:clear(truck).join(''),kind:'truck',msg:'behind',msgJunction:'truck',sweep:{9:[[8,5]],10:[[9,5]]}},
  {path:[[8,12],[8,0]],spawn:gaps(R,2,5).join(''),kind:'moto',msg:'behind'},
  {path:[[8,12],[8,3],[10,3],[0,3]],spawn:npcA.join(''),kind:'moto',npc:true,msg:'behind'},
  {path:[[8,12],[8,3],[9,3],[0,3]],spawn:npcB.join(''),kind:'moto',npc:true,msg:'behind'},
  {path:[[13,3],[0,3]],spawn:gaps(R,4,9).join(''),msg:'cross'},
  {path:[[0,4],[13,4]],spawn:gaps(R,4,9).join(''),speed:2,msg:'cross'},
 ]};}
module.exports={make};
if(require.main===module){
 const OK=new Set(['r','I','Z','M','W','G']);
 const out=[];
 for(let seed=1;seed<=+(process.argv[2]||60);seed++){const d=make(seed);const L=C.parseLevel(d);L.period=840;
  const r=C.solve(L,70,500000);if(r.steps<0)continue;
  let tgt=[1,2];const dist=new Map([[tgt+'',0]]);{const q=[tgt];while(q.length){const[x,y]=q.shift();for(const[dx,dy]of[[1,0],[-1,0],[0,1],[0,-1]]){const k=[x+dx,y+dy]+'';if(!OK.has(C.tileAt(L,x+dx,y+dy))||dist.has(k))continue;dist.set(k,dist.get([x,y]+'')+1);q.push([x+dx,y+dy]);}}}
  let wins=0;const why={};const N=200;
  for(let k=0;k<N;k++){let s=C.initState(L);for(let i=0;i<150;i++){const dz=C.dangerCells(L,s);const opts=[];
   for(const m of['up','down','left','right',null]){const n=C.step(L,s,m);if(!n||n.status==='ticket'||n.status==='lost')continue;if(dz.has(n.p.x+','+n.p.y))continue;opts.push(n);}
   if(!opts.length)s=C.step(L,s,null);else if(Math.random()<.75){opts.sort((a,b)=>(dist.get(a.p.x+','+a.p.y)??99)-(dist.get(b.p.x+','+b.p.y)??99));s=opts[0];}else s=opts[Math.floor(Math.random()*opts.length)];
   if(s.status!=='play')break;}
   if(s.status==='win')wins++;else if(s.status==='crash')why[s.msg]=(why[s.msg]||0)+1;}
  out.push({seed,min:r.steps,path:r.path,wins,why});
  console.log(seed,'min',r.steps,'careful',wins+'/'+N,JSON.stringify(why));}
}
