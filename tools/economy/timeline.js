// The quick estimate behind the colony timeline: one colony, half an hour a step, in the browser in a few hundredths of a second. The numbers are the game's (Timeline.cs
// writes them in, flows through Sim/Rates.cs); the rules here are the game's in short: who works where, which band gets power, what a site waits for. It is NOT the game's
// solver. Nobody walks, gets hurt or dies, nothing wears out, and rock samples and airlock queues are left out: LEVERS.pace stands for all the time those cost.
'use strict';
const LEVERS = {
  // numbers of the estimate itself, not in the game's data: fitted to Ivo's own colony (the "trust" lines in timeline-plan.json)
  pace: 0.5,           // share of a working day (7 to 20 h) a colonist has their hands on a job: the rest is walking, suits, locks, meals, carrying
  sites: 4,            // building sites worked on at once
  lab_people: 1,       // people kept at the lab bench while it has a job
  helpers: 0.6,        // what each person over a site's own crew adds (crew.json site_crowd_share)
  survey_sols: 2.6,    // from sending the rover to the first proven ice
  warm_sols: 0.35,     // a finished room warming up before its doors open
  gas_loss_kg: 0.35,   // buffer gas a sol through leaks and the airlock (measured in Ivo's saves: 0.17 to 0.52)
  dust: 0.93,          // solar panels, wiped now and then
  steel_back_kg: 0,    // steel the workshop leaves alone (60 in the version Ivo started on, gone since 28 Dec)
  storm_sol: 12.16,    // the first dust storm starts (12.0 to 12.5 by the map's seed)
  landing_sol: 52, landing_people: 4,
  heat_pipe: 0,        // 1: the reactor's waste heat warms the main hab and all rooms joined to it. NOT IN THE GAME YET (find 56)
  heat_arrives: 0.7,   // share of that heat that reaches the rooms: Claude's guess
};
const KG = 1e-6;

