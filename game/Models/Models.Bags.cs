using MarsColony.Data;

namespace MarsColony.View.Models;

/// <summary>
/// The sacks of regolith bags (data/upgrades.json, look "bags"; sizes and cloth in data/bags.json): heavy flat sacks on a room's roof, laid like bricks: straight rows of one size, each half a sack over from the one under it.
/// None on the walls: there the dug soil lies against them (View/Banks.cs). The roof they follow is in the data: a box (half_x, half_z, lie: how far the roof lies in from the
/// wall; decks and step for one that has grown), a barrel along x (barrel_r, axis_y, from_x, to_x, sacks_from: the height they start at) or a drum (drum_r, top, cap: how much higher its
/// middle is). What they leave free is seen from the building's own model: no sack lies over a window or on anything that stands out of the roof further than a rib.
/// Every sack carries its place and its turn in the laying: bags.gdshader puts them down one by one. They go with the roof.
/// </summary>
public static partial class Models
{
    const float RibM = 0.17f, LeastBagM = 0.3f, Pressed = 0.6f;

    /// <summary>Sacks sewn into one mesh, close by or plain for further off. Used for a roof and for the few at a bank's foot.</summary>
    public sealed class SackPile(int seed)
    {
        /// <summary>At: its middle. Face: x along it, y up out of the pile, z across. Curve: one over the radius of what it is draped over, across it; Hang: how far its +z side sags.</summary>
        public readonly record struct Sack(Vector3 At, Basis Face, float Long, float Wide, float High, float Curve, float Hang, float Turn);
        public readonly List<Sack> Sacks = new();
        readonly Random _rng = new(seed);
        float Off(float by) => 1 + by * (2 * _rng.NextSingle() - 1);

        /// <summary>One sack, a little bigger or smaller and a little askew.</summary>
        public void Lay(Vector3 at, Vector3 along, Vector3 up, float len, float wide, float turn, float curve = 0, float hang = 0, float pressed = 1)
        {
            var q = BagRules.Book.Sack;
            var face = new Basis(along, up, along.Cross(up).Normalized());
            face = new Basis(up, q.Turn * (2 * _rng.NextSingle() - 1)) * new Basis(face.Z, 0.05f * (2 * _rng.NextSingle() - 1)) * face;
            Sacks.Add(new Sack(at, face, len * 1.07f * Off(0.6f * q.Uneven), wide * 1.10f * Off(q.Uneven), q.HighM * pressed * Off(q.Uneven), curve, hang * Off(0.5f), turn + 0.12f * _rng.NextSingle()));
        }

        /// <summary>One sack as points (u along it and v across, -1 to 1; how high, of half its height; how much light gets there) and the triangles between them.</summary>
        sealed record Shape((float U, float V, float Up, float Lit)[] At, int[] Tris);

        // close by: a pillow, flat on top, thin where its ends are sewn and squashed upright along its sides, with a foot drawn in under it
        static readonly Shape Close = Pillow([-1, -0.92f, -0.70f, -0.28f, 0.28f, 0.70f, 0.92f, 1], [-1, -0.80f, 0, 0.80f, 1]);
        // further off: a slab with its top edges broken
        static readonly Shape Plain = Slab();

