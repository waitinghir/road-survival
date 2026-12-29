// 匿名過關紀錄的報表。用法：node game/tools/diary-report.js <匯出的 .csv 或 .jsonl>
//   測試用收件匣：node game/tools/diary-report.js --listen <存到哪個 .jsonl> [port]
const fs = require('fs');
if (process.argv[2] === '--listen') {
  const out = process.argv[3], port = +process.argv[4] || 8131;
  require('http').createServer((q, r) => { let b = ''; q.on('data', d => b += d); q.on('end', () => { try { const l = JSON.parse(b); fs.appendFileSync(out, l.map(x => JSON.stringify(x) + '\n').join('')); r.writeHead(201); } catch { r.writeHead(400); } r.end(); }); }).listen(port, '127.0.0.1');
} else {
  const text = fs.readFileSync(process.argv[2], 'utf8').trim(), rows = new Map();
  // every value is a word or a number, so a comma never stands inside one
  const all = text[0] === '{' ? text.split('\n').map(l => JSON.parse(l)) : (([h, ...l]) => { const k = h.split(',').map(s => s.replace(/"/g, '').trim()); return l.map(x => Object.fromEntries(x.split(',').map((v, i) => [k[i], v.replace(/"/g, '').trim()]))); })(text.split(/\r?\n/));
  for (const r of all) { for (const k of ['build', 'level', 'nr', 'steps', 'secs', 'count', 'hints']) r[k] = +r[k]; r.open = String(r.open) === 'true'; rows.set(r.id, r); }
  const cheats = new Set([...rows.values()].filter(r => r.open).map(r => r.player)), list = [...rows.values()].filter(r => !cheats.has(r.player)), players = new Set(list.map(r => r.player));
  const mid = a => a.length ? a.sort((x, y) => x - y)[a.length >> 1] : '-', who = (nr, what) => new Set(list.filter(r => r.nr === nr && r.what === what).map(r => r.player));
  console.log(`玩家 ${players.size} 人，紀錄 ${list.length} 筆${cheats.size ? `（另有 ${cheats.size} 人開過全部關卡，不算）` : ''}`);
  const best = {}; for (const p of players) best[p] = 0; for (const r of list) if (r.what === 'win') best[r.player] = Math.max(best[r.player], r.nr);
  console.log('關卡\t開始\t過關\t最遠停在這關前\t每人被撞\t每人提示\t卡死\t過關秒數(中位)\t復原(中位)');
  for (const nr of [...new Set(list.map(r => r.nr))].filter(n => n > 0).sort((a, b) => a - b)) {
    const s = who(nr, 'start'), w = who(nr, 'win'), n = what => list.filter(r => r.nr === nr && r.what === what), per = what => s.size ? (n(what).length / s.size).toFixed(1) : '-';
    console.log([nr, s.size, w.size, Object.values(best).filter(b => b === nr - 1).length, per('hit'), per('hint'), n('stuck').length, mid(n('win').map(r => r.secs)), mid(n('win').map(r => r.count))].join('\t'));
  }
}
