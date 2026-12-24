using MarsColony.Data;

namespace MarsColony.View.Models;

/// <summary>
/// Regolith bags (data/upgrades.json, look "bags"): sacks stacked up a room's walls and laid over its roof, course on course, every joint over the middle of the sack below. The hull they
/// follow is in the data: a box (half_x, half_z, lie, brow; decks and step for one that has grown), a barrel along x (barrel_r, axis_y, from_x, to_x) or a drum (drum_r, top). What they leave
/// free is seen from the building's own model: no sack lies over a window, over anything that stands out of the hull further than a rib, or in a hatch. So a room that is given
/// another window keeps it clear by itself.
/// Every sack carries its place, its turn in the stacking and the side it is on: bags.gdshader puts them up one by one, and with the roofs off takes them down with the wall they stand against.
/// </summary>
public static partial class Models
{
    const float BagLong = 0.78f, BagHigh = 0.235f, BagThick = 0.29f, RibM = 0.17f, HatchHalfM = 0.92f, HatchHighM = 2.1f, LeastBagM = 0.3f;
    static readonly Color BagTan = new(0.66f, 0.53f, 0.41f), BagRust = new(0.56f, 0.36f, 0.24f), BagPale = new(0.74f, 0.65f, 0.54f);

    sealed class BagStack(Func<Model> host)
    {
        readonly record struct Bag(Vector3 At, Basis Face, float Long, float High, Vector2 Way, bool Roof, float Turn);
        readonly List<Bag> _bags = new();
        readonly Random _rng = new(24);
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

        /// <summary>A sack with its middle on the hull at a place; where something is in its way, a short one either side of it, if there is room. along, up: how it lies; way: the side of the room it is on.</summary>
        public void Put(Vector3 at, Vector3 along, Vector3 up, Vector2 way, bool roof, float len = BagLong, float high = BagHigh)
        {
            if (Clear(at, along, up, len, high)) _bags.Add(new Bag(at, new Basis(along, up, along.Cross(up).Normalized()), len, high, way, roof, (roof ? 100 : 0) + at.Y + 0.12f * _rng.NextSingle()));
            else if (len >= 2 * LeastBagM) foreach (float f in Sides) Put(at + along * f * len / 4, along, up, way, roof, len / 2, high);
        }

        bool Clear(Vector3 at, Vector3 along, Vector3 up, float len, float high)
        {
            var o = along.Cross(up).Normalized();
            if (at.Y < HatchHighM && (Mathf.Abs(at.X) < HatchHalfM + len * 0.3f * Mathf.Abs(along.X) && Mathf.Abs(o.Z) > 0.6f || Mathf.Abs(at.Z) < HatchHalfM + len * 0.3f * Mathf.Abs(along.Z) && Mathf.Abs(o.X) > 0.6f)) return false;
            var hull = Hull();
            // half a metre in (a window sits in its wall) to the sack's face
            Vector3 mid = at - o * 0.1f, reach = along.Abs() * len * 0.46f + up.Abs() * high * 0.45f + o.Abs() * 0.4f;
            Vector3I lo = Cell(mid - reach), hi = Cell(mid + reach);
            for (int x = lo.X; x <= hi.X; x++) for (int y = lo.Y; y <= hi.Y; y++) for (int z = lo.Z; z <= hi.Z; z++)
            if (hull.TryGetValue(new Vector3I(x, y, z), out var near)) foreach (var (a, b, c, window) in near)
            {
                Vector3 p = a - at, q = b - at, r = c - at;
                float w0 = Mathf.Min(p.Dot(o), Mathf.Min(q.Dot(o), r.Dot(o))), w1 = Mathf.Max(p.Dot(o), Mathf.Max(q.Dot(o), r.Dot(o)));
                if (window ? w1 < -0.5f || w0 > BagThick : w1 < RibM || w0 > BagThick - 0.03f) continue;
                float u0 = Mathf.Min(p.Dot(along), Mathf.Min(q.Dot(along), r.Dot(along))), u1 = Mathf.Max(p.Dot(along), Mathf.Max(q.Dot(along), r.Dot(along)));
                if (u1 < -len * 0.46f || u0 > len * 0.46f) continue;
                float v0 = Mathf.Min(p.Dot(up), Mathf.Min(q.Dot(up), r.Dot(up))), v1 = Mathf.Max(p.Dot(up), Mathf.Max(q.Dot(up), r.Dot(up)));
                if (v1 < -high * 0.45f || v0 > high * 0.45f) continue;
                return false;
            }
            return true;
        }