        static Shape Pillow(float[] us, float[] vs)
        {
            int nu = us.Length, nv = vs.Length; var at = new List<(float, float, float, float)>(); var tris = new List<int>();
            foreach (float v in vs) foreach (float u in us)
            {
                bool rim = Mathf.Abs(u) == 1 || Mathf.Abs(v) == 1;
                float end = Mathf.Sqrt(1 - Mathf.Pow(Mathf.Abs(u), 3.2f)), side = Mathf.Sqrt(1 - v * v * v * v), low = -0.45f * Mathf.Pow(u, 6);
                // the ends are drawn in between two ears and hang a little, the sides belly out between them
                at.Add((u * (0.965f + 0.035f * v * v), v * (1 - 0.06f * Mathf.Pow(u, 6)), rim ? low : Mathf.Max(low, end * side + 0.5f * low), rim ? 0.36f : 0.55f + 0.45f * end * side));
            }
            void Quad(int a, int b, int c, int d) => tris.AddRange([a, b, c, b, d, c]);
            for (int v = 0; v + 1 < nv; v++) for (int u = 0; u + 1 < nu; u++) Quad(v * nu + u, v * nu + u + 1, (v + 1) * nu + u, (v + 1) * nu + u + 1);
            // its rim, once round, and the foot under it
            var rim_ = new List<int>();
            for (int u = 0; u < nu; u++) rim_.Add(u);
            for (int v = 1; v < nv; v++) rim_.Add(v * nu + nu - 1);
            for (int u = nu - 2; u >= 0; u--) rim_.Add((nv - 1) * nu + u);
            for (int v = nv - 2; v > 0; v--) rim_.Add(v * nu);
            int foot = at.Count;
            foreach (int r in rim_) { var (u, v, _, _) = at[r]; at.Add((u * 0.93f, v * 0.88f, Mathf.Abs(u) > 0.94f ? -0.80f : -0.98f, 0.12f)); }
            for (int i = 0; i < rim_.Count; i++) { int j = (i + 1) % rim_.Count; Quad(foot + i, foot + j, rim_[i], rim_[j]); }
            return new Shape(at.ToArray(), tris.ToArray());
        }

        static Shape Slab()
        {
            var at = new List<(float, float, float, float)>(); var tris = new List<int>();
            foreach (var (wide, up, lit) in new[] { (0.95f, -0.95f, 0.25f), (1.0f, 0.10f, 0.75f), (0.82f, 0.88f, 1f) })
                foreach (var (u, v) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) at.Add((u * Mathf.Lerp(1, wide, 0.6f), v * wide, up, lit));
            for (int r = 0; r < 2; r++) for (int i = 0; i < 4; i++) { int a = r * 4 + i, b = r * 4 + (i + 1) % 4; tris.AddRange([a, b, a + 4, b, b + 4, a + 4]); }
            tris.AddRange([8, 9, 11, 9, 10, 11]);
            return new Shape(at.ToArray(), tris.ToArray());
        }

