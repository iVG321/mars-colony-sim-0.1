using MarsColony.Data;

namespace MarsColony.View.Models;

/// <summary>
/// The sacks of regolith bags (data/upgrades.json, look "bags"; sizes and cloth in data/bags.json): heavy flat sacks on a room's roof, a few courses of them on each other round its edge.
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
            Sacks.Add(new Sack(at, face, len * 1.09f * Off(0.6f * q.Uneven), wide * 1.12f * Off(q.Uneven), q.HighM * pressed * Off(q.Uneven), curve, hang * Off(0.5f), turn + 0.12f * _rng.NextSingle()));
        }

        // a sack from its foot to its top: how wide, how high (of half its height), how much light gets there; close by and plain
        static readonly (float Wide, float Up, float Lit)[] Close = [(0.80f, -1.02f, 0.18f), (1.00f, -0.30f, 0.55f), (0.97f, 0.28f, 0.90f), (0.84f, 0.78f, 1), (0.50f, 0.98f, 1)], Plain = [(0.92f, -1.0f, 0.3f), (1.0f, 0.15f, 0.8f), (0.70f, 0.9f, 1)];

        public ArrayMesh Sew(bool detail)
        {
            var q = BagRules.Book;
            var rings = detail ? Close : Plain; int round = detail ? 14 : 4, own_ = rings.Length * round + 1;
            var sacks = Sacks.OrderBy(s => s.Turn).ToArray();
            var rng = new Random(seed + 7);
            int count = sacks.Length * own_, e = 0;
            var pos = new Vector3[count]; var nrm = new Vector3[count]; var col = new Color[count]; var uv = new Vector2[count]; var own = new float[count * 4];
            var idx = new int[sacks.Length * 3 * (2 * round * (rings.Length - 1) + round)];
            float whole = q.Cloth.Sum(c => c.Share);
            for (int k = 0; k < sacks.Length; k++)
            {
                var s = sacks[k];
                float pick = rng.NextSingle() * whole; var tone = q.Cloth[^1].Rgb;
                foreach (var (share, rgb) in q.Cloth) { if (pick < share) { tone = rgb; break; } pick -= share; }
                tone = tone.Lerp(q.Cloth[0].Rgb, 0.4f * rng.NextSingle()).Darkened(0.14f * rng.NextSingle());
                int first = k * own_; float bulge = rng.NextSingle() * Mathf.Tau, skew = 0.10f * (rng.NextSingle() - 0.5f);
                void Point(int at, float u, float v, float up, float lit)
                {
                    // thin at the sewn ends, thickest off its middle; it hangs over what it lies on, and its free side sags
                    float end = Mathf.Abs(u), thin = 1 - 0.50f * end * end * end * end, side = Mathf.Max(0, v);
                    float x = u * s.Long / 2, z = (v + skew * u) * s.Wide / 2;
                    float y = up * s.High / 2 * thin + 0.012f * Mathf.Sin(3.1f * u + 2.3f * v + bulge) * Mathf.Max(0, up);
                    y -= 0.5f * z * z * s.Curve + s.Hang * side * side + 0.25f * s.Hang * end * end;
                    pos[at] = s.At + s.Face * new Vector3(x, y, z);
                    uv[at] = new Vector2(x / s.Long, z + y);
                    col[at] = tone with { A = lit };
                    own[at * 4] = s.At.X; own[at * 4 + 1] = s.At.Y; own[at * 4 + 2] = s.At.Z; own[at * 4 + 3] = (k + 0.5f) / sacks.Length;
                }
                for (int r = 0; r < rings.Length; r++)
                    for (int i = 0; i < round; i++)
                    {
                        float a = Mathf.Tau * (i + 0.5f) / round, c = Mathf.Cos(a), n = Mathf.Sin(a);
                        // four corners that stick out like ears, ends drawn in between them, long sides that belly
                        float pow = detail ? 0.32f : 0.3f, u = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), pow), v = Mathf.Sign(n) * Mathf.Pow(Mathf.Abs(n), pow);
                        if (detail) { u *= 0.95f + 0.07f * v * v * v * v; v *= 0.93f + 0.09f * (1 - u * u); }
                        float w = rings[r].Wide, end = Mathf.Lerp(1, w, 0.6f);
                        Point(first + r * round + i, u * end, v * w, rings[r].Up, rings[r].Lit);
                    }
                Point(first + own_ - 1, 0, 0, 1.0f, 1);
                void Tri(int x, int y, int z)
                {
                    idx[e++] = x; idx[e++] = y; idx[e++] = z;
                    var n = (pos[z] - pos[x]).Cross(pos[y] - pos[x]);
                    nrm[x] += n; nrm[y] += n; nrm[z] += n;
                }
                for (int i = 0; i < round; i++)
                {
                    int j = (i + 1) % round;
                    for (int r = 0; r + 1 < rings.Length; r++)
                    {
                        int a = first + r * round + i, b = first + r * round + j, c = a + round, d = b + round;
                        Tri(a, b, c); Tri(b, d, c);
                    }
                    Tri(first + (rings.Length - 1) * round + i, first + (rings.Length - 1) * round + j, first + own_ - 1);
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

        /// <summary>A sack lying on the hull at a place, over so much of others; where something is in its way, a short one either side of it, if there is room. Did any fit?</summary>
        public bool Put(Vector3 at, Vector3 along, Vector3 o, float len, float wide, float over, float turn, float curve = 0)
        {
            float high = BagRules.Book.Sack.HighM;
            if (Clear(at, along, o, len, wide, over, high)) { Pile.Lay(at + o * (over + high * 0.45f), along, o, len, wide, turn, curve); return true; }
            // under a pipe or a panel's edge one still goes in, pressed flat
            float low = Mathf.Min(over, 0.02f);
            if (Clear(at, along, o, len, wide, low, high * Pressed)) { Pile.Lay(at + o * (low + high * Pressed * 0.45f), along, o, len, wide, turn, curve, 0, Pressed); return true; }
            if (len < 2 * LeastBagM) return false;
            bool any = false;
            foreach (float f in Sides) any |= Put(at + along * f * len / 4, along, o, len / 2, wide, over, turn, curve);
            return any;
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
            if (Clear(hull, along, looks, len, q.HighM, 0, q.WideM * 0.7f)) Pile.Lay(at, along, Vector3.Up, len, q.WideM, turn, 0, q.SagM);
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
            // laid flat course on course against the barrel, each further in as it curves away; where that leaves more than half a sack open, rows over the top
            float axis = N("axis_y"), from = N("from_x"), to = N("to_x"), mid = (from + to) / 2, half = (to - from) / 2, y = N("sacks_from") + q.HighM / 2, a = 0; int row = 0;
            for (; ; y += step, row++)
            {
                a = Mathf.Asin(Mathf.Clamp((y - axis) / r, 0, 1));
                float zz = r * Mathf.Cos(a);
                if (step * Mathf.Tan(a) > 0.55f * q.WideM) break;
                foreach (float f in Sides)
                {
                    float side = f, high = y, ang = a; int turn = row;
                    RoofStack.Row(half, row, (px, len) => s.Edge(new Vector3(mid + px, high, side * (zz + q.WideM * 0.36f)), x * side, z * side, new Vector3(mid + px, high, side * zz), new Vector3(0, Mathf.Sin(ang), side * Mathf.Cos(ang)), len, turn));
                }
            }
            float left = Mathf.Pi - 2 * a + 0.16f; int over = Math.Max(1, (int)Mathf.Round(left * r / (q.WideM * 0.92f)));
            for (int i = 0; i < over; i++)
            {
                float b = Mathf.Pi / 2 - left / 2 + (i + 0.5f) / over * left; var o = new Vector3(0, Mathf.Sin(b), Mathf.Cos(b));
                float turn = row + 4 - Mathf.Abs(i - (over - 1) / 2f) * 0.3f, under = 0.05f + 0.10f * Mathf.Abs(Mathf.Cos(b));
                RoofStack.Row(half, i, (px, len) => s.Put(new Vector3(mid + px, axis + r * o.Y, r * o.Z), x, o, len, left * r / over, under, turn, 1 / r));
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
            for (int k = 0; k < q.Edge; k++)
            {
                // a low wall of sacks round the edge, each course a hand further in
                float hx = inX - q.WideM * 0.36f - 0.05f * k, hz = inZ - q.WideM * 0.36f - 0.05f * k, over = step * k; int turn = k;
                foreach (float f in Sides)
                {
                    float side = f;
                    RoofStack.Row(hx + q.WideM / 2, k, (px, len) => Flat(new Vector3(px, top, side * hz), x * side, len, over, turn));
                    RoofStack.Row(hz - q.WideM / 2, k + 1, (pz, len) => Flat(new Vector3(side * hx, top, pz), -z * side, len, over, turn));
                }
            }
            void Flat(Vector3 to, Vector3 along, float len, float over, int turn)
            {
                int had = s.Pile.Sacks.Count;
                s.Put(to, along, up, len, q.WideM, over, turn);
                for (int i = had; i < s.Pile.Sacks.Count; i++) s.Pile.Sacks[i] = s.Pile.Sacks[i] with { Hang = q.SagM };
            }
            // within it two layers over the whole roof; of the lower one only what shows
            float rx = inX - q.WideM * 1.0f, rz = inZ - q.WideM * 1.0f; int across = Math.Max(1, (int)Mathf.Round(2 * rz / (q.WideM * 0.92f)));
            var upper = new List<(Vector2 At, float Half)>();
            int first = s.Pile.Sacks.Count;
            for (int i = 0; i < across; i++)
            {
                float pz = rz - (i + 0.5f) * 2 * rz / across; int turn = q.Edge + 2;
                RoofStack.Row(rx, i, (px, len) => s.Put(new Vector3(px, top, pz), x, up, len, 2 * rz / across, step, turn));
            }
            for (int i = first; i < s.Pile.Sacks.Count; i++) { var b = s.Pile.Sacks[i]; upper.Add((new Vector2(b.At.X, b.At.Z), b.Long / 2)); }
            bool Covered(Vector2 p) => upper.Exists(b => Mathf.Abs(b.At.Y - p.Y) < q.WideM * 0.55f && Mathf.Abs(b.At.X - p.X) < b.Half);
            for (int i = 0; i < across; i++)
            {
                float pz = rz - (i + 0.5f) * 2 * rz / across;
                RoofStack.Row(rx, i + 1, (px, len) =>
                {
                    bool shows = false;
                    for (int k = -2; k <= 2 && !shows; k++) foreach (float f in Sides) shows |= !Covered(new Vector2(px + k * len / 4, pz + f * q.WideM * 0.6f));
                    if (shows) s.Put(new Vector3(px, top, pz), x, up, len, 2 * rz / across, 0, q.Edge);
                });
            }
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
