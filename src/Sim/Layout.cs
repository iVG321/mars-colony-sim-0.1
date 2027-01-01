using MarsColony.Data;
using MarsColony.World;

namespace MarsColony.Sim;

/// <summary>
/// Where the colony's sites are and how they are cabled together: the scenario, copied for scale. Never changes during a run,
/// so it is rebuilt from the scenario on load and not saved. What stands on the sites is the layout (Colony's _l* arrays, saved).
/// </summary>
internal sealed class SitePlan
{
    public required string[] Id;
    public required double[] X, Y;
    public required List<LinkDef> Links;
    public required int CrewCount;
    /// <summary>The buildings the colony started with, by id, in the scenario's order: older than any placed since.</summary>
    public required string[] StartIds;
    /// <summary>Ground patches (icy fields) in world metres: every copy of a site brings its own. In a colony that hunts for its ice (<see cref="Bake"/>), the patch on each find
    /// near the base instead, known or not: GroundOf says which deposit it lies on.</summary>
    public required GroundPatch[] Ground;
    /// <summary>Per ground patch: the map deposit it lies on, -1 for one the scenario laid out (known from the start).</summary>
    public int[] GroundOf = Array.Empty<int>();
    /// <summary>Per deposit of ice: what a drill there gets out of the same dirt against ordinary ice (Luck.cs). None: ordinary.</summary>
    public IReadOnlyDictionary<int, double> IceX = new Dictionary<int, double>();
    /// <summary>The scenario's goal_counts.</summary>
    public IReadOnlyDictionary<string, double> GoalCounts = new Dictionary<string, double>();
    /// <summary>The map (World layer), drawn from the colony's seed round the scenario's sites: set once by <see cref="Bake"/>, never changed.
    /// Like the sites, rebuilt on load (from the saved seed), never saved.</summary>
    public WorldMap World { get; private set; } = null!;

    const string IcySoil = "icy_soil";   // data/ground.json: what an ice drill stands on

    /// <summary>Draws the map for a seed round the sites as the scenario lays them out (not what the player builds later, so the map never
    /// moves under a colony): per site, the box round its origin, its starting buildings and its ground patches.
    /// hunt: the colony has to find its first ice (scenario ice_hunt): the land is the same, the scenario's patch is not there.</summary>
    public void Bake(GameData data, ulong seed, IReadOnlyList<LayoutEntry> entries, bool hunt, double iceFromM, bool dark = false)
    {
        var boxes = new SiteBox[Id.Length];
        for (int s = 0; s < Id.Length; s++) boxes[s] = new SiteBox(X[s], Y[s], X[s], Y[s]);
        static SiteBox Grow(SiteBox b, double x0, double y0, double x1, double y1) => new(Math.Min(b.X0, x0), Math.Min(b.Y0, y0), Math.Max(b.X1, x1), Math.Max(b.Y1, y1));
        var things = new List<SiteBox>(entries.Count + Ground.Length);
        foreach (var e in entries)
        {
            if (data.Buildings[e.Kind].OwnGrid) continue;   // a dig site out in the field: the map is not levelled for it
            var (hx, hy) = Placement.Half(data.Buildings[e.Kind], e.Rot);
            things.Add(new SiteBox(e.X - hx, e.Y - hy, e.X + hx, e.Y + hy));
            boxes[e.Site] = Grow(boxes[e.Site], e.X - hx, e.Y - hy, e.X + hx, e.Y + hy);
        }
        foreach (var g in Ground)
        {
            int s = Nearest(g.X, g.Y);
            things.Add(new SiteBox(g.X - g.W / 2, g.Y - g.D / 2, g.X + g.W / 2, g.Y + g.D / 2));
            boxes[s] = Grow(boxes[s], g.X - g.W / 2, g.Y - g.D / 2, g.X + g.W / 2, g.Y + g.D / 2);
        }
        NearIce? near = null;
        if (hunt && data.Ground.TryGetValue(IcySoil, out var icy))
            near = new NearIce(things.Take(things.Count - Ground.Length).ToList(), icy.Num["depth_m"] * icy.Num["soil_density_kg_m3"] * icy.Num["ice_share"], icy.Num["ice_share"], iceFromM) { Dark = dark };
        World = WorldMap.Bake(new DataSet("world.json", data.WorldJson), seed, boxes, things, data.StonesJson, near);
        if (near != null)
        {
            var at = Enumerable.Range(0, World.Scout.Deposits.Count).Where(k => World.Scout.Deposits[k].Family == Scouting.ShallowIce).ToArray();
            Ground = at.Select((k, n) => new GroundPatch($"near-{n + 1}", IcySoil, World.Scout.Deposits[k].X, World.Scout.Deposits[k].Y, World.Scout.NearPatchW, World.Scout.NearPatchD)).ToArray();
            GroundOf = at;
            if (dark)
            {
                var sand = Enumerable.Range(0, World.Scout.Deposits.Count).Where(k => World.Scout.Deposits[k].Type == Scouting.BlackSand).ToArray();
                Ground = [.. Ground, .. sand.Select((k, n) => Shaped($"sand-{n + 1}", "black_sand", World.Scout.Deposits[k]))];
                GroundOf = [.. at, .. sand];
            }
        }
        else { GroundOf = new int[Ground.Length]; Array.Fill(GroundOf, -1); }
    }