        /// <summary>One course from one end to the other: whole sacks, and a short one where the joints have to step.</summary>
        public void Course(Vector3 middle, Vector3 along, Vector3 up, float half, int row, Vector2 way, bool roof, float high = BagHigh)
        {
            if (half < 0.2f) return;
            int n = Math.Max(1, (int)Mathf.Round(2 * half / BagLong)); float len = 2 * half / n;
            if (row % 2 == 0) for (int i = 0; i < n; i++) Put(middle + along * (-half + (i + 0.5f) * len), along, up, way, roof, len, high);
            else
            {
                Put(middle - along * (half - len / 4), along, up, way, roof, len / 2, high);
                for (int i = 0; i + 1 < n; i++) Put(middle + along * (-half + (i + 1) * len), along, up, way, roof, len, high);
                Put(middle + along * (half - len / 4), along, up, way, roof, len / 2, high);
            }
        }

        public int Count => _bags.Count;

        /// <summary>All of them as one mesh.</summary>
        public ArrayMesh Sew()
        {
            _bags.Sort((a, b) => a.Turn.CompareTo(b.Turn));
            float[] us = [-1, -0.74f, 0.74f, 1], vs = [-1, -0.50f, 0.50f, 1];
            int count = _bags.Count * 16;
            var pos = new Vector3[count]; var nrm = new Vector3[count]; var col = new Color[count]; var uv = new Vector2[count]; var side = new Vector2[count]; var own = new float[count * 4];
            var idx = new int[_bags.Count * 54]; int e = 0;
            for (int k = 0; k < _bags.Count; k++)
            {
                var b = _bags[k];
                float fat = 0.90f + 0.18f * _rng.NextSingle(), sag = 0.03f * (_rng.NextSingle() - 0.5f), tilt = 0.05f * (_rng.NextSingle() - 0.5f);
                var tone = BagTan.Lerp(_rng.NextSingle() < 0.35f ? BagRust : BagPale, 0.75f * _rng.NextSingle()).Darkened(0.12f * _rng.NextSingle());
                tone.A = b.Roof ? 1 : 0;
                int at = k * 16;
                for (int j = 0; j < 4; j++)
                    for (int i = 0; i < 4; i++)
                    {
                        bool eu = i is 0 or 3, ev = j is 0 or 3;
                        float deep = eu && ev ? 0.10f : eu ? 0.42f : ev ? 0.50f : 1;
                        float u = us[i] * b.Long / 2 * (ev ? 0.96f : 1), v = vs[j] * b.High / 2 * (eu ? 0.80f : 1.04f) + sag * (1 - us[i] * us[i]) + tilt * u;
                        int q = at + j * 4 + i;
                        pos[q] = b.At + b.Face * new Vector3(u, v, BagThick * fat * deep - 0.02f);
                        col[q] = tone; uv[q] = new Vector2(u, v); side[q] = b.Way;
                        own[q * 4] = b.At.X; own[q * 4 + 1] = b.At.Y; own[q * 4 + 2] = b.At.Z; own[q * 4 + 3] = (k + 0.5f) / _bags.Count;
                    }
                for (int j = 0; j < 3; j++)
                    for (int i = 0; i < 3; i++)
                    {
                        int q = at + j * 4 + i;
                        foreach (var (x, y, z) in new[] { (q, q + 4, q + 1), (q + 1, q + 4, q + 5) })
                        {
                            idx[e++] = x; idx[e++] = y; idx[e++] = z;
                            var n = (pos[z] - pos[x]).Cross(pos[y] - pos[x]);
                            nrm[x] += n; nrm[y] += n; nrm[z] += n;
                        }
                    }
            }
            for (int i = 0; i < count; i++) nrm[i] = nrm[i].Normalized();
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Godot.Mesh.ArrayType.Max);
            arrays[(int)Godot.Mesh.ArrayType.Vertex] = pos; arrays[(int)Godot.Mesh.ArrayType.Normal] = nrm; arrays[(int)Godot.Mesh.ArrayType.Color] = col; arrays[(int)Godot.Mesh.ArrayType.TexUV] = uv;
            arrays[(int)Godot.Mesh.ArrayType.TexUV2] = side; arrays[(int)Godot.Mesh.ArrayType.Custom0] = own; arrays[(int)Godot.Mesh.ArrayType.Index] = idx;
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays, flags: (Godot.Mesh.ArrayFormat)((long)Godot.Mesh.ArrayCustomFormat.RgbaFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom0Shift));
            return mesh;
        }
    }

    /// <summary>The bags on this kind of building.</summary>
    static UpgradeModel BagsOn(UpgradeDef u, BuildingDef on, float h, Func<Model> host)
    {
        var at = u.Look.On[on.Id];
        float N(string key, float or = 0) => at.TryGetValue(key, out double v) ? (float)v : or;
        var s = new BagStack(host);
        Vector3 up = Vector3.Up, x = Vector3.Right, z = Vector3.Back;
        if (N("barrel_r") is var r and > 0)
        {
            float axis = N("axis_y"), from = N("from_x"), to = N("to_x"), mid = (from + to) / 2, half = (to - from) / 2;
            int row = 0;
            // plumb up to the barrel's waist, then over it with the curve
            for (float y = BagHigh / 2; y < axis; y += BagHigh, row++)
                foreach (float f in Sides) s.Course(new Vector3(mid, y, f * r), x * f, up, half, row, new Vector2(0, f), false);
            int over = (int)Mathf.Round(r * Mathf.Pi / 2 / BagHigh / 1.35f);
            for (int i = 0; i < over; i++, row++)
            {
                float a = (i + 0.5f) / over * Mathf.Pi / 2;
                foreach (float f in Sides) s.Course(new Vector3(mid, axis + r * Mathf.Sin(a), f * r * Mathf.Cos(a)), x * f, new Vector3(0, Mathf.Cos(a), -f * Mathf.Sin(a)), half, row, new Vector2(0, f), a > 0.6f, BagHigh * 1.35f);
            }
            // the ends, stacked as high as the barrel is there
            row = 0;
            for (float y = BagHigh / 2; y < axis + r - 0.1f; y += BagHigh, row++)
            {
                float wide = y < axis ? r : Mathf.Sqrt(Mathf.Max(0, r * r - (y - axis) * (y - axis)));
                s.Course(new Vector3(to + N("end"), y, 0), -z, up, wide + 0.12f, row, new Vector2(1, 0), y > axis + r * 0.56f);
                s.Course(new Vector3(from, y, 0), z, up, wide + 0.12f, row, new Vector2(-1, 0), y > axis + r * 0.56f);
            }
        }
        else if (N("drum_r") is var dr and > 0)
        {
            float top = Mathf.Max(h, N("top")), cap = dr * 0.46f; int row = 0;
            void Ring(float rad, float y, Vector3 tilt, bool roof, float high)
            {
                int n = Math.Max(6, (int)Mathf.Round(Mathf.Tau * rad / BagLong)); float len = Mathf.Tau * rad / n;
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Tau * (i + (row % 2) * 0.5f) / n;
                    Vector3 o = new(Mathf.Cos(a), 0, Mathf.Sin(a)), along = up.Cross(o);
                    s.Put(o * rad + up * y, along, (o * tilt.X + up * tilt.Y).Normalized(), new Vector2(o.X, o.Z), roof, len * 1.02f, high);
                }
                row++;
            }
            for (float y = BagHigh / 2; y < top; y += BagHigh) Ring(dr, y, new Vector3(0, 1, 0), false, BagHigh);
            // over the shoulder to the hard cap
            for (int i = 0; i < 9; i++)
            {
                float a = (i + 0.5f) / 9 * Mathf.Pi / 2, c = Mathf.Cos(a), q = Mathf.Sin(a), run = dr - cap;
                Ring(cap + run * c, top + 0.52f * q, new Vector3(-run * q, 0.52f * c, 0).Normalized(), true, BagHigh * 1.25f);
            }
            for (float q = cap - 0.15f; q > 0.3f; q -= 0.36f) Ring(q, top + 0.62f, new Vector3(-1, 0, 0), true, 0.40f);
        }
        else
        {
            float hx = N("half_x"), hz = N("half_z"), lie = N("lie"), brow = N("brow"), step = N("step"), top = h; int decks = Math.Max(1, (int)N("decks", 1));
            top = Mathf.Max(top, N("top"));
            float tall = top / decks, y0 = 0;
            for (int deck = 0; deck < decks; deck++, hx -= step, hz -= step, y0 += tall)
            {
                bool last = deck == decks - 1; float knee = y0 + tall - (last ? brow : 0.12f); int row = 0;
                int rows = (int)((knee - y0) / BagHigh); float high = (knee - y0) / rows;
                for (int i = 0; i < rows; i++, row++)
                {
                    float y = y0 + (i + 0.5f) * high;
                    // at the corners the faces run into each other
                    const float ex = BagThick * 0.45f, ez = ex;
                    // a room is cut open at its lowest deck: the sacks round the ones above go with them
                    foreach (float f in Sides)
                    {
                        s.Course(new Vector3(0, y, f * hz), x * f, up, hx + ex, row, new Vector2(0, f), deck > 0, high);
                        s.Course(new Vector3(f * hx, y, 0), -z * f, up, hz + ez, row, new Vector2(f, 0), deck > 0, high);
                    }
                }
                if (!last) continue;
                // the brow that leans in, then the roof
                float slope = Mathf.Sqrt(lie * lie + brow * brow); int lean = Math.Max(1, (int)Mathf.Round(slope / BagHigh));
                for (int i = 0; i < lean; i++, row++)
                {
                    float q = (i + 0.5f) / lean;
                    foreach (float f in Sides)
                    {
                        s.Course(new Vector3(0, knee + brow * q, f * (hz - lie * q)), x * f, new Vector3(0, brow, -f * lie) / slope, hx - lie * q, row, new Vector2(0, f), true, slope / lean);
                        s.Course(new Vector3(f * (hx - lie * q), knee + brow * q, 0), -z * f, new Vector3(-f * lie, brow, 0) / slope, hz - lie * q, row, new Vector2(f, 0), true, slope / lean);
                    }
                }
                float rz = hz - lie; int across = Math.Max(1, (int)Mathf.Round(2 * rz / 0.42f));
                for (int i = 0; i < across; i++) s.Course(new Vector3(0, top, rz - (i + 0.5f) * 2 * rz / across), x, -z, hx - lie, i, Vector2.Zero, true, 2 * rz / across);
            }
        }
        var m = new UpgradeModel();
        if (OS.IsStdOutVerbose()) GD.Print($"bags on {on.Id}: {s.Count}");
        m.Still.Parts.Add(new ModelPart(s.Sew(), Transform3D.Identity, null, PartLayer.Body, 0f) { Bags = true });
        var box = m.Still.Parts[0].Mesh.GetAabb();
        for (int i = 0; i < 8; i++) m.ReachM = Mathf.Max(m.ReachM, (box.GetEndpoint(i) with { Y = 0 }).Length());
        m.ReachM += 1;
        return m;
    }
}
