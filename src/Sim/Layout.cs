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
    /// <summary>Ground patches (icy fields) in world metres: every copy of a site brings its own.</summary>
    public required GroundPatch[] Ground;
    /// <summary>The scenario's goal_counts.</summary>
    public IReadOnlyDictionary<string, double> GoalCounts = new Dictionary<string, double>();
    /// <summary>The map (World layer), drawn from the colony's seed round the scenario's sites: set once by <see cref="Bake"/>, never changed.
    /// Like the sites, rebuilt on load (from the saved seed), never saved.</summary>
    public WorldMap World { get; private set; } = null!;

    /// <summary>Draws the map for a seed round the sites as the scenario lays them out (not what the player builds later, so the map never
    /// moves under a colony): per site, the box round its origin, its starting buildings and its ground patches.</summary>
    public void Bake(GameData data, ulong seed, IReadOnlyList<LayoutEntry> entries)
    {
        var boxes = new SiteBox[Id.Length];
        for (int s = 0; s < Id.Length; s++) boxes[s] = new SiteBox(X[s], Y[s], X[s], Y[s]);
        static SiteBox Grow(SiteBox b, double x0, double y0, double x1, double y1) => new(Math.Min(b.X0, x0), Math.Min(b.Y0, y0), Math.Max(b.X1, x1), Math.Max(b.Y1, y1));
        foreach (var e in entries)
        {
            var (hx, hy) = Placement.Half(data.Buildings[e.Kind], e.Rot);
            boxes[e.Site] = Grow(boxes[e.Site], e.X - hx, e.Y - hy, e.X + hx, e.Y + hy);
        }
        foreach (var g in Ground)
        {
            int s = Nearest(g.X, g.Y);
            boxes[s] = Grow(boxes[s], g.X - g.W / 2, g.Y - g.D / 2, g.X + g.W / 2, g.Y + g.D / 2);
        }
        World = WorldMap.Bake(new DataSet("world.json", data.WorldJson), seed, boxes);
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
                    entries.Add(new LayoutEntry(b.Kind, k == 0 ? b.Id : $"{b.Id}@{k}", site, sx + b.X, sy + b.Y, b.Rot, LayoutEntry.Standing, b.Start));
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
    public string[] FitList => Fits.Length == 0 ? Array.Empty<string>() : Fits.Split(';');
    public LevelPad Pad(GameData data)
        => LevelPad.Under(TurnedBox.Of(data.Buildings[Kind], X, Y, Rot), Z);
    /// <summary>ComingDown: its kit goes back in the crate; Stripping: it is cut up for material and spares (Dismantle.cs).</summary>
    public const byte Standing = 0, UnderWay = 1, ComingDown = 2, Stripping = 3;
}
