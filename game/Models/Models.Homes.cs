using Godot;

namespace MarsColony.View.Models;

/// <summary>
/// The habitat ladder's looks (habitats, 12-21): the Earth-kit inflatable (a fabric drum on the surface), the three buried homes (bermed
/// vault, mined gallery, underground complex) and the 5 m passages. A buried home shows its soil cap with the roofs on (a mound, its hatch
/// heads, vents and the surface radiators that shed its crew's heat) and, in a cutaway, the deck under it: the bunks in the grid the sim
/// walks its crew to (Walk.Spot: the galley the first third of the floor, the bunks the rest) and a section band round the rim, as tall as
/// its cover reads, so the depth of soil over the crew shows. The seat count and cover come from data (BuildingLayer.ModelOf).
/// </summary>
public static partial class Models
{
    /// <summary>A home's look option from its data: "seats|cover_m".</summary>
    public static string HomeVariant(double seats, double coverM, MarsColony.Data.DockPoint? bend = null, int open = 0)
    {
        string v = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{seats:0}|{coverM:0.##}");
        // a bent passage: how far its east hatch is from its middle, and how many degrees that looks round to the north
        // a straight one with a room or tube on a side hatch: which sides (1 its north, 2 its south)
        if (bend == null && open != 0) return v + "|" + open.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return bend is { } b ? v + string.Create(System.Globalization.CultureInfo.InvariantCulture, $"|{b.X:0.###}|{Math.Atan2(b.Ny, b.Nx) * 180 / Math.PI:0.###}") : v;
    }

    /// <summary>Where a room stands flush against a buried home, from the end of its look option "side,from,to;…": the side (0 north, 1 east, 2 south, 3 west) and from where
    /// to where along it (x or z, m). No soil slides out there: it would lie in that room.</summary>
    static (int Side, float From, float To)[] FlushOf(string? variant)
    {
        var parts = (variant ?? "").Split('|');
        if (parts.Length != 3 || !parts[2].Contains(',')) return [];
        return parts[2].Split(';').Select(x => x.Split(',')).Select(x => (int.Parse(x[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(x[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(x[2], System.Globalization.CultureInfo.InvariantCulture))).ToArray();
    }

    static (float HalfM, float TurnRad) BendOf(string? variant)
    {
        var parts = (variant ?? "").Split('|');
        return parts.Length < 4 ? default : (float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture), Mathf.DegToRad(float.Parse(parts[3], System.Globalization.CultureInfo.InvariantCulture)));
    }

    static (int Seats, float CoverM) HomeOf(string? variant)
    {
        var parts = (variant ?? "").Split('|');
        int seats = parts.Length > 0 && int.TryParse(parts[0], System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : 0;
        float cover = parts.Length > 1 && float.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out var c) ? c : 0;
        return (seats, cover);
    }

    static readonly Color SoilCap = new(0.55f, 0.36f, 0.24f, HullLook.Soil), SoilDeep = new(0.40f, 0.26f, 0.18f, HullLook.Soil), SoilLight = new(0.64f, 0.45f, 0.31f, HullLook.Soil);

    /// <summary>The cutaway's section band (m): how tall the rim of soil round a buried deck is drawn, by its cover (2.5 m to 10 m).</summary>
    static float SectionM(float coverM) => Mathf.Clamp(0.6f + coverM * 0.22f, 0.9f, 2.9f);

    /// <summary>The grid of a big home in its own frame (x east, z south): the bunks over the far two thirds of its length, the galley's
    /// seats over the first third. The same numbers as Walk.Spot (0.85 of each side, cols from the cell's shape), so a sleeper lies on a bed.</summary>
    static (List<Vector2> Bunks, List<Vector2> Galley, Vector2 BunkCell, bool AlongX) HomeGrid(int seats, float w, float d)
    {
        bool alongX = w >= d;
        float len = (alongX ? w : d) * 0.85f, wid = (alongX ? d : w) * 0.85f;
        List<Vector2> Grid(float off, float l, out Vector2 cell)
        {
            int cols = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(seats * l / Math.Max(0.1f, wid))));
            int rows = Math.Max(1, (seats + cols - 1) / cols);
            cell = new Vector2(l / cols, wid / rows);
            var list = new List<Vector2>(seats);
            for (int k = 0; k < seats; k++)
            {
                float a = off - l / 2 + l * (k % cols + 0.5f) / cols, c = -wid / 2 + wid * (k / cols % rows + 0.5f) / rows;
                // the sim's +y (north) is the model's -z
                list.Add(alongX ? new Vector2(a, -c) : new Vector2(c, -a));
            }
            return list;
        }
        var bunks = Grid(len / 6, len * 2 / 3, out var bunkCell);
        var galley = Grid(-len / 3, len / 3, out _);
        return (bunks, galley, bunkCell, alongX);
    }

    /// <summary>A single bed at a grid point, lying along the longer side of its cell.</summary>
    static void HomeBed(KitParts p, Vector2 at, Vector2 cell, bool alongX)
    {
        // the cell's length runs along the home's length: x when alongX, z otherwise
        float cellX = alongX ? cell.X : cell.Y, cellZ = alongX ? cell.Y : cell.X;
        bool bedAlongX = cellX >= cellZ;
        float bl = Mathf.Min(1.9f, Mathf.Max(cellX, cellZ) * 0.82f), bw = Mathf.Min(0.85f, Mathf.Min(cellX, cellZ) * 0.6f);
        var f = new Fit(p.Inside, new Vector3(at.X, KitFloorM, at.Y), bedAlongX ? -90 : 180);
        f.Box(bw - 0.06f, 0.22f, bl - 0.06f, 0, 0.12f, 0, FitDark);
        p.Places.Add((IndoorSpot.Bunk, new Vector3(at.X, KitFloorM + 0.42f, at.Y), bedAlongX ? -90 : 180));
        MadeBed(f, bw, bl, 0.42f, (int)Mathf.Round(at.X * 3 + at.Y * 7));
        f.Box(bw, 0.42f, 0.03f, 0, 0.36f, bl / 2 + 0.01f, FitShell);   // the head board
    }

    /// <summary>The galley: a long table down each row of its seats, benches either side.</summary>
    static void Galley(KitParts p, List<Vector2> seats, bool alongX)
    {
        float y = KitFloorM;
        foreach (var row in seats.GroupBy(s => MathF.Round(alongX ? s.Y : s.X, 2)))
        {
            float lo = row.Min(s => alongX ? s.X : s.Y), hi = row.Max(s => alongX ? s.X : s.Y);
            float len = hi - lo + 1.0f, mid = (hi + lo) / 2, across = row.Key;
            float yaw = alongX ? 0 : 90;
            LongTable(new Fit(p.Inside, alongX ? new Vector3(mid, y, across - 0.5f) : new Vector3(across - 0.5f, y, mid), yaw), len, 0.7f, (int)Mathf.Round(across * 3));
            foreach (var s in row) p.Places.Add((IndoorSpot.Chair, new Vector3(s.X, y, s.Y), alongX ? 180 : -90));
            Bench(new Fit(p.Inside, alongX ? new Vector3(mid, y, across) : new Vector3(across, y, mid), yaw), len);
        }
    }

    /// <summary>The section band round a buried deck (the body: shown with the roofs off too): soil strata with the liner on the inside
    /// face and the category's colour on the cut top.</summary>
    static void SectionBand(KitParts p, float w, float d, float coverM, bool sidesOnly = false, Func<float, float[]>? waysOf = null)
    {
        float hgt = SectionM(coverM), t = 0.55f, liner = 0.06f;
        var keep = p.Layer;
        p.Layer = p.Look != null ? KitParts.Layers.Roof : KitParts.Layers.Body;   // cut open, it goes with the walls that face the camera
        void Slab(float sx, float sz, float x, float z, bool alongX)
        {
            // three strata: deep at the floor, the cap's colour, a light crust on top
            p.Box(sx, hgt * 0.45f, sz, x, hgt * 0.225f, z, HullLook.Earthy(SoilDeep));
            p.Box(sx, hgt * 0.4f, sz, x, hgt * 0.65f, z, HullLook.Earthy(SoilCap));
            p.Box(sx, hgt * 0.15f, sz, x, hgt * 0.925f, z, HullLook.Earthy(SoilLight));
            if (p.Look == null) p.Box(alongX ? sx : sz, 0.06f, alongX ? sz : sx, x, hgt + 0.03f, z, p.Accent, alongX ? default : new Vector3(0, 90, 0));
        }
        foreach (float s in Sides)
            if (waysOf?.Invoke(s) is { Length: > 0 } ways)   // ways through to what is docked at this side
            {
                float from = -w / 2;
                foreach (float way in ways.Append(w / 2 + SideWayM / 2))
                {
                    float to = way - SideWayM / 2, mid = (from + to) / 2;
                    if (to - from > 0.02f)
                    {
                        Slab(to - from, t, mid, s * (d / 2 - t / 2), true);
                        p.Box(to - from - 0.02f, hgt - 0.1f, liner, mid, hgt / 2, s * (d / 2 - t - liner / 2), ViewStyle.HullWhite);
                    }
                    from = way + SideWayM / 2;
                }
            }
            else
            {
                Slab(w, t, 0, s * (d / 2 - t / 2), true);
                p.Box(w - 2 * t, hgt - 0.1f, liner, 0, hgt / 2, s * (d / 2 - t - liner / 2), ViewStyle.HullWhite);
            }
        if (!sidesOnly)
        {
            Slab(t, d - 2 * t, -w / 2 + t / 2, 0, false);
            Slab(t, d - 2 * t, w / 2 - t / 2, 0, false);
            p.Box(liner, hgt - 0.1f, d - 2 * t - 2 * liner, -w / 2 + t + liner / 2, hgt / 2, 0, ViewStyle.HullWhite);
            p.Box(liner, hgt - 0.1f, d - 2 * t - 2 * liner, w / 2 - t - liner / 2, hgt / 2, 0, ViewStyle.HullWhite);
        }
        p.Layer = keep;
    }

    /// <summary>A buried room with no bunks, to sit out a flare in: benches facing each other over a table, water stacked along the walls
    /// (the best shield there is), food, a radio and a dose meter by the door.</summary>
    static void Shelter(KitParts p, float w, float d)
    {
        float y = KitFloorM, hx = w / 2 - 0.75f, hz = d / 2 - 0.75f;
        foreach (float side in Sides)
        {
            LongTable(new Fit(p.Inside, new Vector3(side * 1.6f, y, 0), 90), 2.4f, 0.7f, side > 0 ? 3 : 8);
            foreach (float s in Sides)
            {
                float x = side * 1.6f + s * 0.68f;
                Bench(new Fit(p.Inside, new Vector3(x, y, 0), 90), 2.4f);
                foreach (float z in new[] { -0.6f, 0.6f }) p.Places.Add((IndoorSpot.Chair, new Vector3(x, y, z), s > 0 ? -90 : 90));
            }
        }
        for (float x = -hx + 0.3f; x <= hx - 0.2f; x += 0.62f)
        {
            if (Mathf.Abs(x) < KitDoorM / 2 + 0.3f) continue;
            var f = new Fit(p.Inside, new Vector3(x, y, -hz + 0.28f), 0);
            for (int k = 0; k < 2; k++)
            {
                f.Cyl(0.26f, 0.56f, 0, 0.30f + k * 0.60f, 0, new Color(0.18f, 0.38f, 0.58f, HullLook.Matte), seg: 14);
                f.Cyl(0.27f, 0.03f, 0, 0.59f + k * 0.60f, 0, FitDark, seg: 14);
            }
        }
        Lockers(new Fit(p.Inside, new Vector3(-hx + 0.95f, y, hz - 0.02f), 180), 1.8f, 1.7f, p.Accent);
        Cupboards(new Fit(p.Inside, new Vector3(hx - 0.95f, y, hz - 0.02f), 180), 1.8f, 0.5f, 0.9f, FitShell);
        var radio = new Fit(p.Inside, new Vector3(hx - 0.95f, y + 0.94f, hz - 0.3f), 180);
        radio.Box(0.42f, 0.24f, 0.22f, -0.4f, 0.12f, 0, FitDark);
        radio.Box(0.24f, 0.14f, 0.01f, -0.45f, 0.13f, 0.115f, FitScreen);
        for (int i = 0; i < 3; i++) radio.Box(0.3f, 0.10f, 0.22f, 0.35f, 0.05f + i * 0.105f, 0, i == 1 ? FitOrange : FitFood);
    }

    /// <summary>Which of the buried rooms it is, for data/inside.json: the bunker has no bunks, the others lie ever deeper.</summary>
    static string BuriedKind(string? variant) => HomeOf(variant) is var (seats, cover) && seats == 0 ? "storm_bunker" : cover < 4 ? "habitat_vault" : cover < 8 ? "habitat_gallery" : "habitat_complex";

    /// <summary>Tier 2 to 4: a buried home. Variant "seats|cover_m".</summary>
    private static void BuriedHome(KitParts p, float w, float d, float h)
    {
        var (seats, cover) = HomeOf(p.Variant);
        var k = ViewStyle.Kit;
        // the deck and its furniture (the cutaway)
        p.Layer = KitParts.Layers.Inside;
        p.Box(w - 1.06f, KitFloorM, d - 1.06f, 0, KitFloorM / 2, 0, FloorOf(p.Accent));
        p.Decks = p.Inside.Count;
        if (seats > 0)
        {
            var (bunks, galley, cell, alongX) = HomeGrid(seats, w, d);
            foreach (var b in bunks) HomeBed(p, b, cell, alongX);
            Galley(p, galley, alongX);
            // the galley's counter along the end wall
            float end = (alongX ? w : d) / 2 - 0.9f;
            if (alongX) p.Box(0.6f, 0.9f, d * 0.6f, -end, KitFloorM + 0.45f, 0, k.Steel);
            else p.Box(w * 0.6f, 0.9f, 0.6f, 0, KitFloorM + 0.45f, end, k.Steel);
        }
        else Shelter(p, w, d);
        SectionBand(p, w, d, cover);
        // the soil over it (the roof), and what stands on it: Models.Painted.cs
        p.Layer = KitParts.Layers.Roof;
        BuriedTop(p, w, d, seats, cover);
        p.Layer = KitParts.Layers.Body;
        // under the soil a vault: its walls straight to over head height, a lining well below the crown
        bool deep = cover >= 4; float edge = deep ? SectionM(cover) + 0.35f : 2.0f, cap = deep ? edge + 1.3f : 3.0f + Mathf.Min(0.6f, Mathf.Min(w, d) * 0.03f);
        var flush = FlushOf(p.Variant);
        CutOpen(p, new CutSpec(w / 2, d / 2, 0.66f, deep ? 1.9f : 1.7f, cap, Mathf.Min(2.4f, Mathf.Min(w, d) / 2), CutShape.Barrel) { AlongZ = d > w, Into = 0.62f, IntoTop = 0.5f, Soil = true, Bank = (x, z) => SoilHigh(w, d, cap, edge, deep ? 2.0f : 1.3f, x, z, flush), Deck = new Color(0.50f, 0.48f, 0.46f) },
            (on, _) => BuriedDress(on, w - 1.24f, d - 1.24f, seats));
    }

    /// <summary>Soil heaped over a room: steep banks sliding out past its walls to a ragged toe, over a colonist's head everywhere inside, a rounded,
    /// lumpy crown. One sheet from toe to toe, so there is no edge or step in it anywhere.</summary>
    static ArrayMesh SoilHeap(float w, float d, float h, float edge, float toe, (int Side, float From, float To)[]? flush = null)
    {
        float step = w * d < 200 ? 0.32f : 0.45f;
        float High(float x, float z) => SoilHigh(w, d, h, edge, toe, x, z, flush);
        // evenly, and where a room stands against it a line on the wall and one just outside, so it ends there in an upright face
        float[] Lines(float half, bool alongX)
        {
            int n = (int)Mathf.Ceil((2 * half + 2 * toe) / step);
            var at = Enumerable.Range(0, n + 1).Select(i => -half - toe + i * (2 * half + 2 * toe) / n).ToList();
            foreach (var (side, from, to) in flush ?? [])
                foreach (float x in side % 2 == 1 == alongX ? new[] { (side is 1 or 2 ? 1 : -1) * half, (side is 1 or 2 ? 1 : -1) * (half + 0.02f) } : new[] { from - 0.02f, from, to, to + 0.02f })
                    if (Mathf.Abs(x) < half + toe && !at.Any(o => Mathf.Abs(o - x) < 0.001f)) at.Add(x);
            at.Sort();
            return at.ToArray();
        }
        var xs = Lines(w / 2, true); var zs = Lines(d / 2, false);
        int nx = xs.Length - 1, nz = zs.Length - 1;
        var verts = new Vector3[(nx + 1) * (nz + 1)]; var norms = new Vector3[verts.Length]; var index = new List<int>(nx * nz * 6);
        for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = xs[i], z = zs[j];
                int at = j * (nx + 1) + i;
                verts[at] = new Vector3(x, High(x, z), z);
                norms[at] = new Vector3(High(x - 0.2f, z) - High(x + 0.2f, z), 0.4f, High(x, z - 0.2f) - High(x, z + 0.2f)).Normalized();
                if (i < nx && j < nz) index.AddRange([at, at + 1, at + nx + 1, at + 1, at + nx + 2, at + nx + 1]);
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts;
        arrays[(int)Mesh.ArrayType.Normal] = norms;
        arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>How high that soil lies at a spot, for what stands on it.</summary>
    static float SoilHigh(float w, float d, float h, float edge, float toe, float x, float z, (int Side, float From, float To)[]? flush = null)
    {
        if (flush != null)
            foreach (var (side, from, to) in flush)
            {
                float outM = side switch { 0 => -z - d / 2, 1 => x - w / 2, 2 => z - d / 2, _ => -x - w / 2 }, along = side % 2 == 0 ? x : z;
                if (outM > 0.01f && along > from - 0.01f && along < to + 0.01f) return -0.12f;
            }
        float round = toe + 0.1f;   // rounder, and the deck's corners would show
        float half = Mathf.Min(w, d) / 2;
        static float Lump(float x, float z) => 0.5f * Mathf.Sin(x * 1.31f + 1.7f * Mathf.Sin(z * 0.83f)) + 0.3f * Mathf.Sin(z * 2.17f + 1.3f * Mathf.Sin(x * 1.49f)) + 0.2f * Mathf.Sin(x * 3.7f + z * 2.9f);
        // metres in from the wall line, its corners rounded
        var q = new Vector2(Mathf.Abs(x) - (w / 2 + toe - round), Mathf.Abs(z) - (d / 2 + toe - round));
        float into = round - new Vector2(Mathf.Max(q.X, 0), Mathf.Max(q.Y, 0)).Length() - Mathf.Min(Mathf.Max(q.X, q.Y), 0) - toe;
        float lump = Lump(x, z);
        if (into < 0)
        {
            float up = Mathf.Clamp((into + toe - 0.18f * (1 + lump)) / (toe - 0.18f * (1 + lump)), 0, 1);
            return edge * up * (0.72f + 0.28f * up) + 0.10f * lump * up - (up <= 0 ? 0.12f : 0);
        }
        float crown = 1 - Mathf.Min(1, into / half);
        return edge + (h - edge) * (1 - crown * crown) + 0.10f * lump;
    }

    /// <summary>Tier 1: the Earth-kit inflatable, a fabric drum on two decks. Variant "seats|cover_m".</summary>
    private static void Inflatable(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var c = ViewStyle.Inside;
        float r = Mathf.Min(w, d) / 2 - 0.7f;
        var (seats, _) = HomeOf(p.Variant);
        // the deck: a round floor, bunks round the wall, the galley table in the middle
        p.Layer = KitParts.Layers.Inside;
        p.Cyl(r - 0.1f, KitFloorM, 0, KitFloorM / 2, 0, FloorOf(p.Accent), seg: 28);
        p.Decks = p.Inside.Count;
        int pairs = Math.Max(1, (seats + 1) / 2);
        for (int i = 0; i < pairs; i++)
        {
            float a = Mathf.Pi * 0.25f + Mathf.Tau * i / Math.Max(pairs + 1, 4);
            var foot = new Vector3(Mathf.Cos(a) * (r - 0.75f), KitFloorM, Mathf.Sin(a) * (r - 0.75f));
            p.Bunks(foot, -Mathf.RadToDeg(a));   // along the wall: turned to it, a bunk's end stood out through the shell
        }
        p.Cyl(0.7f, 0.06f, -0.6f, KitFloorM + 0.74f, -0.3f, c.Table, seg: 18);
        p.Cyl(0.08f, 0.72f, -0.6f, KitFloorM + 0.37f, -0.3f, c.Frame, seg: 8);
        // the core: the stair and the rigid tunnel up to the second deck
        p.Cyl(0.55f, 1.0f, 1.2f, KitFloorM + 0.5f, 0.8f, k.Steel, seg: 12);
        // the low wall (body): a ring of fabric panels with the category's band
        p.Layer = p.Look != null ? KitParts.Layers.Roof : KitParts.Layers.Body;
        int seg = 20;
        float t = 0.14f, side = Mathf.Tau * r / seg + 0.02f;
        for (int i = 0; i < seg; i++)
        {
            float a = Mathf.Tau * (i + 0.5f) / seg;
            float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, yaw = -Mathf.RadToDeg(a) + 90f;
            p.Box(side, KitWallM, t, x, KitWallM / 2, z, ViewStyle.CrewWall(p.Accent), new Vector3(0, yaw, 0));
            p.Box(side, KitStripH, t + 0.1f, x, KitStripY, z, p.Accent, new Vector3(0, yaw, 0));
        }
        // the shell (the roof) and what stands round its foot: Models.Painted.cs
        float top = Mathf.Max(h, 4.6f);
        InflatableShell(p, r, top);
        CutOpen(p, new CutSpec(r, r, 0.05f, top, top + 0.52f, r * 0.54f, CutShape.Drum) { Deck = new Color(0.52f, 0.51f, 0.49f), Wall = new Color(0.80f, 0.77f, 0.70f, SurfPaint) }, (on, parts) => DrumDress(parts, r - 0.14f, Mathf.Min(w, d) / 2));
    }

    /// <summary>The sides of a straight passage that something is docked to (HomeVariant).</summary>
    static int OpenOf(string? variant)
    {
        var parts = (variant ?? "").Split('|');
        return parts.Length == 3 ? int.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture) : 0;
    }

    /// <summary>The way through a passage's side wall: as wide as a tube is inside (m).</summary>
    const float SideWayM = 1.9f;

    /// <summary>A 5 m passage: a fabric tube on hoops on the surface, or a brick culvert under a soil berm. Variant "0|cover_m".</summary>
    private static void Tube(KitParts p, float w, float d, float h)
    {
        var (_, cover) = HomeOf(p.Variant);
        var k = ViewStyle.Kit;
        float length = Mathf.Max(w, d), span = Mathf.Min(w, d);
        bool alongX = w >= d;
        var (half, turn) = BendOf(p.Variant);
        if (turn != 0) (w, length) = (2 * half * turn / Mathf.Sin(turn), 2 * half * turn / Mathf.Sin(turn));   // built straight, as long as the curve is, and bent at the end
        int open = alongX ? OpenOf(p.Variant) : 0;
        // its ways through: one in the middle, or on the 3 m steps two a side (bits 1 and 4 north, 2 and 8 south, west one first)
        bool steps = turn == 0 && Whole(length) && Whole(span);
        float[] Ways(float side) => !steps ? (open & (side < 0 ? 1 : 2)) != 0 ? [0f] : [] : new[] { 0, 1 }.Where(n => (open & (side < 0 ? 1 : 2) << 2 * n) != 0).Select(n => (n - 0.5f) * StepM).ToArray();
        bool Open(float side) => Ways(side).Length > 0;   // north is -z
        p.Layer = KitParts.Layers.Inside;
        p.Box(alongX ? length - 0.1f : span - 0.6f, 0.2f, alongX ? span - 0.6f : length - 0.1f, 0, 0.1f, 0, cover > 0 ? k.Brick : FloorOf(p.Accent));   // proud of the terrain's bumps
        if (cover > 0)
        {
            SectionBand(p, alongX ? length : span, alongX ? span : length, cover, sidesOnly: true, waysOf: Ways);
            p.Layer = KitParts.Layers.Roof;
            PassageBerm(p, w, d);
        }
        else
        {
            // the low walls (body) and the tube over them (roof), hooped every metre and a quarter
            p.Layer = KitParts.Layers.Body;
            foreach (float s in Sides)
            {
                void Rail(float tall, float thick, float y, Color c, float shy = 0)   // shy: so much short of the tube's ends
                {
                    if (Open(s))
                    {
                        float from = -length / 2 + shy;
                        foreach (float way in Ways(s).Append(length / 2 + SideWayM / 2 - shy))
                        {
                            float to = way - SideWayM / 2;
                            if (to - from > 0.02f) p.Box(to - from, tall, thick, (from + to) / 2, y, s * (span / 2 - 0.20f), c);
                            from = way + SideWayM / 2;
                        }
                    }
                    else if (alongX) p.Box(length - shy, tall, thick, 0, y, s * (span / 2 - 0.20f), c);
                    else p.Box(thick, tall, length - shy, s * (span / 2 - 0.20f), y, 0, c);
                }
                if (View.Inside.Book.Rooms.Count == 0) { Rail(0.62f, 0.10f, 0.31f, ViewStyle.CrewWall(p.Accent)); Rail(0.16f, 0.14f, 0.44f, p.Accent, 0.02f); Rail(0.06f, 0.16f, 0.65f, ViewStyle.HullFrame); }
                else
                {
                    // as low as the cut walls of the rooms it runs between; the rest of its rail (0.68 m) goes with the tube
                    const float full = 0.68f, cap = 0.04f, stripe = 0.16f, stripeY = 0.44f;
                    float low = Mathf.Min(View.Inside.Book.SillM, full), wall = low - cap;
                    bool striped = wall > stripeY + stripe / 2;
                    Rail(wall, 0.10f, wall / 2, ViewStyle.CrewWall(p.Accent)); Rail(cap, 0.16f, low - cap / 2, ViewStyle.HullFrame);
                    if (!striped) p.Layer = KitParts.Layers.Roof;
                    Rail(stripe, 0.14f, stripeY, p.Accent, 0.02f);
                    p.Layer = KitParts.Layers.Roof;
                    if (full - low > 0.005f) Rail(full - low, 0.16f, (full + low) / 2, ViewStyle.HullFrame);
                    p.Layer = KitParts.Layers.Body;
                }
            }
            p.Layer = KitParts.Layers.Roof;
            PassageTube(p, length, span, alongX);
        }
        // the floor runs on to what is docked there
        p.Layer = KitParts.Layers.Inside;
        foreach (float s in Sides)
            foreach (float way in Ways(s)) p.Box(SideWayM, 0.2f, 0.4f, way, 0.1f, s * (span / 2 - 0.2f), cover > 0 ? k.Brick : FloorOf(p.Accent));
        p.Layer = KitParts.Layers.Body;
        if (turn != 0) p.BendAll(half / Mathf.Sin(turn));
    }
}