    /// <summary>A patch as its deposit lies: the line the map draws round it is the line that counts.</summary>
    GroundPatch Shaped(string id, string kind, DepositSpot d)
    {
        var edge = DepositMap.Edges(d.Shape).Select(l => l.Select(p => (X: World.SimX(p.X), Y: World.SimY(p.Y))).ToArray()).ToList();
        return new GroundPatch(id, kind, d.X, d.Y, edge.Count == 0 ? 0 : edge.Max(l => l.Max(p => p.X)) - edge.Min(l => l.Min(p => p.X)), edge.Count == 0 ? 0 : edge.Max(l => l.Max(p => p.Y)) - edge.Min(l => l.Min(p => p.Y))) { Edge = edge };
    }

    /// <summary>
    /// The levels a new colony's starting buildings stand at on natural land: each on a pad at the mean height of its ground, rooms that dock
    /// together all on one floor, and a neighbour's level taken when it is within a small step (rows of tiles make one terrace), as when a
    /// player builds. The work was done before the crew came.
    /// </summary>
    public void Settle(GameData data, List<LayoutEntry> entries)
    {
        var rules = World.Slopes;
        var boxes = entries.Select(e => TurnedBox.Of(data.Buildings[e.Kind], e.X, e.Y, e.Rot)).ToArray();
        var z = new double[entries.Count];
        var bySite = Enumerable.Range(0, entries.Count).GroupBy(k => entries[k].Site).Select(g => g.ToArray());
        foreach (var here in bySite)
        {
            var at = here.ToDictionary(k => entries[k].Id);
            var prints = here.Select(k => new Footprint(entries[k].Id, entries[k].Kind, entries[k].X, entries[k].Y, entries[k].Rot)).ToArray();
            var done = new List<int>();
            var seen = new HashSet<int>();
            foreach (int first in here)
            {
                if (!seen.Add(first)) continue;
                var floor = new List<int> { first };
                for (int n = 0; n < floor.Count; n++)
                {
                    var e = entries[floor[n]];
                    foreach (var o in Placement.DockedTo(data, e.Kind, e.X, e.Y, e.Rot, prints)) if (seen.Add(at[o.Id])) floor.Add(at[o.Id]);
                }
                double area = floor.Sum(k => boxes[k].Hx * boxes[k].Hy), mean = floor.Sum(k => boxes[k].Hx * boxes[k].Hy * Mean(boxes[k])) / area, level = mean, best = rules.TerraceStepM;
                foreach (int o in done)
                    if (Math.Abs(z[o] - mean) is var step && step < best && floor.Any(k => boxes[k].GapTo(boxes[o]).Gap <= rules.TerraceGapM)) (best, level) = (step, z[o]);
                foreach (int k in floor) { z[k] = level; done.Add(k); }
            }
        }
        for (int k = 0; k < z.Length; k++) entries[k] = entries[k] with { Z = z[k] };

        double Mean(in TurnedBox b)
        {
            const int n = 5;
            double sum = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++) { var (x, y) = b.World(((i + 0.5) / n * 2 - 1) * b.Hx, ((j + 0.5) / n * 2 - 1) * b.Hy); sum += World.HeightAt(x, y); }
            return sum / (n * n);
        }
    }

    /// <summary>The sites, and the scenario's buildings on them in world metres (the first layout).</summary>
    public static (SitePlan Plan, List<LayoutEntry> Entries) From(ScenarioDef scen, int crewTarget)
    {
        var ids = new List<string>(); var xs = new List<double>(); var ys = new List<double>();
        var entries = new List<LayoutEntry>();
        var ground = new List<GroundPatch>();
        var links = new List<LinkDef>(scen.Links);
        int copies = Math.Max(1, (int)Math.Ceiling(crewTarget / (double)(scen.CrewPerSite * scen.Sites.Count)));
        for (int k = 0; k < copies; k++)
        {
            foreach (var s in scen.Sites)
            {
                string sid = k == 0 ? s.Id : $"{s.Id}@{k}";
                double spacing = scen.Scale?.SpacingM ?? 50;
                double sx = s.X + spacing * (k % 25), sy = s.Y + spacing * (k / 25);
                int site = ids.Count;
                ids.Add(sid); xs.Add(sx); ys.Add(sy);
                foreach (var g in s.Ground) ground.Add(g with { Id = k == 0 ? g.Id : $"{g.Id}@{k}", X = sx + g.X, Y = sy + g.Y });
                foreach (var b in s.Buildings)
                    entries.Add(new LayoutEntry(b.Kind, k == 0 ? b.Id : $"{b.Id}@{k}", site, sx + b.X, sy + b.Y, b.Rot, b.Built != null ? LayoutEntry.UnderWay : LayoutEntry.Standing, b.Start) { Fits = string.Join(';', b.Fits), Joined = b.Joined });
                if (copies > 1 && scen.Scale != null)
                    for (int e = 0; e < scen.Scale.ExtraPerSite.Length; e++)
                    {
                        var at = e < scen.Scale.ExtraAt.Count ? scen.Scale.ExtraAt[e] : (0.0, 0.0);
                        string extra = scen.Scale.ExtraPerSite[e];
                        entries.Add(new LayoutEntry(extra, $"{extra}@{k}", site, sx + at.Item1, sy + at.Item2, 0, LayoutEntry.Standing, null));
                    }
                if (k > 0 && scen.Scale != null) links.Add(new LinkDef(scen.Scale.Link, scen.Sites[0].Id, sid));
            }
        }
        var plan = new SitePlan
        {
            Id = ids.ToArray(), X = xs.ToArray(), Y = ys.ToArray(), Links = links,
            CrewCount = crewTarget > 0 ? crewTarget : scen.CrewPerSite * scen.Sites.Count,
            StartIds = entries.Select(e => e.Id).ToArray(),
            Ground = ground.ToArray(), GoalCounts = scen.GoalCounts,
        };
        return (plan, entries);
    }

    /// <summary>The site a building placed at (x, y) joins: the one whose origin is nearest.</summary>
    public int Nearest(double x, double y)
    {
        int best = 0; double bestD = double.MaxValue;
        for (int s = 0; s < Id.Length; s++)
        {
            double d = (X[s] - x) * (X[s] - x) + (Y[s] - y) * (Y[s] - y);
            if (d < bestD) { bestD = d; best = s; }
        }
        return best;
    }
}

