using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The power yard tied to the base: a cable on the ground from every panel, battery, turbine and reactor to its nearest neighbour on the way
/// home, the reactor's heat pipe beside it (to the nearest room it warms), and warning posts round the fenced ground of a reactor (the clearance it keeps from everything: header clearance.all). Only a
/// picture: power reaches the base's net without them, and nobody builds them. Made again only when the layout or the ground changes.
/// </summary>
public sealed partial class PowerLines : Node3D
{
    const double FencedM = 15, PostEveryM = 14, CableStepM = 1, CableHalfM = 0.10, PostInsideM = 1;
    const float PostM = 0.05f, PostTallM = 1.85f, SignMidM = 1.36f, PlateScale = 0.44f;
    static readonly Color Cable = new(0.19f, 0.14f, 0.12f), Post = new(0.52f, 0.50f, 0.48f);

    readonly MeshInstance3D _cables = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { AlbedoColor = Cable, Roughness = 0.8f } };
    // the heat pipe: an insulated line half sunk in the ground, so a rover gets over it as it does over the cable, with a dark collar every few metres
    const float PipeM = 0.17f, PipeUpM = 0.11f, CollarM = 0.235f; const int PipeSides = 10, CollarEvery = 6; const double PipeAsideM = 1.6;
    static readonly Color Jacket = new(0.80f, 0.78f, 0.74f), Collar = new(0.72f, 0.36f, 0.16f);
    readonly MeshInstance3D _pipe = new() { MaterialOverride = new StandardMaterial3D { AlbedoColor = Jacket, Roughness = 0.45f, Metallic = 0.25f } };
    readonly MultiMeshInstance3D _collars = Many(new CylinderMesh { TopRadius = CollarM, BottomRadius = CollarM, Height = 0.34f, RadialSegments = 12, Rings = 1 }, Collar);
    readonly MultiMeshInstance3D _posts = Many(new CylinderMesh { TopRadius = PostM / 2, BottomRadius = PostM / 2, Height = PostTallM, RadialSegments = 6, Rings = 1 }, Post);
    readonly SignBoards _signs = new();
    // where a cable comes home: a cabinet against the wall with a warning plate, so the line has somewhere to go
    readonly MultiMeshInstance3D _boxes = Many(new BoxMesh { Size = new Vector3(0.95f, 1.15f, 0.42f) }, Box), _lids = Many(new BoxMesh { Size = new Vector3(1.05f, 0.08f, 0.52f) }, Lid);
    static readonly Color Box = new(0.62f, 0.60f, 0.57f), Lid = new(0.30f, 0.29f, 0.28f);
    (int Layout, MarsColony.World.Land? Land) _shown = (-1, null);
    /// <summary>A point every metre along the cables (sim metres): nothing stands on them.</summary>
    public readonly List<(double X, double Y)> Along = new();
    /// <summary>The cabinets where they come home.</summary>
    public readonly List<(double X, double Y)> Home = new();

    static MultiMeshInstance3D Many(Mesh mesh, Color c) => new()
    {
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh },
        MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.9f },
    };

    public override void _Ready() { AddChild(_cables); AddChild(_posts); AddChild(_signs); AddChild(_boxes); AddChild(_lids); AddChild(_pipe); AddChild(_collars); }

    public void Apply(ColonySnapshot s, GameData data)
    {
        if (_shown == (s.LayoutVersion, OnLand.Now)) return;
        _shown = (s.LayoutVersion, OnLand.Now);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        bool any = false;
        Along.Clear(); Home.Clear();
        var homes = new List<Transform3D>();
        foreach (var site in s.Buildings.Where(b => b.Work == null && b.FieldOf == null && !b.OwnGrid).GroupBy(b => b.Site))
        {
            var rooms = site.Where(b => b.Indoor).ToList();
            if (rooms.Exists(b => !LockLayer.Shut(data.Buildings[b.Kind]))) rooms.RemoveAll(b => LockLayer.Shut(data.Buildings[b.Kind]));   // its box would stand before the suitports
            var left = site.Where(b => data.Buildings[b.Kind].IsPowerSource && !b.Indoor).ToList();
            if (rooms.Count == 0) continue;
            // each source in turn, nearest first, to the nearest of what is wired already: one run home from a yard, short hops inside it
            var best = left.Select(b => rooms.Select(r => (Room: r, Gap: Gap(b, r))).MinBy(x => x.Gap)).ToList();
            while (left.Count > 0)
            {
                int k = 0;
                for (int i = 1; i < left.Count; i++) if (best[i].Gap < best[k].Gap) k = i;
                var b = left[k];
                var (x, y) = Lay(st, b, best[k].Room, site);
                if (best[k].Room is { Indoor: true } r) homes.Add(AtWall(r, x, y));
                any = true;
                left.RemoveAt(k); best.RemoveAt(k);
                for (int i = 0; i < left.Count; i++) if (Gap(left[i], b) is var g && g < best[i].Gap) best[i] = (b, g);
            }
        }
        Pipes(s, data);
        Home.AddRange(homes.Select(h => ((double)h.Origin.X, (double)-h.Origin.Z)));
        if (any) st.GenerateNormals();
        _cables.Mesh = any ? st.Commit() : null;
        Fill(_boxes, homes.ConvertAll(h => h.TranslatedLocal(new Vector3(0, 0.62f, 0.24f))));
        Fill(_lids, homes.ConvertAll(h => h.TranslatedLocal(new Vector3(0, 1.22f, 0.26f))));
        var signs = homes.ConvertAll(h => (h.TranslatedLocal(new Vector3(0, 0.72f, 0.46f)).ScaledLocal(Vector3.One * PlateScale), new SignFace(SignKind.Electric)));
        Fence(s, data, signs);
        _signs.Set(signs);
    }

    /// <summary>The heat pipe of each reactor that has one: to the nearest room it warms. Under whatever stands in its way it runs in the ground.</summary>
    void Pipes(ColonySnapshot s, GameData data)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        bool any = false; var collars = new List<Transform3D>();
        var warmed = s.Volumes.Where(v => v.Piped).Select(v => v.BuildingId).ToHashSet();
        foreach (var r in s.Buildings.Where(b => b.Work == null && b.Radiator is { PipeM: > 0 }))
        {
            if (s.Buildings.Where(b => b.Site == r.Site && warmed.Contains(b.Id)).MinBy(b => Gap(b, r) + (LockLayer.Shut(data.Buildings[b.Kind]) ? 1000 : 0)) is not { } room) continue;   // as the cable: not where the suits step out
            var others = s.Buildings.Where(b => b.Site == r.Site && b != r && b != room).ToList();
            var (way, _) = Way(r, room, others, PipeAsideM);
            var boxes = others.Select(b => b.Box.Grow(0.3)).ToList();
            var at = way.Select(p => { bool under = boxes.Exists(o => o.Holds(p.X, p.Y)); return new Vector3((float)p.X, OnLand.At(p.X, p.Y) + (under ? -0.5f : PipeUpM), (float)-p.Y); }).ToList();
            if (at.Count < 2) continue;
            any = true;
            Along.AddRange(way);
            Vector3[] Ring(int k)
            {
                var along = (at[Math.Min(k + 1, at.Count - 1)] - at[Math.Max(k - 1, 0)]).Normalized();
                var side = along.Cross(Vector3.Up).Normalized(); var up = side.Cross(along);
                return Enumerable.Range(0, PipeSides).Select(i => { float a = Mathf.Tau * i / PipeSides; return side * Mathf.Cos(a) + up * Mathf.Sin(a); }).ToArray();
            }
            var last = Ring(0);
            for (int k = 1; k < at.Count; k++)
            {
                var ring = Ring(k);
                for (int i = 0; i < PipeSides; i++)
                {
                    int j = (i + 1) % PipeSides;
                    void V(int of, Vector3 n) { st.SetNormal(n); st.AddVertex(at[of] + n * PipeM); }
                    V(k - 1, last[i]); V(k, ring[j]); V(k, ring[i]); V(k - 1, last[i]); V(k - 1, last[j]); V(k, ring[j]);
                }
                last = ring;
                if (k % CollarEvery == 3)
                {
                    var along = (at[k] - at[k - 1]).Normalized(); var side = along.Cross(Vector3.Up).Normalized();
                    collars.Add(new Transform3D(new Basis(side, along, side.Cross(along)), at[k]));
                }
            }
        }
        _pipe.Mesh = any ? st.Commit() : null;
        Fill(_collars, collars);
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

    const double BoxRoomM = 0.5;

    /// <summary>Where a cable from (ax, ay) ends on a room's wall: at (x, y), or if something is docked there on the nearest free piece of wall it reaches without crossing anything.</summary>
    static (double X, double Y) FreeWall(BuildingSnap room, List<TurnedBox> others, double ax, double ay, double x, double y)
    {
        if (!others.Exists(o => o.Holds(x, y))) return (x, y);
        var (best, at) = (double.MaxValue, (x, y));
        var inner = room.Box.Grow(-0.1);
        foreach (var (px, py, _, _) in Round(room.Box, 0.01, 0.7))
        {
            if (inner.Crosses(ax, ay, px, py) || others.Exists(o => o.Holds(px, py))) continue;
            double far = Math.Sqrt((px - ax) * (px - ax) + (py - ay) * (py - ay)) + (others.Exists(o => o.Crosses(ax, ay, px, py)) ? 100 : 0);
            if (far < best) (best, at) = (far, (px, py));
        }
        return at;
    }

    static double Gap(BuildingSnap a, BuildingSnap b) => a.Box.GapTo(b.Box).Gap;

    /// <summary>The way of a line between the walls of two buildings that face each other, a point a metre, round the rocks and with a little slack; asideM: so far beside where the cable runs. And where it ends.</summary>
    static (List<(double X, double Y)> Way, (double X, double Y) End) Way(BuildingSnap a, BuildingSnap b, IEnumerable<BuildingSnap> others, double asideM = 0)
    {
        var none = new List<(double X, double Y)>();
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
            if (far < 0.1) return (none, (b.X, b.Y));
            (mx, my) = (mx / far, my / far);
            double from = Math.Min(far / 2, a.Box.Wall(mx, my)), to = Math.Max(far / 2, far - b.Box.Wall(mx, my));
            (ax, ay, bx, by) = (a.X + mx * from, a.Y + my * from, a.X + mx * to, a.Y + my * to);
        }
        if (b.Indoor) (bx, by) = FreeWall(b, others.Where(o => o != a && o != b).Select(o => o.Box.Grow(BoxRoomM)).ToList(), ax, ay, bx, by);
        double dx = bx - ax, dy = by - ay, len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 0.1) return (none, (bx, by));
        double nx = -dy / len, ny = dx / len, slack = Math.Min(1.2, len * 0.03);
        int n = Math.Max(1, (int)Math.Ceiling(len / CableStepM));
        // round the rocks in its way, on the side it already passes them: how far along each lies, how far out it has to go, over what stretch
        var rocks = new List<(double Along, double Out, double Half)>();
        foreach (var (rx, ry, r) in OnLand.RocksIn(Math.Min(ax, bx) - 9, Math.Min(ay, by) - 9, Math.Max(ax, bx) + 9, Math.Max(ay, by) + 9))
        {
            if (r < (asideM > 0 ? 0.15 : 0.3)) continue;   // it lies over a small stone
            double along = (rx - ax) * dx / len + (ry - ay) * dy / len, side = (rx - ax) * nx + (ry - ay) * ny - Slack(along / len) - asideM, room = r + 0.5;
            if (along > 0 && along < len && Math.Abs(side) < room) rocks.Add((along, side > 0 ? side - room : side + room, 2.5 * room));
        }
        double Slack(double t) => slack * Math.Sin(t * Math.PI) * Math.Sin(t * len / 9 + ax);
        (double X, double Y) At(int k)
        {
            double t = k / (double)n, off = Slack(t), most = 0;
            foreach (var (along, way, half) in rocks)
                if (Math.Abs(t * len - along) / half is var u && u < 1 && way * Math.Pow(1 - u * u, 2) is var push && Math.Abs(push) > Math.Abs(most)) most = push;
            off += (most + asideM) * Math.Min(1, Math.Min(t, 1 - t) * len / (1 + 3 * asideM));   // it still ends at the walls
            return (ax + dx * t + nx * off, ay + dy * t + ny * off);
        }
        for (int k = 0; k <= n; k++) none.Add(At(k));
        return (none, (bx, by));
    }

    /// <summary>One cable along that way. Where it ends.</summary>
    (double X, double Y) Lay(SurfaceTool st, BuildingSnap a, BuildingSnap b, IEnumerable<BuildingSnap> others)
    {
        var (way, end) = Way(a, b, others);
        static Vector3 On((double X, double Y) p, double ox, double oy, float up) => new((float)(p.X + ox), OnLand.At(p.X + ox, p.Y + oy) + up, (float)-(p.Y + oy));
        for (int k = 0; k + 1 < way.Count; k++)
        {
            var (p, q) = (way[k], way[k + 1]);
            double len = Math.Max(1e-6, Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y))), nx = -(q.Y - p.Y) / len, ny = (q.X - p.X) / len;
            Along.Add(p);
            // a low ridge: up one side, down the other
            foreach (double side in new[] { 1.0, -1.0 })
            {
                double ox = nx * CableHalfM * side, oy = ny * CableHalfM * side;
                Vector3 e0 = On(p, ox, oy, 0), e1 = On(q, ox, oy, 0), t0 = On(p, 0, 0, 0.13f), t1 = On(q, 0, 0, 0.13f);
                if (side > 0) { st.AddVertex(e0); st.AddVertex(e1); st.AddVertex(t1); st.AddVertex(e0); st.AddVertex(t1); st.AddVertex(t0); }
                else { st.AddVertex(e0); st.AddVertex(t1); st.AddVertex(e1); st.AddVertex(e0); st.AddVertex(t0); st.AddVertex(t1); }
            }
        }
        return end;
    }

    /// <summary>Posts round the ground a reactor keeps for itself; where two of those meet, one fence round both. Each reactor has one sign
    /// that warns of something else (Ivo, 2026-12-23: "BEWARE TRIANGLE!").</summary>
    void Fence(ColonySnapshot s, GameData data, List<(Transform3D, SignFace)> signs)
    {
        var fenced = s.Buildings.Where(b => data.Buildings[b.Kind] is { IsPowerSource: true } d && d.Clearance.Row != null && d.Clearance.All >= FencedM)
            .Select(b => (B: b, Ring: data.Buildings[b.Kind].Clearance.All - PostInsideM)).ToList();
        var posts = new List<Transform3D>();
        foreach (var (b, ring) in fenced)
        {
            var own = new List<(Transform3D At, double Seen)>();
            foreach (var (x, y, nx, ny) in Round(b.Box, ring, PostEveryM))
            {
                if (fenced.Any(o => o.B != b && o.B.Box.Away(x, y) < o.Ring - 0.1)) continue;
                if (s.Buildings.Any(o => o.Box.Holds(x, y, 0.5))) continue;
                var at = new Transform3D(new Basis(Vector3.Up, (float)Math.Atan2(nx, -ny)), new Vector3((float)x, OnLand.At(x, y), (float)-y));
                posts.Add(at.TranslatedLocal(new Vector3(0, PostTallM / 2, 0)));
                own.Add((at.TranslatedLocal(new Vector3(0, SignMidM, (PostM + SignBoards.Thick) / 2)), -nx - ny));
            }
            // the odd one out: next to the sign that looks most squarely at the usual view (from the south-west), to be found rather than met first
            int odd = own.Count < 2 ? -1 : Enumerable.Range(0, own.Count).OrderByDescending(i => own[i].Seen).ElementAt(1);
            var keepOut = new SignFace(SignKind.Reactor, (int)Math.Round(data.Buildings[b.Kind].Clearance.All));
            for (int i = 0; i < own.Count; i++) signs.Add((own[i].At, i == odd ? new SignFace(SignKind.Triangle) : keepOut));
        }
        Fill(_posts, posts);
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