function simulate(D, plan, L, days) {
  const N = D.slots, dtH = D.sol_h / N, T = Math.round(days * N), K = D.kinds, start = D.start, P0 = start.sites[0].buildings;
  const C = D.crew, floor = D.spine.floor, targets = D.spine.targets, bandOrder = ['life_support', 'homes', 'food', 'industry', 'research'];
  const stock = {}, cap = {}, made = {}, firstMade = {}, kits = {}, count = {}, open = [], ev = [], done = {}, series = {}, fits = {};
  const say = (sol, type, text, id) => ev.push({ sol, type, text, id });
  const addCap = (k, s) => { for (const r in K[k].store) cap[r] = (cap[r] || 0) + s * K[k].store[r]; };
  let crew = 4, money = 0, battery, people = crew, stormSaid = false, stormOver = false, landed = false;
  const stand = (kind, sol, id) => { const b = { kind, k: K[kind], sol, id, run: 0 }; open.push(b); count[kind] = (count[kind] || 0) + 1; addCap(kind, 1); return b; };
  for (const b of P0) {
    for (const s in b.start || {}) if (s.endsWith('_kg')) stock[s.slice(0, -3)] = (stock[s.slice(0, -3)] || 0) + b.start[s];
    for (const k in b.kits || {}) kits[k] = (kits[k] || 0) + b.kits[k];
    if (K[b.kind]) stand(b.kind, 0, b.id);
  }
  stock.water_clean += stock.water_dirty || 0;
  const kwhCap = () => open.reduce((a, b) => a + b.k.kwh, 0);
  battery = kwhCap();
  const H = D.spine.heat, first = D.spine.charge_first; let charging = false;   // both missing in data from before 28 Dec: the old rules
  const steps = plan.steps.map((s, i) => ({ ...s, i, id: s.id || i, n: s.n || 1, st: 'wait', prog: 0, got: {}, why: '', spans: [], on: {} }));
  const lab = (plan.earn ? steps.filter(s => s.do === 'lab') : plan.lab).map((s, i) => ({ job: s.job, at: s.at, step: plan.earn ? s : null, i, prog: 0, st: 'wait' }));
  for (const k in K) if (!K[k].makes) K[k].makes = K[k].conv.filter(c => c.law === 'fixed' && Object.keys(c.out).length && !/relief|crucible|conveyor|scrap f|feed|valve/i.test(c.name)), K[k].shows = K[k].conv.some(c => c.law !== 'receiver' && Object.keys(c.out).length);
  if (plan.rates) for (const k in plan.rates) for (const r in plan.rates[k]) for (const c of K[k].conv) if (c.out[r]) for (const o of [c.in, c.out]) for (const i in o) if (i !== 'power') o[i] *= plan.rates[k][r];
  if (plan.bands) for (const k in plan.bands) for (const c of K[k].conv) if (c.in.power) c.band = plan.bands[k];
  const T1 = D.tech, tierOf = {};
  for (const g in T1.tiers) T1.tiers[g].forEach((t, i) => t.kinds.forEach(k => tierOf[k] = { g, i, t }));
  const has = k => (count[k] || 0) > 0, wasMade = list => (list || []).every(m => m.split('|').some(x => made[x] > 0.5));
  const tierOpened = {};
  const tierOpen = (g, i, sol) => {
    const key = g + i; if (tierOpened[key]) return true;
    const t = T1.tiers[g][i];
    if (i === 0 || sol >= (t.by_sol || 1e9) || ((t.from || []).some(has) && wasMade(t.made)) || T1.tiers[g].slice(i).some(x => x.kinds.some(has))) return tierOpened[key] = true;
    return false;
  };
  const E = plan.earn ? Object.fromEntries(steps.map(s => [s.id, s])) : null, M = plan.mood, moods = M ? M.spread.map(x => ({ x, v: M.base + M.bonus + x, off: 0 })) : null;   // the slower start: every step has a price in goods, no dates
  const label = r => (D.names[r] || r).toLowerCase(), marsMade = new Set(T1.mars_made || []);
  const nodeName = n => (T1.tree['node:' + n] || T1.nodes[n] || {}).label || n;
  const locked = (kind, sol) => {
    const k = K[kind], t = tierOf[kind], nd = T1.nodes[k.node], own = (T1.kind_needs || {})[kind];
    if (t && !tierOpen(t.g, t.i, sol)) { const w = !(t.t.from || []).some(has) ? K[t.t.from[0]]?.name : (t.t.made || []).filter(m => !m.split('|').some(x => made[x] > 0.5)).map(m => label(m.split('|')[0])).join(', '); return 'first ' + w; }
    if (own && (own.from || []).length && !own.from.some(has)) return 'first ' + K[own.from[0]].name;
    if (own && !wasMade(own.made)) return 'first ' + own.made.map(label).join(', ');
    if (nd?.research && !done[k.node] && (nd.research.for_kits || Object.keys(k.cost).some(r => marsMade.has(r)))) return 'research: ' + nodeName(k.node);
    return null;
  };
  // what may be placed: said once, the moment it opens
  const free = {}; for (const k in K) free[k] = !locked(k, 0);
  // money: Earth's goals the estimate can see, and the lab's results
  const goals = (D.goals || []).map(g => ({ ...g, met: false, base: g.fresh ? 0 : 0 }));
  const goalMet = (g, sol) => g.built ? (count[g.built] || 0) >= (g.id === 'tiles' ? (start.goal_counts || {}).tiles || g.count : g.count || 1) : g.made ? (made[g.made] || 0) >= g.kg : g.alive_at_sol ? sol >= g.alive_at_sol : g.crew_at_least ? crew >= g.crew_at_least
    : g.fitted ? Object.values(fits).flat().filter(f => f !== 'robotics_kit').length >= g.fitted : g.alive_through === 'first_storm' ? stormOver : false;
  const rec = (k, v) => (series[k] = series[k] || new Float32Array(T))[t] = v;
  const S = D.storm, stormAt = sol => { const x = sol - L.storm_sol; return x < 0 ? 0 : x < S.ramp_sols ? x / S.ramp_sols : x < S.ramp_sols + S.hold_sols ? 1 : Math.max(0, 1 - (x - S.ramp_sols - S.hold_sols) / S.decay_sols); };
  const offAt = (kind, sol) => (plan.off?.[kind] || []).some(o => sol >= o[0] && sol < o[1]);
  const keepOf = r => { if (plan.keep?.[r] != null) return plan.keep[r]; const k = targets[r]?.keep; return k ? Math.min(k.most_kg || 1e9, k.kg + (k.per_person_kg || 0) * crew) : 1e9; };
  const price = k => K[k].price;
  const bench = b => b.kind === 'workshop' || b.kind === 'metal_shop' || b.kind === 'supply_works';
  const machine = b => b.k.seats > 0 && b.kind !== 'science_lab';
  const made4 = b => machine(b) || !b.k.seats && !b.k.gen && !b.k.volume_m3 && b.k.conv.some(c => Object.keys(c.out).some(o => ['o2_bottled', 'n2_bottled', 'water_clean', 'food', 'compost'].includes(o)) && !c.in.water_dirty);
  let t = 0, waterLab = 0, desk = 0, carrying = 0, outLeft = 1e9; const HL = E && plan.haul, route = {}, hauls = []; const sick = []; let worn = 0, lacks = {}, made1 = 0, happy = 0, prize = null;
  const sky = (table, sol, h) => { const a = Math.min(table.length - 2, Math.floor(sol / D.sky_step)), f = Math.min(1, sol / D.sky_step - a); return table[a][h] * (1 - f) + table[a + 1][h] * f; };

  for (t = 0; t < T; t++) {
    const sol = t / N, h = t % N, hour = 24 * h / N, storm = stormAt(sol);
    if (storm > 0 && !stormSaid) { stormSaid = true; say(sol, 'storm', 'Dust storm'); }
    if (stormSaid && !stormOver && storm === 0) { stormOver = true; say(sol, 'storm_over', 'Storm over'); }
    // ---- the ship
    if (!landed && sol >= L.landing_sol) {
      landed = true; const bunks = open.reduce((a, b) => a + b.k.bunks, 0), seats = Math.max(0, Math.min(L.landing_people, bunks - crew));
      crew += seats; say(sol, 'land', seats ? seats + ' people land' : 'Ship lands, no free beds');
      const c = { ...(Array.isArray(D.founding) ? D.founding[0] : D.founding).cargo, ...plan.cargo };
      for (const k in c) if (k.startsWith('kit:')) kits[k.slice(4)] = (kits[k.slice(4)] || 0) + c[k]; else { const it = D.catalogue[k]; if (it?.resource) stock[it.resource] = (stock[it.resource] || 0) + it.kg * c[k]; }
      stock.food += seats * 250;
    }
    // ---- power made
    const sun = sky(D.sun_w, sol, h) * (1 - storm * (1 - S.peak_insolation)) * (sol < 0.3 ? start.panel_dust || 1 : L.dust);
    let solar = 0, wind = 0, fission = 0, waste = 0;
    for (const b of open) { const g = b.k.gen; if (!g || b.kind === 'dig_site') continue; if (g.law === 'solar') solar += sun * g.kw_per_sun * (g.times ?? 1); else if (g.law === 'wind') wind += (g.kw[h] * (1 - storm) + g.kw_storm[h] * storm) * (g.times ?? 1); else { fission += g.kw; if (b.kind.startsWith('kilopower')) waste += g.kw * (g.heat_ratio || 0); } }
    const makes = solar + wind + fission, kwh = kwhCap(), soc = kwh > 0 ? battery / kwh : 0;
    // ---- hands
    const day = hour >= 7 && hour < 20; let glad = 1, away = 0;
    if (M) { [glad, away] = feel(sol, h === 0); }
    people = day ? (crew - away - desk) * L.pace * glad : 0;   // desk: somebody who sits at a control desk all day
    if (E) { made1 = 0; const q = Math.min(N, t); for (let i = t - q; i < t; i++) made1 += series.makes[i] / q; if (!q) made1 = makes; }
    let left = people, building = 0, atLab = 0, atPlant = 0; carrying = 0; if (HL?.out_h && h === 0) outLeft = HL.out_h * HL.out_share * crew;
    const missing = {}, saved = {}; let asking = 0, steelHeld = 0, upkeep = 0, powerHeld = 0;
    // sites: which start, what they get
    let working = 0; for (const s of steps) if (s.st === 'build' && !s.why) working++;   // one that waits for material holds nobody up
    for (const s of steps) {
      if (s.st !== 'wait') continue;
      if (sol < (s.at || 0)) { s.why = 'your start date'; continue; }
      if (E) { earn(s, sol); continue; }
      if (s.do === 'survey') { if (has('science_lab')) { s.st = 'survey'; s.from = sol; } else s.why = 'lab'; continue; }
      if (s.do === 'buy') { const it = D.catalogue[s.item], p = D.depot.stock[s.item]?.price ?? it.price; if (money >= p) { money -= p; s.st = 'drop'; s.from = sol; s.lands = sol + D.depot.drop_sols; } else s.why = 'money: ' + Math.round(money) + ' of ' + p; continue; }
      if (working >= L.sites) { s.why = 'its turn'; continue; }
      const def = s.do === 'fit' ? fitOf(s.fit) : K[s.kind];
      if (!def) { s.why = 'not in the game'; continue; }
      if (s.do === 'fit') {
        if (!has(s.kind)) { s.why = 'first ' + K[s.kind].name; continue; }
        const nd = def.unlock; if (T1.nodes[nd]?.research && !done[nd] && !def.from_earth) { s.why = 'research: ' + nodeName(nd); continue; }
      } else {
        const why = locked(s.kind, sol); if (why) { s.why = why; continue; }
        if (def.upgrades && !has(def.upgrades)) { s.why = 'first ' + K[def.upgrades].name; continue; }
        if (s.kind === 'ice_drill' && !steps.some(x => x.do === 'survey' && x.st === 'done') && steps.some(x => x.do === 'survey')) { s.why = 'ice to be found'; continue; }
        if (def.kit_kg > 0 && !s.paid) {
          if ((kits[s.kind] || 0) >= s.n) { kits[s.kind] -= s.n; s.paid = true; }
          else { const p = (price(s.kind) ?? 0) * s.n; if (money < p) { s.why = 'money: ' + Math.round(money) + ' of ' + p; continue; } money -= p; s.paid = true; s.bought = p; s.lands = sol + D.depot.drop_sols; }
        }
        if (s.lands > sol) { s.why = 'kit on its way'; continue; }
      }
      if (s.move && !s.moved) { const a = fits[s.move], j = a ? a.indexOf(s.fit) : -1; if (j < 0) { s.why = 'first a kit on ' + K[s.move].name; continue; } a.splice(j, 1); s.moved = true; for (const r in def.cost) stock[r] = (stock[r] || 0) + def.cost[r]; }
      s.st = 'build'; s.from = sol; s.why = ''; working++;
      s.need = {}; for (const r in def.cost) s.need[r] = def.cost[r] * s.n; s.hours = def.crew_hours * s.n; s.men = def.crew * (s.n > 1 ? Math.min(s.n, 4) : 1); s.tools = def.tools_kw;
    }
    // the slower start: a thing is on offer once what it hangs on stands. It starts when its goods (only what did not land), its air and the power to run it are there and the crew has a free pair of hands for a site
    function earn(s, sol) {
      const first = (s.after || []).find(i => E[i] && E[i].st !== 'done'); if (first) { s.why = 'first ' + (E[first].kind ? K[E[first].kind].name : E[first].do === 'lab' ? 'the lab: ' + E[first].label || nodeName(E[first].job) : 'the ice'); return; }
      if (s.offer == null) { s.offer = sol; const d = s.do === 'build' ? K[s.kind] : null; s.asks = { h: s.hours || (d ? d.crew_hours * s.n * (d.kit_kg >= 100 ? plan.work_times : 1) : s.do === 'fit' ? fitOf(s.fit).crew_hours : 0), air: airOf(d), kw: d ? loadOf(d) - (d.upgrades ? loadOf(K[d.upgrades]) : 0) : 0 }; if (s.lane !== 'start') say(sol, 'unlock', titleOf(s), s.id); }
      const price = s.price || {}, short = [], have = r => (stock[r] || 0) - (r === 'water_clean' ? 100 * crew : 0) - (saved[r] || 0);
      const k = s.do === 'build' ? K[s.kind] : null, air = airOf(k), draws = k ? loadOf(k) - (k.upgrades ? loadOf(K[k.upgrades]) : 0) : 0;
      for (const r in price) if (have(r) < price[r] - KG) short.push(r);
      const noAir = air > KG && stock.n2_bottled - 5 - (saved.n2_bottled || 0) < air;
      if (short.length || noAir) { if (!plan.one_order || asking++ < plan.one_order) for (const r of short) missing[r] = (missing[r] || 0) + price[r] - Math.max(0, have(r)); for (const r in price) saved[r] = (saved[r] || 0) + price[r]; if (air > 0) saved.n2_bottled = (saved.n2_bottled || 0) + air; if (short.includes('steel') && !missing.beams && !missing.panels) steelHeld = saved.steel; s.why = [...short.map(label), ...(noAir ? ['air to fill it'] : [])].join(', '); return; }
      if (!s.any_power && draws > 0 && (plan.settings ? least() + leastOf(k) - (k.upgrades ? leastOf(K[k.upgrades]) : 0) : drawn() + draws) + powerHeld > made1 * plan.power_share) { powerHeld += plan.settings ? leastOf(k) : draws; s.why = 'power'; return; }
      if (s.do !== 'survey' && s.do !== 'lab' && working >= plan.sites_at_once) { s.why = 'hands'; return; }
      for (const r in price) stock[r] -= price[r];
      s.paid = sol; s.from = sol; s.why = ''; say(sol, 'earned', titleOf(s), s.id);
      if (s.do === 'survey') { s.st = 'survey'; return; } if (s.do === 'lab') { s.st = 'lab'; return; }
      const def = s.do === 'fit' ? fitOf(s.fit) : k; s.st = 'build'; s.need = {}; s.got = {}; s.hours = def.crew_hours * s.n * (k && k.kit_kg >= 100 ? plan.work_times : 1); s.men = def.crew * (s.n > 1 ? Math.min(s.n, 4) : 1); s.tools = def.tools_kw; working++;
      if (HL) { s.haul = 0; s.hauled = 0; for (const r in price) if (HL.solid.includes(r) && price[r] > KG) bring(s, r, price[r]); if (s.do === 'build' && k.kit_kg * s.n > KG && !k.upgrades) bring(s, 'kits', k.kit_kg * s.n); }
    }
    function airOf(k) { return k?.volume_m3 ? Math.max(0, k.volume_m3 - (k.upgrades ? K[k.upgrades].volume_m3 : 0)) * D.air_n2_kg_m3 : 0; }
    // what a building draws round the clock, roughly: a machine flat out, a bench a third of the time, a room its cabin systems and (without reactor heat) its heaters
    function loadOf(k) { return flat(k); }
    function flat(k) { const kw = k.conv.filter(c => c.law === 'fixed' || Object.keys(c.out).length).map(c => c.in.power || 0), most = Math.max(0, ...kw); if (k.name === K.base_t1.name) return 3.1; if (k.name === K.base_t2.name) return 4.5 + (L.heat_pipe ? 0 : 1.4); return (k.ua_w_k ? (k.seats ? most * .35 : k.conv.filter(c => /cabin|keep|table/i.test(c.name)).reduce((a, c) => a + c.in.power, 0) + k.conv.reduce((a, c) => a + (c.out.o2_bottled ? c.in.power * .75 : c.out.n2_bottled ? c.in.power : 0), 0)) + (L.heat_pipe ? 0 : k.ua_w_k * .06) : k.gen ? 0 : most * (k.conv.some(c => c.out.o2_bottled && c.law === 'co2_electrolysis') ? .3 : 1)); }
    // the same with every machine on its power saving setting: what the player counts with before placing one more
    function leastOf(k) { return loadOf(k) * (k.volume_m3 || !k.conv.length ? 1 : plan.gears.saving[1]); }
    function least() { return drawn(leastOf); }
    function drawn(loadOf = flat) { return open.reduce((a, b) => a + (b.k.gen || plan.off?.[b.kind] ? 0 : loadOf(b.k)), 0) + steps.reduce((a, s) => a + ((s.st === 'build' || s.st === 'air') && s.do === 'build' && !s.any_power ? loadOf(K[s.kind]) - (K[s.kind].upgrades ? loadOf(K[K[s.kind].upgrades]) : 0) : 0), 0); }
    function titleOf(s) { return s.do === 'survey' ? 'The rover goes looking for ice' : s.do === 'lab' ? 'Research: ' + (s.label || nodeName(s.job)) : s.do === 'fit' ? fitOf(s.fit).name + ': ' + K[s.kind].name : (s.n > 1 ? s.n + ' x ' : '') + K[s.kind].name; }
    // mood, ROUGH: each need starts to hurt at its sol unless what meets it stands; it changes the speed of all work, and somebody really fed up stays in bed for a sol
    function feel(sol, morning) {
      let to = M.base + M.bonus * (1 - ramp(sol, M.bonus_from, M.bonus_gone)); for (const n of M.needs) to += n.met_by.some(has) ? n.gives : -n.costs * ramp(sol, n.from, n.full);
      const speed = v => { const p = M.speed; let i = 1; while (i < p.length - 1 && v > p[i][0]) i++; const [a, b] = [p[i - 1], p[i]]; return b[1] + (Math.min(v, 1) - b[0]) * (b[1] - a[1]) / (b[0] - a[0]); }; let sum = 0, off = 0;
      for (const m of moods) { m.v += (Math.max(0, Math.min(1, to + m.x)) - m.v) * M.moves_per_sol / N; if (morning) { m.off = m.v < M.day_off_under ? 1 : 0; if (m.off) { m.v += M.day_off_gives; sick.push(sol); } } if (m.off) off++; sum += speed(m.v); }
      const v = moods.reduce((a, m) => a + m.v, 0) / moods.length; rec('mood', v); if (morning && sol > M.needs[1].from) { happy = v >= M.prize_over ? happy + 1 : 0; if (happy >= M.prize_sols && prize == null) { prize = sol; say(sol, 'prize', 'A happy crew'); } } rec('glad', sum / moods.length); return [sum / moods.length, off * crew / moods.length];
    }
    function ramp(x, a, b) { return Math.max(0, Math.min(1, (x - a) / (b - a))); }
    function fitOf(id) { const u = D.fits[id]; if (!u) return null; const c = u.build_cost, cost = {}; for (const r in c) if (r.endsWith('_kg')) cost[r.slice(0, -3)] = c[r]; return { cost, crew_hours: c.crew_hours, crew: c.crew, tools_kw: c.power_kw || 0, unlock: u.unlock, from_earth: u.from_earth, name: u.label }; }
    for (const s of steps) if (s.st === 'build') for (const r in s.need) {
      const lack = s.need[r] - (s.got[r] || 0); if (lack <= KG) continue;
      const take = Math.min(lack, Math.max(0, stock[r] || 0)); stock[r] = (stock[r] || 0) - take; s.got[r] = (s.got[r] || 0) + take;
      if (lack - take > KG) missing[r] = (missing[r] || 0) + lack - take;
    }
    if (missing.panels) { missing.steel = (missing.steel || 0) + missing.panels * .85; missing.polymer = (missing.polymer || 0) + missing.panels * .15; }
    if (missing.beams) missing.steel = (missing.steel || 0) + missing.beams;
    // ---- what every plant would do this half hour
    if (E && plan.settings) { for (const r in missing) lacks[r] = 1; if (h === 0) { setAll(); lacks = {}; } }
    const stormSlow = 1 - storm * 0.3, plants = [];
    for (const b of open) {
      b.run = 0; b.rest = 0; if (!machine(b) || offAt(b.kind, sol) || b.opens > sol) continue;
      let cv = null, goal = '';
      const wants = c => { if (E && Object.keys(c.out).some(o => plan.goods_box?.[o] && E['b_' + plan.goods_box[o]] && !done['b_' + plan.goods_box[o]])) return null; const r = Object.keys(c.out).find(x => x !== 'o2_bottled' && x !== 'slag' && x !== 'scrap') || Object.keys(c.out)[0]; if (!r) return null;
        const lim = targets[r]?.keep ? Math.max(keepOf(r), (missing[r] || 0)) : (cap[r] || 0) * 0.98; if ((stock[r] || 0) >= Math.min(lim, cap[r] ?? 1e9) - KG && !missing[r]) return null;
        for (const i in c.in) if (i !== 'power') { const back = i === 'steel' ? L.steel_back_kg + steelHeld : i === 'water_clean' ? waterKept(b.k.family === 'food' ? 'food' : 'industry') : 0; if ((stock[i] || 0) - back < c.in[i] * dtH) { b.why = label(i); b.rest = 4; return null; } }
        return r; };
      b.why = ''; if (HL && unbrought(b.kind)) { b.why = 'a load to be brought'; b.rest = 2; continue; }
      const list = b.k.makes;
      if (bench(b)) { const first = list.map(c => ({ c, r: Object.keys(c.out)[0] })).filter(x => { b.rest = 0; x.ok = wants(x.c); return x.ok || plan.one_order && b.rest === 4; }); const line = E && Object.keys(missing), rank = x => (missing[x.r] ? (E ? line.indexOf(x.r) / 10 - (x.r === 'beams' ? 0 : x.r === 'panels' ? 1 : x.r === 'spares' ? 2 : 3) : 0) : 10) + (x.r === 'beams' ? 0 : x.r === 'panels' ? 1 : x.r === 'spares' ? 2 : 3); first.sort((p, q) => rank(p) - rank(q)); b.rest = first.length && !first[0].ok ? 4 : 0; if (first.length && !b.rest) { cv = first[0].c; goal = first[0].r; b.why = ''; } }
      else for (const c of list) { const r = wants(c); if (r) { cv = c; goal = r; b.why = ''; break; } }
      if (!cv) { if (!b.rest) b.rest = 3; continue; }
      b.rest = 0;
      plants.push({ b, cv, goal, seats: b.k.seats, robot: (fits[b.kind] || []).some(f => f.startsWith('robotics')), alone: E && plan.alone && !bench(b), gear: gearOf(b) });
    }
    // the slower start's three power settings. By itself: every morning, with the power the machines had yesterday, all on saving first, then the ones on top of the list up to sustain, then to high (what the Hard drive does today, so only where one is fitted)
    function gearOf(b) { const hard = (fits[b.kind] || []).includes('hard_drive'); if (!E || !plan.settings) return hard ? [1.4, 1.8] : [1, 1]; return plan.gears[b.set || 'sustain']; }
    function setAll() {
      const q = Math.min(N, t), mean = k => { let a = 0; for (let i = t - q; i < t; i++) a += (series[k]?.[i] || 0) / Math.max(1, q); return a; }, list = [];
      for (const b of open) { const own = b.k.conv.filter(c => c.in.power && Object.keys(c.out).some(o => ['o2_bottled', 'n2_bottled', 'water_clean'].includes(o)) && !c.in.water_dirty), m = machine(b), kw = m ? Math.max(0, ...b.k.makes.map(c => c.in.power || 0)) : !b.k.seats && own.length ? own.reduce((a, c) => a + c.in.power, 0) : 0; if (!kw || offAt(b.kind, sol)) continue;
        const use = b.asked == null ? kw : b.asked / N; b.asked = 0; const by = plan.set?.[b.kind]; b.set = by ? ['', 'saving', 'sustain', 'high'][by] : 'saving'; list.push({ b, by, kw: use, rank: m ? b.k.makes.some(c => lacks[Object.keys(c.out)[0]]) ? 1 : 2 : 0 }); }
      let room = made1 - mean('living') - mean('heat') - list.reduce((a, x) => a + x.kw * plan.gears[x.b.set][1], 0); list.sort((a, b) => a.rank - b.rank);
      for (const g of ['sustain', 'high']) for (const x of list) { const more = x.kw * (plan.gears[g][1] - plan.gears[x.b.set][1]); if (!x.by && more <= room && (g !== 'high' || (fits[x.b.kind] || []).includes('hard_drive'))) { x.b.set = g; room -= more; } }
    }
    // clean water a band leaves for the crew: so much a head (a share of the tanks before 28 Dec)
    function waterKept(band) { const w = targets.water_clean; return w?.keep_per_person_kg ? (w.keep_per_person_kg[band] ?? 0) * crew : (cap.water_clean || 0) * (w?.reserve_floor?.[band] ?? 0); }
    // ---- goods that have to be moved (timeline-tiers.json, haul): what a machine eats is owed on its route and brought a load at a time, what a site needs is there before that part of it is built. People take a cart, a haul rover once it stands (with a driver, or by itself once it may and knows the way)
    function way(r, to) { const id = r + '>' + to, rich = r === 'regolith' && to === 'smelter' && has('rich_field'), key = rich ? 'rich dirt>smelter' : id; return route[key] ??= { id: key, r, to, m: rich ? HL.rich_m : HL.metres[id] ?? HL.metres[r + '>site'] ?? HL.metres[r] ?? 30, owed: 0, trips: 0, kg: 0 }; }
    function owe(r, to, kg) { if (HL.solid.includes(r) && kg > 0) way(r, to).owed += kg; }
    function unbrought(kind) { return Object.values(route).some(w => w.to === kind && w.owed > 2 * (w.r === 'regolith' && has('haul_rover') ? HL.rover.kg : HL.cart_kg)); }
    function bring(s, r, kg) { s.haul += kg; (s.loads ??= []).push({ w: way(r, 'site'), kg }); }
    function carry() {
      const self = HL.self && (HL.self.from ? sol >= HL.self.from : true) && has('haul_rover'), wheels = has('haul_rover'); let hands = left * HL.most, rover = wheels ? dtH : 0;
      const jobs = []; for (const s of steps) if (s.st === 'build' && s.loads) for (const l of s.loads) if (l.kg > KG) jobs.push({ w: l.w, kg: l.kg, done: x => { l.kg -= x; s.hauled += x; } });
      for (const k in route) { const w = route[k]; if (w.owed >= (HL.small.includes(w.r) ? HL.hand_kg : wheels ? HL.rover.kg * HL.rover.least : HL.cart_kg) || w.on) jobs.push({ w, kg: w.owed, plant: true, done: x => { w.owed -= x; w.on = w.owed > KG; } }); }
      for (const j of jobs) {
        const w = j.w, worn = Math.min(1, w.trips / HL.path_trips), v = HL.walk_m_h * (HL.fresh + (HL.worn - HL.fresh) * worn), cartH = kg => (w.m / (HL.walk_m_h * (1 + .25 * worn)) + w.m / v + HL.load_h) / Math.min(HL.cart_kg, Math.max(kg, KG)) ;
        let kg = j.kg;
        const R = HL.rover, full = Math.min(R.kg, Math.max(kg, w.big || 0)), can = wheels && (w.big || kg >= R.kg * R.least);
        if (can && rover > KG) { w.big = Math.max(w.big || 0, Math.min(R.kg, kg)); const load1 = w.big, robot = self && w.trips >= HL.self.trips, clock = (2 * w.m / R.m_h + load1 / R.load_kg_h + load1 / R.unload_kg_h) / load1, man = (robot ? HL.self.hands_h / load1 : clock), x = Math.min(kg, rover / clock, robot ? (man > 0 ? Math.min(hands * dtH, outNow()) / man : 1e9) : Math.min(hands * dtH, outNow()) / man);
          if (x > 0) { rover -= x * clock; spend(w, x, x * man, load1, robot ? 'self' : 'rover'); j.done(x); kg -= x; battery = Math.max(0, battery - x * w.m * 2 * (R.mass_kg / load1 + .5) * R.kwh_kg_m); } if (kg <= KG) w.big = 0; }
        else if (hands > KG && !can) { const one = cartH(kg > HL.cart_kg ? HL.cart_kg : Math.max(kg, w.part || 0)); w.part = Math.max(w.part || 0, Math.min(kg, HL.cart_kg)); const x = Math.min(kg, Math.min(hands * dtH, outNow()) / one); if (x > 0) { spend(w, x, x * one, Math.min(HL.cart_kg, w.part), 'cart'); j.done(x); if (kg - x <= KG) w.part = 0; } }
      }
      function outNow() { return HL.out_h ? Math.max(0, outLeft) : 1e9; }
      function spend(w, x, hours, size, how) { const p = hours / dtH; hands -= p; left -= p; carrying += p; outLeft -= hours; w.trips += x / size; w.kg += x; hauls.push([sol, w.id, how, x, hours]); }
    }
    // one person makes what a site lacks first (Walk.cs PickMaker), then whoever is kept at the lab bench, then the sites, then the other plants share
    for (const p of plants) p.hands = 0;
    if (E && day) { let h = 0; for (const b of open) if (!plan.off?.[b.kind]) h += b.k.volume_m3 ? plan.upkeep_h.room : b.k.gen || b.k.kwh ? plan.upkeep_h.power : machine(b) || b.k.makes.length ? plan.upkeep_h.machine : 0; const x = Math.min(left * .8, h / (13 * D.sol_h / 24)); left -= x; upkeep = x; if (HL) { outLeft -= x * HL.upkeep_out * dtH; carry(); } sites(left * plan.builders); }   // the slower start: everything that stands wants looking after, every sol; then the site, then the benches
    const kept = E && plan.lab_first && steps.some(s => s.st === 'lab') ? Math.min((plan.lab_people || 1) * L.pace * glad, left) : 0;   // research first: the lab's person sits down before the workshop's
    for (const p of plants) if (!p.robot && !p.alone && missing[p.goal]) { const x = Math.min(1, p.seats, left - kept); p.hands = x; left -= x; atPlant += x; }
    const job = has('science_lab') && open.some(b => b.kind === 'science_lab' && !(b.opens > sol)) ? nextJob() : null;
    function nextJob() { const j = lab.find(x => x.st !== 'done' && ready(x)); return j && sol >= (j.at || 0) ? j : null; }
    function ready(j) { if (j.step) return j.step.st === 'lab'; if (j.job.startsWith('exp:')) { const x = T1.experiments[j.job.slice(4)]; if (!x) return false; if (x.core) return steps.some(s => s.do === 'survey' && s.st === 'done') || !steps.some(s => s.do === 'survey'); if ((x.requires || []).includes('comms')) return has('comms_mast'); return treeOk(j.job); } return !!T1.nodes[j.job]?.research && treeOk('node:' + j.job); }
    function treeOk(id) { const n = T1.tree[id]; return !n || (n.after || []).every(a => done[a.replace('node:', '')]); }
    if (job) { atLab = Math.min(left, 2, plan.lab_people ? plan.lab_people * L.pace * glad : L.lab_people); left -= atLab; }
    sites(left);
    function sites(hands) { for (const s of steps) if (s.st === 'build' && hands > KG) {
      let most = 1; for (const r in s.need) most = Math.min(most, (s.got[r] || 0) / s.need[r]);
      if (s.prog >= most * s.hours - KG) { s.why = Object.keys(s.need).filter(r => s.need[r] - (s.got[r] || 0) > KG).map(label).join(', '); continue; }
      const part = HL && s.haul ? s.hauled / s.haul : 1; if (s.prog >= part * s.hours - KG) { s.why = 'its goods carried here'; continue; } if (HL && !HL.inside.includes(s.kind) && s.do === 'build' && outLeft <= KG) { s.why = 'time outside'; continue; } most = Math.min(most, part);
      s.why = ''; const x = Math.min(4, hands), speed = Math.min(x, s.men) + Math.max(0, x - s.men) * L.helpers;
      s.prog = Math.min(most * s.hours, s.prog + speed * dtH * stormSlow); s.work = true; s.on[Math.floor(sol)] = (s.on[Math.floor(sol)] || 0) + x * dtH; left -= x; hands -= x; building += x; if (HL && !HL.inside.includes(s.kind) && s.do === 'build') outLeft -= x * dtH;
    } }
    const open2 = plants.filter(p => !p.robot && !p.alone && p.hands < p.seats), inBand = p => p.cv.band === 'food' || p.cv.band === 'life_support', seatsWanted = open2.reduce((a, p) => a + (inBand(p) ? 0 : p.seats - p.hands), 0);
    for (const p of open2) if (inBand(p)) { const x = Math.min(p.seats - p.hands, left); p.hands += x; left -= x; atPlant += x; }   // water and food before industry, as the bands go
    const share = seatsWanted > 0 ? Math.min(1, left / seatsWanted) : 0;
    for (const p of open2) if (!inBand(p)) { const x = (p.seats - p.hands) * share; p.hands += x; atPlant += x; }
    // ---- power: every load in its band, then the bands from the top
    const load = { life_support: 0, homes: 0, food: 0, industry: 0, research: 0 }, out = sky(D.outside_k, sol, h);
    let heat = 0, inside = 0, rooms = 0;
    const pipe = L.heat_pipe ? waste * L.heat_arrives : 0;
    const dirty = (C.water_kg_d + C.metabolic_water_kg_d) * crew / 24, breath = C.o2_kg_d * crew / 24; let clean = dirty, air = breath, co2 = C.co2_kg_d * crew / 24;
    for (const b of open) {
      const k = b.k; let own = 0;
      if (offAt(b.kind, sol) && !k.seats) continue;
      for (const c of k.conv) {
        const w = c.in.power || 0; if (!w) continue; let run = 0;
        if (c.out.water_clean && c.in.water_dirty) { run = Math.min(1, clean / c.in.water_dirty); clean -= run * c.in.water_dirty; }
        else if (c.in.co2) { run = Math.min(1, co2 / c.in.co2); co2 -= run * c.in.co2; }
        else if (c.law === 'electrolysis') { run = Math.min(1, 0.5 * air / c.out.o2); air -= run * c.out.o2; stock.water_clean -= run * (c.in.water_clean || 0) * dtH; }
        else if (c.law === 'fixed' && !Object.keys(c.out).length && !/lamp|pool/i.test(c.name)) run = 1;
        else if (c.law === 'receiver') run = 1; else if (c.law === 'radio' || c.law === 'laser') run = 0.6;
        else continue;
        if (b.opens > sol && !c.in.co2) run = 0;
        own += run * w; load.life_support += run * w;
      }
      const lamps = k.place_kw * (hour > 6 && hour < 23 ? 0.6 : 0.1); own += lamps; load.homes += lamps;
      if (k.ua_w_k) { const gains = own * 0.7 + (k.bunks ? Math.min(k.bunks, crew) * 0.06 : 0); let need = Math.max(0, H && k.cap_kwh_k ? roomNeeds(b, k, gains) : k.ua_w_k * (293.15 - out) / 1000 - gains); if (b.opens > sol) need = Math.max(need, k.heater_kw); need = Math.min(need, k.heater_kw || need); heat += need; rooms++; if (H && k.cap_kwh_k) b.temp += (need + gains - k.ua_w_k * (b.temp - out) / 1000) * dtH / k.cap_kwh_k; if (b.temp > 297) b.temp = 297; }
      inside += own;
    }
    // a room nobody sleeps in cools by itself at night, never so low that its heater can't have it warm by the morning (HeatWear.cs NightFloorK)
    function roomNeeds(b, k, gains) {
      b.temp ??= H.comfort_floor_k; let hold = H.comfort_floor_k; const left = ((C.sleep_to_h - hour) % 24 + 24) % 24, night = left > 0 && left <= ((C.sleep_to_h - C.sleep_from_h) % 24 + 24) % 24;
      if (offAt(b.kind, sol) && !k.bunks) hold = H.off_floor_k;
      else if (night && !k.bunks) { const ends = out + H.empty_night_heater_share * k.heater_kw * 1000 / k.ua_w_k; if (ends > H.empty_night_ready_k) hold = Math.min(H.comfort_floor_k, Math.max(H.empty_night_k, ends - (ends - H.empty_night_ready_k) * Math.exp(left / 24 * D.sol_h * k.ua_w_k / 1000 / k.cap_kwh_k))); }
      return k.ua_w_k * (b.temp - out) / 1000 - gains + k.cap_kwh_k * (hold - b.temp) / dtH;
    }
    const piped = Math.min(heat, pipe), electric = heat - piped; load.life_support += electric;
    const loads = [];
    for (const p of plants) { const band = p.cv.band, full = p.cv.in.power || 0, want = p.alone ? 1 : p.robot ? .7 : Math.min(1, p.hands / p.seats); if (want <= 0) p.b.rest = 2; if (want > 0) p.b.asked = (p.b.asked || 0) + full * want, loads.push({ band, kw: full * want * p.gear[1], act: g => plantRuns(p, want * g) }); }
    for (const b of open) {   // plants nobody has to stand at
      if (b.k.seats || offAt(b.kind, sol) || b.opens > sol) continue;
      for (const c of b.k.conv) {
        const r = Object.keys(c.out).find(x => ['o2_bottled', 'n2_bottled', 'water_clean', 'food', 'compost'].includes(x)); if (!r || c.in.water_dirty) continue;
        if ((stock[r] || 0) > (cap[r] || 0) * (r === 'o2_bottled' ? .8 : .97)) { b.rest = 3; continue; }
        if (HL && unbrought(b.kind)) { b.why = 'a load to be brought'; b.rest = 2; continue; }
        if (Object.keys(c.in).some(i => i !== 'power' && (stock[i] || 0) - (i === 'water_clean' && targets.water_clean?.keep_per_person_kg ? waterKept(c.band) : 0) < c.in[i] * dtH)) { b.why = label(Object.keys(c.in).find(i => i !== 'power')); b.rest = 4; continue; }
        const band = r === 'n2_bottled' ? c.band : r === 'o2_bottled' && stock[r] > 10 * C.o2_kg_d * crew ? 'research' : c.band;
        const lit = c.law === 'crop' && !c.in.power ? Math.min(1, sun / 300) : 1;
        const G = E && plan.settings && b.set ? plan.gears[b.set] : [1, 1]; b.asked = (b.asked || 0) + (c.in.power || 0) * lit; loads.push({ band, kw: (c.in.power || 0) * lit * G[1], act: g => { g *= G[0]; b.run = g * lit; wearHigh(b, g); for (const i in c.in) if (i !== 'power') { stock[i] -= c.in[i] * g * lit * dtH; if (HL) owe(i, b.kind, c.in[i] * g * lit * dtH); } for (const o in c.out) add(o, c.out[o] * g * lit * dtH); } });
      }
    }
    if (atLab > 0) loads.push({ band: 'research', kw: 1, act: g => labRuns(g) });
    const tools = steps.reduce((a, s) => a + (s.work ? s.tools : 0), 0); if (tools) load.industry += tools; for (const s of steps) s.work = false;
    function add(r, kg) { const x = Math.min(kg, Math.max(0, (cap[r] ?? 1e9) - (stock[r] || 0))); stock[r] = (stock[r] || 0) + x; made[r] = (made[r] || 0) + kg; if (firstMade[r] == null && made[r] >= 1) { firstMade[r] = sol; if (!['o2_bottled', 'scrap', 'slag', 'compost'].includes(r)) say(sol, 'first', 'First ' + label(r), r); } }
    function plantRuns(p, g) { const b = p.b; g *= p.gear[0]; if (HL) { for (const i in p.cv.in) owe(i, b.kind, p.cv.in[i] * g * dtH); if (p.cv.out.slag) owe('slag', 'slag_heap', p.cv.out.slag * g * dtH); } b.run = Math.max(b.run, g); wearHigh(b, g); for (const i in p.cv.in) if (i !== 'power') stock[i] = Math.max(0, (stock[i] || 0) - p.cv.in[i] * g * dtH); for (const o in p.cv.out) add(o, p.cv.out[o] * g * dtH); }
    function wearHigh(b, g) { if (E && plan.settings && b.set === 'high') { const x = Math.min(stock.spares || 0, (plan.wear[b.kind] || 0) * (1 / plan.high_life - 1) * g / plan.gears.high[0] * dtH); stock.spares -= x; worn += x; } }
    function labRuns(g) {
      const x = job.job.startsWith('exp:') ? T1.experiments[job.job.slice(4)] : T1.nodes[job.job]?.research || { lab_hours: job.step.hours, label: job.step.label }; if (job.st === 'wait') { job.st = 'on'; job.from = sol; }
      job.prog += atLab * g * dtH; if (x.water_lost_kg) stock.water_clean -= x.water_lost_kg * Math.min(1, atLab * g * dtH / x.lab_hours);
      if (job.prog >= (job.step?.hours || x.lab_hours)) { if (job.step) { job.step.st = 'done'; job.step.end = job.step.open = sol; } job.st = 'done'; job.end = sol; done[job.job] = true; if (x.points) money += x.points; say(sol, 'lab', 'Lab: ' + (T1.tree[job.job.startsWith('exp:') ? job.job : 'node:' + job.job]?.label || x.label || x.name), 'lab:' + job.job); }
    }
    let fresh = makes, short = 0, used = 0, machines = 0;
    // under its mark the battery charges before these bands get any fresh power, and they come back a little over it (Solver.cs Charge)
    if (first) charging = soc < first.under || (charging && soc < first.under + D.spine.resume_over);
    const held = charging ? Math.min(open.reduce((a, b) => a + b.k.charge_kw, 0), Math.max(0, kwh - battery) / dtH / 0.9) : 0;
    for (const band of bandOrder) {
      const mine = loads.filter(l => l.band === band), want = load[band] + mine.reduce((a, l) => a + l.kw, 0); if (want <= 0) { continue; }
      const f = Math.min(charging && first.bands.includes(band) ? Math.max(0, fresh - held) : fresh, want); fresh -= f; let got = f;
      if (got < want && soc > (floor[band] || 0) + (band === 'industry' || band === 'research' ? .02 : 0)) { const x = Math.min(want - got, (battery - (floor[band] || 0) * kwh) / dtH, kwh / 5); if (x > 0) { battery -= x * dtH; got += x; } }
      const g = got / want; short += want - got; used += got; for (const l of mine) { l.act(g); machines += l.kw * g; }
    }
    if (loads.length) for (const l of loads) if (l.kw === 0 && l.act && !bandOrder.includes(l.band)) l.act(1);
    if (E) rec('waste', Math.max(0, fresh - (kwh - battery) / dtH / 0.9));
    battery = Math.min(kwh, battery + fresh * dtH * 0.9);
    // ---- people live
    stock.water_clean = Math.min(cap.water_clean, Math.max(0, stock.water_clean + (dirty * 0.935 - C.water_kg_d * crew / 24) * dtH)); stock.food -= C.food_kg_d * crew / 24 * dtH;
    stock.o2_bottled = Math.max(0, (stock.o2_bottled || 0) - 0.5 * breath * dtH); stock.n2_bottled = Math.max(0, stock.n2_bottled - L.gas_loss_kg / N);
    // ---- what got finished
    // what a tier changes besides standing there (timeline-tiers.json): more out of a machine, fewer hands at it, one more at the lab bench
    function gives(s) { const g = s.gives; if (!g) return; for (const w of ['in', 'out']) for (const k in g[w]) for (const c of K[k].conv) for (const o in g[w][k]) if (c[w][o]) c[w][o] *= g[w][k][o]; for (const k in g.flow) for (const c of K[k].conv) for (const o of [c.in, c.out]) for (const q in o) if (q !== 'power') o[q] *= g.flow[k]; for (const k in g.gen) K[k].gen.kw *= g.gen[k]; for (const k in g.seats) K[k].seats = g.seats[k]; if (g.lab) plan.lab_people += g.lab; desk += g.desk || 0; }
    for (const s of steps) {
      if (s.st === 'survey' && sol - s.from >= L.survey_sols) { s.st = 'done'; s.end = s.open = sol; say(sol, 'found', 'Ice found', s.id); }
      if (s.st === 'drop' && sol >= s.lands) { const it = D.catalogue[s.item]; s.st = 'done'; s.end = s.open = sol; stock[it.resource] = (stock[it.resource] || 0) + it.kg; cap[it.resource] = Math.max(cap[it.resource] || 0, stock[it.resource]); }
      if (s.st === 'build' && s.prog >= s.hours - KG && Object.keys(s.need).every(r => (s.got[r] || 0) >= s.need[r] - KG)) {
        s.built = sol;
        if (s.do === 'fit') { (fits[s.kind] = fits[s.kind] || []).push(s.fit); gives(s); s.st = 'done'; s.end = s.open = sol; say(sol, 'fit', fitOf(s.fit).name + ': ' + K[s.kind].name, s.id); continue; }
        const k = K[s.kind], old = k.upgrades ? open.find(b => b.kind === k.upgrades) : null;
        s.gas = !k.volume_m3 ? 0 : Math.max(0, (k.volume_m3 - (old ? old.k.volume_m3 : 0)) * D.air_n2_kg_m3) * s.n; s.gasGot = 0; s.st = k.volume_m3 ? 'air' : 'open'; s.warm = sol + (k.volume_m3 ? L.warm_sols : 0);
      }
      if (s.st === 'air') { const x = Math.min(s.gas - s.gasGot, Math.max(0, stock.n2_bottled - 5)); s.gasGot += x; stock.n2_bottled -= x; s.why = s.gasGot < s.gas - KG ? label('n2_bottled') : ''; if (s.gasGot >= s.gas - KG && sol >= s.warm) s.st = 'open'; }
      if (s.st === 'open') {
        const k = K[s.kind];
        for (let i = 0; i < s.n; i++) {
          if (k.upgrades) { const j = open.findIndex(b => b.kind === k.upgrades); if (j >= 0) { const o = open[j]; open.splice(j, 1); addCap(o.kind, -1); if (fits[o.kind]) fits[s.kind] = fits[o.kind]; } }
          stand(s.kind, sol, s.id); gives(s); if (k.kwh) battery += k.kwh * 0.5;
        }
        s.st = 'done'; s.end = s.built; s.open = sol; say(sol, 'open', (s.n > 1 ? s.n + ' x ' : '') + k.name, s.id);
      }
    }
    for (const g of goals) if (!g.met && goalMet(g, sol)) { g.met = true; money += g.pays || 0; }
    if (h % 4 === 0 && !E) for (const k in K) if (!free[k] && !locked(k, sol)) { free[k] = true; say(sol, 'unlock', K[k].name, k); }
    for (const s of steps) if (s.st !== 'done') { const w = s.why || (s.st === 'build' ? '' : s.st === 'drop' ? 'on its way' : ''); const last = s.spans[s.spans.length - 1]; if (last && last[2] === w && last[3] === s.st) last[1] = sol + 1 / N; else s.spans.push([sol, sol + 1 / N, w, s.st]); }
    // ---- the picture
    rec('solar', solar); rec('wind', wind); rec('fission', fission); rec('makes', makes); rec('battery', kwh > 0 ? battery / kwh : 0); rec('short', short);
    rec('heat', electric); rec('piped', piped); rec('machines', machines + tools); rec('living', Math.max(0, used - machines - electric - tools));
    rec('p_build', building); rec('p_plant', atPlant); rec('p_lab', atLab); if (E) { rec('p_upkeep', upkeep); rec('spare', made1 - drawn()); } if (HL) rec('p_haul', carrying); rec('p_free', Math.max(0, people - building - atPlant - atLab - upkeep - carrying)); rec('crew', crew); rec('money', money);
    for (const r of ['steel', 'beams', 'panels', 'bricks', 'polymer', 'glass', 'spares', 'n2_bottled', 'water_clean', 'o2_bottled', 'regolith', 'food', 'slag']) rec('s_' + r, stock[r] || 0);
    const seen = {}; for (const b of open) seen[b.kind] = Math.max(seen[b.kind] || 0, b.run || 0); for (const k in seen) if (K[k].shows) rec('r_' + k, seen[k]);
    // why a production building rests: 1 power, 2 nobody at it, 3 nothing needs what it makes, 4 what it works with has run out
    if (E) for (const b of open) if (made4(b) && !plan.unmeasured?.includes(b.kind)) rec('w_' + b.kind, (b.run || 0) > .02 ? 0 : b.rest || 1);
    if (E && plan.settings) for (const b of open) if (b.set) rec('set_' + b.kind, b.set === 'saving' ? 1 : b.set === 'sustain' ? 2 : 3);
  }
  for (const s of steps) if (s.st !== 'done' && !s.why) s.why = 'still going';
  return { hauls, route, steps, lab, ev, series, N, T, days, stock, made, crew, money, free, sick, prize, worn, quiet: quiet(ev, days, E ? 6 : 2) };
}

