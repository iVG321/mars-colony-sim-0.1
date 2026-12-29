// Puts the tech map's boxes into the slower start: node tools/economy/take-map.js <the map page's source/data.js>
// A box: [id, name, picture, kind, "Now I can ...", needs, where from, after, lab hours, opens a building]. What each box opens is in timeline-slow.json: "box" on a building, "goods_box" for a material.
const fs = require('fs'), path = require('path'), file = path.join(__dirname, 'timeline-slow.json');
const G = new Function(fs.readFileSync(process.argv[2], 'utf8') + '\nreturn G;')(), S = JSON.parse(fs.readFileSync(file, 'utf8'));
S.map = G.flat().filter(b => b && b[8] > 0).map(b => ({ id: b[0], name: b[1], can: b[4], after: b[7], hours: b[8] }));
const has = new Set(S.map.map(b => b.id)), lost = [...Object.values(S.steps).map(s => s.box), ...Object.values(S.goods_box || {}), ...Object.values(S.lab_order || {}).flat()].filter(i => i && !has.has(i));
if (lost.length) console.log('Not on this map any more, so nothing waits for them:', [...new Set(lost)].join(', '));
fs.writeFileSync(file, JSON.stringify(S, null, 1) + '\n'); console.log(S.map.length, 'boxes,', S.map.reduce((a, b) => a + b.hours, 0), 'lab hours');
