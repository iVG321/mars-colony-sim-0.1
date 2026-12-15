using MarsColony.Core.World;

namespace MarsColony.Game.View;

/// Terrain slice 3: the ground's height as the view draws it, in layout metres (x east, y south from the build zone's corner): the terrain's
/// relief, flattened to each building's levelled pad (<see cref="Sim.Pads"/>) with a cut or fill slope round it at the regolith's angle of
/// repose. Everything that stands on the ground asks here for its height: the terrain mesh, buildings, sites, tubes, crew, vehicles, picking.
/// The pads are an immutable snapshot replaced whole when the layout changes, so the terrain's chunk builders can read it from their threads.
public static class ViewGround
{
    private sealed record PadSet(int Version, (OrientedRect Area, float PadM, (double X0, double Y0, double X1, double Y1) Box)[] Pads, int[][] Buckets);

    private const double BucketM = 32;
    private const double ReposeRun = 1.6;   // metres of apron per metre of cut or fill: about 32 deg, loose regolith's angle of repose
    private const double ApronMinM = 0.6;   // the graded shoulder round every pad

    private static Sim? s_sim;
    private static Terrain? s_terrain;
    private static double s_zx, s_zy;
    private static int s_bx, s_by;
    private static volatile PadSet s_pads = new(-1, [], []);

    public static bool Ready => s_terrain != null;

    public static void Setup(Sim sim)
    {
        (s_sim, s_terrain, s_zx, s_zy) = (sim, sim.Terrain, sim.World.ZoneXM, sim.World.ZoneYM);
        s_bx = (int)Math.Ceiling(sim.World.WidthM / BucketM);
        s_by = (int)Math.Ceiling(sim.World.DepthM / BucketM);
        s_pads = new(-1, [], []);
        Refresh();
    }

    /// Takes the sim's pads again when the layout moved; returns the boxes (layout metres) whose ground changed, or null when nothing did.
    public static List<(double X0, double Y0, double X1, double Y1)>? Refresh()
    {
        if (s_sim is not { } sim || sim.PadsVersion == s_pads.Version) return null;
        var old = s_pads;
        var list = sim.Pads;
        var pads = new (OrientedRect, float, (double, double, double, double))[list.Count];
        var buckets = new List<int>?[s_bx * s_by];
        for (int i = 0; i < list.Count; i++)
        {
            var (area, pad) = list[i];
            var b = area.Bounds;
            double reach = ApronMinM + 12;   // the widest apron a 2.5 m relief pad can need, with room
            var box = (b.X0 - reach, b.Y0 - reach, b.X0 + b.W + reach, b.Y0 + b.D + reach);
            pads[i] = (area, (float)pad, box);
            for (int by = BY(box.Item2); by <= BY(box.Item4); by++)
                for (int bx = BX(box.Item1); bx <= BX(box.Item3); bx++)
                    (buckets[by * s_bx + bx] ??= []).Add(i);
        }
        var next = new PadSet(sim.PadsVersion, pads, buckets.Select(l => l?.ToArray() ?? []).ToArray());
        s_pads = next;
        // what changed: every pad in one set and not the other
        var changed = new List<(double, double, double, double)>();
        var before = old.Pads.Select(p => (p.Area, p.PadM)).ToHashSet();
        var after = next.Pads.Select(p => (p.Area, p.PadM)).ToHashSet();
        foreach (var p in old.Pads) if (!after.Contains((p.Area, p.PadM))) changed.Add(p.Box);
        foreach (var p in next.Pads) if (!before.Contains((p.Area, p.PadM))) changed.Add(p.Box);
        return old.Version < 0 ? null : changed;
    }

    private static int BX(double layoutX) => Math.Clamp((int)Math.Floor((layoutX + s_zx) / BucketM), 0, s_bx - 1);
    private static int BY(double layoutY) => Math.Clamp((int)Math.Floor((layoutY + s_zy) / BucketM), 0, s_by - 1);

    /// The natural ground (no pads) at a point of the layout.
    public static float Natural(double x, double y) => s_terrain is { } t ? (float)t.Height(x + s_zx, y + s_zy) : 0f;

