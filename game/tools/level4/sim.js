// a cautious player for level 4: sees only the 1-step red cells, never takes a ticket,
// heads for the 待轉區 first and home after; hesitates now and then
const C=require('../../core.js');
const OK=new Set(['r','I','Z','M','W','G']);
function distTo(L,targets,skip=()=>false){const dist=new Map();const q=[];for(const t of targets){dist.set(t+'',0);q.push(t);}
 while(q.length){const[x,y]=q.shift();for(const[dx,dy]of[[1,0],[-1,0],[0,1],[0,-1]]){const k=[x+dx,y+dy]+'';if(!OK.has(C.tileAt(L,x+dx,y+dy))||C.tileAt(L,x+dx,y+dy)==='X'||skip(x+dx,y+dy)||dist.has(k))continue;dist.set(k,dist.get([x,y]+'')+1);q.push([x+dx,y+dy]);}}return dist;}
function sim(L,N=150,greedy=.75){
 const box=[],goal=[];for(let y=0;y<L.h;y++)for(let x=0;x<L.w;x++){if(L.tiles[y][x]==='W')box.push([x,y]);if(L.tiles[y][x]==='G')goal.push([x,y]);}
 const bx=Math.min(...box.map(b=>b[0]));const dB=distTo(L,box,(x,y)=>C.tileAt(L,x,y)==='I'&&x<bx-1),dG=distTo(L,goal);let wins=0,steps=0;const why={},where={};
 for(let k=0;k<N;k++){let s=C.initState(L),boxed=false;
  for(let i=0;i<150;i++){const d=boxed?dG:dB;const dz=C.dangerCells(L,s);const opts=[];
   for(const m of['up','down','left','right',null]){const n=C.step(L,s,m);if(!n||n.status==='ticket'||n.status==='lost')continue;if(dz.has(n.p.x+','+n.p.y))continue;
    // you can see the 待轉區 is full: don't ride into the junction until there's room
    if(!boxed&&C.tileAt(L,n.p.x,n.p.y)==='I'&&C.tileAt(L,s.p.x,s.p.y)!=='I'){const occ=new Set(s.cars.map(c=>C.carCell(L,c)+''));if(box.every(b=>occ.has(b+'')))continue;}
    opts.push(n);}
   if(!opts.length)s=C.step(L,s,null);else if(Math.random()<greedy){opts.sort((a,b)=>(d.get(a.p.x+','+a.p.y)??99)-(d.get(b.p.x+','+b.p.y)??99));const best=d.get(opts[0].p.x+','+opts[0].p.y);const tied=opts.filter(o=>d.get(o.p.x+','+o.p.y)===best);s=tied[Math.floor(Math.random()*tied.length)];}
   else s=opts[Math.floor(Math.random()*opts.length)];
   if(C.tileAt(L,s.p.x,s.p.y)==='W')boxed=true;
   if(s.status!=='play')break;}
  if(s.status==='win'){wins++;steps+=s.steps;}else if(s.status==='crash'){why[s.msg]=(why[s.msg]||0)+1;const kk=s.p.x+','+s.p.y+' '+s.msg;where[kk]=(where[kk]||0)+1;}}
 return {wins,N,avg:wins?Math.round(steps/wins):0,why,where};}
module.exports={sim};
if(require.main===module){const {make}=require('./gen.js');const d=make(+process.argv[2]);const L=C.parseLevel(d);L.period=840;
 console.log('min',C.solve(L,70,500000).steps);const r=sim(L,300);console.log(r.wins+'/'+r.N,'avg',r.avg,JSON.stringify(r.why));console.log(Object.entries(r.where).sort((a,b)=>b[1]-a[1]).slice(0,10).join('  '));}
