const C=require('../../core.js');const {make}=require('./gen.js');const {sim}=require('./sim.js');
const [a,b]=process.argv.slice(2).map(Number);
for(let seed=a;seed<=b;seed++){const d=make(seed);const L=C.parseLevel(d);L.period=840;const r=C.solve(L,60,250000);if(r.steps<0)continue;
 const o=sim(L,150);console.log(seed,'min',r.steps,'wins',o.wins+'/150','avg',o.avg,JSON.stringify(o.why),r.path);}
