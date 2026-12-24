using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The power yard tied to the base: a cable on the ground from every panel, battery, turbine and reactor to its nearest neighbour on the way
/// home, and warning posts round the fenced ground of a reactor (the clearance it keeps from everything: header clearance.all). Only a
/// picture: power reaches the base's net without them, and nobody builds them. Made again only when the layout or the ground changes.
/// </summary>
public sealed partial class PowerLines : Node3D
{
    const double FencedM = 15, PostEveryM = 14, CableStepM = 1, CableHalfM = 0.10, PostInsideM = 1;
    static readonly Color Cable = new(0.19f, 0.14f, 0.12f), Post = new(0.80f, 0.78f, 0.74f), Sign = new(0.95f, 0.72f, 0.08f), Mark = new(0.08f, 0.07f, 0.07f);

    readonly MeshInstance3D _cables = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { AlbedoColor = Cable, Roughness = 0.8f } };
    readonly MultiMeshInstance3D _posts = Many(new BoxMesh { Size = new Vector3(0.12f, 1.5f, 0.12f) }, Post),
        _signs = Many(new BoxMesh { Size = new Vector3(0.75f, 0.55f, 0.05f) }, Sign), _marks = Many(new PrismMesh { Size = new Vector3(0.36f, 0.32f, 0.07f) }, Mark);
    // where a cable comes home: a cabinet against the wall with a warning plate, so the line has somewhere to go
    readonly MultiMeshInstance3D _boxes = Many(new BoxMesh { Size = new Vector3(0.95f, 1.15f, 0.42f) }, Box), _lids = Many(new BoxMesh { Size = new Vector3(1.05f, 0.08f, 0.52f) }, Lid),
        _plates = Many(new BoxMesh { Size = new Vector3(0.30f, 0.30f, 0.03f) }, Sign);
    static readonly Color Box = new(0.62f, 0.60f, 0.57f), Lid = new(0.30f, 0.29f, 0.28f);
    (int Layout, MarsColony.World.Land? Land) _shown = (-1, null);

    static MultiMeshInstance3D Many(Mesh mesh, Color c) => new()
    {
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh },
        MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.9f },
    };

    public override void _Ready() { AddChild(_cables); AddChild(_posts); AddChild(_signs); AddChild(_marks); AddChild(_boxes); AddChild(_lids); AddChild(_plates); }

    public void Apply(ColonySnapshot s, GameData data)
    {
        if (_shown == (s.LayoutVersion, OnLand.Now)) return;
        _shown = (s.LayoutVersion, OnLand.Now);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        bool any = false;
        var homes = new List<Transform3D>();
        foreach (var site in s.Buildings.Where(b => b.Work == null && b.FieldOf == null && !b.OwnGrid).GroupBy(b => b.Site))
        {
            var rooms = site.Where(b => b.Indoor).ToList();
            var left = site.Where(b => data.Buildings[b.Kind].IsPowerSource && !b.Indoor).ToList();
            if (rooms.Count == 0) continue;
            // each source in turn, nearest first, to the nearest of what is wired already: one run home from a yard, short hops inside it
            var best = left.Select(b => rooms.Select(r => (Room: r, Gap: Gap(b, r))).MinBy(x => x.Gap)).ToList();
            while (left.Count > 0)
            {
                int k = 0;
                for (int i = 1; i < left.Count; i++) if (best[i].Gap < best[k].Gap) k = i;
                var b = left[k];
                var (x, y) = Lay(st, b, best[k].Room);
                if (best[k].Room is { Indoor: true } r) homes.Add(AtWall(r, x, y));
                any = true;
                left.RemoveAt(k); best.RemoveAt(k);
                for (int i = 0; i < left.Count; i++) if (Gap(left[i], b) is var g && g < best[i].Gap) best[i] = (b, g);
            }
        }
        if (any) st.GenerateNormals();
        _cables.Mesh = any ? st.Commit() : null;
        Fill(_boxes, homes.ConvertAll(h => h.TranslatedLocal(new Vector3(0, 0.62f, 0.24f))));
        Fill(_lids, homes.ConvertAll(h => h.TranslatedLocal(new Vector3(0, 1.22f, 0.26f))));
        Fill(_plates, homes.ConvertAll(h => h.TranslatedLocal(new Vector3(0, 0.78f, 0.46f))));
        Fence(s, data);
    }

    /// <summary>A spot on a building's outer wall, its back to the wall (sim x, y on the footprint's edge).</summary>
    static Transform3D AtWall(BuildingSnap b, double x, double y)
    {
        var box = b.Box;
        var (lx, ly) = box.Local(x, y);
        bool ns = box.Hy - Math.Abs(ly) < box.Hx - Math.Abs(lx);   // the nearer edge
        const double CornerM = 0.6;
        if (ns) lx = Math.Clamp(lx, -box.Hx + CornerM, box.Hx - CornerM); else ly = Math.Clamp(ly, -box.Hy + CornerM, box.Hy - CornerM);
        (x, y) = box.World(lx, ly);
        var (nx, ny) = ns ? box.Out(0, ly < 0 ? -1 : 1) : box.Out(lx > 0 ? 1 : -1, 0);   // the way out
        return new Transform3D(new Basis(Vector3.Up, (float)Math.Atan2(nx, -ny)), new Vector3((float)x, OnLand.At(x, y), (float)-y));
    }

    static double Gap(BuildingSnap a, BuildingSnap b) => a.Box.GapTo(b.Box).Gap;

    /// <summary>One cable between the walls that face each other, a little slack in it. Where it ends.</summary>
    static (double X, double Y) Lay(SurfaceTool st, BuildingSnap a, BuildingSnap b)
    {
        // where the two overlap along an axis it runs straight across; else from the near corners
        static (double, double) Ends(double a, double ha, double b, double hb)
        {
            double lo = Math.Max(a - ha, b - hb), hi = Math.Min(a + ha, b + hb);
            return lo <= hi ? ((lo + hi) / 2, (lo + hi) / 2) : a < b ? (a + ha, b - hb) : (a - ha, b + hb);
        }
        var (ax, bx) = Ends(a.X, a.HalfX, b.X, b.HalfX);
        var (ay, by) = Ends(a.Y, a.HalfY, b.Y, b.HalfY);
        if (!a.Box.Square || !b.Box.Square)
        {
            // at an angle: from wall to wall along the line between the two middles
            double mx = b.X - a.X, my = b.Y - a.Y, far = Math.Sqrt(mx * mx + my * my);
            if (far < 0.1) return (b.X, b.Y);
            (mx, my) = (mx / far, my / far);
            double from = Math.Min(far / 2, a.Box.Wall(mx, my)), to = Math.Max(far / 2, far - b.Box.Wall(mx, my));
            (ax, ay, bx, by) = (a.X + mx * from, a.Y + my * from, a.X + mx * to, a.Y + my * to);
        }
        double dx = bx - ax, dy = by - ay, len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 0.1) return (bx, by);
        double nx = -dy / len, ny = dx / len, slack = Math.Min(1.2, len * 0.03);
        int n = Math.Max(1, (int)Math.Ceiling(len / CableStepM));
        // round the rocks in its way, on the side it already passes them: how far along each lies, how far out it has to go, over what stretch
        var rocks = new List<(double Along, double Out, double Half)>();
        foreach (var (rx, ry, r) in OnLand.RocksIn(Math.Min(ax, bx) - 9, Math.Min(ay, by) - 9, Math.Max(ax, bx) + 9, Math.Max(ay, by) + 9))
        {
            if (r < 0.3) continue;   // it lies over a small stone
            double along = (rx - ax) * dx / len + (ry - ay) * dy / len, side = (rx - ax) * nx + (ry - ay) * ny - Slack(along / len), room = r + 0.5;
            if (along > 0 && along < len && Math.Abs(side) < room) rocks.Add((along, side > 0 ? side - room : side + room, 2.5 * room));
        }
        double Slack(double t) => slack * Math.Sin(t * Math.PI) * Math.Sin(t * len / 9 + ax);
        (double X, double Y) At(int k)
        {
            double t = k / (double)n, off = Slack(t), most = 0;
            foreach (var (along, way, half) in rocks)
                if (Math.Abs(t * len - along) / half is var u && u < 1 && way * Math.Pow(1 - u * u, 2) is var push && Math.Abs(push) > Math.Abs(most)) most = push;
            off += most * Math.Min(1, Math.Min(t, 1 - t) * len);   // it still ends at the walls
            return (ax + dx * t + nx * off, ay + dy * t + ny * off);
        }
        static Vector3 On((double X, double Y) p, double ox, double oy, float up) => new((float)(p.X + ox), OnLand.At(p.X + ox, p.Y + oy) + up, (float)-(p.Y + oy));
        for (int k = 0; k < n; k++)
        {
            var (p, q) = (At(k), At(k + 1));
            // a low ridge: up one side, down the other
            foreach (double side in new[] { 1.0, -1.0 })
            {
                double ox = nx * CableHalfM * side, oy = ny * CableHalfM * side;
                Vector3 e0 = On(p, ox, oy, 0), e1 = On(q, ox, oy, 0), t0 = On(p, 0, 0, 0.13f), t1 = On(q, 0, 0, 0.13f);
                if (side > 0) { st.AddVertex(e0); st.AddVertex(e1); st.AddVertex(t1); st.AddVertex(e0); st.AddVertex(t1); st.AddVertex(t0); }
                else { st.AddVertex(e0); st.AddVertex(t1); st.AddVertex(e1); st.AddVertex(e0); st.AddVertex(t0); st.AddVertex(t1); }
            }
        }
        return (bx, by);
    }

    /// <summary>Posts round the ground a reactor keeps for itself; where two of those meet, one fence round both.</summary>
    void Fence(ColonySnapshot s, GameData data)
    {
        var fenced = s.Buildings.Where(b => data.Buildings[b.Kind] is { IsPowerSource: true } d && d.Clearance.Row != null && d.Clearance.All >= FencedM)
            .Select(b => (B: b, Ring: data.Buildings[b.Kind].Clearance.All - PostInsideM)).ToList();
        var posts = new List<Transform3D>(); var signs = new List<Transform3D>(); var marks = new List<Transform3D>();
        foreach (var (b, ring) in fenced)
            foreach (var (x, y, nx, ny) in Round(b.Box, ring, PostEveryM))
            {
                if (fenced.Any(o => o.B != b && o.B.Box.Away(x, y) < o.Ring - 0.1)) continue;
                if (s.Buildings.Any(o => o.Box.Holds(x, y, 0.5))) continue;
                var at = new Transform3D(new Basis(Vector3.Up, (float)Math.Atan2(nx, -ny)), new Vector3((float)x, OnLand.At(x, y), (float)-y));
                posts.Add(at.TranslatedLocal(new Vector3(0, 0.75f, 0)));
                signs.Add(at.TranslatedLocal(new Vector3(0, 1.3f, 0.09f)));
                marks.Add(at.TranslatedLocal(new Vector3(0, 1.3f, 0.09f)));
            }
        Fill(_posts, posts); Fill(_signs, signs); Fill(_marks, marks);
    }

    static void Fill(MultiMeshInstance3D to, List<Transform3D> at)
    {
        to.Multimesh.InstanceCount = at.Count;
        for (int k = 0; k < at.Count; k++) to.Multimesh.SetInstanceTransform(k, at[k]);
    }

    /// <summary>Points about every step metres on the line ring metres outside a box (its corners round), with the way out at each. Sim metres.</summary>
    public static IEnumerable<(double X, double Y, double Nx, double Ny)> Round(TurnedBox box, double ring, double step)
    {
        foreach (var (x, y, nx, ny) in Round(0, 0, box.Hx, box.Hy, ring, step))
        {
            var (px, py) = box.World(x, y); var (ox, oy) = box.Out(nx, ny);
            yield return (px, py, ox, oy);
        }
    }

    static IEnumerable<(double X, double Y, double Nx, double Ny)> Round(double x, double y, double hx, double hy, double ring, double step)
    {
        double arc = ring * Math.PI / 2, all = 4 * (hx + hy + arc);
        int n = Math.Max(8, (int)Math.Round(all / step));
        for (int k = 0; k < n; k++)
        {
            double t = (k + 0.5) * all / n;
            for (int side = 0; ; side++)   // east wall, its north corner, north wall...
            {
                double half = side % 2 == 0 ? hy : hx, other = side % 2 == 0 ? hx : hy, a = side * Math.PI / 2;
                double c = Math.Round(Math.Cos(a)), d = Math.Round(Math.Sin(a));
                if (t <= 2 * half) { double u = other + ring, v = t - half; yield return (x + c * u - d * v, y + d * u + c * v, c, d); break; }
                t -= 2 * half;
                if (t <= arc)
                {
                    double g = t / ring, nx = Math.Cos(a + g), ny = Math.Sin(a + g);
                    yield return (x + c * other - d * half + nx * ring, y + d * other + c * half + ny * ring, nx, ny);
                    break;
                }
                t -= arc;
            }
        }
    }
}
