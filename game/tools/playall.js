const {chromium}=require('playwright');const C=require('../core.js');const {LEVELS}=require('../levels.js');
// plays every level's shortest solution in the browser: game/index.html, game/clay3d.html (level 3) and game/proto.html
(async()=>{const b=await chromium.launch();
const html='<!doctype html><html><head><meta charset="utf-8"></head><body>'+require('fs').readFileSync(require('path').join(__dirname,'../index.html'),'utf8')+'</body></html>';
const p=await b.newPage({viewport:{width:1200,height:800}});const errs=[];p.on('pageerror',e=>errs.push(e.message));p.on('console',m=>{if(m.type()==='error')errs.push(m.text())});
await p.setContent(html);await p.waitForTimeout(600);
for(const d of LEVELS){const L=C.parseLevel(d);L.period=840;const path=C.solve(L,100,4000000).path;
 await p.click('#lv-'+d.id);await p.click('#go');await p.waitForTimeout(250);
 if([1,3,5].includes(d.id))await p.screenshot({path:require('path').join(require('os').tmpdir(),'n'+d.id+'.png'),clip:{x:56,y:100,width:780,height:d.id===5?720:470}});
 for(const c of path){await p.keyboard.press({U:'ArrowUp',D:'ArrowDown',L:'ArrowLeft',R:'ArrowRight','.':' '}[c]);await p.waitForTimeout(25);}
 await p.waitForTimeout(800);console.log(d.id,(await p.textContent('#card')).replace(/\s+/g,' ').slice(0,26));}
// the 3D clay version (game/clay3d.html, the prototype levels): three.js comes from jsDelivr, served from node_modules when present.
// Moves go straight to the game (on screen, the arrow keys follow the camera, which looks down the street)
{const fs=require('fs'),path=require('path');const tdir=path.join(__dirname,'../../node_modules/three');const PROTO=require('../proto-levels.js').LEVELS;
 const b3=await chromium.launch({args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']});
 const q=await b3.newPage({viewport:{width:390,height:844}});q.on('pageerror',e=>errs.push('3d: '+e.message));q.on('console',m=>{if(m.type()==='error')errs.push('3d: '+m.text())});
 if(fs.existsSync(tdir))await q.route('https://cdn.jsdelivr.net/npm/three@0.160.0/**',r=>r.fulfill({path:path.join(tdir,r.request().url().split('three@0.160.0/')[1]),contentType:'application/javascript'}));
 await q.route('https://clay.local/**',r=>r.fulfill({contentType:'text/html',body:'<!doctype html><html><head><meta charset="utf-8"></head><body>'+fs.readFileSync(path.join(__dirname,'../clay3d.html'),'utf8')+'</body></html>'}));
 await q.goto('https://clay.local/');await q.waitForSelector('body[data-ready="1"]',{timeout:120000});
 // in every look (their houses differ in height): no walkable cell may hide behind a building, and on a phone held upright
 // whatever is within two steps of you must also be on screen; held sideways, one look is enough
 for(const [vw,vh,looks] of [[390,844,['street','night','sunny','comic']],[844,390,['street','night']]]){await q.setViewportSize({width:vw,height:vh});for(const lk of looks){await q.evaluate(k=>window.game.setLook(k),lk);
  for(const d of PROTO){const [hid,off]=await q.evaluate(i=>{window.game.load(i);return [window.game.occlusion(),window.game.offscreen()];},d.id);
   if(hid.length)errs.push('3d '+lk+' '+vw+'x'+vh+' level '+d.id+': cells hidden behind buildings '+hid.join(' '));
   if(vw<vh&&off.length)errs.push('3d '+lk+' level '+d.id+': cells within two steps off screen '+off.slice(0,6).join(' '));}}}
 await q.setViewportSize({width:390,height:844});
 for(const [id,lk] of [[207,'street'],[206,'sunny'],[208,'comic'],[216,'night']]){await q.evaluate(k=>window.game.setLook(k),lk);const d=PROTO.find(l=>l.id===id);const L=C.parseLevel(d);L.period=720;const sol=C.solve(L,100,4000000).path;
  await q.evaluate(i=>window.game.load(i),id);await q.click('#go');
  for(const c of sol){await q.evaluate(m=>window.game.act(m),{U:'up',D:'down',L:'left',R:'right','.':null}[c]);await q.waitForTimeout(40);}
  await q.waitForSelector('#overlay:not([hidden])',{timeout:30000});
  console.log('3D',lk,id,(await q.textContent('#card')).replace(/\s+/g,' ').slice(0,26));}
 await b3.close();}
// the vehicle-behaviour prototype (game/proto.html): play each level twice, the fastest way and the fastest way without a ticket
{const fs=require('fs'),path=require('path');const PROTO=require('../proto-levels.js').LEVELS;
 const q=await b.newPage({viewport:{width:1200,height:800}});q.on('pageerror',e=>errs.push('proto: '+e.message));q.on('console',m=>{if(m.type()==='error')errs.push('proto: '+m.text())});
 await q.setContent('<!doctype html><html><head><meta charset="utf-8"></head><body>'+fs.readFileSync(path.join(__dirname,'../proto.html'),'utf8')+'</body></html>');await q.waitForTimeout(600);
 for(const d of PROTO)for(const legal of d.softTickets?[false,true]:[false]){const L=C.parseLevel(d);L.period=720;const sol=C.solve(L,100,4000000,{legal}).path;
  await q.click('#lv-'+d.id);await q.click('#go');await q.waitForTimeout(250);
  for(const c of sol){await q.keyboard.press({U:'ArrowUp',D:'ArrowDown',L:'ArrowLeft',R:'ArrowRight','.':' '}[c]);await q.waitForTimeout(25);}
  await q.waitForTimeout(800);console.log('proto',d.id,legal?'no tickets':'fastest',(await q.textContent('#card')).replace(/\s+/g,' ').slice(0,60));}
 await q.close();}
console.log('errors',errs);await b.close();})();