        public ArrayMesh Sew(bool detail)
        {
            var q = BagRules.Book;
            var shape = detail ? Close : Plain; int own_ = shape.At.Length;
            var sacks = Sacks.OrderBy(s => s.Turn).ToArray();
            var rng = new Random(seed + 7);
            int count = sacks.Length * own_, e = 0;
            var pos = new Vector3[count]; var nrm = new Vector3[count]; var col = new Color[count]; var uv = new Vector2[count]; var own = new float[count * 4];
            var idx = new int[sacks.Length * shape.Tris.Length];
            float whole = q.Cloth.Sum(c => c.Share);
            for (int k = 0; k < sacks.Length; k++)
            {
                var s = sacks[k];
                float pick = rng.NextSingle() * whole; var tone = q.Cloth[^1].Rgb;
                foreach (var (share, rgb) in q.Cloth) { if (pick < share) { tone = rgb; break; } pick -= share; }
                tone = tone.Lerp(q.Cloth[0].Rgb, 0.4f * rng.NextSingle()).Darkened(0.14f * rng.NextSingle());
                int first = k * own_; float bulge = rng.NextSingle() * Mathf.Tau, skew = 0.3f * q.Sack.Uneven * (rng.NextSingle() - 0.5f);
                void Point(int at, float u, float v, float up, float lit)
                {
                    // it hangs over what it lies on, and its free side sags; settled a little differently each
                    float end = Mathf.Abs(u), side = Mathf.Max(0, v);
                    float x = u * s.Long / 2, z = (v + skew * u) * s.Wide / 2;
                    float y = up * s.High / 2 + 0.010f * Mathf.Sin(3.1f * u + 2.3f * v + bulge) * Mathf.Max(0, up);
                    y -= 0.5f * z * z * s.Curve + s.Hang * side * side + 0.25f * s.Hang * end * end;
                    pos[at] = s.At + s.Face * new Vector3(x, y, z);
                    uv[at] = new Vector2(x / s.Long, z + y);
                    col[at] = tone with { A = lit };
                    own[at * 4] = s.At.X; own[at * 4 + 1] = s.At.Y; own[at * 4 + 2] = s.At.Z; own[at * 4 + 3] = (k + 0.5f) / sacks.Length;
                }
                for (int i = 0; i < own_; i++) { var (u, v, up, lit) = shape.At[i]; Point(first + i, u, v, up, lit); }
                for (int t = 0; t < shape.Tris.Length; t += 3)
                {
                    int x = idx[e++] = first + shape.Tris[t], y = idx[e++] = first + shape.Tris[t + 1], z = idx[e++] = first + shape.Tris[t + 2];
                    var n = (pos[z] - pos[x]).Cross(pos[y] - pos[x]);
                    nrm[x] += n; nrm[y] += n; nrm[z] += n;
                }
            }
            for (int i = 0; i < count; i++) nrm[i] = nrm[i].Normalized();
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Godot.Mesh.ArrayType.Max);
            arrays[(int)Godot.Mesh.ArrayType.Vertex] = pos; arrays[(int)Godot.Mesh.ArrayType.Normal] = nrm; arrays[(int)Godot.Mesh.ArrayType.Color] = col; arrays[(int)Godot.Mesh.ArrayType.TexUV] = uv;
            arrays[(int)Godot.Mesh.ArrayType.Custom0] = own; arrays[(int)Godot.Mesh.ArrayType.Index] = idx;
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays, flags: (Godot.Mesh.ArrayFormat)((long)Godot.Mesh.ArrayCustomFormat.RgbaFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom0Shift));
            return mesh;
        }
    }

    /// <summary>The sacks of one roof, kept clear of what stands on it.</summary>
    sealed class RoofStack(Func<Model> host)
    {
        public readonly SackPile Pile = new(24);
        // the building's own triangles by where they are, in cubes of CellM, so a sack only looks at what is around it
        const float CellM = 0.8f;
        Dictionary<Vector3I, List<(Vector3 A, Vector3 B, Vector3 C, bool Window)>>? _tris;
        static Vector3I Cell(Vector3 p) => new(Mathf.FloorToInt(p.X / CellM), Mathf.FloorToInt(p.Y / CellM), Mathf.FloorToInt(p.Z / CellM));

        Dictionary<Vector3I, List<(Vector3 A, Vector3 B, Vector3 C, bool Window)>> Hull()
        {
            if (_tris != null) return _tris;
            _tris = new();
            foreach (var part in host().Parts)
            {
                if (part.Room != null || part.CutWall || part.OpenSite || !UpgradeLayer.Shows(part, false)) continue;
                for (int s = 0; s < part.Mesh.GetSurfaceCount(); s++)
                {
                    var a = part.Mesh.SurfaceGetArrays(s);
                    var v = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var idx = a[(int)Mesh.ArrayType.Index].AsInt32Array();
                    int n = idx.Length > 0 ? idx.Length : v.Length;
                    for (int i = 0; i < v.Length; i++) v[i] = part.At * v[i];
                    for (int i = 0; i + 2 < n; i += 3)
                    {
                        Vector3 p = v[idx.Length > 0 ? idx[i] : i], q = v[idx.Length > 0 ? idx[i + 1] : i + 1], r = v[idx.Length > 0 ? idx[i + 2] : i + 2];
                        Vector3I lo = Cell(p.Min(q).Min(r)), hi = Cell(p.Max(q).Max(r));
                        for (int x = lo.X; x <= hi.X; x++) for (int y = lo.Y; y <= hi.Y; y++) for (int z = lo.Z; z <= hi.Z; z++)
                        {
                            var at = new Vector3I(x, y, z);
                            if (!_tris.TryGetValue(at, out var here)) _tris[at] = here = new();
                            here.Add((p, q, r, part.Layer == PartLayer.Window));
                        }
                    }
                }
            }
            return _tris;
        }

        /// <summary>Is there room on the hull at a place, its outside looking along o, for something this long, wide and thick, from this high over it?</summary>
        bool Clear(Vector3 at, Vector3 along, Vector3 o, float len, float wide, float over, float thick)
        {
            var across = along.Cross(o).Normalized();
            var hull = Hull();
            Vector3 mid = at + o * (over + thick) / 2, reach = along.Abs() * len * 0.46f + across.Abs() * wide * 0.45f + o.Abs() * ((over + thick) / 2 + 0.5f);
            Vector3I lo = Cell(mid - reach), hi = Cell(mid + reach);
            float least = Mathf.Max(RibM, over);
            for (int x = lo.X; x <= hi.X; x++) for (int y = lo.Y; y <= hi.Y; y++) for (int z = lo.Z; z <= hi.Z; z++)
            if (hull.TryGetValue(new Vector3I(x, y, z), out var near)) foreach (var (a, b, c, window) in near)
            {
                Vector3 p = a - at, q = b - at, r = c - at;
                float w0 = Mathf.Min(p.Dot(o), Mathf.Min(q.Dot(o), r.Dot(o))), w1 = Mathf.Max(p.Dot(o), Mathf.Max(q.Dot(o), r.Dot(o)));
                if (window ? w1 < -0.4f || w0 > over + thick : w1 < least || w0 > over + thick - 0.03f) continue;
                float u0 = Mathf.Min(p.Dot(along), Mathf.Min(q.Dot(along), r.Dot(along))), u1 = Mathf.Max(p.Dot(along), Mathf.Max(q.Dot(along), r.Dot(along)));
                if (u1 < -len * 0.46f || u0 > len * 0.46f) continue;
                float v0 = Mathf.Min(p.Dot(across), Mathf.Min(q.Dot(across), r.Dot(across))), v1 = Mathf.Max(p.Dot(across), Mathf.Max(q.Dot(across), r.Dot(across)));
                if (v1 < -wide * 0.45f || v0 > wide * 0.45f) continue;
                // a long slanted piece (a solar panel) is near more than it is in the way of: what of it is really in there
                _cut.Clear();
                foreach (var e in (ReadOnlySpan<Vector3>)[p, q, r]) _cut.Add(new Vector3(e.Dot(along), e.Dot(o), e.Dot(across)));
                Keep(0, len * 0.46f, 1); Keep(0, -len * 0.46f, -1); Keep(2, wide * 0.45f, 1); Keep(2, -wide * 0.45f, -1);
                Keep(1, over + thick - (window ? 0 : 0.03f), 1); Keep(1, window ? -0.4f : least, -1);
                if (_cut.Count > 0) return false;
            }
            return true;
        }

        List<Vector3> _cut = new(), _rest = new();
        /// <summary>Of the piece being cut, what lies on one side of a plane.</summary>
        void Keep(int axis, float at, int side)
        {
            _rest.Clear();
            for (int i = 0; i < _cut.Count; i++)
            {
                Vector3 a = _cut[i], b = _cut[(i + 1) % _cut.Count]; float da = side * (at - a[axis]), db = side * (at - b[axis]);
                if (da >= 0) _rest.Add(a);
                if (da >= 0 != db >= 0) _rest.Add(a.Lerp(b, da / (da - db)));
            }
            (_cut, _rest) = (_rest, _cut);
        }

        /// <summary>A sack lying over the hull at a place, so far above it; where something is in its way, a short one either side of it, if there is room. low: under a pipe or a panel's edge
        /// one still goes in, on the hull and pressed flat.</summary>
        public void Put(Vector3 at, Vector3 along, Vector3 o, float len, float wide, float over, float turn, float curve = 0, bool low = true)
        {
            float high = BagRules.Book.Sack.HighM;
            if (Clear(at, along, o, len, wide, over, high)) Pile.Lay(at + o * (over + high / 2), along, o, len, wide, turn, curve);
            else if (low && Clear(at, along, o, len, wide, 0, high * Pressed)) Pile.Lay(at + o * high * Pressed / 2, along, o, len, wide, turn, curve, 0, Pressed);
            else if (len >= 2 * LeastBagM) foreach (float f in Sides) Put(at + along * f * len / 4, along, o, len / 2, wide, over, turn, curve, low);
        }

        /// <summary>One row from one end to the other: whole sacks, and a half one at the ends of every other row, so that no joint lies over a joint. lay: a sack at its middle (from the row's), so long.</summary>
        public static void Row(float half, int row, Action<float, float> lay)
        {
            if (half < 0.2f) return;
            int n = Math.Max(1, (int)Mathf.Round(2 * half / BagRules.Book.Sack.LongM)); float len = 2 * half / n;
            if (row % 2 == 0) for (int i = 0; i < n; i++) lay(-half + (i + 0.5f) * len, len);
            else
            {
                lay(-(half - len / 4), len / 2);
                for (int i = 0; i + 1 < n; i++) lay(-half + (i + 1) * len, len);
                lay(half - len / 4, len / 2);
            }
        }

        /// <summary>A sack in a course at the roof's edge: flat on the one under it, its outer side free. out: the way out, hull: the hull there and the way it looks, for what is in its way.</summary>
        public void Edge(Vector3 at, Vector3 along, Vector3 out_, Vector3 hull, Vector3 looks, float len, float turn)
        {
            var q = BagRules.Book.Sack;
            if (Clear(hull, along, looks, len, q.HighM, 0, Mathf.Max(q.WideM * 0.7f, (at - hull).Dot(looks) + q.WideM / 2))) Pile.Lay(at, along, Vector3.Up, len, q.WideM, turn, 0, q.SagM);
            else if (len >= 2 * LeastBagM) foreach (float f in Sides) Edge(at + along * f * len / 4, along, out_, hull + along * f * len / 4, looks, len / 2, turn);
        }
    }

    /// <summary>The bags on this kind of building's roof.</summary>
    static UpgradeModel BagsOn(UpgradeDef u, BuildingDef on, float h, Func<Model> host)
    {
        var at = u.Look.On[on.Id];
        float N(string key, float or = 0) => at.TryGetValue(key, out double v) ? (float)v : or;
        var q = BagRules.Book.Sack;
        float step = q.HighM * (1 - q.Squash);
        var s = new RoofStack(host);
        Vector3 up = Vector3.Up, x = Vector3.Right, z = Vector3.Back;
        if (N("barrel_r") is var r and > 0)
        {
            // a low upright wall of flat courses along each side, and over it and the barrel's back rows from side to side in one shallow arch, its first ones the wall's coping
            float axis = N("axis_y"), from = N("from_x"), to = N("to_x"), mid = (from + to) / 2, half = (to - from) / 2, y0 = N("sacks_from") + q.HighM / 2;
            float foot = Mathf.Sqrt(r * r - (y0 - axis) * (y0 - axis)) + q.WideM * 0.2f;
            for (int k = 0; k < q.Side; k++)
            {
                float y = y0 + step * k, zz = foot - q.SetInM * k, a = Mathf.Asin(Mathf.Clamp((y - axis) / r, 0, 1)); int turn = k;
                foreach (float f in Sides)
                {
                    float side = f;
                    RoofStack.Row(half, k, (px, len) => s.Edge(new Vector3(mid + px, y, side * zz), x * side, z * side, new Vector3(mid + px, y, side * r * Mathf.Cos(a)), new Vector3(0, Mathf.Sin(a), side * Mathf.Cos(a)), len, turn));
                }
            }
            float lip = foot - q.SetInM * q.Side + q.WideM / 2, low = y0 + step * q.Side - q.HighM / 2, rise = axis + r + 0.03f - low;
            float arch = (lip * lip + rise * rise) / (2 * rise), whole = 2 * Mathf.Asin(lip / arch);
            int over = Math.Max(1, 2 * (int)Mathf.Round((whole * arch / q.WideM - 1) / 2) + 1);   // an odd number: both sides then break joint with their wall
            for (int i = 0; i < over; i++)
            {
                float b = ((i + 0.5f) / over - 0.5f) * whole; var o = new Vector3(0, Mathf.Cos(b), Mathf.Sin(b));
                var on_ = new Vector3(0, low + rise - arch - axis, 0) + o * arch;   // from the barrel's axis
                float away = on_.Dot(o), off = away - Mathf.Sqrt(Mathf.Max(0, away * away - on_.LengthSquared() + r * r));
                var hull = on_ - o * off + up * axis; float turn = q.Side + 4 - Mathf.Abs(i - (over - 1) / 2f) * 0.3f;
                RoofStack.Row(half, q.Side + i, (px, len) => s.Put(hull + x * (mid + px), x, o, len, whole * arch / over, off, turn, 1 / arch));
                // the arch stands off the barrel's shoulders: at both ends something lies under it, or one could look in
                if (off > q.HighM * 0.4f) foreach (float f in Sides) s.Put(hull + x * (mid + f * (half - q.LongM * 0.5f)), x, o, q.LongM, whole * arch / over, 0, q.Side, 1 / r);
            }
        }
        else if (N("drum_r") is var dr and > 0)
        {
            float top = Mathf.Max(h, N("top")), cap = N("cap"), mid = dr * 0.46f;
            void Ring(float rad, int row, Action<Vector3, Vector3, float> lay)
            {
                int n = Math.Max(5, (int)Mathf.Round(Mathf.Tau * rad / q.LongM)); float len = Mathf.Tau * rad / n;
                for (int i = 0; i < n; i++) { float b = Mathf.Tau * (i + (row % 2) * 0.5f) / n; Vector3 o = new(Mathf.Cos(b), 0, Mathf.Sin(b)); lay(o, o.Cross(up), len); }
            }
            float Dome(float rad) => rad < mid ? top + cap : top + cap * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((rad - mid) / (dr - mid), 2)));
            for (int k = 0; k < q.Edge; k++)
            {
                float rad = dr - q.WideM * 0.40f - 0.07f * k, high = top + 0.10f + step * k; int turn = k;
                Ring(rad, k, (o, along, len) => s.Edge(o * rad + up * high, along, o, o * (rad + 0.05f) + up * high, (o + up * 0.6f).Normalized(), len, turn));
            }
            int row = q.Edge;
            for (float rad = dr - q.WideM * 1.15f; rad > 0.25f; rad -= q.WideM * 0.9f, row++)
            {
                float slope = (Dome(rad + 0.1f) - Dome(rad - 0.1f)) / 0.2f, high = Dome(rad), rr = rad; int turn = row;
                Ring(rad, row, (o, along, len) => s.Put(o * rr + up * high, along, (up - o * slope).Normalized(), len, q.WideM, 0.06f, turn, -slope > 0.2f ? 0.3f : 0));
            }
        }
        else
        {
            int decks = Math.Max(1, (int)N("decks", 1));
            float top = Mathf.Max(h, N("top")), inX = N("half_x") - N("lie") - (decks - 1) * N("step"), inZ = N("half_z") - N("lie") - (decks - 1) * N("step");
            // courses over the whole roof, each a hand further in than the one under it. Of the lower ones only what shows is there: their ends, their outer rows and what a gap above lets see
            int across = Math.Max(1, (int)Mathf.Round(2 * inZ / q.WideM));
            var above = new List<(Vector3 At, float Long)>();
            for (int k = q.Edge - 1; k >= 0; k--)
            {
                float hx = inX - q.SetInM * k, hz = inZ - q.SetInM * k, wide = 2 * hz / across, over = step * k; int turn = k, had = s.Pile.Sacks.Count;
                for (int i = 0; i < across; i++)
                {
                    float pz = (i + 0.5f) * wide - hz;
                    RoofStack.Row(hx, i + k, (px, len) =>
                    {
                        bool shows = turn == q.Edge - 1;
                        for (int n = -2; n <= 2 && !shows; n++) foreach (float f in Sides) shows |= !Covered(px + n * len / 4, pz + f * wide * 0.6f);
                        if (shows) s.Put(new Vector3(px, top, pz), x, up, len, wide, over, turn, low: turn == 0);
                    });
                }
                above = s.Pile.Sacks.Skip(had).Select(b => (b.At, b.Long)).ToList();
            }
            bool Covered(float px, float pz) => above.Exists(b => Mathf.Abs(b.At.Z - pz) < q.WideM * 0.55f && Mathf.Abs(b.At.X - px) < b.Long / 2);
        }
        var m = new UpgradeModel();
        if (OS.IsStdOutVerbose()) GD.Print($"bags on {on.Id}: {s.Pile.Sacks.Count}");
        m.Still.Parts.Add(new ModelPart(s.Pile.Sew(true), Transform3D.Identity, null, PartLayer.Roof, 0f, true) { Bags = true, Range = (0, q.DetailToM) });
        m.Still.Parts.Add(new ModelPart(s.Pile.Sew(false), Transform3D.Identity, null, PartLayer.Roof, 0f, true) { Bags = true, Range = (q.DetailToM, float.MaxValue) });
        var box = m.Still.Parts[0].Mesh.GetAabb();
        for (int i = 0; i < 8; i++) m.ReachM = Mathf.Max(m.ReachM, (box.GetEndpoint(i) with { Y = 0 }).Length());
        m.ReachM += 1;
        return m;
    }
}