/// the stretches in which nothing new happens: nothing opens, stands, lands or is found for more than two sols (six in the slower start, which means to be slow)
function quiet(ev, days, over) {
  const at = [0, ...ev.map(e => e.sol).sort((a, b) => a - b), days], q = [];
  for (let i = 1; i < at.length; i++) if (at[i] - at[i - 1] > over) q.push([at[i - 1], at[i]]);
  return q;
}
/// the slower start's plan for one way to play (timeline-slow.json)
function slowPlan(S, style) {
  const M = S.only?.[style]?.map || S.map, on = new Set(M.map(b => b.id)), order = [...new Set([...S.lab_order[style].filter(i => on.has(i)), ...M.map(b => b.id)])], by = Object.fromEntries(M.map(b => [b.id, { ...b, ...S.map_moves?.[b.id] }]));
  const boxes = order.map(i => ({ id: 'b_' + i, do: 'lab', job: 'b_' + i, label: by[i].name, can: by[i].can, hours: by[i].hours, lane: 'research', after: ['lab', ...by[i].after.filter(a => on.has(a)).map(a => 'b_' + a), ...(S.only?.[style]?.box_steps?.[i] || S.box_steps[i] || [])] }));
  const builds = [...S.first, ...S.orders[style]].map(id => { const s = { ...S.steps[id], ...S.only?.[style]?.change?.[id] }, at = S.only?.[style]?.at?.[id]; return { id, ...s, ...(at && { at }), after: [...(s.after || []), ...(on.has(s.box) ? ['b_' + s.box] : [])] }; });
  return { ...S, ...S.only?.[style], earn: true, map: undefined, lab_people: S.lab_people[style], lab_first: S.lab_first.includes(style), steps: [...builds, ...boxes], lab: [], off: Object.fromEntries((S.waits || []).map(k => [k, [[0, 1e9]]])) };
}
/// the tier sheet on top of the slower start: its own steps, orders and new buildings, the rest as it is there
const tierSpec = (S, T) => ({ ...S, ...T, steps: Object.fromEntries([...new Set([...Object.keys(S.steps), ...Object.keys(T.steps)])].map(k => [k, { ...S.steps[k], ...T.steps[k] }])), new_kinds: { ...S.new_kinds, ...T.new_kinds }, kinds: { ...S.kinds, ...T.kinds }, mood: { ...S.mood, ...T.mood }, map_moves: { ...S.map_moves, ...T.map_moves }, keep: { ...S.keep, ...T.keep } });
/// what the slower start changes in a building (timeline-slow.json, kinds; docked: rooms whose wall against the next one loses a tenth of what it does today, dock_w_k off for the two sides together): the service module is the wash station with the small oxygen and buffer gas machines in it
const slowKinds = (S, K) => { for (const k in S.new_kinds || {}) { const { kw, ...own } = S.new_kinds[k]; K[k] = { ...structuredClone(K.common_room), volume_m3: 0, ua_w_k: 0, heater_kw: 0, cap_kwh_k: 0, place_kw: 0, kit_kg: 0, node: '', cost: {}, conv: [{ name: 'Lights and machines', law: 'fixed', band: 'homes', in: { power: kw }, out: {} }], ...own }; } for (const k of S.docked || []) K[k].ua_w_k = Math.max(K[k].ua_w_k * .4, K[k].ua_w_k - S.dock_w_k); for (const k in S.kinds || {}) { const { borrow, ...own } = S.kinds[k]; Object.assign(K[k], own); for (const b of borrow || []) for (const c of K[b].conv) if (c.in.power) K[k].conv.push(structuredClone(c)); } };
if (typeof module !== 'undefined') module.exports = { simulate, LEVERS, quiet, slowPlan, slowKinds, tierSpec };
