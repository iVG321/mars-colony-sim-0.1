using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MarsColony.Data;

/// <summary>Reads data/ into definitions. Unit suffixes in keys are turned into SI per-second rates here, once.</summary>
public static partial class Loader
{
    static readonly JsonDocumentOptions Opts = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>Walks up from a folder until it finds data/spine.json.</summary>
    public static string FindDataDir(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir != null)
        {
            var p = Path.Combine(dir.FullName, "data", "spine.json");
            if (File.Exists(p)) return Path.Combine(dir.FullName, "data");
            dir = dir.Parent;
        }
        throw new DataException($"no data/spine.json above {start}");
    }

    /// <summary>oldRooms: the rooms as they were before their footprints went onto steps of 3 m (old_rooms.json), for a colony from then.
    /// oldDiggers: a digger and an ice drill are a kit each, and ordinary dirt is as good as black sand (old_diggers.json).</summary>
    public static GameData Load(string dataDir, bool oldRooms = false, bool oldDiggers = false)
    {
        var laws = LoadValues(Path.Combine(dataDir, "laws.json"));
        var resources = LoadResources(Path.Combine(dataDir, "resources.json"));
        var spine = LoadSpine(Path.Combine(dataDir, "spine.json"));
        var crew = LoadCrew(Path.Combine(dataDir, "crew.json"));
        double day = laws["earth_day"], sol = laws["sol_length"];
        // two passes: the kits are resources, one per kind with a kit in its header, so every header is read before any part
        var docs = new List<JsonDocument>();
        var raw = new List<(string Id, string Family, JsonElement E)>();
        try
        {
            foreach (var file in Directory.GetFiles(Path.Combine(dataDir, "buildings"), "*.json").OrderBy(f => f, StringComparer.Ordinal))
            {
                string family = Path.GetFileNameWithoutExtension(file);
                if (!spine.FamilyBand.ContainsKey(family)) throw new DataException($"{file}: family '{family}' has no band in spine.json family_band");
                var doc = JsonDocument.Parse(File.ReadAllText(file), Opts);
                docs.Add(doc);
                foreach (var b in doc.RootElement.EnumerateObject())
                {
                    if (b.Name.StartsWith('_')) continue;
                    if (raw.Any(r => r.Id == b.Name)) throw new DataException($"building '{b.Name}' defined twice");
                    raw.Add((b.Name, family, b.Value));
                }
            }
            if (oldRooms) AsBefore(Path.Combine(dataDir, "old_rooms.json"), raw, docs);
            if (oldDiggers) AsBefore(Path.Combine(dataDir, "old_diggers.json"), raw, docs);
            for (int i = 0; i < raw.Count; i++)
                if (raw[i].E.GetProperty("header").TryGetProperty("bend_of", out var of)) raw[i] = (raw[i].Id, raw[i].Family, Bent(raw[i].Id, raw[i].E, raw.FirstOrDefault(r => r.Id == of.GetString()).E, docs));
            foreach (var (id, _, e) in raw)
            {
                var cost = ParseCost(id, e.GetProperty("header"));
                if (cost.KitKg <= 0 || e.GetProperty("header").TryGetProperty("bend_of", out _) || e.GetProperty("header").TryGetProperty("kit_of", out var kitOf) && kitOf.ValueKind == JsonValueKind.String) continue;   // a bend is made from the straight one's kit
                string kit = "kit_" + id;
                if (resources.ContainsKey(kit)) throw new DataException($"resource '{kit}' clashes with {id}'s kit");
                resources[kit] = new ResourceDef { Id = kit, Name = cost.EarthPart ?? Str(e.GetProperty("header"), "name") + " kit", Kind = ResourceKind.Mass, IsKit = true };
            }
            var buildings = new Dictionary<string, BuildingDef>(StringComparer.Ordinal);
            foreach (var (id, family, e) in raw) buildings[id] = ParseBuilding(id, family, e, resources, day, sol);
            foreach (var b in buildings.Values) if (b.BendOf is { } straight) buildings[straight].Bend = b.Id;
            foreach (var b in buildings.Values)
                foreach (var u in b.Waits?.Until ?? Array.Empty<string>())
                    if (!buildings.ContainsKey(u) && !resources.ContainsKey(u)) throw new DataException($"{b.Id}: waits.until '{u}' is no resource and no building");
            foreach (var b in buildings.Values)
            {
                if (b.Upgrades == null) continue;
                // the step up takes the old one's place and all it holds: same ground, same hatches, the old stores first and in their order
                if (!buildings.TryGetValue(b.Upgrades, out var from)) throw new DataException($"{b.Id}: upgrades '{b.Upgrades}', which is no building");
                static List<string> Holds(BuildingDef d) => d.Parts.Where(p => p.Type is PartType.Store or PartType.AirVolume).Select(p => p.Resource ?? "air").ToList();
                var (old, now) = (Holds(from), Holds(b));
                if (b.FootprintW != from.FootprintW || b.FootprintD != from.FootprintD || !b.Docks.SequenceEqual(from.Docks) || old.Count > now.Count || !old.SequenceEqual(now.Take(old.Count)))
                    throw new DataException($"{b.Id}: an upgrade of {from.Id} keeps its footprint, its docks and its stores in their order");
            }
            string upgradesPath = Path.Combine(dataDir, "upgrades.json");
            var upgrades = File.Exists(upgradesPath) ? LoadUpgrades(upgradesPath, buildings, resources, day, sol, laws["regolith_bulk_density"], oldRooms ? Path.Combine(dataDir, "old_rooms.json") : null) : new Dictionary<string, UpgradeDef>();
            foreach (var b in buildings.Values)
                foreach (var r in b.Cost.Local.Keys)
                    if (!resources.TryGetValue(r, out var rd) || rd.Kind != ResourceKind.Mass || rd.IsKit)
                        throw new DataException($"{b.Id}: build_cost '{r}_kg' is not a material (a mass resource in resources.json)");
            foreach (var b in buildings.Values)
                if (b.Cost.SpoilTo is { } sp && (!resources.TryGetValue(sp, out var srd) || srd.Kind != ResourceKind.Mass || srd.IsKit))
                    throw new DataException($"{b.Id}: build_cost spoil_to '{sp}' is not a mass resource in resources.json");
            var earth = LoadEarth(Path.Combine(dataDir, "earth.json"), resources, buildings, day, sol);
            var ground = LoadGround(Path.Combine(dataDir, "ground.json"));
            foreach (var b in buildings.Values)
                if (b.SitsOn != null && !ground.ContainsKey(b.SitsOn)) throw new DataException($"{b.Id}: sits_on '{b.SitsOn}' is not a ground kind in ground.json");
            string eventsPath = Path.Combine(dataDir, "events.json");
            var events = File.Exists(eventsPath) ? LoadEvents(eventsPath, sol) : new EventsDef();
            foreach (var g in earth.Goals)
                if (g.AliveThrough != null && !events.HasEvent(g.AliveThrough))
                    throw new DataException($"earth.json goal {g.Id}: alive_through '{g.AliveThrough}' is not an event of events.json");
            foreach (var g in earth.Goals)
                if (g.Place != null && !buildings.ContainsKey(g.Place)) throw new DataException($"earth.json goal {g.Id}: place '{g.Place}' is not a building kind");
            string hintsPath = Path.Combine(dataDir, "hints.json");
            var hints = File.Exists(hintsPath) ? LoadHints(hintsPath, buildings, earth) : new HintsDef();
            var hale = LoadHale(Path.Combine(dataDir, "hale.json"), earth);
            string worldPath = Path.Combine(dataDir, "world.json");
            string world = File.Exists(worldPath) ? File.ReadAllText(worldPath) : throw new DataException($"no {worldPath}: the map's data (World layer)");
            string stonesPath = Path.Combine(dataDir, "stones.json");
            string stones = File.Exists(stonesPath) ? File.ReadAllText(stonesPath) : throw new DataException($"no {stonesPath}: where the loose stones lie (World layer)");
            string vehiclesPath = Path.Combine(dataDir, "vehicles.json");
            var (vehicles, vrules) = File.Exists(vehiclesPath) ? LoadVehicles(vehiclesPath, resources, day, sol) : (new Dictionary<string, VehicleDef>(), null);
            if (vehicles.Count > 0 && !buildings.Values.Any(b => b.Special?.Kind == "vehicle_dock"))
                throw new DataException("vehicles.json has vehicles but no building has a vehicle_dock special (a charging pad to stand on)");
            foreach (var b in buildings.Values)
                if (b.Special?.Brings is { } br && (b.Special.Kind != "vehicle_dock" || !vehicles.ContainsKey(br)))
                    throw new DataException($"{b.Id}: brings '{br}': only a vehicle_dock brings a vehicle, and one of data/vehicles.json");
            string techPath = Path.Combine(dataDir, "tech.json");
            var tech = File.Exists(techPath) ? LoadTech(techPath, buildings) : new TechDef();
            string sitesPath = Path.Combine(dataDir, "expeditions.json");
            var sites = File.Exists(sitesPath) ? LoadExpeditions(sitesPath, resources) : new ExpeditionsDef();
            foreach (var g in earth.Goals)
                if (g.Sites > sites.Sites.Count) throw new DataException($"earth.json goal {g.Id}: {g.Sites} sites, but expeditions.json has {sites.Sites.Count}");
            var (lessons, until) = LoadLessons(Path.Combine(dataDir, "lessons.json"), buildings);
            string stepsPath = Path.Combine(dataDir, "steps.json");
            var steps = File.Exists(stepsPath) ? LoadSteps(stepsPath, buildings, earth, tech) : new StepsDef();
            return new GameData { OldRooms = oldRooms, OldDiggers = oldDiggers, Carry = CarryDef.Load(Path.Combine(dataDir, "carry.json")), Hale = hale, Steps = steps, Evening = LoadEvening(Path.Combine(dataDir, "evening.json"), resources), Clock = ClockDef.From(LoadValues(Path.Combine(dataDir, "clock.json"))), Upgrades = upgrades, Salvage = SalvageDef.Load(Path.Combine(dataDir, "salvage.json"), buildings, resources), Album = LoadAlbum(Path.Combine(dataDir, "album.json"), buildings, earth), Expeditions = sites, Lessons = lessons, LessonsUntilSol = until, Tech = tech, Spine = spine, Resources = resources, Laws = laws, Crew = crew, People = LoadPeople(Path.Combine(dataDir, "people.json")), Buildings = buildings, Earth = earth, Events = events, Hints = hints, Ground = ground, WorldJson = world, StonesJson = stones,
                Vehicles = vehicles, VehicleRules = vrules };
        }
        finally { foreach (var d in docs) d.Dispose(); }
    }

    public static ScenarioDef LoadScenario(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        var sites = new List<SiteDef>();
        foreach (var s in r.GetProperty("sites").EnumerateArray())
        {
            var bs = new List<PlacedBuilding>();
            foreach (var b in s.GetProperty("buildings").EnumerateArray())
            {
                var start = b.TryGetProperty("start", out var st) ? Numbers(st) : new Dictionary<string, double>();
                // "kits": { "solar_tile": 2 }: whole kits of a kind, as start["kits:solar_tile"] = 2 (the model turns them into kg)
                if (b.TryGetProperty("kits", out var kits))
                    foreach (var k in kits.EnumerateObject())
                        if (k.Value.ValueKind == JsonValueKind.Number) start["kits:" + k.Name] = k.Value.GetDouble();
                bs.Add(new PlacedBuilding
                {
                    Kind = Str(b, "kind"), Id = Str(b, "id"), Start = start,
                    X = Num(b, "x", 0), Y = Num(b, "y", 0), Rot = Num(b, "rot", 0),
                    Built = b.TryGetProperty("built", out var bt) ? bt.GetDouble() : null, Condition = b.TryGetProperty("condition", out var cd) ? cd.GetDouble() : null,
                    Fits = Words(b, "fits"), Joined = (int)Num(b, "joined", 0),
                });
            }
            var ground = new List<GroundPatch>();
            if (s.TryGetProperty("ground", out var gr))
                foreach (var g in gr.EnumerateArray())
                {
                    var gp = new GroundPatch(Str(g, "id"), Str(g, "kind"), Num(g, "x", 0), Num(g, "y", 0), Num(g, "w", 0), Num(g, "d", 0));
                    if (gp.W <= 0 || gp.D <= 0) throw new DataException($"{path}: ground '{gp.Id}' needs a size (w, d in metres)");
                    ground.Add(gp);
                }
            sites.Add(new SiteDef { Id = Str(s, "id"), X = Num(s, "x", 0), Y = Num(s, "y", 0), Buildings = bs, Ground = ground });
        }
        var links = new List<LinkDef>();
        if (r.TryGetProperty("links", out var ls))
            foreach (var l in ls.EnumerateArray()) links.Add(new LinkDef(Str(l, "kind"), Str(l, "from"), Str(l, "to")));
        var script = new List<ScriptLine>();
        if (r.TryGetProperty("script", out var sc))
            foreach (var l in sc.EnumerateArray()) script.Add(new ScriptLine(Str(l, "order"), Str(l, "target"), Num(l, "every_sols", 0)));
        ScaleDef? scale = null;
        if (r.TryGetProperty("scale", out var sd))
            scale = new ScaleDef
            {
                ExtraPerSite = sd.GetProperty("extra_per_site").EnumerateArray().Select(e => e.GetString()!).ToArray(),
                Link = Str(sd, "link"),
                SpacingM = Num(sd, "spacing_m", 50),
                ExtraAt = sd.TryGetProperty("extra_at", out var ea)
                    ? ea.EnumerateArray().Select(a => (a[0].GetDouble(), a[1].GetDouble())).ToArray()
                    : Array.Empty<(double, double)>(),
            };
        var vehicles = new List<ScenarioVehicle>();
        if (r.TryGetProperty("vehicles", out var vs))
            foreach (var v in vs.EnumerateArray())
                vehicles.Add(new ScenarioVehicle(Str(v, "kind"), Str(v, "id"), Str(v, "pad"), v.TryGetProperty("site", out var vsite) ? vsite.GetString()! : sites[0].Id));
        return new ScenarioDef
        {
            Vehicles = vehicles,
            Name = Path.GetFileNameWithoutExtension(path),
            CrewPerSite = (int)Num(r, "crew_per_site", 4), OldRooms = r.TryGetProperty("rooms", out var rooms) && rooms.GetString() == "old", OldDiggers = !(r.TryGetProperty("diggers", out var diggers) && diggers.GetString() == "one_kit"),
            RunningS = Num(r, "running_h", 0) * 3600, ReactorFirstStart = r.TryGetProperty("reactor_first_start", out var fs) && fs.ValueKind == JsonValueKind.True,
            GoalCounts = r.TryGetProperty("goal_counts", out var gc) ? Numbers(gc) : new Dictionary<string, double>(),
            Found = r.TryGetProperty("found", out var fnd) ? fnd.EnumerateArray().Select(x => x.GetString()!).ToArray() : Array.Empty<string>(),
            IceHunt = r.TryGetProperty("ice_hunt", out var ih) && ih.ValueKind == JsonValueKind.True, PanelDust = Math.Clamp(Num(r, "panel_dust", 1), 0.01, 1),
            TechOpen = r.TryGetProperty("tech", out var tk) && tk.ValueKind == JsonValueKind.String && tk.GetString() == "open",
            Sites = sites, Links = links, Script = script, Scale = scale,
            Seed = r.TryGetProperty("seed", out var sd2) ? sd2.GetUInt64() : null,
            Underway = r.TryGetProperty("underway", out var uw) ? LoadUnderway(uw) : null,
        };
    }

    static string[] Words(JsonElement e, string k) => e.TryGetProperty(k, out var x) ? x.EnumerateArray().Select(a => a.GetString()!).ToArray() : Array.Empty<string>();

    static UnderwayDef LoadUnderway(JsonElement u)
    {
        static (double, double) Range(JsonElement a) => (a[0].GetDouble(), a[1].GetDouble());
        return new UnderwayDef
        {
            Sol = Num(u, "sol", 0), Researched = Words(u, "researched"), Experiments = Words(u, "experiments"), Samples = (int)Num(u, "samples", 0),
            Made = u.TryGetProperty("made_kg", out var mk) ? Numbers(mk) : new Dictionary<string, double>(),
            GoalsMet = Words(u, "goals_met"), SitesDone = Words(u, "sites_done"),
            People = u.TryGetProperty("people", out var pe) ? pe.EnumerateObject().Where(p => !p.Name.StartsWith('_')).Select(p => (p.Name, Range(p.Value))).ToArray() : Array.Empty<(string, (double, double))>(),
            Worn = u.TryGetProperty("worn", out var wo) ? Range(wo) : null, Dust = u.TryGetProperty("dust", out var du) ? Range(du) : null,
            LandedUntil = Num(u, "landed_until", 0.95), LandedCurve = Num(u, "landed_curve", 1), Walked = (int)Num(u, "walked", 0),
            Orders = u.TryGetProperty("orders", out var os) ? os.EnumerateArray().Select(o => (Str(o, "order"), Str(o, "target"))).ToArray() : Array.Empty<(string, string)>(),
        };
    }


    /// <summary>The tech map (data/tech.json): nodes ordered parents first (a cycle is refused), each building kind's node from its header's
    /// unlock ("none": on no node; a kind in the build menu must name one), the experiments and the lab's levers.</summary>
    static TechDef LoadTech(string path, IReadOnlyDictionary<string, BuildingDef> buildings)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        double V(JsonElement e, string k, double fallback) => e.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.Object && x.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble() : fallback;
        string[] List(JsonElement e, string k)
        {
            if (!e.TryGetProperty(k, out var x)) return Array.Empty<string>();
            if (x.ValueKind == JsonValueKind.Object && x.TryGetProperty("value", out var v)) x = v;
            return x.ValueKind == JsonValueKind.Array ? x.EnumerateArray().Select(a => a.GetString() ?? "").ToArray() : Array.Empty<string>();
        }
        var raw = new List<TechNodeDef>();
        if (r.TryGetProperty("nodes", out var ns))
            foreach (var n in ns.EnumerateObject())
            {
                if (n.Name.StartsWith('_')) continue;
                var e = n.Value;
                TechResearchDef? research = null;
                if (e.TryGetProperty("research", out var re))
                    research = new TechResearchDef(Num(re, "lab_hours", 0) * 3600, (int)Num(re, "samples", 0), re.TryGetProperty("for_kits", out var fk) && fk.ValueKind == JsonValueKind.True)
                        { Name = re.TryGetProperty("name", out var rn) ? rn.GetString() ?? "" : Str(e, "label"), Does = re.TryGetProperty("does", out var rd) ? rd.GetString() ?? "" : "" };
                raw.Add(new TechNodeDef
                {
                    Id = n.Name, Label = Str(e, "label"), Parents = List(e, "parents"), LitBy = List(e, "lit_by"), Words = e.TryGetProperty("words", out var w) ? w.GetString() ?? "" : "", Research = research,
                });
            }
        var byId = raw.ToDictionary(n => n.Id, StringComparer.Ordinal);
        foreach (var n in raw)
        {
            foreach (var p in n.Parents) if (!byId.ContainsKey(p)) throw new DataException($"{path}: node {n.Id}: parent '{p}' is not a node");
            foreach (var k in n.LitBy) if (!buildings.ContainsKey(k)) throw new DataException($"{path}: node {n.Id}: lit_by '{k}' is not a building kind");
            if (n.Research is { LabS: <= 0 }) throw new DataException($"{path}: node {n.Id}: research needs lab_hours");
        }
        // parents first: depth-first, a cycle refused naming a node on it
        var ordered = new List<TechNodeDef>();
        var mark = new Dictionary<string, int>(StringComparer.Ordinal);
        void Visit(TechNodeDef n)
        {
            if (mark.TryGetValue(n.Id, out int m)) { if (m == 1) throw new DataException($"{path}: node '{n.Id}' is its own ancestor (a cycle in the parents)"); return; }
            mark[n.Id] = 1;
            foreach (var p in n.Parents) Visit(byId[p]);
            mark[n.Id] = 2;
            ordered.Add(n);
        }
        foreach (var n in raw) Visit(n);
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < ordered.Count; i++) index[ordered[i].Id] = i;
        var kindNode = new Dictionary<string, int>(StringComparer.Ordinal);
        var kinds = ordered.Select(_ => new List<string>()).ToArray();
        foreach (var b in buildings.Values)
        {
            if (b.Unlock == "none") { if (b.Menu != null) throw new DataException($"{b.Id}: unlock 'none', but it is in the build menu: name its tech map node ({path})"); kindNode[b.Id] = -1; continue; }
            if (!index.TryGetValue(b.Unlock, out int at)) throw new DataException($"{b.Id}: unlock '{b.Unlock}' is not a node of {path} (or 'none' for a kind on no node)");
            kindNode[b.Id] = at;
            if (b.BendOf == null && (b.Fit == null || b.Upgrades == b.Fit.Fits[0])) kinds[at].Add(b.Id);   // an upgrade is one thing on the map, however many kinds it goes on
        }
        for (int i = 0; i < ordered.Count; i++) ordered[i].Kinds = kinds[i];
        var exps = new List<ExperimentDef>();
        if (r.TryGetProperty("experiments", out var xs))
            foreach (var x in xs.EnumerateObject())
            {
                if (x.Name.StartsWith('_')) continue;
                var e = x.Value;
                var req = List(e, "requires");
                foreach (var q in req)
                    if (!buildings.ContainsKey(q) && !index.ContainsKey(q) && !(e.TryGetProperty("requires_kind", out var rk0) && rk0.GetString() == q))
                        throw new DataException($"{path}: experiment {x.Name}: requires '{q}' is neither a building kind nor a node");
                bool hidden = e.TryGetProperty("requires_kind", out var rk) && !buildings.ContainsKey(rk.GetString() ?? "");
                double water = Num(e, "water_kg", 0), lost = Num(e, "water_lost_kg", 0);
                if (lost > water + 1e-9) throw new DataException($"{path}: experiment {x.Name}: water_lost_kg is more than water_kg");
                exps.Add(new ExperimentDef(x.Name, e.TryGetProperty("label", out var l) ? l.GetString() ?? x.Name : x.Name, Num(e, "lab_hours", 0) * 3600, water, lost,
                    Num(e, "points", 0), req, hidden)
                { Sols = Num(e, "sols", 0), ResultGb = Num(e, "result_gb", 0), Samples = (int)Num(e, "samples", 0), Repeat = e.TryGetProperty("repeat", out var rp) && rp.GetBoolean(), Core = e.TryGetProperty("core", out var ic) && ic.GetBoolean(), FetchKg = e.TryGetProperty("fetch", out var fe) ? Num(fe, "kg", 0) : 0 });
            }
        var luck = new Dictionary<string, IReadOnlyList<LuckDef>>(StringComparer.Ordinal);
        if (r.TryGetProperty("luck", out var lks))
            foreach (var x in lks.EnumerateObject())
            {
                if (x.Name.StartsWith('_')) continue;
                string Txt(JsonElement e, string k) => e.TryGetProperty(k, out var t) ? t.GetString() ?? "" : "";
                var outs = x.Value.EnumerateArray().Select(e => new LuckDef(Txt(e, "id"), Num(e, "share", 0), Txt(e, "found"), Txt(e, "note"))
                {
                    Again = Txt(e, "again"), Way = Txt(e, "way"), IceX = Num(e, "ice_x", 1), LostFrom = Num(e, "lost_from", 0), LostTo = Num(e, "lost_to", Num(e, "lost_from", 0)), DustX = Num(e, "dust_x", 1), WindX = Num(e, "wind_x", 1),
                    MoreS = Num(e, "more_hours", 0) * 3600, MoreWaterKg = Num(e, "more_water_kg", 0), ThirstOf = Txt(e, "thirst_of"), ThirstX = Num(e, "thirst_x", 1),
                }).ToList();
                if (!(x.Name.StartsWith("exp:", StringComparison.Ordinal) ? exps.Any(e => e.Id == x.Name[4..]) : x.Name.StartsWith("node:", StringComparison.Ordinal) && index.ContainsKey(x.Name[5..]))) throw new DataException($"{path}: luck for '{x.Name}', which the lab does not do");
                if (Math.Abs(outs.Sum(o => o.Share) - 1) > 1e-9) throw new DataException($"{path}: the shares of luck {x.Name} do not add up to 1");
                luck[x.Name] = outs;
            }
        var tiers = new List<TierDef>();
        var kindTier = new Dictionary<string, TierDef>(StringComparer.Ordinal);
        var kindNeeds = new Dictionary<string, KindNeedsDef>(StringComparer.Ordinal);
        string[] Kinds(JsonElement e, string k)
        {
            var l = List(e, k);
            return l.FirstOrDefault(x => !buildings.ContainsKey(x)) is { } odd ? throw new DataException($"{path}: tiers: '{odd}' is not a building kind") : l;
        }
        if (r.TryGetProperty("tiers", out var tg))
            foreach (var g in tg.EnumerateObject())
            {
                if (g.Name.StartsWith('_') || g.Value.ValueKind != JsonValueKind.Array) continue;
                int n = 0;
                foreach (var e in g.Value.EnumerateArray())
                {
                    var t = new TierDef(g.Name, ++n, Kinds(e, "kinds"), Kinds(e, "from"), List(e, "made"), e.TryGetProperty("ran", out var ran) && ran.ValueKind == JsonValueKind.True, Num(e, "by_sol", double.PositiveInfinity));
                    if (n > 1 && t.From.Count + t.Made.Count == 0) throw new DataException($"{path}: tiers: {g.Name} {n} needs a rule (from or made)");
                    foreach (var k in t.Kinds) if (!kindTier.TryAdd(k, t)) throw new DataException($"{path}: tiers: '{k}' stands on two");
                    tiers.Add(t);
                }
            }
        if (r.TryGetProperty("kind_needs", out var kn))
            foreach (var k in kn.EnumerateObject())
                if (!k.Name.StartsWith('_')) kindNeeds[buildings.ContainsKey(k.Name) ? k.Name : throw new DataException($"{path}: kind_needs: '{k.Name}' is not a building kind")] = new KindNeedsDef(Kinds(k.Value, "from"), List(k.Value, "made")) { Research = k.Value.TryGetProperty("research", out var rq) ? rq.GetString() : null };
        var samples = r.TryGetProperty("samples", out var sm) ? sm : default;
        var lab = r.TryGetProperty("lab", out var lb) ? lb : default;
        // the tree: each box a job the lab has, after boxes that come before it in the list
        var lanes = new List<LaneDef>();
        if (r.TryGetProperty("lanes", out var ln))
            foreach (var x in ln.EnumerateObject())
                if (!x.Name.StartsWith('_')) lanes.Add(new LaneDef(x.Name, Str(x.Value, "label"), Str(x.Value, "sign"), Str(x.Value, "colour"), Str(x.Value, "dark"), x.Value.GetProperty("cols")[0].GetInt32(), x.Value.GetProperty("cols")[1].GetInt32()));
        var tree = new List<TechStepDef>();
        var stepOf = new Dictionary<string, TechStepDef>(StringComparer.Ordinal);
        if (r.TryGetProperty("tree", out var tr))
            foreach (var x in tr.EnumerateObject())
            {
                if (x.Name.StartsWith('_')) continue;
                bool known = x.Name.StartsWith("node:", StringComparison.Ordinal) ? index.TryGetValue(x.Name[5..], out int at) && ordered[at].Research != null
                    : x.Name.StartsWith("exp:", StringComparison.Ordinal) && exps.Any(e => e.Id == x.Name[4..] && !e.Hidden);
                if (!known) throw new DataException($"{path}: tree: '{x.Name}' is nothing the lab can do (node:ID with research, or exp:ID)");
                var after = List(x.Value, "after");
                if (after.FirstOrDefault(a => !stepOf.ContainsKey(a)) is { } odd) throw new DataException($"{path}: tree: {x.Name} comes after '{odd}', which does not stand before it");
                var pos = x.Value.GetProperty("at");
                var step = new TechStepDef(x.Name, Str(x.Value, "label"), pos[0].GetDouble(), pos[1].GetDouble(), after, Str(x.Value, "line"), x.Value.TryGetProperty("found", out var fo) ? fo.GetString() ?? "" : "", x.Value.TryGetProperty("note", out var no) ? no.GetString() ?? "" : "")
                    { Lane = Str(x.Value, "lane"), Picture = Str(x.Value, "picture"), Sketch = x.Value.TryGetProperty("sketch", out var sk) ? sk.GetString() ?? "" : "" };
                if (lanes.FirstOrDefault(l => l.Id == step.Lane) is not { } lane || step.Col < lane.From || step.Col > lane.To) throw new DataException($"{path}: tree: {x.Name} does not stand in its lane '{step.Lane}'");
                if (tree.FirstOrDefault(o => o.Col == step.Col && o.Row == step.Row) is { } there) throw new DataException($"{path}: tree: {x.Name} stands on {there.Job}");
                if (after.FirstOrDefault(a => stepOf[a].Lane == step.Lane && stepOf[a].Row >= step.Row) is { } high) throw new DataException($"{path}: tree: {x.Name} does not stand above '{high}'");
                tree.Add(step); stepOf[x.Name] = step;
            }
        if (tree.Count > 0 && ordered.FirstOrDefault(n => n.Research != null && !stepOf.ContainsKey("node:" + n.Id)) is { } off) throw new DataException($"{path}: tree: the research of {off.Id} is not on it, so nobody could ever start it");
        var fetch = r.TryGetProperty("fetch", out var ft) ? ft : default;
        bool fetches = fetch.ValueKind == JsonValueKind.Object;
        if (!fetches && exps.Any(e => e.FetchKg > 0)) throw new DataException($"{path}: an experiment fetches something, and there is no 'fetch' to say how");
        return new TechDef
        {
            SelfMost = r.TryGetProperty("self_most", out var sfm) ? (int)sfm.GetProperty("value").GetDouble() : 2,
            Nodes = ordered, Index = index, KindNode = kindNode, Experiments = exps, Luck = luck, Tiers = tiers, KindTier = kindTier, KindNeeds = kindNeeds,
            MarsMade = new HashSet<string>(List(r, "mars_made"), StringComparer.Ordinal),
            SamplesStart = samples.ValueKind == JsonValueKind.Object ? (int)V(samples, "start", 0) : 0,
            SamplesPerRadarFind = samples.ValueKind == JsonValueKind.Object ? (int)V(samples, "per_radar_find", 0) : 0,
            SamplesPerSurveyFind = samples.ValueKind == JsonValueKind.Object ? (int)V(samples, "per_survey_find", 0) : 0,
            SamplesPerSurveyStop = samples.ValueKind == JsonValueKind.Object ? (int)V(samples, "per_survey_stop", 0) : 0,
            SamplesPerDigTrip = samples.ValueKind == JsonValueKind.Object ? (int)V(samples, "per_dig_trip", 0) : 0,
            FloorSols = lab.ValueKind == JsonValueKind.Object ? V(lab, "floor_sols", 0) : 0,
            PointsToMs = lab.ValueKind == JsonValueKind.Object ? V(lab, "points_to_ms", 0) : 0,
            Lanes = lanes, Tree = tree, StepOf = stepOf, FetchWalkM = fetches ? V(fetch, "walk_m", 0) : 0, FetchClearM = fetches ? V(fetch, "clear_m", 0) : 0,
            FetchHours = fetches && fetch.GetProperty("hours").GetProperty("value") is var fh ? (fh[0].GetDouble(), fh[1].GetDouble()) : (0, 24),
        };
    }

    // ---------------------------------------------------------------------------------------------

    /// <summary>A bent passage (header bend_of): the straight one's header and parts, with the header lines of its own laid over them.</summary>
    static JsonElement Bent(string id, JsonElement e, JsonElement straight, List<JsonDocument> docs)
    {
        if (straight.ValueKind != JsonValueKind.Object) throw new DataException($"{id}: bend_of names no building");
        if (e.TryGetProperty("parts", out _)) throw new DataException($"{id}: a bend has the parts of the straight one, none of its own");
        var all = JsonNode.Parse(straight.GetRawText(), null, Opts)!;
        foreach (var line in e.GetProperty("header").EnumerateObject()) all["header"]![line.Name] = JsonNode.Parse(line.Value.GetRawText(), null, Opts);
        docs.Add(JsonDocument.Parse(all.ToJsonString()));
        return docs[^1].RootElement;
    }

    /// <summary>old_rooms.json laid over the buildings: header lines, and numbers of the parts it names.</summary>
    static void AsBefore(string path, List<(string Id, string Family, JsonElement E)> raw, List<JsonDocument> docs)
    {
        using var was = JsonDocument.Parse(File.ReadAllText(path), Opts);
        foreach (var kind in was.RootElement.EnumerateObject())
        {
            if (kind.Name.StartsWith('_')) continue;
            int at = raw.FindIndex(r => r.Id == kind.Name);
            if (at < 0) throw new DataException($"old_rooms.json: no building '{kind.Name}'");
            var all = JsonNode.Parse(raw[at].E.GetRawText(), null, Opts)!;
            foreach (var line in kind.Value.GetProperty("header").EnumerateObject()) all["header"]![line.Name] = JsonNode.Parse(line.Value.GetRawText(), null, Opts);
            if (kind.Value.TryGetProperty("parts", out var parts))
                foreach (var part in parts.EnumerateObject())
                {
                    var mine = all["parts"]!.AsArray().FirstOrDefault(p => (string?)p!["part"] == part.Name) ?? throw new DataException($"old_rooms.json: {kind.Name} has no {part.Name}");
                    foreach (var n in part.Value.EnumerateObject()) mine[n.Name] = JsonNode.Parse(n.Value.GetRawText(), null, Opts);
                }
            docs.Add(JsonDocument.Parse(all.ToJsonString()));
            raw[at] = (raw[at].Id, raw[at].Family, docs[^1].RootElement);
        }
    }

    /// <summary>docks { "every_m": 3, "sides": ["n", "e", "s", "w"] }: a door spot in the middle of each such step along those sides of the footprint.</summary>
    static IEnumerable<DockPoint> StepDocks(string id, JsonElement d, double fw, double fd)
    {
        double step = d.GetProperty("every_m").GetDouble();
        foreach (var f in d.GetProperty("sides").EnumerateArray())
        {
            var mid = ParseDock(id, f, fw, fd);
            double len = mid.Ny != 0 ? fw : fd; int n = (int)Math.Round(len / step);
            if (n < 1 || Math.Abs(n * step - len) > 1e-6) throw new DataException($"{id}: a side of {len} m is no whole number of steps of {step} m");
            for (int k = 0; k < n; k++) { double off = (k + 0.5) * step - len / 2; yield return mid.Ny != 0 ? mid with { X = off } : mid with { Y = off }; }
        }
    }

    /// <summary>A line of docks: a face of the footprint (n, e, s, w), or a hatch at an angle: { "at": [x, y], "faces_deg": clockwise from north }.
    /// Whatever stands against such a hatch may be as wide as it likes, so the footprint must lie wholly behind it.</summary>
    static DockPoint ParseDock(string id, JsonElement f, double fw, double fd)
    {
        if (f.ValueKind == JsonValueKind.Object)
        {
            var at = f.GetProperty("at"); double deg = f.GetProperty("faces_deg").GetDouble() * Math.PI / 180;
            var d = new DockPoint(at[0].GetDouble(), at[1].GetDouble(), Math.Sin(deg), Math.Cos(deg));
            if (Math.Abs(d.Nx) * fw / 2 + Math.Abs(d.Ny) * fd / 2 > d.X * d.Nx + d.Y * d.Ny + 1e-6) throw new DataException($"{id}: the footprint sticks out past its hatch at {d.X}, {d.Y}: nothing wide could dock there");
            return d;
        }
        return f.GetString() switch
        {
            "n" => new(0, fd / 2, 0, 1), "e" => new(fw / 2, 0, 1, 0), "s" => new(0, -fd / 2, 0, -1), "w" => new(-fw / 2, 0, -1, 0),
            var face => throw new DataException($"{id}: dock '{face}' is not a face (n, e, s, w)"),
        };
    }

    static BuildingDef ParseBuilding(string id, string family, JsonElement e, IReadOnlyDictionary<string, ResourceDef> res, double day, double sol)
    {
        var h = e.GetProperty("header");
        var parts = ParseParts(id, e.GetProperty("parts"), res, day, sol);
        SpecialDef? special = null;
        if (e.TryGetProperty("special", out var sp))
            special = new SpecialDef { Kind = Str(sp, "kind"), Num = Numbers(sp), Brings = sp.TryGetProperty("brings", out var br) ? br.GetString() : null };
        double fw = 1, fd = 1;
        if (h.TryGetProperty("footprint", out var fp) && fp.ValueKind == JsonValueKind.Array && fp.GetArrayLength() == 2)
        { fw = fp[0].GetDouble(); fd = fp[1].GetDouble(); }
        var docks = new List<DockPoint>();
        if (h.TryGetProperty("docks", out var dk))
            if (dk.ValueKind == JsonValueKind.Object) docks.AddRange(StepDocks(id, dk, fw, fd));
            else foreach (var f in dk.EnumerateArray()) docks.Add(ParseDock(id, f, fw, fd));
        var cools = parts.FirstOrDefault(p => p.Type == PartType.Heat && p.Serves != null);   // a radiator that serves another kind: it stands within reach of one
        return new BuildingDef
        {
            Id = id, Family = family,
            Name = Str(h, "name"),
            FootprintW = fw, FootprintD = fd,
            Model = h.TryGetProperty("model", out var md) ? md.GetString() ?? "" : "",
            Clearance = ParseClearance(id, h),
            KitOf = h.TryGetProperty("kit_of", out var ko) ? ko.GetString() : null, Moves = h.TryGetProperty("moves", out var mv) && mv.ValueKind == JsonValueKind.True, RichOn = h.TryGetProperty("rich_on", out var ro) ? ro.GetString() : null,
            Docks = docks, BendOf = h.TryGetProperty("bend_of", out var bo) ? bo.GetString() : null,
            Cost = ParseCost(id, h),
            Menu = h.TryGetProperty("menu", out var mn) ? mn.GetString() : null,
            Unlock = h.TryGetProperty("unlock", out var ul) ? ul.GetString() ?? "" : "",
            Blurb = h.TryGetProperty("blurb", out var bl) ? bl.GetString() ?? "" : "", ForWhat = h.TryGetProperty("for_what", out var fwh) ? fwh.GetString() ?? "" : "",
            Waits = !h.TryGetProperty("waits", out var wt) ? null : new WaitsDef(Str(wt, "say"), wt.GetProperty("until").EnumerateArray().Select(u => u.GetString()!).ToList(), wt.TryGetProperty("works", out var wk) && wk.ValueKind == JsonValueKind.True),
            Marked = h.TryGetProperty("marked", out var mk) && mk.ValueKind == JsonValueKind.True,
            Pile = !h.TryGetProperty("pile", out var pl) ? null : new PileDef(Str(pl, "resource"), pl.GetProperty("at")[0].GetDouble(), pl.GetProperty("at")[1].GetDouble(),
                pl.GetProperty("max_r_m").GetDouble(), pl.GetProperty("density_kg_m3").GetDouble()),
            Stacks = !h.TryGetProperty("stacks", out var stk) ? Array.Empty<StackDef>() : stk.EnumerateArray().Select(e =>
            {
                var (at, n, step) = (e.GetProperty("at"), e.GetProperty("count"), e.GetProperty("step_m"));
                return new StackDef(Str(e, "resource"), at[0].GetDouble(), at[1].GetDouble(), e.GetProperty("piece_kg").GetDouble(), n[0].GetInt32(), n[1].GetInt32(), n[2].GetInt32(),
                    step[0].GetDouble(), step[1].GetDouble(), step[2].GetDouble());
            }).ToList(),
            CardNote = h.TryGetProperty("card_note", out var cn) ? cn.GetString() ?? "" : "",
            WorkSide = !h.TryGetProperty("work_side", out var ws) ? (0, 0) : ws.GetString() switch
            {
                "n" => (0, 1), "e" => (1, 0), "s" => (0, -1), "w" => (-1, 0),
                var other => throw new DataException($"{id}: work_side '{other}' is not n, e, s or w"),
            },
            SitsOn = h.TryGetProperty("sits_on", out var so) ? so.GetString() : null,
            OwnGrid = h.TryGetProperty("own_grid", out var og) && og.ValueKind == JsonValueKind.True,
            PowerReachM = h.TryGetProperty("power_reach_m", out var prm) ? prm.GetDouble() : 0,
            Digs = h.TryGetProperty("digs", out var dg) ? dg.GetString() : null,
            SplitWater = h.TryGetProperty("deposit_split", out var ds) && ds.TryGetProperty("water", out var dw) ? dw.GetString() : null,
            SplitRest = h.TryGetProperty("deposit_split", out var ds2) && ds2.TryGetProperty("rest", out var dr) ? dr.GetString() : null,
            Upgrades = h.TryGetProperty("upgrades", out var ug) ? ug.GetString() : null, Slots = (int)Num(h, "slots", 0),
            Street = h.TryGetProperty("street", out var sr) && sr.ValueKind == JsonValueKind.True,
            Low = h.TryGetProperty("low", out var lw) && lw.ValueKind == JsonValueKind.True,
            NearKind = cools?.Serves, NearM = cools?.Need("reach_m") ?? 0,
            Parts = parts, Special = special,
            IsHome = parts.Any(p => p.Type == PartType.Place && p.Serves == "sleep"),
            Pressurised = parts.Any(p => p.Type == PartType.AirVolume),
        };
    }


    /// <summary>data/vehicles.json: "rules" (value objects, as crew.json) and "kinds" (a header and parts each, as a building).</summary>
    static (Dictionary<string, VehicleDef>, VehicleRules) LoadVehicles(string path, IReadOnlyDictionary<string, ResourceDef> res, double day, double sol)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        var num = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var p in r.GetProperty("rules").EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.Object && p.Value.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number) num[p.Name] = v.GetDouble();
        var rules = new VehicleRules { Num = num };
        double minTurn = rules.Need("min_turn_radius_m");
        var kinds = new Dictionary<string, VehicleDef>(StringComparer.Ordinal);
        foreach (var k in r.GetProperty("kinds").EnumerateObject())
        {
            if (k.Name.StartsWith('_')) continue;
            var h = k.Value.GetProperty("header");
            var parts = ParseParts(k.Name, k.Value.GetProperty("parts"), res, day, sol);
            double fw = 2, fd = 4;
            if (h.TryGetProperty("footprint", out var fp) && fp.ValueKind == JsonValueKind.Array && fp.GetArrayLength() == 2) { fw = fp[0].GetDouble(); fd = fp[1].GetDouble(); }
            var def = new VehicleDef
            {
                Id = k.Name, Name = Str(h, "name"), Model = h.TryGetProperty("model", out var md) ? md.GetString() ?? "" : "",
                FootprintW = fw, FootprintD = fd, Parts = parts,
            };
            if (!parts.Any(p => p.Type == PartType.Drive)) throw new DataException($"vehicle {k.Name}: needs a drive part");
            foreach (var key in new[] { "speed_m_s", "reverse_speed_m_s", "turn_radius_m", "max_slope_deg", "mass_kg", "rolling_resistance", "drive_efficiency", "aux_kw", "look_ahead_m", "half_width_m" })
                def.Drive.Need(key);
            if (def.Drive.Need("turn_radius_m") < minTurn) throw new DataException($"vehicle {k.Name}: turn_radius_m {def.Drive.Need("turn_radius_m")} is under the rules' min_turn_radius_m {minTurn} (Ivo's ruling: never tighter)");
            if (def.Battery is { } bat) { bat.Need("capacity_kwh"); bat.Need("charge_kw"); bat.Need("round_trip"); }
            if (def.Sensor("ground_radar") is { } rad) rad.Need("strip_m");
            if (def.Seats > 4) throw new DataException($"vehicle {k.Name}: {def.Seats} seats, a vehicle holds 4 at most");
            if (def.Blade is { } bl2) { bl2.Need("people"); bl2.Need("draw_kw"); if (def.Battery == null) throw new DataException($"vehicle {k.Name}: a blade needs a battery"); }
            if (def.Cargo is { } cargo) { cargo.Need("capacity_kg"); cargo.Need("load_kg_h"); cargo.Need("unload_kg_h"); cargo.Get("trailer_kg", 0); }
            if (def.Seat is { } seat && seat.Work != null && Array.IndexOf(WorkKind.Names, seat.Work) < 0) throw new DataException($"vehicle {k.Name}: seat work '{seat.Work}' is not a kind of work");
            kinds[k.Name] = def;
        }
        return (kinds, rules);
    }

    /// <summary>A "parts" array: the 12 parts of ARCHITECTURE.md section 2, numbers as written (a building's or a vehicle's).</summary>
    static List<PartDef> ParseParts(string id, JsonElement partsArray, IReadOnlyDictionary<string, ResourceDef> res, double day, double sol)
    {
        var parts = new List<PartDef>();
        foreach (var p in partsArray.EnumerateArray())
        {
            string kind = Str(p, "part");
            var type = kind switch
            {
                "converter" => PartType.Converter, "generator" => PartType.Generator, "store" => PartType.Store,
                "conduit" => PartType.Conduit, "air_volume" => PartType.AirVolume, "heat" => PartType.Heat,
                "shield" => PartType.Shield, "place" => PartType.Place, "work_seat" => PartType.WorkSeat,
                "wear" => PartType.Wear, "sensor" => PartType.Sensor, "drive" => PartType.Drive,
                _ => throw new DataException($"{id}: unknown part '{kind}'"),
            };
            var num = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var f in p.EnumerateObject())
                if (f.Value.ValueKind == JsonValueKind.Number) num[f.Name] = f.Value.GetDouble();
            string? resource = p.TryGetProperty("resource", out var rr) ? rr.GetString() : null;
            // a store of "kits" holds every kind's kit (a cargo pad): the model gives it one store per kit
            if (resource != null && !res.ContainsKey(resource) && !(resource is "kits" or "cargo" && type == PartType.Store)) throw new DataException($"{id}: unknown resource '{resource}'");
            var ofAll = !p.TryGetProperty("of", out var of) ? new List<string>()
                : of.ValueKind == JsonValueKind.Array ? of.EnumerateArray().Select(x => x.GetString()!).ToList() : new List<string> { of.GetString()! };
            parts.Add(new PartDef
            {
                Type = type,
                Name = p.TryGetProperty("name", out var n) ? n.GetString() : null,
                Was = p.TryGetProperty("was", out var ws) ? ws.GetString() : null,
                Law = p.TryGetProperty("law", out var lw) ? lw.GetString() : null,
                Band = p.TryGetProperty("band", out var bd) ? bd.GetString() : null,
                Resource = resource,
                Serves = p.TryGetProperty("serves", out var sv) ? sv.GetString() : null,
                Work = p.TryGetProperty("work", out var wk) ? wk.GetString() : null,
                Of = ofAll.Count > 0 ? ofAll[0] : null, OfAll = ofAll,
                Num = num,
                In = p.TryGetProperty("in", out var fi) ? Flows(id, fi, res, day, sol, input: true) : Array.Empty<Flow>(),
                Out = p.TryGetProperty("out", out var fo) ? Flows(id, fo, res, day, sol, input: false) : Array.Empty<Flow>(),
            });
        }
        return parts;
    }

    /// <summary>"clearance": 2 (against anything), or { "all": 2, "rooms": 4, "homes": 30, "same": 80, "row": { "group": "solar", "side": 0.5, "end": 3 } }.</summary>
    static Clearance ParseClearance(string id, JsonElement h)
    {
        if (!h.TryGetProperty("clearance", out var c)) return new Clearance(0, 0, 0);
        if (c.ValueKind == JsonValueKind.Number) return new Clearance(c.GetDouble(), 0, 0);
        if (c.ValueKind != JsonValueKind.Object) throw new DataException($"{id}: clearance is a number or {{ all, rooms, homes, same, row }}");
        RowGap? row = null;
        if (c.TryGetProperty("row", out var r))
            row = new RowGap(r.TryGetProperty("group", out var g) && g.GetString() is { Length: > 0 } name ? name : throw new DataException($"{id}: clearance row needs a group"),
                Num(r, "side", 0), Num(r, "end", 0));
        return new Clearance(Num(c, "all", 0), Num(c, "homes", 0), Num(c, "same", 0)) {
            Rooms = Num(c, "rooms", 0), Row = row, NearKinds = c.TryGetProperty("near", out var near) ? Words(near, "kinds") : Array.Empty<string>(), NearM = c.TryGetProperty("near", out var nm) ? Num(nm, "m", 1) : 0,
        };
    }

    static BuildCost ParseCost(string id, JsonElement h)
    {
        if (!h.TryGetProperty("build_cost", out var c)) return new BuildCost(0, 1, 0, 1, 0);
        int crates = (int)Num(c, "crates", 1), crew = (int)Num(c, "crew", 1);
        if (crates < 1 || crew < 1) throw new DataException($"{id}: build_cost needs at least one crate and one crew seat");
        // every other "<resource>_kg" is a Mars material the site takes besides its kit
        static Dictionary<string, double> Materials(JsonElement from)
        {
            var d = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var p in from.EnumerateObject())
                if (p.Name != "kit_kg" && p.Name.EndsWith("_kg", StringComparison.Ordinal) && p.Value.ValueKind == JsonValueKind.Number && p.Value.GetDouble() > 0)
                    d[p.Name[..^3]] = p.Value.GetDouble();
            return d;
        }
        var local = Materials(c);
        (int, IReadOnlyDictionary<string, double>)? before = c.TryGetProperty("before", out var old) ? ((int)Num(old, "round", 0), Materials(old)) : null;
        // digging (underground kinds): dig_m3 of ground moved at the site (crew time at crew.json dig_m3_per_crew_h), spoil_m3 of it left over,
        // which goes to the site's spoil_to store (the regolith heap) as the work goes, the rest tipped on the spoil heap beside it
        var perKm = new Dictionary<string, double>(StringComparer.Ordinal);
        if (c.TryGetProperty("per_km", out var pk)) foreach (var p in pk.EnumerateObject()) if (p.Name.EndsWith("_kg", StringComparison.Ordinal)) perKm[p.Name[..^3]] = p.Value.GetDouble();
        double dig = Num(c, "dig_m3", 0), spoil = Num(c, "spoil_m3", 0);
        string? spoilTo = c.TryGetProperty("spoil_to", out var st) ? st.GetString() : null;
        if (dig < 0 || spoil < 0 || spoil > dig) throw new DataException($"{id}: build_cost dig_m3 {dig} and spoil_m3 {spoil}: spoil is part of what is dug");
        if (spoil > 0 && spoilTo == null) throw new DataException($"{id}: build_cost spoil_m3 needs spoil_to (the resource the spoil is, e.g. regolith)");
        return new BuildCost(Num(c, "kit_kg", 0), crates, Num(c, "crew_hours", 0), crew, Num(c, "power_kw", 0)) { Local = local, Before = before, PerKm = perKm, DigM3 = dig, SpoilM3 = spoil, SpoilTo = spoilTo,
            EarthPart = c.TryGetProperty("earth_part", out var ep) && ep.GetString() is { Length: > 0 } part ? part : null };
    }

    /// <summary>"co2_kg_d": 4.7 -> Flow(co2, 4.7 / 86400 kg/s). "power_kw": 1 -> Flow(power, 1000 W). "vent_brine_kg_h" -> a vent.</summary>
    static IReadOnlyList<Flow> Flows(string id, JsonElement e, IReadOnlyDictionary<string, ResourceDef> res, double day, double sol, bool input)
    {
        var list = new List<Flow>();
        foreach (var f in e.EnumerateObject())
        {
            double v = f.Value.GetDouble();
            (string name, double perSecond) = SplitUnit(id, f.Name, v, day, sol);
            if (!input && name.StartsWith("vent_", StringComparison.Ordinal)) list.Add(new Flow(null, name[5..], perSecond));
            else if (input && name.StartsWith("intake_", StringComparison.Ordinal)) list.Add(new Flow(null, name, perSecond));
            else if (name.StartsWith("vent_", StringComparison.Ordinal) || name.StartsWith("intake_", StringComparison.Ordinal))
                throw new DataException($"{id}: '{f.Name}': a vent is an output and an intake an input");
            else if (res.ContainsKey(name)) list.Add(new Flow(name, null, perSecond));
            else throw new DataException($"{id}: unknown resource '{name}' in '{f.Name}'");
        }
        return list;
    }

    public static (string name, double perSecond) SplitUnit(string id, string key, double v, double day, double sol)
    {
        (string suffix, double factor)[] units =
        {
            ("_kw", 1000.0), ("_w", 1.0),
            ("_kg_d", 1.0 / day), ("_kg_h", 1.0 / 3600.0), ("_kg_sol", 1.0 / sol), ("_kg_s", 1.0),
            ("_gb_sol", 1.0 / sol),
        };
        foreach (var (suffix, factor) in units)
            if (key.EndsWith(suffix, StringComparison.Ordinal)) return (key[..^suffix.Length], v * factor);
        throw new DataException($"{id}: '{key}' has no known unit suffix (_kw, _w, _kg_d, _kg_h, _kg_sol, _kg_s, _gb_sol)");
    }

    /// <summary>data/ground.json: ground kinds by id, each a name and its numbers ({ "value" } or plain). No file: no ground kinds.</summary>
    static Dictionary<string, GroundDef> LoadGround(string path)
    {
        var d = new Dictionary<string, GroundDef>(StringComparer.Ordinal);
        if (!File.Exists(path)) return d;
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (p.Name.StartsWith('_')) continue;
            var num = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var f in p.Value.EnumerateObject())
                if (f.Value.ValueKind == JsonValueKind.Number) num[f.Name] = f.Value.GetDouble();
                else if (f.Value.ValueKind == JsonValueKind.Object && f.Value.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number) num[f.Name] = v.GetDouble();
            d[p.Name] = new GroundDef { Name = Str(p.Value, "name"), Num = num };
        }
        return d;
    }

    static Dictionary<string, double> LoadValues(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var d = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (p.Value.ValueKind != JsonValueKind.Object || !p.Value.TryGetProperty("value", out var v)) continue;
            if (v.ValueKind == JsonValueKind.Number) d[p.Name] = v.GetDouble();
            else if (v.ValueKind == JsonValueKind.Array)
            {
                // a curve (a list of numbers): kept as key#0, key#1... (GameData.LawList reads it back)
                int k = 0;
                foreach (var x in v.EnumerateArray()) if (x.ValueKind == JsonValueKind.Number) d[$"{p.Name}#{k++}"] = x.GetDouble();
            }
        }
        return d;
    }

    static Dictionary<string, ResourceDef> LoadResources(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var d = new Dictionary<string, ResourceDef>(StringComparer.Ordinal);
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (p.Name.StartsWith('_')) continue;
            var kind = Str(p.Value, "kind") switch
            {
                "energy" => ResourceKind.Energy, "mass" => ResourceKind.Mass, "gas" => ResourceKind.Gas, "points" => ResourceKind.Points, "data" => ResourceKind.Data, "heat" => ResourceKind.Heat,
                var k => throw new DataException($"resource {p.Name}: unknown kind '{k}'"),
            };
            double mm = Num(p.Value, "molar_mass_kg_mol", 0);
            if (kind == ResourceKind.Gas && mm <= 0) throw new DataException($"gas {p.Name} needs molar_mass_kg_mol");
            string name = Str(p.Value, "name");
            d[p.Name] = new ResourceDef
            {
                Id = p.Name, Name = name, Kind = kind, MolarMass = mm,
                Picture = p.Value.TryGetProperty("picture", out var pic) ? pic.GetString() ?? p.Name : p.Name,
                From = p.Value.TryGetProperty("from", out var whose) ? whose.GetString() ?? "" : "",
                NoLimit = p.Value.TryGetProperty("no_limit", out var nl) && nl.ValueKind == JsonValueKind.True,
                Store = p.Value.TryGetProperty("store", out var st) && st.ValueKind == JsonValueKind.String ? st.GetString()! : name + " store",
                PieceKg = Num(p.Value, "piece_kg", 0), Won = p.Value.TryGetProperty("won", out var won) ? won.GetString() ?? "make" : "make", Plain = p.Value.TryGetProperty("plain", out var pw) ? pw.GetString() ?? "" : "", Pieces = p.Value.TryGetProperty("pieces", out var pcs) ? pcs.GetString() ?? name : name, Joined = (int)Num(p.Value, "joined", 0),
                Was = p.Value.TryGetProperty("was", out var was) ? was.GetString() : null, WasTill = (int)Num(p.Value, "was_till", 0),
                Unit = p.Value.TryGetProperty("unit", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString()! : "kg",
                Tip = p.Value.TryGetProperty("tip", out var tp) && tp.ValueKind == JsonValueKind.String ? tp.GetString()! : "",
                Cell = p.Value.TryGetProperty("cell", out var ce) && ce.ValueKind == JsonValueKind.String ? ce.GetString()! : "",
                RunsOut = p.Value.TryGetProperty("runs_out", out var ro) && ro.ValueKind == JsonValueKind.String ? ro.GetString()! : "",
                RunsOutThen = p.Value.TryGetProperty("runs_out_then", out var rt) && rt.ValueKind == JsonValueKind.String ? rt.GetString()! : "",
                RunsOutCell = p.Value.TryGetProperty("runs_out_cell", out var rc) && rc.ValueKind == JsonValueKind.String ? rc.GetString()! : "",
            };
        }
        return d;
    }

    static HaleDef LoadHale(string path, EarthDef earth)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        JsonElement Val(string k) => r.TryGetProperty(k, out var x) && x.TryGetProperty("value", out var v) ? v : throw new DataException($"hale.json: missing {{ \"value\" }} for '{k}'");
        IReadOnlyDictionary<string, string> Words(string k, params string[] keys)
        {
            var d = Val(k).EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal);
            foreach (var key in keys) if (!d.ContainsKey(key)) throw new DataException($"hale.json: {k} needs '{key}'");
            return d;
        }
        var h = new HaleDef
        {
            BusySols = Val("busy_sols").GetDouble(), WorkHPerSol = Val("work_h_per_sol").GetDouble(), BedsMarginSols = Val("beds_margin_sols").GetDouble(), BedsPowerSols = Val("beds_power_sols").GetDouble(),
            GoalReachSols = Val("goal_reach_sols").GetDouble(), RestingPaceShare = Val("resting_pace_share").GetDouble(), RowAheadSols = Val("row_ahead_sols").GetDouble(), UnwellLevel = Val("unwell_level").GetDouble(), ChillRedLevel = Val("chill_red_level").GetDouble(), DeadSaySols = Val("dead_say_sols").GetDouble(), NewsSols = Val("news_sols").GetDouble(), GoalsAhead = (int)Val("goals_ahead").GetDouble(),
            Card = Words("card", "goal", "going", "wait", "sky", "warning", "critical", "news", "calm", "notice", "crew_on_it", "first", "first_made", "beds_wait", "takes", "then", "goal_is", "to_spend", "smaller_one", "smaller_many", "more_one", "more_many", "close", "today", "built", "whole", "go", "nothing", "left", "by", "battery", "lands", "power_first", "storm_wind"),
            Calm = Val("calm").EnumerateArray().Select(x => x.GetString()!).ToList(),
            Heads = Words("heads"), Ends = Words("ends"), Remarks = Words("remarks"), Goals = Words("goals"),
            People = Words("people", new[] { "cold", "hot", "breath", "thirst", "hunger", "tired" }.SelectMany(k => new[] { k + "_one", k + "_two", k + "_many" })
                .Concat(new[] { "in", "room_cold", "room_hot", "heater_soon", "heater_dark", "heater_broken", "heater_small", "heater_off", "goes_home", "on_order", "nowhere", "own_bed", "nowhere_hot", "hours_left", "air_thin", "air_co2", "air_better",
                    "tank_dry", "tank_left", "days_left", "slow", "slow_stays", "no_bunk", "dark_bunk", "catching_up", "show", "show_next" }).ToArray()),
        };
        if (h.Calm.Count == 0 || h.WorkHPerSol <= 0) throw new DataException("hale.json: calm needs a line, and work_h_per_sol is over 0");
        foreach (var id in h.Goals.Keys) if (!earth.Goals.Any(g => g.Id == id)) throw new DataException($"hale.json goals: earth.json has no goal '{id}'");
        return h;
    }

    static StepsDef LoadSteps(string path, IReadOnlyDictionary<string, BuildingDef> buildings, EarthDef earth, TechDef tech)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        JsonElement Val(string k) => r.TryGetProperty(k, out var x) && x.TryGetProperty("value", out var v) ? v : throw new DataException($"steps.json: missing {{ \"value\" }} for '{k}'");
        string? Opt(JsonElement e, string k) => e.TryGetProperty(k, out var x) ? x.GetString() : null;
        var steps = new List<StepDef>();
        foreach (var e in r.GetProperty("steps").EnumerateArray())
        {
            var s = new StepDef(Str(e, "id"), Str(e, "label"), Str(e, "why"), Opt(e, "place"), (int)Num(e, "count", 1), Opt(e, "count_goal"), Opt(e, "do"), Opt(e, "exp"), Opt(e, "verb"))
            {
                Due = e.TryGetProperty("due", out var due) ? new StepDue(Num(due, "push_sols_before", 0), Num(due, "late_sols_before", 0), Str(due, "push"), Str(due, "late_title"), Str(due, "late"), Str(due, "late_going")) : null,
                Make = Opt(e, "make"), Node = Opt(e, "node"), Path = Opt(e, "path"), FromSol = Num(e, "from_sol", 0), After = Opt(e, "after"), LabAfter = Opt(e, "lab_after"), AfterCore = e.TryGetProperty("after_core", out var ac) && ac.GetBoolean(),
                Stops = e.TryGetProperty("stops", out var stops) ? stops.EnumerateArray().Select(x => (Str(x, "kind"), Str(x, "what"), Str(x, "said"))).ToList() : Array.Empty<(string, string, string)>(),
            };
            if (steps.Any(x => x.Id == s.Id)) throw new DataException($"steps.json: '{s.Id}' stands there twice");
            if (s.Place != null ? !buildings.ContainsKey(s.Place) : s.Do is not ("check" or "clean" or "survey" or "radar" or "test" or "robot" or "make" or "research" or "fit" or "warm")) throw new DataException($"steps.json {s.Id}: place names a building, or do is check, clean, survey, test, robot or make");
            if (s.Do == "make" && !buildings.Values.Any(b => b.Parts.Any(p => p.Out.Any(o => o.Resource == s.Make)))) throw new DataException($"steps.json {s.Id}: no building makes '{s.Make}'");
            if (s.Due != null && (s.Place == null || !buildings[s.Place].IsHome || s.Due.LateSols > s.Due.PushSols)) throw new DataException($"steps.json {s.Id}: due is for a home, and late comes after push");
            if (s.Do == "check" && (s.Stops.Count == 0 || s.Stops.Any(x => !buildings.ContainsKey(x.Kind)))) throw new DataException($"steps.json {s.Id}: a check needs stops, each a kind of building");
            if (s.Do == "test" && !tech.Experiments.Any(x => x.Id == s.Exp)) throw new DataException($"steps.json {s.Id}: '{s.Exp}' is no experiment of tech.json");
            if (s.CountGoal != null && !earth.Goals.Any(g => g.Id == s.CountGoal)) throw new DataException($"steps.json {s.Id}: earth.json has no goal '{s.CountGoal}'");
            steps.Add(s);
        }
        foreach (var s in steps) if (s.After != null && !steps.Any(x => x.Id == s.After)) throw new DataException($"steps.json {s.Id}: after names no step '{s.After}'");
        var h = Val("core_hours");
        var d = new StepsDef
        {
            Steps = steps, UntilSol = Val("until_sol").GetDouble(), PassedAfter = Val("passed_after").GetInt32(), CheckKinds = steps.SelectMany(x => x.Stops).ToDictionary(x => x.Kind, x => x.What, StringComparer.Ordinal), CorePeople = Val("core_people").GetInt32(), CoreWalkM = Val("core_walk_m").GetDouble(), CoreHours = (h[0].GetDouble(), h[1].GetDouble()),
            Words = Val("words").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal),
        };
        foreach (var k in new[] { "count", "send_one", "send_many", "send_rover", "radar_out", "rover_wait", "missed", "missed_last", "found", "found_wait", "core_out", "core_in", "core_no_lab", "core_lab_built", "core_busy", "core_test", "soil_verb", "soil_here", "early", "early_seat", "keep_seat", "waits", "turns", "robot_title", "robot_lead", "robot_after", "robot_power" }) if (!d.Words.ContainsKey(k)) throw new DataException($"steps.json: words needs '{k}'");
        return d;
    }

    static HintsDef LoadHints(string path, IReadOnlyDictionary<string, BuildingDef> buildings, EarthDef earth)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        JsonElement Val(string k) => r.TryGetProperty(k, out var x) && x.TryGetProperty("value", out var v) ? v : throw new DataException($"hints.json: missing {{ \"value\" }} for '{k}'");
        List<string> List(string k) => Val(k).EnumerateArray().Select(e => e.GetString()!).ToList();
        IReadOnlyDictionary<string, string> Words(JsonElement e) => e.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal);
        var h = new HintsDef
        {
            StormBatteryFrac = Val("storm_battery_frac").GetDouble(), PipeHeatersW = Val("pipe_heaters_w").GetDouble(), PipeBatteryFrac = Val("pipe_battery_frac").GetDouble(), SparesShortSols = Val("spares_short_sols").GetDouble(),
            BunksLeadSols = Val("bunks_lead_sols").GetDouble(), SpendFromMs = Val("spend_from_ms").GetDouble(), SpareSayH = Val("spare_say_h").GetDouble(), SpareAgainTimes = Val("spare_again_times").GetDouble(), ClearedForgetH = Val("cleared_forget_h").GetDouble(), SaveAheadSols = Val("save_ahead_sols").GetDouble(), SaveOrder = List("save_order"), WashesPerSol = Val("washes_per_sol").GetDouble(),
            DepotPickStorm = List("depot_pick_storm"), DepotPick = List("depot_pick"), StormPlace = List("storm_place"), HomeKinds = List("home_kinds"), PowerKinds = List("power_kinds"),
            NearNightsSols = Val("near_nights_sols").GetDouble(), PowerShortShare = Val("power_short_share").GetDouble(),
            DoomWarningWithinSols = Val("doom_warning_within_sols").GetDouble(), DoomCriticalWithinSols = Val("doom_critical_within_sols").GetDouble(),
            AirSpareShare = Val("air_spare_share").GetDouble(), AirLeadSols = Val("air_lead_sols").GetDouble(),
            MetalMoreSols = Val("metal_more_sols").GetDouble(), MetalKinds = List("metal_kinds"), PartsKinds = List("parts_kinds"), BenchGoods = List("bench_goods"), LeadPowerShare = Val("lead_power_share").GetDouble(), LeadPowerAny = List("lead_power_any"), LeadPowerFreeKw = Val("lead_power_free_kw").GetDouble(), MetalWants = List("metal_wants"),
            GasKinds = List("gas_kinds"), GasWaitSols = Val("gas_wait_sols").GetDouble(),
            AirKinds = Val("air_kinds").EnumerateObject().ToDictionary(p => p.Name, p => (IReadOnlyList<string>)p.Value.EnumerateArray().Select(x => x.GetString()!).ToList(), StringComparer.Ordinal),
            StockKinds = Val("stock_kinds").EnumerateObject().ToDictionary(p => p.Name, p => (IReadOnlyList<string>)p.Value.EnumerateArray().Select(x => x.GetString()!).ToList(), StringComparer.Ordinal),
            StockLeadSols = Val("stock_lead_sols").GetDouble(),
            CabinTopShare = Val("cabin_top_share").GetDouble(),
            Comfort = Val("comfort").EnumerateObject().ToDictionary(p => p.Name, p => (IReadOnlyList<string>)p.Value.EnumerateArray().Select(x => x.GetString()!).Select(k => buildings.ContainsKey(k) ? k : throw new DataException($"hints.json comfort: no kind '{k}'")).ToList(), StringComparer.Ordinal),
            ComfortPerSpot = Val("comfort_per_spot").GetDouble(), ComfortKeepMs = Val("comfort_keep_ms").GetDouble(),
            FullStore = Val("full_store").EnumerateObject().ToDictionary(p => p.Name, p => (IReadOnlyList<string>)p.Value.EnumerateArray().Select(x => x.GetString()!).ToList(), StringComparer.Ordinal),
            FullStoreShare = Val("full_store_share").GetDouble(), FullStoreFullShare = Val("full_store_full_share").GetDouble(),
            FullStoreUnder = List("full_store_under"),
            FullStoreWords = Val("full_store_words").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal),
            QuietBands = List("quiet_bands"), DeckWaitsOn = List("deck_waits_on"), SparesPlanSols = Val("spares_plan_sols").GetDouble(), TagCrowd = Val("tag_crowd").GetInt32(), FieldGapM = Val("field_gap_m").GetDouble(), TagWords = Words(Val("tag_words")), DialFromK = Val("dial_from_c").GetDouble() + 273.15, DialStillH = Val("dial_still_h").GetDouble(), DoomFar = Words(Val("doom_far")),
            CauseWords = Val("cause_words").EnumerateObject().ToDictionary(p => p.Name, p => Words(p.Value), StringComparer.Ordinal),
            Follows = Val("follows").EnumerateObject().ToDictionary(p => p.Name, p => (p.Value[0].GetString()!, p.Value[1].GetString()!), StringComparer.Ordinal),
            SparesRoute = Val("spares_route").EnumerateArray().Select(x => (x.GetProperty("kind").GetString()!, x.GetProperty("does").GetString()!,
                (IReadOnlyList<string>)(x.TryGetProperty("or", out var or) ? or.EnumerateArray().Select(k => k.GetString()!).ToList() : new List<string>()))).ToList(),
            AlarmWarningWithinSols = Val("alarm_warning_within_sols").GetDouble(), AlarmCriticalWithinSols = Val("alarm_critical_within_sols").GetDouble(),
            LeadWhy = Words(Val("lead_why")), ResearchWhy = Words(Val("research_why")), LabFromSol = Val("lab_from_sol").GetDouble(),
            ResearchFor = Val("research_for").EnumerateObject().ToDictionary(p => p.Name, p => (IReadOnlyList<string>)p.Value.EnumerateArray().Select(x => x.GetString()!).ToList(), StringComparer.Ordinal),
            UnlockLeads = List("unlock_leads"), LeadBuilds = List("lead_builds"), LeadReadyShare = Val("lead_ready_share").GetDouble(), LeadReachSols = Val("lead_reach_sols").GetDouble(), HomeSavingSols = Val("home_saving_sols").GetDouble(),
            CloseHomeSols = Val("close_home_sols").GetDouble(), ReadyWithinSols = Val("ready_within_sols").GetDouble(), CloseHomeNewSols = Val("close_home_new_sols").GetDouble(), OpenHomeSols = Val("open_home_sols").GetDouble(),
            PowerCardRows = (int)Val("power_card_rows").GetDouble(), PowerCardLeastW = Val("power_card_least_kw").GetDouble() * 1000, PowerCardJustFrac = Val("power_card_just_frac").GetDouble(), PowerCardWords = Words(Val("power_card_words")),
            UpgradeFromSol = Val("upgrade_from_sol").GetDouble(), OftenWornSols = Val("often_worn_sols").GetDouble(), SlowSols = Val("slow_sols").GetDouble(), HandsShare = Val("hands_share").GetDouble(), QueueWaitMin = Val("queue_wait_min").GetDouble(),
            SurveyMinDaylightH = Val("survey_min_daylight_h").GetDouble(), SurveyReachShare = Val("survey_reach_share").GetDouble(),
            SurveyDoneShare = Val("survey_done_share").GetDouble(), SurveyRadarDoneShare = Val("survey_radar_done_share").GetDouble(),
            GlacierWaterFrac = Val("glacier_water_frac").GetDouble(), GlacierMinCrew = Val("glacier_min_crew").GetDouble(),
            LinkKinds = List("link_kinds"), LinkWaitSols = Val("link_wait_sols").GetDouble(), LinkCallsShare = Val("link_calls_share").GetDouble(), QuietLowSols = Val("quiet_low_sols").GetDouble(),
            SiteFromSol = Val("site_from_sol").GetDouble(), SiteMinWorkH = Val("site_min_work_h").GetDouble(),
        };
        if (h.AlarmCriticalWithinSols > h.AlarmWarningWithinSols) throw new DataException("hints.json: alarm_critical_within_sols must not exceed alarm_warning_within_sols");
        if (!h.SaveOrder.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(HintsDef.Purposes.OrderBy(x => x, StringComparer.Ordinal))) throw new DataException($"hints.json: save_order must name each of {string.Join(", ", HintsDef.Purposes)} once");
        foreach (var key in new[] { "filling", "full", "filling_then", "full_then", "kit", "materials", "building", "short" })
            if (!h.FullStoreWords.ContainsKey(key)) throw new DataException($"hints.json: full_store_words needs '{key}'");
        void Has(string where, IReadOnlyDictionary<string, string>? words, params string[] keys)
        {
            foreach (var key in keys) if (words?.ContainsKey(key) != true) throw new DataException($"hints.json: {where} needs '{key}'");
        }
        Has("cause_words power", h.CauseWords.GetValueOrDefault("power"), "off", "off_do", "broken", "broken_do", "storm", "storm_do", "ahead", "ahead_do", "short", "short_do", "empty", "empty_do", "quiet", "quiet_do", "all", "storm_too", "site_waits", "site_on", "site_dark", "site_storm", "site_flare", "site_send", "look");
        Has("power_card_words", h.PowerCardWords, "now_short", "now_until", "now_floor", "now_dry", "tonight_until", "tonight_holds", "tonight_spare", "now", "made", "used", "tonight", "heating", "many", "small", "new", "new_tip", "got", "sun", "floor",
            "site", "site_do", "here", "here_do", "home", "home_few", "home_do", "home_ship", "off", "off_do", "down", "down_do", "earth", "open", "open_do", "place_short", "place_dry", "place_holds");
        Has("cause_words spares", h.CauseWords.GetValueOrDefault("spares"), "title", "none_title", "none_one", "none_out", "none", "after", "dark", "out", "soon", "then", "crate", "way", "made", "building", "off", "broken");
        Has("doom_far", h.DoomFar, "o2", "co2", "power", "spares", "food", "water", "cold", "heat", "other", "then");
        Has("tag_words", h.TagWords, "power", "dust");
        foreach (var item in h.DepotPickStorm.Concat(h.DepotPick))
            if (!earth.Depot.Any(d => d.Item == item)) throw new DataException($"hints.json: '{item}' is not a line of earth.json depot");
        foreach (var kind in h.StormPlace.Concat(h.HomeKinds).Concat(h.LinkKinds).Concat(h.PowerKinds).Concat(h.UnlockLeads).Concat(h.LeadBuilds).Concat(h.MetalKinds).Concat(h.PartsKinds).Concat(h.GasKinds).Concat(h.AirKinds.Values.SelectMany(x => x)).Concat(h.StockKinds.Values.SelectMany(x => x)).Concat(h.FullStore.Values.SelectMany(x => x)).Concat(h.SparesRoute.SelectMany(x => x.Or.Append(x.Kind))))
            if (!buildings.ContainsKey(kind)) throw new DataException($"hints.json: '{kind}' is not a building kind");
        foreach (var (what, _) in h.ResearchFor)
            if (!HintsDef.Troubles.Contains(what) || !h.ResearchWhy.ContainsKey(what)) throw new DataException($"hints.json: research_for '{what}' is no trouble HALE-9 knows, or has no words in research_why");
        return h;
    }

    static EventsDef LoadEvents(string path, double sol)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        JsonElement Val(JsonElement e, string k) => e.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.Object && x.TryGetProperty("value", out var v)
            ? v : throw new DataException($"events.json: missing {{ \"value\" }} for '{k}'");
        double V(JsonElement e, string k) => Val(e, k) is { ValueKind: JsonValueKind.Number } v ? v.GetDouble() : throw new DataException($"events.json: '{k}' is not a number");
        var storms = new List<StormDef>();
        if (r.TryGetProperty("dust_storms", out var ds))
            foreach (var e in ds.EnumerateArray())
            {
                var w = Val(e, "start_sol");
                if (w.ValueKind != JsonValueKind.Array || w.GetArrayLength() != 2) throw new DataException("events.json: a storm's start_sol is [first, last]");
                double a = w[0].GetDouble() * sol, b = w[1].GetDouble() * sol;
                double peak = V(e, "peak_insolation");
                if (b < a || peak < 0 || peak > 1) throw new DataException($"events.json storm {Str(e, "id")}: start_sol runs backwards or peak_insolation is outside 0-1");
                double wind = V(e, "peak_wind");
                if (wind < 1) throw new DataException($"events.json storm {Str(e, "id")}: peak_wind is 1 (it brings no wind) or more");
                storms.Add(new StormDef(Str(e, "id"), Str(e, "label"), a, b, V(e, "warn_sols") * sol, V(e, "ramp_sols") * sol, V(e, "hold_sols") * sol, V(e, "decay_sols") * sol,
                    peak, V(e, "outside_hold_below"), V(e, "panel_dust_gain"), wind, Math.Clamp(V(e, "outside_work_share"), 0.01, 1)));
            }
        (double Lo, double Hi) Range(JsonElement e, string k)
        {
            var w = Val(e, k);
            if (w.ValueKind != JsonValueKind.Array || w.GetArrayLength() != 2 || w[1].GetDouble() < w[0].GetDouble()) throw new DataException($"events.json: '{k}' is [least, most]");
            return (w[0].GetDouble(), w[1].GetDouble());
        }
        StormRepeatDef? again = null;
        if (r.TryGetProperty("dust_storms_repeat", out var rp))
        {
            var like = storms.FirstOrDefault(s => s.Id == Str(rp, "like")) ?? throw new DataException($"events.json dust_storms_repeat: no storm '{Str(rp, "like")}' in dust_storms");
            var (g0, g1) = Range(rp, "gap_sols"); var (p0, p1) = Range(rp, "peak_insolation"); var (h0, h1) = Range(rp, "hold_sols");
            if (p0 <= 0 || p1 > 1 || g0 * sol < like.WarnS) throw new DataException("events.json dust_storms_repeat: peak_insolation is over 0 and up to 1, and gap_sols leaves room for the warning");
            again = new StormRepeatDef(like, g0 * sol, g1 * sol, p0, p1, h0 * sol, h1 * sol);
        }
        FlareDef? flares = null;
        if (r.TryGetProperty("solar_flares", out var fl))
        {
            var (f0, f1) = Range(fl, "first_sol");
            flares = new FlareDef(f0 * sol, f1 * sol, V(fl, "first_power"), V(fl, "gap_mean_sols") * sol, V(fl, "gap_min_sols") * sol, V(fl, "warn_min") * 60, V(fl, "ramp_min") * 60,
                V(fl, "hold_h") * 3600, V(fl, "decay_h") * 3600, V(fl, "rate_gain"), V(fl, "large_power"), V(fl, "large_chance"))
            {
                BigPower = V(fl, "big_power"),
                WorthShare = V(fl, "shelter_worth_share"), RoomM3 = V(fl, "shelter_m3"), SickMsv = V(fl, "sick_msv"), SickS = V(fl, "sick_sols") * sol,
                GoodShare = V(fl, "shelter_good_share"), WorkShare = V(fl, "work_share"), ShelterKinds = Val(fl, "shelter_kinds").EnumerateArray().Select(x => x.GetString()!).ToList(),
            };
            if (flares.GapMinS < flares.WarnS || flares.RoomM3 <= 0) throw new DataException("events.json solar_flares: gap_min_sols must leave room for the warning, and shelter_m3 is over 0");
        }
        StrikeDef? strikes = null;
        if (r.TryGetProperty("hull_strikes", out var hs))
        {
            strikes = new StrikeDef(V(hs, "first_sol") * sol, V(hs, "gap_sols") * sol, V(hs, "gap_ref_m2"), V(hs, "gap_min_sols") * sol, V(hs, "gap_spread"), V(hs, "min_mm"), V(hs, "max_mm_at_ref"), V(hs, "max_mm"))
            {
                TripS = V(hs, "hatch_s"), KitResource = Val(hs, "kit").GetString()!, KitKg = V(hs, "kit_kg"), WorkS = V(hs, "patch_h") * 3600, CureS = V(hs, "cure_h") * 3600,
                RefillS = V(hs, "refill_h") * 3600, RefillFloorPa = V(hs, "refill_o2_floor_kpa") * 1000, OpenShare = V(hs, "open_share"), WantKits = (int)V(hs, "want_kits"),
            };
            if (strikes.GapSpread is < 0 or >= 1 || strikes.RefM2 <= 0 || strikes.KitKg <= 0 || strikes.RefillS <= 0 || strikes.OpenShare is <= 0 or >= 1 || strikes.MaxMmAtRef < strikes.MinMm)
                throw new DataException("events.json hull_strikes: gap_spread and open_share lie in 0-1, gap_ref_m2 and kit_kg are over 0, max_mm_at_ref is at least min_mm");
        }
        return new EventsDef { Seed = (ulong)V(r, "seed"), Storms = storms, StormRepeat = again, Flares = flares, Strikes = strikes };
    }

    static (IReadOnlyList<LessonDef>, double) LoadLessons(string path, Dictionary<string, BuildingDef> buildings)
    {
        if (!File.Exists(path)) return (Array.Empty<LessonDef>(), 0);
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var list = new List<LessonDef>();
        foreach (var e in doc.RootElement.GetProperty("lessons").EnumerateArray())
        {
            var done = e.TryGetProperty("done", out var d) ? d.GetString()!.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : Array.Empty<string>();
            foreach (var a in done)
                if (!a.StartsWith("view:", StringComparison.Ordinal) && !(a.StartsWith("placed:", StringComparison.Ordinal) && buildings.ContainsKey(a[7..])))
                    throw new DataException($"lessons.json {Str(e, "id")}: '{a}' is not view:<fact> or placed:<building kind>");
            string when = Str(e, "when");
            if (!LessonMoments.Contains(when) && !((when.StartsWith("stands:", StringComparison.Ordinal) || when.StartsWith("rises:", StringComparison.Ordinal)) && buildings.ContainsKey(when[(when.IndexOf(':') + 1)..]))) throw new DataException($"lessons.json {Str(e, "id")}: when '{when}' is not a moment the game knows ({string.Join(", ", LessonMoments)}, stands:<building kind>, rises:<building kind>)");
            list.Add(new LessonDef(Str(e, "id"), Str(e, "title"), Str(e, "text"), done)
                { When = when, First = e.TryGetProperty("first", out var fi) && fi.GetBoolean(), Verb = e.TryGetProperty("verb", out var vb) ? vb.GetString() : null, Press = e.TryGetProperty("press", out var pr) ? pr.GetString() : null });
        }
        return (list, doc.RootElement.GetProperty("until_sol").GetProperty("value").GetDouble());
    }

    /// <summary>What a lesson can wait for (src/Advice/DeckLessons.cs).</summary>
    static readonly string[] LessonMoments = { "start", "work", "wait", "list", "air", "night", "paid", "money", "storm", "suitport", "lab", "ice", "compost", "soil", "black_soil" };

    /// <summary>The facts a line of the evening report can wait for, beside "log:KIND" (src/Advice/DeckEvening.cs).</summary>
    static readonly string[] EveningFacts = { "bad_day", "up_two", "up_one", "battery", "content", "all_in", "all_runs", "ship", "sky", "goal" };

    static EveningDef LoadEvening(string path, IReadOnlyDictionary<string, ResourceDef> resources)
    {
        if (!File.Exists(path)) return new EveningDef();
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        JsonElement Val(string k) => r.TryGetProperty(k, out var x) && x.TryGetProperty("value", out var v) ? v : throw new DataException($"evening.json: missing {{ \"value\" }} for '{k}'");
        double Num(string k) => Val(k).GetDouble();
        int week = (int)Math.Ceiling(Num("week_sols"));
        var all = new HashSet<string>(StringComparer.Ordinal);
        // the sol picks the line, so a list longer than a week and no line in two lists is all it takes for nothing to come back within one
        List<string> Lines(string what, JsonElement e)
        {
            var l = e.EnumerateArray().Select(x => x.GetString()!).ToList();
            if (l.Count <= week) throw new DataException($"evening.json: '{what}' has {l.Count} lines and needs more than {week}, or one comes back within a week");
            foreach (var x in l) if (!all.Add(x)) throw new DataException($"evening.json: '{what}': this line stands there twice: {x}");
            return l;
        }
        List<EveningLines> Kinds(string k) => r.GetProperty(k).EnumerateArray().Select(e =>
        {
            var when = Str(e, "when").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var w in when) if (!w.StartsWith("log:", StringComparison.Ordinal) && !EveningFacts.Contains(w)) throw new DataException($"evening.json {Str(e, "id")}: when '{w}' is not log:KIND or one of {string.Join(", ", EveningFacts)}");
            return new EveningLines(Str(e, "id"), when, Lines(Str(e, "id"), e.GetProperty("lines")), e.TryGetProperty("plain", out var p) && p.GetBoolean(), e.TryGetProperty("small", out var sm) && sm.GetBoolean());
        }).ToList();
        var words = Val("words").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal);
        foreach (var w in new[] { "note", "title", "next", "show", "morale", "number", "one_of", "today", "tomorrow", "later", "person", "people" }) if (!words.ContainsKey(w)) throw new DataException($"evening.json: words needs '{w}'");
        var up = Val("up").EnumerateArray().Select(x => x.GetString()!).ToList();
        foreach (var x in up) if (!resources.ContainsKey(x)) throw new DataException($"evening.json: up: '{x}' is no resource");
        return new EveningDef
        {
            Hour = Num("hour"), TillHour = Num("till_hour"), LateHour = Num("late_hour"), LeastShowS = Num("least_show_s"), MournSols = Num("mourn_sols"), UpLeastKg = Num("up_least_kg"), UpLeastShare = Num("up_least_share"),
            UpLeastMood = Num("up_least_mood"), BatteryFull = Num("battery_full"), ShipWithinSols = Num("ship_within_sols"), GoalEverySols = Math.Max(1, (int)Num("goal_every_sols")), Words = words, Up = up, Things = Val("things").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.OrdinalIgnoreCase),
            Events = Kinds("events"), Good = Kinds("good"), Next = Kinds("next"), Worry = Lines("worry", Val("worry")), WorryPeople = Lines("worry_people", Val("worry_people")), Dull = Lines("dull", Val("dull")), After = Lines("after", Val("after")),
        };
    }

    static AlbumDef LoadAlbum(string path, Dictionary<string, BuildingDef> buildings, EarthDef earth)
    {
        if (!File.Exists(path)) return AlbumDef.None;
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var root = doc.RootElement;
        var u = root.GetProperty("rules");
        static double N(JsonElement e, string k, double or) => e.TryGetProperty(k, out var x) ? x.GetDouble() : or;
        static string[] Split(JsonElement e, string k) => Str(e, k).Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var rules = new AlbumRules
        {
            Width = (int)N(u, "width", 1200), Height = (int)N(u, "height", 800), Sharp = N(u, "sharp", 1), Jpg = N(u, "jpg", 0.9), MostPrints = (int)N(u, "most_prints", 60),
            MostAlbums = (int)N(u, "most_albums", 12), LookEveryS = N(u, "look_every_s", 0.3), Tries = (int)N(u, "tries", 3), Good = N(u, "good", 0.7), Enough = N(u, "enough", 0.5),
            GapH = N(u, "gap_h", 1.5), CardS = N(u, "card_s", 6), Angles = (int)N(u, "angles", 6), AngleSlack = N(u, "angle_slack", 0), DarkMean = N(u, "dark_mean", 0), BrightMean = N(u, "bright_mean", 1), LeastContrast = N(u, "least_contrast", 0),
        };
        var shots = new Dictionary<string, ShotDef>(StringComparer.Ordinal);
        foreach (var p in root.GetProperty("shots").EnumerateObject())
        {
            if (p.Name.StartsWith('_')) continue;
            var e = p.Value;
            var sun = e.GetProperty("sun").EnumerateArray().Select(x => x.GetDouble()).ToArray();
            string light = Str(e, "light");
            if (light is not ("front" or "side" or "back")) throw new DataException($"album.json {p.Name}: light '{light}' is not front, side or back");
            shots[p.Name] = new ShotDef(p.Name, N(e, "fill", 0.5), N(e, "fov", 32), e.GetProperty("pitch").EnumerateArray().Select(x => x.GetDouble()).ToArray(), sun[0], sun[1], light, (int)N(e, "people", 0), (int)N(e, "want", 0))
            {
                Dust = N(e, "dust", 1), LeastDust = N(e, "least_dust", 0), Blur = N(e, "blur", 0),
            };
        }
        var moments = new List<MomentDef>();
        foreach (var e in root.GetProperty("moments").EnumerateArray())
        {
            string id = Str(e, "id");
            var when = Split(e, "when");
            foreach (var a in when)
            {
                string of = a[(a.IndexOf(':') + 1)..];
                bool known = a.StartsWith("built:", StringComparison.Ordinal) ? buildings.ContainsKey(of) : a.StartsWith("goal:", StringComparison.Ordinal) ? earth.Goals.Any(g => g.Id == of)
                    : a.StartsWith("sol:", StringComparison.Ordinal) || a.StartsWith("away:", StringComparison.Ordinal) || a.StartsWith("quiet:", StringComparison.Ordinal) ? double.TryParse(of, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _)
                    : a.StartsWith("log:", StringComparison.Ordinal) || a is "sun_between" or "lost" or "descent";
                if (!known) throw new DataException($"album.json {id}: '{a}' is not a moment the game knows");
            }
            var about = Split(e, "about");
            foreach (var a in about)
                if (a.StartsWith("kind:", StringComparison.Ordinal) ? !buildings.ContainsKey(a[5..]) : a is not ("event" or "ship" or "descending" or "base" or "patcher" or "rover" or "walker" or "sun"))
                    throw new DataException($"album.json {id}: about '{a}' is nothing a picture can be of");
            if (!shots.TryGetValue(Str(e, "shot"), out var shot)) throw new DataException($"album.json {id}: no shot '{Str(e, "shot")}'");
            moments.Add(new MomentDef(id, when, about, shot, N(e, "wait_h", 24), N(e, "keep", 5), Str(e, "title"), e.GetProperty("lines").EnumerateArray().Select(x => x.GetString()!).ToArray())
            {
                Posed = e.TryGetProperty("posed", out var po) ? po.GetString() : null, GapSols = N(e, "gap_sols", -1), Series = e.TryGetProperty("series", out var se) && se.GetBoolean(),
            });
        }
        return new AlbumDef(rules, moments);
    }

    static ExpeditionsDef LoadExpeditions(string path, Dictionary<string, ResourceDef> resources)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        static double V(JsonElement e, string k, double or) => e.TryGetProperty(k, out var x) ? x.GetProperty("value").GetDouble() : or;
        var list = new List<ExpeditionDef>();
        foreach (var p in r.GetProperty("sites").EnumerateObject())
        {
            var e = p.Value;
            var gives = new List<(string, double)>();
            if (e.TryGetProperty("gives", out var gs))
                foreach (var g in gs.EnumerateObject())
                {
                    if (!resources.TryGetValue(g.Name, out var rd) || rd.Kind != ResourceKind.Mass) throw new DataException($"expeditions.json {p.Name}: gives '{g.Name}' is not a mass resource");
                    gives.Add((g.Name, g.Value.GetProperty("value").GetDouble()));
                }
            double work = V(e, "work_h", 0) * 3600, far = V(e, "distance_m", 0);
            if (work <= 0 || far <= 0) throw new DataException($"expeditions.json {p.Name}: needs work_h and distance_m over 0");
            list.Add(new ExpeditionDef(p.Name, Str(e, "label"), Str(e, "words"), V(e, "bearing_deg", 0), far, work, V(e, "pays_ms", 0), (int)V(e, "samples", 0), gives, Str(e, "model")) { FromSol = V(e, "from_sol", 0) });
        }
        var ru = r.GetProperty("rules");
        return new ExpeditionsDef { Sites = list, ReachM = V(ru, "reach_m", 20), StandOffM = V(ru, "stand_off_m", 9), SnapM = V(ru, "snap_m", 30) };
    }

    static EarthDef LoadEarth(string path, Dictionary<string, ResourceDef> resources, Dictionary<string, BuildingDef> buildings, double day, double sol)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        double V(JsonElement e, string k) => e.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.Object && x.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble() : throw new DataException($"earth.json: missing {{ \"value\" }} for '{k}'");
        var ms = r.GetProperty("mission_support");
        string msRes = Str(ms, "resource");
        if (!resources.TryGetValue(msRes, out var msDef) || msDef.Kind != ResourceKind.Points) throw new DataException($"earth.json: mission_support.resource '{msRes}' is not a points resource");
        var goals = new List<GoalDef>();
        foreach (var g in r.GetProperty("goals").EnumerateArray())
        {
            string? built = g.TryGetProperty("built", out var b) ? b.GetString() : null, made = g.TryGetProperty("made", out var mk) ? mk.GetString() : null;
            if (built != null && !buildings.ContainsKey(built)) throw new DataException($"earth.json goal {Str(g, "id")}: no building '{built}'");
            if (made != null && !resources.ContainsKey(made)) throw new DataException($"earth.json goal {Str(g, "id")}: no resource '{made}'");
            goals.Add(new GoalDef(Str(g, "id"), Str(g, "label"), Num(g, "pays", 0), built, (int)Num(g, "count", 1), made, Num(g, "kg", 0), Num(g, "alive_at_sol", 0), (int)Num(g, "crew_at_least", 0))
                { AliveThrough = g.TryGetProperty("alive_through", out var at) ? at.GetString() : null, Fresh = (int)Num(g, "fresh", 0), Place = g.TryGetProperty("place", out var pl) ? pl.GetString() : null,
                  Found = g.TryGetProperty("found", out var fd) ? fd.GetString() : null, Sites = (int)Num(g, "sites", 0), Born = (int)Num(g, "born", 0), Fitted = (int)Num(g, "fitted", 0), Soil = Num(g, "soil", 0), QuietSols = Num(g, "quiet_sols", 0) });
        }
        var cat = new Dictionary<string, CatalogueItem>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var c in r.GetProperty("catalogue").EnumerateObject())
        {
            if (c.Name.StartsWith('_')) continue;
            double price = Num(c.Value, "price", -1);
            if (price < 0) throw new DataException($"earth.json catalogue {c.Name}: no price");
            if (c.Name.StartsWith("kit:"))
            {
                string kind = c.Name[4..];
                if (!buildings.TryGetValue(kind, out var bd) || bd.KitResource == null) throw new DataException($"earth.json catalogue {c.Name}: no building with a kit '{kind}'");
                cat[c.Name] = new CatalogueItem(bd.KitName, price, false, bd.KitResource, bd.Cost.KitKg);
            }
            else if (Num(c.Value, "seat", 0) > 0) cat[c.Name] = new CatalogueItem(Str(c.Value, "label"), price, true, null, 0);
            else
            {
                string res = Str(c.Value, "resource");
                if (!resources.TryGetValue(res, out var rd) || rd.Kind != ResourceKind.Mass) throw new DataException($"earth.json catalogue {c.Name}: '{res}' is not a mass resource");
                cat[c.Name] = new CatalogueItem(Str(c.Value, "label"), price, false, res, Num(c.Value, "kg", 0));
            }
            if (!(c.Value.TryGetProperty("not_sold", out var ns) && ns.ValueKind == JsonValueKind.True)) order.Add(c.Name);   // it flies on Earth's word only (founding)
        }
        var brings = new List<(string, int)>();
        if (r.TryGetProperty("seat_brings", out var sbr))
            foreach (var c in sbr.EnumerateObject())
            {
                if (c.Name.StartsWith('_')) continue;
                if (!cat.TryGetValue(c.Name, out var bi) || bi.Seat || bi.Resource == null) throw new DataException($"earth.json seat_brings: '{c.Name}' is not a cargo line of the catalogue");
                brings.Add((c.Name, c.Value.GetInt32()));
            }
        var quiet = r.GetProperty("quiet");
        var w = r.GetProperty("windows");
        var zone = w.GetProperty("landing_zone_m").GetProperty("value");
        var ships = r.GetProperty("ships").EnumerateArray().Select(s => new ShipDef(Str(s, "label"), (int)Num(s, "seats", 0), Num(s, "cargo_kg", 0))).ToList();
        var lands = w.GetProperty("lands_sol").EnumerateArray().Select(x => x.GetDouble()).ToArray();
        if (lands.Length != ships.Count) throw new DataException("earth.json: one ship per wave (windows.lands_sol and ships differ in length)");
        var founding = new List<FoundingWave>();
        foreach (var f in r.GetProperty("founding").EnumerateArray())
        {
            var lines = new List<(string, int)>();
            foreach (var c in f.GetProperty("cargo").EnumerateObject())
            {
                if (!cat.ContainsKey(c.Name)) throw new DataException($"earth.json founding: '{c.Name}' is not in the catalogue");
                lines.Add((c.Name, c.Value.GetInt32()));
            }
            founding.Add(new FoundingWave((int)Num(f, "seats", 0), lines));
        }
        if (founding.Count > ships.Count) throw new DataException("earth.json: more founding waves than ships");
        var depot = new List<DepotLine>();
        double dropS = 0, descentS = 0, staySols = 1, backS = 0;
        var capsule = new Dictionary<string, string>(StringComparer.Ordinal);
        if (r.TryGetProperty("depot", out var dp))
        {
            dropS = V(dp, "drop_sols") * sol;
            descentS = V(dp, "descent_min") * 60;
            staySols = V(dp, "stay_sols");
            backS = V(dp, "take_back_h") * 3600;
            if (backS > dropS - descentS) throw new DataException("earth.json depot: take_back_h ends after its capsule is on the way down");
            foreach (var w0 in dp.GetProperty("capsule").EnumerateObject()) capsule[w0.Name] = w0.Value.GetString()!;
            // what each ship of a window leaves at the depot, in the order of lands_sol
            var restock = new List<Dictionary<string, int>>();
            if (dp.TryGetProperty("restock", out var rs))
                foreach (var ship in rs.EnumerateArray())
                    restock.Add(ship.EnumerateObject().Where(l => !l.Name.StartsWith('_')).ToDictionary(l => l.Name, l => l.Value.GetInt32(), StringComparer.Ordinal));
            foreach (var l in restock.SelectMany(x => x))
                if (l.Value < 0 || !dp.GetProperty("stock").TryGetProperty(l.Key, out _)) throw new DataException($"earth.json depot restock: '{l.Key}' is not a line of its stock (or a count under 0)");
            if (restock.Count > lands.Length) throw new DataException("earth.json depot restock: more entries than a window has ships (windows.lands_sol)");
            foreach (var l in dp.GetProperty("stock").EnumerateObject())
            {
                if (l.Name.StartsWith('_')) continue;
                if (!cat.TryGetValue(l.Name, out var it) || it.Seat) throw new DataException($"earth.json depot: '{l.Name}' is not a cargo line of the catalogue");
                int count = (int)Num(l.Value, "count", -1);
                double price = Num(l.Value, "price", -1);
                if (count < 0 || price < 0) throw new DataException($"earth.json depot {l.Name}: needs a count and a price");
                depot.Add(new DepotLine(l.Name, count, price) { PerShip = restock.Select(x => x.GetValueOrDefault(l.Name)).ToArray() });
            }
        }
        EarthLinkDef? link = null;
        if (r.TryGetProperty("link", out var lk))
        {
            link = new EarthLinkDef(V(lk, "first_sun_sol") * sol, V(lk, "sun_days") * day, V(lk, "sun_warn_sols") * sol, V(lk, "sun_loud_sols") * sol, V(lk, "call_gb"),
                V(lk, "calls_settle_sols") * sol, V(lk, "down_after_h") * 3600, V(lk, "earth_au"), V(lk, "mars_au"), V(lk, "light_s_per_au"));
            if (link.CallsSettleS <= 0 || link.SunS >= V(w, "period_days") * day) throw new DataException("earth.json link: calls_settle_sols is over 0 and a blackout is shorter than windows.period_days");
        }
        return new EarthDef
        {
            Link = link, SeatBrings = brings, QuietSettleSols = V(quiet, "settle_sols"), QuietMostSols = V(quiet, "most_sols"),
            MsResource = msRes, MsStart = V(ms, "start"), Goals = goals, LandsSol = lands,
            PeriodS = V(w, "period_days") * day, CrewTransitS = V(w, "crew_transit_days") * day, OrbitSuppliesS = V(w, "orbit_supplies_sols") * sol, SeatCheckSols = V(w, "seat_check_sols"),
            LandingCheckSols = V(w, "landing_check_sols"), LandingRecheckS = V(w, "landing_recheck_sols") * sol, CheckCrewSols = V(w, "check_crew_sols"), CheckAheadS = V(w, "check_ahead_h") * 3600,
            NoLaunchWhileParked = V(w, "no_launch_while_parked") > 0, ZoneX = zone[0].GetDouble(), ZoneY = zone[1].GetDouble(), SpacingM = V(w, "landing_spacing_m"), RampFootM = V(w, "ramp_foot_m"), ShipDescentS = V(w, "ship_descent_min") * 60,
            Ships = ships, Founding = founding, Catalogue = cat, CatalogueOrder = order, Depot = depot, DepotDropS = dropS, TakeBackS = backS, DepotDescentS = descentS, DropStaySols = staySols, Capsule = capsule,
        };
    }

    static Spine LoadSpine(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        var bands = r.GetProperty("bands").EnumerateArray().Select(b => b.GetString()!).ToArray();
        if (bands.Length == 0 || bands[0] != "life_support") throw new DataException("spine.json: life_support must be the first band (the one hard-coded rule)");
        var names = Strings(r.GetProperty("band_names").GetProperty("value"));
        var bandNames = bands.Select(b => names.TryGetValue(b, out var word) ? word : throw new DataException($"spine.json band_names: no name for {b}")).ToArray();
        var floors = new double[bands.Length];
        var rf = r.GetProperty("battery").GetProperty("reserve_floor");
        for (int i = 0; i < bands.Length; i++) floors[i] = rf.TryGetProperty(bands[i], out var f) ? f.GetDouble() : 0;
        var targets = new Dictionary<string, StoreTarget>(StringComparer.Ordinal);
        foreach (var t in r.GetProperty("store_targets").EnumerateObject())
        {
            if (t.Value.ValueKind != JsonValueKind.Object) continue;
            var wf = t.Value.TryGetProperty("waits_for", out var wfe) && wfe.ValueKind == JsonValueKind.Object ? wfe : (JsonElement?)null;
            var sf = t.Value.TryGetProperty("spare_fill", out var sfe) && sfe.ValueKind == JsonValueKind.Object ? sfe : (JsonElement?)null;
            int spareBand = sf is { } s0 ? Array.IndexOf(bands, Str(s0, "band")) : -1;
            if (sf != null && spareBand < 0) throw new DataException($"spine.json store_targets.{t.Name}.spare_fill: no such band");
            targets[t.Name] = new StoreTarget
            {
                SpareBand = spareBand, SpareOverSols = sf is { } s1 ? Num(s1, "over_sols", 0) : 0, SpareAgainSols = sf is { } s2 ? Num(s2, "again_under_sols", 0) : 0,
                BatchH = Num(t.Value, "batch_h", 0), SideLine = t.Value.TryGetProperty("side_line", out var sl) && sl.ValueKind == JsonValueKind.True, SitesLeaveKg = Num(t.Value, "sites_leave_kg", 0),
                WaitsFor = wf is { } w0 ? Str(w0, "resource") : null, WaitsForKg = wf is { } w1 ? Num(w1, "kg", 0) : 0,
                FillToKpa = Opt(t.Value, "fill_to_kpa"), DrainToKpa = Opt(t.Value, "drain_to_kpa"),
                FillToFrac = Opt(t.Value, "fill_to_frac"), DrainToKg = Opt(t.Value, "drain_to_kg"),
                DrainToFrac = Opt(t.Value, "drain_to_frac"), Keep = KeepOf(t.Name, t.Value),
                DrainVentsOnly = t.Value.TryGetProperty("drain_vents_only", out var dvo) && dvo.ValueKind == JsonValueKind.True,
                KeepPerPersonKg = t.Value.TryGetProperty("keep_per_person_kg", out var tf) && tf.ValueKind == JsonValueKind.Object
                    ? bands.Select(b => tf.TryGetProperty(b, out var x) && x.ValueKind == JsonValueKind.Number ? x.GetDouble() : 0).ToArray() : null,
                FillToFracByBand = t.Value.TryGetProperty("fill_to_frac_by_band", out var fb) && fb.ValueKind == JsonValueKind.Object
                    ? bands.Select(b => fb.TryGetProperty(b, out var x) && x.ValueKind == JsonValueKind.Number ? x.GetDouble() : double.NaN).ToArray() : null,
            };
        }
        static KeepRule? KeepOf(string name, JsonElement t)
        {
            if (!t.TryGetProperty("keep", out var k)) return null;
            double kg = Num(k, "kg", 0), step = Num(k, "step_kg", 0);
            if (step <= 0) throw new DataException($"spine.json store_targets.{name}.keep: step_kg must be over 0");
            return new KeepRule(kg, Num(k, "per_person_kg", 0), Math.Max(kg, Num(k, "most_kg", kg)), step, Num(k, "least_kg", 0), Num(k, "piece_kg", 0));
        }
        var makeFirst = r.TryGetProperty("make_first", out var mfs) ? mfs.GetProperty("value").EnumerateArray().Select(x => x.GetString()!).ToArray() : Array.Empty<string>();
        if (makeFirst.FirstOrDefault(x => targets.GetValueOrDefault(x)?.Keep == null) is { } bare) throw new DataException($"spine.json make_first: {bare} has no store_targets keep");
        var heat = r.GetProperty("heat");
        var wear = r.GetProperty("wear");
        var fc = r.GetProperty("forecast");
        var wk = r.GetProperty("work");
        double V(JsonElement e, string k) => e.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.Object && x.TryGetProperty("value", out var v) ? v.GetDouble()
            : throw new DataException($"spine.json: missing {{ \"value\" }} for '{k}'");
        var chargeFirst = new double[bands.Length];
        if (r.GetProperty("battery").TryGetProperty("charge_first", out var chf))
            foreach (var bandId in chf.GetProperty("bands").EnumerateArray().Select(x => x.GetString()!))
                chargeFirst[Array.IndexOf(bands, bandId) is > 0 and var chb ? chb : throw new DataException($"spine.json battery.charge_first: '{bandId}' is no band under the top one")] = Math.Clamp(chf.GetProperty("under").GetDouble(), 0, 1);
        var md = r.GetProperty("battery").GetProperty("modes");
        foreach (var x in md.GetProperty("list").EnumerateArray())
            if (x.TryGetProperty("floor", out var xf))
                foreach (var of in xf.EnumerateObject()) if (Array.IndexOf(bands, of.Name) < 1) throw new DataException($"spine.json battery.modes: '{of.Name}' is no band under the top one");
        var modes = md.GetProperty("list").EnumerateArray().Select(x => new PowerMode(Str(x, "id"), Str(x, "name"),
            bands.Select((b, i) => x.TryGetProperty("floor", out var xf) && xf.TryGetProperty(b, out var v) ? Math.Clamp(v.GetDouble(), 0, 1) : floors[i]).ToArray(),
            chargeFirst.Select(c => c > 0 && x.TryGetProperty("charge_under", out var cu) ? Math.Clamp(cu.GetDouble(), 0, 1) : c).ToArray(),
            x.TryGetProperty("waits", out var xw) ? xw.EnumerateArray().Select(k => k.GetString()!).ToArray() : Array.Empty<string>(),
            x.TryGetProperty("more", out var xm) && xm.ValueKind == JsonValueKind.True)).ToArray();
        int firstMode = Array.FindIndex(modes, x => x.Id == Str(md, "first"));
        if (firstMode < 0) throw new DataException("spine.json battery.modes.first: no such mode");
        return new Spine
        {
            Modes = modes, FirstMode = firstMode, ModeLookSols = Num(md, "look_sols", 5),
            Heat = new HeatRules { LifeSupportFloorK = V(heat, "life_support_floor_k"), ComfortFloorK = V(heat, "comfort_floor_k"), CoolAboveK = V(heat, "cool_above_k"), CatchUpS = V(heat, "comfort_catch_up_min") * 60,
                EmptyNightK = V(heat, "empty_night_k"), EmptyNightHeaterShare = V(heat, "empty_night_heater_share"), EmptyNightReadyK = V(heat, "empty_night_ready_k"), EmptyNightCatchUpH = V(heat, "empty_night_catch_up_h"), OffFloorK = V(heat, "off_floor_k") },
            Work = new WorkRules(V(wk, "curve"), V(wk, "care_shift_h"), V(wk, "care_fade_sols"), V(wk, "care_call"), V(wk, "care_stay")),
            Wear = new WearRules { WornBelow = V(wear, "worn_below"), WornOutputAtZero = V(wear, "worn_output_at_zero"), CleanBelow = V(wear, "clean_below"), CleanBand = Str(wear.GetProperty("clean_band"), "value"), CleanFirstOrderSols = V(wear, "clean_first_order_sols") },
            TeardownShare = r.TryGetProperty("construction", out var con) ? Num(con, "teardown_share", 0.5) : 0.5,
            ConfirmCheckSols = r.TryGetProperty("confirm", out var cf) ? V(cf, "power_source_check_sols") : 2,
            ForecastMaxSols = V(fc, "max_sols"), ForecastMinSols = V(fc, "min_sols"), ForecastCrewSols = V(fc, "crew_sols"), ForecastBusyShare = Math.Clamp(V(fc, "busy_share"), 0.01, 1), ForecastOutDays = V(fc, "out_days"),
            Bands = bands, BandNames = bandNames,
            BumpBands = (int)r.GetProperty("bump").GetProperty("bands").GetDouble(),
            ReserveFloor = floors, ChargeFirst = chargeFirst, ResumeOver = V(r.GetProperty("battery"), "resume_over"), AloneFloor = V(r.GetProperty("battery"), "alone_floor"), StartShare = Math.Clamp(V(r.GetProperty("battery"), "start_share"), 0, 1), DarkLeaveS = Math.Max(60, V(r.GetProperty("battery"), "dark_leave_h") * 3600), DarkBackS = Math.Max(60, V(r.GetProperty("battery"), "dark_back_h") * 3600),
            BatteryArrivalCharge = Math.Clamp(V(r.GetProperty("battery"), "arrival_charge"), 0, 1),
            MinLoadDefault = r.GetProperty("min_load_default").GetProperty("value").GetDouble(),
            FamilyBand = Strings(r.GetProperty("family_band")),
            BandOf = Strings(r.GetProperty("band_of")),
            StoreTargets = targets,
            MakeFirst = makeFirst, CallBelow = r.TryGetProperty("make_first", out var mfc) ? Math.Clamp(Num(mfc, "call_below", 1), 0, 1) : 1, WaitsNear = r.TryGetProperty("make_first", out var mfn) ? Math.Clamp(Num(mfn, "waits_near", 1), 0, 1) : 1,
            MakeCrewEach = r.TryGetProperty("make_first", out var mfe) ? Math.Max(1, Num(mfe, "crew_each", 1)) : 1,
        };
    }

    static CrewDef LoadCrew(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        return new CrewDef
        {
            Num = Valued(r),
            FirstNames = r.GetProperty("first_names").EnumerateArray().Select(x => x.GetString()!).ToArray(),
            LastNames = r.GetProperty("last_names").EnumerateArray().Select(x => x.GetString()!).ToArray(),
        };
    }

    static PeopleDef LoadPeople(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), Opts);
        var r = doc.RootElement;
        var traits = new List<TraitDef>();
        foreach (var t in r.GetProperty("traits").EnumerateObject())
        {
            var w = Enumerable.Repeat(1.0, PeopleDef.WeightCount).ToArray();
            if (t.Value.TryGetProperty("weights", out var ws))
                foreach (var x in ws.EnumerateObject())
                    w[Array.IndexOf(PeopleDef.Weighs, x.Name) is var k and >= 0 ? k : throw new DataException($"people.json: trait '{t.Name}' weighs '{x.Name}': one of {string.Join(", ", PeopleDef.Weighs)}")] = x.Value.GetDouble();
            traits.Add(new TraitDef(t.Name, Str(t.Value, "label"), Str(t.Value, "says"), Num(t.Value, "mood", 0), w, t.Value.TryGetProperty("down_only", out var dn) && dn.GetBoolean(),
                t.Value.TryGetProperty("clash", out var cl) ? cl.EnumerateArray().Select(x => x.GetString()!).ToList() : Array.Empty<string>(), t.Value.TryGetProperty("from_earth", out var fe) && fe.GetBoolean()));
        }
        foreach (var t in traits)
            foreach (var c in t.Clash) if (!traits.Any(x => x.Id == c)) throw new DataException($"people.json: trait '{t.Id}' clashes with '{c}', which is not there");
        if (traits.Count is 0 or > 200) throw new DataException("people.json: 1 to 200 traits");
        return new PeopleDef { Values = Valued(r), Traits = traits, BornNames = r.GetProperty("born_names").EnumerateArray().Select(x => x.GetString()!).ToList() };
    }

    static Dictionary<string, string> Strings(JsonElement e)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in e.EnumerateObject())
            if (p.Name != "note" && p.Value.ValueKind == JsonValueKind.String) d[p.Name] = p.Value.GetString()!;
        return d;
    }

    static Dictionary<string, double> Valued(JsonElement e)
    {
        var d = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var p in e.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.Object && p.Value.TryGetProperty("value", out var v)) d[p.Name] = v.GetDouble();
        return d;
    }

    static Dictionary<string, double> Numbers(JsonElement e)
    {
        var d = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var p in e.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.Number) d[p.Name] = p.Value.GetDouble();
        return d;
    }

    static string Str(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : throw new DataException($"missing string '{k}'");
    static double Num(JsonElement e, string k, double fallback) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : fallback;
    static double? Opt(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
}
