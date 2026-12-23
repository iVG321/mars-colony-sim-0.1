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
    public static string HomeVariant(double seats, double coverM) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{seats:0}|{coverM:0.##}");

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
    static void SectionBand(KitParts p, float w, float d, float coverM, bool sidesOnly = false)
    {
        float hgt = SectionM(coverM), t = 0.55f, liner = 0.06f;
        var keep = p.Layer;
        p.Layer = KitParts.Layers.Body;
        void Slab(float sx, float sz, float x, float z, bool alongX)
        {
            // three strata: deep at the floor, the cap's colour, a light crust on top
            p.Box(sx, hgt * 0.45f, sz, x, hgt * 0.225f, z, HullLook.Earthy(SoilDeep));
            p.Box(sx, hgt * 0.4f, sz, x, hgt * 0.65f, z, HullLook.Earthy(SoilCap));
            p.Box(sx, hgt * 0.15f, sz, x, hgt * 0.925f, z, HullLook.Earthy(SoilLight));
            p.Box(alongX ? sx : sz, 0.06f, alongX ? sz : sx, x, hgt + 0.03f, z, p.Accent, alongX ? default : new Vector3(0, 90, 0));
        }
        Slab(w, t, 0, -d / 2 + t / 2, true);
        Slab(w, t, 0, d / 2 - t / 2, true);
        p.Box(w - 2 * t, hgt - 0.1f, liner, 0, hgt / 2, -d / 2 + t + liner / 2, ViewStyle.HullWhite);
        p.Box(w - 2 * t, hgt - 0.1f, liner, 0, hgt / 2, d / 2 - t - liner / 2, ViewStyle.HullWhite);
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

    /// <summary>Tier 2 to 4: a buried home. Variant "seats|cover_m".</summary>
    private static void BuriedHome(KitParts p, float w, float d, float h)
    {
        var (seats, cover) = HomeOf(p.Variant);
        var k = ViewStyle.Kit;
        // the deck and its furniture (the cutaway)
        p.Layer = KitParts.Layers.Inside;
        p.Box(w - 1.1f, KitFloorM, d - 1.1f, 0, KitFloorM / 2, 0, FloorOf(p.Accent));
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
        // the soil cap (the roof): a mound over the barrel for the bermed vault, a low flat cap over the mined homes
        p.Layer = KitParts.Layers.Roof;
        bool berm = cover < 4;
        float capH = berm ? 3.0f : 2.3f;   // over a colonist's head (1.8 m): the deck is drawn at grade
        if (berm)
        {
            p.Roof.Add((SoilHeap(w, d, capH), Transform3D.Identity, HullLook.Earthy(SoilCap)));
            // the way in at its end: a white portal cut into the bank between two dark cheeks that hold the soil back, a door in it and a lamp over that
            var turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
            float end = -Mathf.Max(w, d) / 2;
            void Q(float sx, float sy, float sz, float x, float y, float z, Color c) => p.Roof.Add((new BoxMesh { Size = new Vector3(sx, sy, sz) }, new Transform3D(turn, turn * new Vector3(end + x, y, z)), c));
            Q(1.7f, 2.5f, 2.3f, -0.25f, 1.25f, 0, ViewStyle.HullWhite);
            Q(1.9f, 0.14f, 2.6f, -0.32f, 2.56f, 0, ViewStyle.HullFrame);
            foreach (float s in Sides) Q(1.9f, 2.5f, 0.14f, -0.32f, 1.25f, s * 1.22f, ViewStyle.HullFrame);
            Q(0.06f, 2.06f, 1.42f, -1.12f, 1.08f, 0, ViewStyle.HullFrame);
            Q(0.06f, 1.90f, 1.22f, -1.15f, 1.04f, 0, k.Pale);
            Q(0.06f, 0.30f, 0.44f, -1.17f, 1.55f, 0, ViewStyle.KitWindowGlass);
            Q(0.05f, 0.14f, 1.22f, -1.17f, 0.95f, 0, p.Accent);
            Q(0.06f, 0.07f, 0.24f, -1.19f, 0.95f, 0.36f, k.Steel);
            Q(0.9f, 0.08f, 1.9f, -1.5f, 0.05f, 0, k.Dark);
            p.Lamps.Add((new BoxMesh { Size = new Vector3(0.10f, 0.08f, 0.5f) }, new Transform3D(turn, turn * new Vector3(end - 1.20f, 2.32f, 0)), ViewStyle.Command.Flood));
        }
        else
        {
            p.Roof.Add((SoilHeap(w, d, capH), Transform3D.Identity, HullLook.Earthy(SoilCap)));
            // the shaft head and the hatch heads (white), vent stacks
            p.Cyl(1.6f, 1.4f, -w / 4, capH + 0.7f, -d / 4, ViewStyle.HullWhite, seg: 18);
            p.Cyl(1.7f, 0.12f, -w / 4, capH + 1.45f, -d / 4, p.Accent, seg: 18);
            foreach (var (x, z) in new[] { (w / 4, d / 4), (-w / 4, d / 4), (w / 4, -d / 4) })
            {
                p.Cyl(0.9f, 0.6f, x, capH + 0.3f, z, ViewStyle.HullWhite, seg: 14);
                p.Cyl(0.95f, 0.08f, x, capH + 0.62f, z, k.Dark, seg: 14);
            }
            for (int i = 0; i < 4; i++)
                p.Cyl(0.22f, 1.6f, -w / 2 + 2f + i * (w - 4f) / 3, capH + 0.8f, d / 2 - 1.6f, k.Steel, seg: 8);
        }
        // the surface radiators that shed a buried home's heat (its crew, beds and plant): white panels on stands along the cap
        int panels = Math.Clamp(seats / 16, 2, 10);
        float span2 = (w >= d ? w : d) - 4f;
        for (int i = 0; i < panels; i++)
        {
            float a = -span2 / 2 + span2 * (i + 0.5f) / panels;
            float x = w >= d ? a : (berm ? w / 2 - 1.2f : w / 2 - 2.2f), z = w >= d ? (berm ? d / 2 - 1.2f : d / 2 - 2.8f) : a;
            float y = berm ? 2.6f : capH + 0.4f;
            p.Box(w >= d ? 1.6f : 0.08f, 1.0f, w >= d ? 0.08f : 1.6f, x, y + 0.5f, z, k.White, new Vector3(w >= d ? -25 : 0, 0, w >= d ? 0 : 25));
        }
        p.Layer = KitParts.Layers.Body;
    }

    /// <summary>Soil heaped over a room: steep banks sliding out past its walls to a ragged toe, over a colonist's head everywhere inside, a rounded,
    /// lumpy crown. One sheet from toe to toe, so there is no edge or step in it anywhere.</summary>
    static ArrayMesh SoilHeap(float w, float d, float h)
    {
        const float edge = 2.0f, toe = 1.25f, round = 1.8f, step = 0.45f;
        float half = Mathf.Min(w, d) / 2;
        static float Lump(float x, float z) => 0.5f * Mathf.Sin(x * 1.31f + 1.7f * Mathf.Sin(z * 0.83f)) + 0.3f * Mathf.Sin(z * 2.17f + 1.3f * Mathf.Sin(x * 1.49f)) + 0.2f * Mathf.Sin(x * 3.7f + z * 2.9f);
        float High(float x, float z)
        {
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
        int nx = (int)Mathf.Ceil((w + 2 * toe) / step), nz = (int)Mathf.Ceil((d + 2 * toe) / step);
        float sx = (w + 2 * toe) / nx, sz = (d + 2 * toe) / nz;
        var verts = new Vector3[(nx + 1) * (nz + 1)]; var norms = new Vector3[verts.Length]; var index = new List<int>(nx * nz * 6);
        for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = -w / 2 - toe + i * sx, z = -d / 2 - toe + j * sz;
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

    /// <summary>A soil mound's profile across its span (z, y): a skirt edge high at each side (over a colonist's head, so nobody inside
    /// shows through the cap), then a flattened half-ellipse up to h.</summary>
    static (Vector2[] Points, Vector2[] Normals) SoilMound(float span, float h, int steps, float edge = 0f)
    {
        float a = span / 2, bank = 0.45f * edge;   // loose soil doesn't stand up straight: it slides out into a bank
        var pts = new List<Vector2>();
        var ns = new List<Vector2>();
        if (edge > 0) { pts.Add(new Vector2(-a - bank, 0)); ns.Add(new Vector2(-edge, bank).Normalized()); }
        for (int i = 0; i <= steps; i++)
        {
            float t = Mathf.Pi * i / steps;
            float sn = Mathf.Max(0f, Mathf.Sin(t)), z = -a * Mathf.Cos(t), rise = h - edge, y = edge + rise * Mathf.Pow(sn, 0.7f);
            pts.Add(new Vector2(z, y));
            ns.Add(new Vector2(z / (a * a), (y - edge) / Mathf.Max(1e-3f, rise * rise) + 1e-4f).Normalized());
        }
        if (edge > 0) { pts.Add(new Vector2(a + bank, 0)); ns.Add(new Vector2(edge, bank).Normalized()); }
        return (pts.ToArray(), ns.ToArray());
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
        int pairs = Math.Max(1, (seats + 1) / 2);
        for (int i = 0; i < pairs; i++)
        {
            float a = Mathf.Pi * 0.25f + Mathf.Tau * i / Math.Max(pairs + 1, 4);
            var foot = new Vector3(Mathf.Cos(a) * (r - 0.75f), KitFloorM, Mathf.Sin(a) * (r - 0.75f));
            p.Bunks(foot, -Mathf.RadToDeg(a) + 90f);
        }
        p.Cyl(0.7f, 0.06f, -0.6f, KitFloorM + 0.74f, -0.3f, c.Table, seg: 18);
        p.Cyl(0.08f, 0.72f, -0.6f, KitFloorM + 0.37f, -0.3f, c.Frame, seg: 8);
        // the core: the stair and the rigid tunnel up to the second deck
        p.Cyl(0.55f, 1.0f, 1.2f, KitFloorM + 0.5f, 0.8f, k.Steel, seg: 12);
        // the low wall (body): a ring of fabric panels with the category's band
        p.Layer = KitParts.Layers.Body;
        int seg = 20;
        float t = 0.14f, side = Mathf.Tau * r / seg + 0.02f;
        for (int i = 0; i < seg; i++)
        {
            float a = Mathf.Tau * (i + 0.5f) / seg;
            float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, yaw = -Mathf.RadToDeg(a) + 90f;
            p.Box(side, KitWallM, t, x, KitWallM / 2, z, ViewStyle.CrewWall(p.Accent), new Vector3(0, yaw, 0));
            p.Box(side, KitStripH, t + 0.1f, x, KitStripY, z, p.Accent, new Vector3(0, yaw, 0));
        }
        // the shell (the roof): the drum, its hoop straps, a soft crown
        p.Layer = KitParts.Layers.Roof;
        float top = Mathf.Max(h, 4.6f);
        p.Cyl(r + 0.05f, top - KitWallM, 0, KitWallM + (top - KitWallM) / 2, 0, ViewStyle.Hab.Fabric, seg: 32);
        p.Cyl(r + 0.05f, 0.7f, 0, top + 0.35f, 0, ViewStyle.Hab.Fabric, topR: r * 0.62f, seg: 32);
        for (int i = 1; i <= 4; i++)
            p.Cyl(r + 0.09f, 0.08f, 0, KitWallM + (top - KitWallM) * i / 5f, 0, ViewStyle.Hab.Strap, seg: 32);
        p.Cyl(r * 0.6f, 0.1f, 0, top + 0.72f, 0, p.Accent, seg: 24);
        // the windows: a row of small ports on the upper deck
        for (int i = 0; i < 6; i++)
        {
            float a = Mathf.Tau * i / 6 + 0.3f;
            p.Windows.Add((new BoxMesh { Size = new Vector3(0.5f, 0.35f, 0.08f) },
                new Transform3D(new Basis(Vector3.Up, -a + Mathf.Pi / 2), new Vector3(Mathf.Cos(a) * (r + 0.08f), top - 0.9f, Mathf.Sin(a) * (r + 0.08f))), ViewStyle.Kit.Dark));
        }
        // the anchor pads round its foot
        p.Layer = KitParts.Layers.Body;
        for (int i = 0; i < 8; i++)
        {
            float a = Mathf.Tau * i / 8;
            p.Box(0.5f, 0.15f, 0.5f, Mathf.Cos(a) * (r + 0.45f), 0.075f, Mathf.Sin(a) * (r + 0.45f), k.Steel);
        }
    }

    /// <summary>A 5 m passage: a fabric tube on hoops on the surface, or a brick culvert under a soil berm. Variant "0|cover_m".</summary>
    private static void Tube(KitParts p, float w, float d, float h)
    {
        var (_, cover) = HomeOf(p.Variant);
        var k = ViewStyle.Kit;
        float length = Mathf.Max(w, d), span = Mathf.Min(w, d);
        bool alongX = w >= d;
        p.Layer = KitParts.Layers.Inside;
        p.Box(alongX ? length - 0.1f : span - 0.6f, 0.2f, alongX ? span - 0.6f : length - 0.1f, 0, 0.1f, 0, cover > 0 ? k.Brick : FloorOf(p.Accent));   // proud of the terrain's bumps
        if (cover > 0)
        {
            SectionBand(p, alongX ? length : span, alongX ? span : length, cover, sidesOnly: true);
            p.Layer = KitParts.Layers.Roof;
            var turn = alongX ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
            var (pts, ns) = SoilMound(span + 0.6f, 2.4f, 14, edge: 1.9f);
            p.Roof.Add((Extrude(pts, ns, length, 0f), new Transform3D(turn, Vector3.Zero), HullLook.Earthy(SoilCap)));
            p.RoofLit.Add((new BoxMesh { Size = new Vector3(0.2f, 0.12f, 0.2f) }, new Transform3D(Basis.Identity, new Vector3(0, 2.45f, 0)), p.Accent));
        }
        else
        {
            // the low walls (body) and the tube over them (roof), hooped every metre and a quarter
            p.Layer = KitParts.Layers.Body;
            foreach (float s in new[] { -1f, 1f })
            {
                if (alongX) { p.Box(length, 0.9f, 0.1f, 0, 0.45f, s * (span / 2 - 0.35f), ViewStyle.CrewWall(p.Accent)); p.Box(length, 0.3f, 0.16f, 0, 0.6f, s * (span / 2 - 0.35f), p.Accent); }
                else { p.Box(0.1f, 0.9f, length, s * (span / 2 - 0.35f), 0.45f, 0, ViewStyle.CrewWall(p.Accent)); p.Box(0.16f, 0.3f, length, s * (span / 2 - 0.35f), 0.6f, 0, p.Accent); }
            }
            p.Layer = KitParts.Layers.Roof;
            var rot = alongX ? new Vector3(0, 0, 90) : new Vector3(90, 0, 0);
            float rr = span / 2 - 0.25f;
            p.Cyl(rr, length, 0, rr - 0.05f, 0, ViewStyle.Hab.Fabric, rot, seg: 20);
            int hoops = Math.Max(2, (int)(length / 1.25f));
            for (int i = 0; i <= hoops; i++)
            {
                float a = -length / 2 + 0.1f + (length - 0.2f) * i / hoops;
                p.Cyl(rr + 0.04f, 0.08f, alongX ? a : 0, rr - 0.05f, alongX ? 0 : a, ViewStyle.Hab.Strap, rot, seg: 20);
            }
        }
        p.Layer = KitParts.Layers.Body;
    }
}