    /// The ground as drawn at a point of the layout: the terrain, flattened onto the pads.
    public static float At(double x, double y)
    {
        if (s_terrain is not { } t) return 0f;
        double nat = t.Height(x + s_zx, y + s_zy);
        var set = s_pads;
        if (set.Pads.Length == 0) return (float)nat;
        double best = 0, h = nat;
        foreach (int i in set.Buckets[BY(y) * s_bx + BX(x)])
        {
            var (area, pad, box) = set.Pads[i];
            if (x < box.X0 || x > box.X1 || y < box.Y0 || y > box.Y1) continue;
            double d = Outside(area, x, y);
            if (d <= 0) return pad;   // on the pad
            double apron = ApronMinM + Math.Abs(nat - pad) * ReposeRun;
            if (d >= apron) continue;
            double s = 1 - d / apron, w = s * s * (3 - 2 * s);
            if (w > best) (best, h) = (w, nat + (pad - nat) * w);
        }
        return (float)h;
    }

    /// The ground at a point of the map (world metres from the map's corner), as <see cref="At"/>.
    public static float AtWorld(double wx, double wy) => At(wx - s_zx, wy - s_zy);

    /// A flat ring laid on the drawn ground (a band halfWidth either side of radius r round a layout point), its vertices relative to the
    /// centre at y 0: put the mesh at (cx, 0, cz). A flat torus at one height sank into the relief or floated over the lows.
    public static ArrayMesh DrapedRing(double cx, double cz, float r, float halfWidth, float lift)
    {
        int n = Math.Clamp((int)(Mathf.Tau * r / 2.5f), 48, 1200);   // a vertex pair about every 2.5 m round
        var verts = new Vector3[2 * (n + 1)];
        var normals = new Vector3[verts.Length];
        var idx = new int[6 * n];
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.Tau * i / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
            for (int k = 0; k < 2; k++)
            {
                float rr = r + (k == 0 ? -halfWidth : halfWidth);
                float x = rr * c, z = rr * s;
                verts[2 * i + k] = new Vector3(x, At(cx + x, cz + z) + lift, z);
                normals[2 * i + k] = Vector3.Up;
            }
            if (i < n)
            {
                int v = 2 * i;
                idx[6 * i] = v; idx[6 * i + 1] = v + 1; idx[6 * i + 2] = v + 2;
                idx[6 * i + 3] = v + 1; idx[6 * i + 4] = v + 3; idx[6 * i + 5] = v + 2;
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// The relief's rubble cells in map metres (the terrain's frame), for the rocks the view strews on them.
    public static IEnumerable<(double X, double Y)> RubbleWorld()
    {
        if (s_sim is not { } sim) yield break;
        foreach (var (x, y) in sim.RubbleCells()) yield return (x + s_zx, y + s_zy);
    }

    /// A box's pad height: the level its building stands on.
    public static float Pad(Footprint a) => Pad(a.Shape);

    public static float Pad(OrientedRect r)
    {
        if (s_sim is not { } sim) return 0f;
        foreach (var p in s_pads.Pads) if (p.Area == r) return p.PadM;
        return sim.SlopeP == null ? 0f : (float)sim.PadFor(r).PadM;
    }

    /// How far a point lies outside a box (m), 0 or less inside.
    private static double Outside(OrientedRect r, double x, double y)
    {
        var ((ux, uy), (vx, vy)) = r.Axes;
        double dx = x - r.Cx, dy = y - r.Cy;
        double a = Math.Abs(dx * ux + dy * uy) - r.W / 2, b = Math.Abs(dx * vx + dy * vy) - r.D / 2;
        double ox = Math.Max(a, 0), oy = Math.Max(b, 0);
        return ox == 0 && oy == 0 ? Math.Max(a, b) : Math.Sqrt(ox * ox + oy * oy);
    }

    /// Where a screen ray meets the drawn ground (layout metres, view y), by stepping the ray's plane to the ground's height a few times.
    public static Vector3? Hit(Camera3D camera, Vector2 screen)
    {
        var from = camera.ProjectRayOrigin(screen);
        var dir = camera.ProjectRayNormal(screen);
        if (new Plane(Vector3.Up, 0).IntersectsRay(from, dir) is not { } p) return null;
        if (!Ready) return p;
        for (int k = 0; k < 6; k++)
        {
            float h = At(p.X, p.Z);
            if (new Plane(Vector3.Up, h).IntersectsRay(from, dir) is not { } q) break;
            bool done = (q - p).LengthSquared() < 0.0004f;
            p = q;
            if (done) break;
        }
        return p;
    }
}