/// <summary>One building in the layout: what, where (world metres, clockwise turn) and whether it stands, is being built or is coming down.
/// Start: the scenario's starting stores (only when the colony is made).</summary>
internal readonly record struct LayoutEntry(string Kind, string Id, int Site, double X, double Y, double Rot, byte State, IReadOnlyDictionary<string, double>? Start)
{
    /// <summary>A room shut off for a hole: its air is its own and its hatches are closed (Hull.cs).</summary>
    public bool Shut { get; init; }
    /// <summary>The height its ground is levelled to (m), and the crew's work to level it (s, part of its site's work); set when it is placed (World/Land.cs).</summary>
    public double Z { get; init; }
    public double LevelS { get; init; }
    /// <summary>The field building (an ice well) whose own grid it is wired to, by id; empty for all that stands on the base's nets.</summary>
    public string Field { get => _field ?? ""; init => _field = value; }
    readonly string? _field;
    /// <summary>The upgrades fitted to it (data/upgrades.json ids), ";" between them; empty for none.</summary>
    public string Fits { get => _fits ?? ""; init => _fits = value; }
    readonly string? _fits;
    /// <summary>The round it was added to the scenario (PlacedBuilding.Joined).</summary>
    public int Joined { get; init; }
    public string[] FitList => Fits.Length == 0 ? Array.Empty<string>() : Fits.Split(';');
    public LevelPad Pad(GameData data)
        => LevelPad.Under(TurnedBox.Of(data.Buildings[Kind], X, Y, Rot), Z);
    /// <summary>ComingDown: its kit goes back in the crate; Stripping: it is cut up for material and spares (Dismantle.cs).</summary>
    public const byte Standing = 0, UnderWay = 1, ComingDown = 2, Stripping = 3;
}
