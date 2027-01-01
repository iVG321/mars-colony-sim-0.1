using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.View;

/// <summary>
/// The ground as it stands now, for everything the view puts on it: the map with the pads levelled so far (World/Land.cs). A site's pad
/// comes in as its levelling goes (in a few steps, so the ground is redrawn a handful of times, not every tick). One ground for the terrain
/// mesh, the colonists, the vehicles, the marks and the mouse, so nothing floats or sinks and a click lands where it looks.
/// </summary>
public static class OnLand
{
    const int Steps = 6;   // how many times a site's ground is redrawn while it is levelled
    static WorldMap? _map;
    static int _layout = -1;
    static bool _levelling;
    static Dictionary<string, LevelPad> _pads = new(StringComparer.Ordinal);

    public static Land? Now { get; private set; }

    /// <summary>The ground's height under a sim point (m); 0 with no map.</summary>
    public static float At(double x, double y) => Now == null ? 0 : (float)Now.HeightAt(x, y);

    /// <summary>The boulders and outcrops still standing in a box of sim metres: (x, y, radius).</summary>
    public static IEnumerable<(double X, double Y, double R)> RocksIn(double x0, double y0, double x1, double y1)
    {
        if (Now is not { } land) yield break;
        foreach (var (x, y, d) in land.Map.RocksIn(x0, y0, x1, y1)) if (!land.Levelled(x, y)) yield return (x, y, d / 2);
        foreach (var o in land.Map.Terrain.Ground.Outcrops)
            if (land.Map.SimX(o.X) is var x && land.Map.SimY(o.Y) is var y && x + o.RadiusM > x0 && x - o.RadiusM < x1 && y + o.RadiusM > y0 && y - o.RadiusM < y1) yield return (x, y, 1.1 * o.RadiusM);
    }

    /// <summary>The vehicles' pads with their lanes; a new array when the layout changes, never written after.</summary>
    public static TurnedBox[] Lanes { get; private set; } = [];

    public static void Clear() { Now = null; Lanes = []; _map = null; _layout = -1; _levelling = false; _pads = new(StringComparer.Ordinal); }

    /// <summary>Takes a snapshot's pads; the boxes of the ones that changed (sim metres), or null when the ground is as it was.</summary>
    /// <param name="lane">Is this kind of building mostly open lane (a vehicle's pad)? Its ground is only shown as turned where soil was really moved.</param>
    public static List<LevelPad>? Take(ColonySnapshot s, WorldMap map, Func<string, bool> lane)
    {
        if (map == _map && s.LayoutVersion == _layout && !_levelling) return null;
        (_map, _layout, _levelling) = (map, s.LayoutVersion, false);
        Lanes = s.Buildings.Where(b => lane(b.Kind)).Select(b => b.Box).ToArray();
        var pads = new Dictionary<string, LevelPad>(StringComparer.Ordinal);
        var f = map.Flat;
        foreach (var b in s.Buildings)
        {
            double share = LevelledShare(b);
            if (share < 1) _levelling = true;
            if (b.Z == 0 && b.X - b.HalfX >= f.X0 && b.X + b.HalfX <= f.X1 && b.Y - b.HalfY >= f.Y0 && b.Y + b.HalfY <= f.Y1) continue;
            pads[b.Id] = LevelPad.Under(b.Box, b.Z) with { Share = Math.Floor(share * Steps) / Steps };
        }
        for (int k = 0; k < s.OldPads.Count; k++) pads["old:" + k] = s.OldPads[k];
        var changed = new List<LevelPad>();
        foreach (var (id, p) in pads) if (!_pads.TryGetValue(id, out var had) || had != p) changed.Add(p);
        foreach (var (id, p) in _pads) if (!pads.ContainsKey(id)) changed.Add(p);
        if (changed.Count == 0 && Now != null) return null;
        _pads = pads;
        Now = new Land(map, s.OldPads.Concat(pads.Where(p => !p.Key.StartsWith("old:", StringComparison.Ordinal)).Select(p => p.Value)));
        return changed;
    }

    /// <summary>How far a building's ground is levelled: 1 when done (or none was needed).</summary>
    public static double LevelledShare(BuildingSnap b) => b.Work is { Down: false } w ? w.Level : 1;

    /// <summary>Where a ray meets the ground (scene metres), or null: it steps down by what the gap to the ground allows, then halves in.</summary>
    public static Vector3? Hit(Vector3 from, Vector3 dir)
    {
        if (dir.Y > -1e-3f) return null;
        if (Now == null) return from + dir * (-from.Y / dir.Y);
        float side = Mathf.Sqrt(dir.X * dir.X + dir.Z * dir.Z), fall = -dir.Y + side;   // ground no steeper than 45 deg cannot be stepped over
        float t = 0, last = 0;
        for (int k = 0; k < 400; k++)
        {
            var p = from + dir * t;
            float gap = p.Y - At(p.X, -p.Z);
            if (gap <= 0.01f) break;
            last = t;
            t += Mathf.Max(0.05f, gap / fall);
        }
        for (int k = 0; k < 12 && t - last > 0.01f; k++)
        {
            float mid = (t + last) / 2;
            var p = from + dir * mid;
            if (p.Y > At(p.X, -p.Z)) last = mid; else t = mid;
        }
        return from + dir * t;
    }

    public static Vector3? Hit(Camera3D cam, Vector2 screen) => Hit(cam.ProjectRayOrigin(screen), cam.ProjectRayNormal(screen));

    /// <summary>A frame round a building's shape, bar width t, laid on the ground: it turns with the building and goes up and down with the land.</summary>
    public static ArrayMesh Frame(TurnedBox box, float t, float lift = 0.08f) => Frames(new[] { box }, t, lift);

    /// <summary>The same round many boxes, in one mesh.</summary>
    public static ArrayMesh Frames(IEnumerable<TurnedBox> boxes, float t, float lift = 0.08f)
    {
        var at = new List<Vector3>();
        foreach (var box in boxes) Frame(at, box, t, lift);
        return Mesh(at);
    }

    /// <summary>These triangles as a mesh.</summary>
    public static ArrayMesh Mesh(List<Vector3> at)
    {
        var mesh = new ArrayMesh();
        if (at.Count == 0) return mesh;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = at.ToArray();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    public static void Frame(List<Vector3> at, TurnedBox box, float t, float lift)
    {
        Vector3 On(double lx, double ly) { var (px, py) = box.World(lx, ly); return new((float)px, At(px, py) + lift, (float)-py); }
        void Side(double ax, double ay, double bx, double by, double ox, double oy)   // from a to b in the box's frame, t wide toward (ox, oy)
        {
            int n = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(bx - ax), Math.Abs(by - ay)) / 2));
            for (int k = 0; k < n; k++)
            {
                double f0 = k / (double)n, f1 = (k + 1) / (double)n;
                double x0 = ax + (bx - ax) * f0, y0 = ay + (by - ay) * f0, x1 = ax + (bx - ax) * f1, y1 = ay + (by - ay) * f1;
                Vector3 a = On(x0, y0), b = On(x1, y1), c = On(x1 + ox * t, y1 + oy * t), d = On(x0 + ox * t, y0 + oy * t);
                at.Add(a); at.Add(b); at.Add(c);
                at.Add(a); at.Add(c); at.Add(d);
            }
        }
        double hx = box.Hx, hy = box.Hy, w = hx + t, h = hy + t;
        Side(-w, hy, w, hy, 0, 1);
        Side(-w, -h, w, -h, 0, 1);
        Side(-w, -hy, -w, hy, 1, 0);
        Side(hx, -hy, hx, hy, 1, 0);
    }
}
