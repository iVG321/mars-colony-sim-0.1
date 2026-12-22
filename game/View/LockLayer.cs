using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// How the suitport airlocks read (Ivo 12-19: "crew clip into the lock and it looks like a bathtub"). View only: the sim's lock is untouched.
/// <list type="bullet">
/// <item>An empty suit hangs on each FREE suitport ring on the outer hull (ports minus cycles running), its back docked to the ring.</item>
/// <item>A small grate pad on the ground in front of the suit wall: the suited crew step off it and wait on it to come in.</item>
/// <item>Crew waiting to go out queue inside the room the lock docks on, behind its hatch, never in the lock's shell.</item>
/// <item>A colonist whose cycle is running is not drawn: they are in the suit (going out) or in the cabin's vestibule (coming in).</item>
/// </list>
/// Cost: the queue is sorted once per snapshot into reused lists; per frame each colonist does a lookup and a few multiplies, no allocations.
/// </summary>
public sealed partial class LockLayer : Node3D
{
    /// <summary>The session's lock layer, for <see cref="CrewLayer.Place"/> (every place a colonist is drawn, picked or followed agrees).</summary>
    public static LockLayer? Current { get; set; }

    sealed class Lock
    {
        public required string Id;
        public double Cx, Cy;          // centre (sim metres)
        public double OutX, OutY;      // the way out: away from the room it docks on (as the sim's Model.AOutX/Y)
        public double Reach, Across;   // half length along the way out, half width across it
        public double PadX, PadY;      // the pad's middle (sim metres), and its across axis
        public double PadAx, PadAy;
        public double PadNx, PadNy;    // the pad's step away from the hull (the way out)
        public int Ports, PortStart, Drawn, BIndex;   // BIndex: its place in the snapshot's buildings (fixed until the layout moves)   // ports, the first of its suits, how many rings the model has for them
        public int Cycling = -1;
        public readonly List<int> Queue = new();
    }

    readonly List<Lock> _locks = new();
    readonly Dictionary<string, int> _byId = new(StringComparer.Ordinal);
    readonly List<(MultiMesh Mesh, float[] Buf)> _suitParts = new();
    Transform3D[] _portSuit = Array.Empty<Transform3D>();
    readonly MultiMesh _padMesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
    readonly MultiMesh _ringMesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
    // the locks by ground cell (CellM): a spot looks only at the locks whose zone reaches its cell, so 250 locks cost as little as 1
    readonly Dictionary<long, List<int>> _cells = new();
    const double CellM = 16;
    // per colonist, from the newest snapshot: -1 nothing special, -2 hidden (cycling), else their place in the lock's queue
    int[] _rank = Array.Empty<int>();
    int[] _lockOf = Array.Empty<int>();
    ColonySnapshot? _for;
    double[] _t1 = Array.Empty<double>();
    // per colonist, once per snapshot: their leg's ends as drawn (moved off a lock's shell), and the raw ends they came from
    double[] _ends = Array.Empty<double>();   // x0 y0 x1 y1 drawn, x0 y0 x1 y1 raw
    readonly Comparison<int> _byArrival;

    const double PadOutM = 0.4, PadDeepM = 1.3, CabinInM = 1.2, QueueStepM = 0.7;
    const float PortY = 1.4f;
    const int MaxShownPorts = 6;
    const float PadW = 1f;   // the pad mesh is a metre wide, stretched to the lock's width per instance

    public LockLayer()
    {
        var mat = BuildingLayer.VertexMaterial();
        foreach (var mesh in new Mesh[] { Models.Models.CrewSuit, Models.Models.CrewSuitTrim, Models.Models.CrewVisor })
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
            AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat });
            _suitParts.Add((mm, Array.Empty<float>()));
        }
        var lk = ViewStyle.Lock;
        var k = ViewStyle.Kit;
        // one pad and one ring, built once in their own frames (pad: x across, z out; ring: facing +z), drawn as instances
        _padMesh.Mesh = MeshMerge.Build(new List<(Mesh, Transform3D, Color)>
        {
            (new BoxMesh { Size = new Vector3(PadW, 0.06f, (float)PadDeepM) }, new Transform3D(Basis.Identity, new Vector3(0, 0.03f, 0)), lk.Grate),
            (new BoxMesh { Size = new Vector3(PadW, 0.05f, 0.08f) }, new Transform3D(Basis.Identity, new Vector3(0, 0.035f, (float)(PadDeepM / 2))), lk.Hazard),
        });
        var axisZ = new Basis(Vector3.Right, Mathf.Pi / 2);   // a cylinder's axis is y: lay it along z
        _ringMesh.Mesh = MeshMerge.Build(new List<(Mesh, Transform3D, Color)>
        {
            (new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 0.08f, RadialSegments = 16, Rings = 1 }, new Transform3D(axisZ, Vector3.Zero), k.Dark.Lightened(0.1f)),
            (new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.22f, Height = 0.06f, RadialSegments = 16, Rings = 1 }, new Transform3D(axisZ, new Vector3(0, 0, 0.03f)), k.Steel),
        });
        AddChild(new MultiMeshInstance3D { Multimesh = _padMesh, MaterialOverride = mat });
        AddChild(new MultiMeshInstance3D { Multimesh = _ringMesh, MaterialOverride = mat });
        _byArrival = (a, b) => _t1[a] != _t1[b] ? _t1[a].CompareTo(_t1[b]) : a.CompareTo(b);
    }

    /// <summary>On a layout change: where each lock, its ports, its suits and its pad are.</summary>
    public void Build(ColonySnapshot s, GameData data)
    {
        _locks.Clear(); _byId.Clear();
        var suits = new List<Transform3D>();
        var pads = new List<Transform3D>();
        var rings = new List<Transform3D>();
        _cells.Clear();
        var lk = ViewStyle.Lock;
        for (int bi = 0; bi < s.Buildings.Count; bi++)
        {
            var b = s.Buildings[bi];
            if (b.Lock is not { } ls || !data.Buildings.TryGetValue(b.Kind, out var def)) continue;
            var L = new Lock { Id = b.Id, Cx = b.X, Cy = b.Y, Ports = ls.Ports, PortStart = suits.Count, BIndex = bi };
            // the way out, as the sim finds it: away from the nearest room of its site, along the axis the two do not overlap on
            BuildingSnap? room = null; double best = double.PositiveInfinity;
            foreach (var r in s.Buildings)
            {
                if (ReferenceEquals(r, b) || !r.Indoor || r.Lock != null || r.Site != b.Site) continue;
                double gx = Math.Max(0, Math.Abs(r.X - b.X) - r.HalfX - b.HalfX), gy = Math.Max(0, Math.Abs(r.Y - b.Y) - r.HalfY - b.HalfY);
                if (gx * gx + gy * gy < best) { best = gx * gx + gy * gy; room = r; }
            }
            double dx = room != null ? b.X - room.X : 1, dy = room != null ? b.Y - room.Y : 0;
            bool alongX = room == null || Math.Abs(dx) - room.HalfX - b.HalfX > Math.Abs(dy) - room.HalfY - b.HalfY;
            if (alongX) { L.OutX = dx >= 0 ? 1 : -1; } else { L.OutY = dy >= 0 ? 1 : -1; }
            L.Reach = Math.Abs(L.OutX) * b.HalfX + Math.Abs(L.OutY) * b.HalfY;
            L.Across = Math.Abs(L.OutY) * b.HalfX + Math.Abs(L.OutX) * b.HalfY;
            // the outer end, away from the room: a ring per port across it at chest height, a suit on each, the pad on the ground before it
            var outW = new Vector3((float)L.OutX, 0, (float)-L.OutY);         // the way out, in the scene
            var acrossW = Vector3.Up.Cross(outW);
            var faceW = new Vector3((float)b.X, (float)b.Z, (float)-b.Y) + outW * (float)(L.Reach + 0.1);
            int n = Math.Clamp(ls.Ports, 1, MaxShownPorts);
            L.Drawn = n;
            float half = Mathf.Max(0.3f, (float)L.Across - 0.4f), step = n > 1 ? Mathf.Min(0.7f, 2 * half / (n - 1)) : 0;
            var suitBasis = new Basis(Vector3.Up.Cross(outW), Vector3.Up, outW);   // a figure faces +z: out, its back to the hull
            for (int k = 0; k < n; k++)
            {
                var at = faceW + acrossW * ((k - (n - 1) / 2f) * step);
                suits.Add(new Transform3D(suitBasis, at + outW * 0.22f + new Vector3(0, PortY - 1.08f, 0)));
                rings.Add(new Transform3D(suitBasis, at + new Vector3(0, PortY, 0)));
            }
            float padW = 2 * (float)L.Across, padAt = (float)(PadOutM + PadDeepM / 2);
            var padBasis = new Basis(acrossW, Vector3.Up, outW);
            var padMid = faceW + outW * padAt;
            pads.Add(new Transform3D(padBasis * Basis.FromScale(new Vector3(padW / PadW, 1, 1)), padMid));
            L.PadX = padMid.X; L.PadY = -padMid.Z;
            L.PadAx = -L.OutY; L.PadAy = L.OutX;
            L.PadNx = L.OutX; L.PadNy = L.OutY;
            // its zone (shell, pad and the step beyond) in the cell index
            double zone = Math.Max(L.Reach, L.Across) + 3;
            for (long cx = (long)Math.Floor((L.Cx - zone) / CellM); cx <= (long)Math.Floor((L.Cx + zone) / CellM); cx++)
                for (long cy = (long)Math.Floor((L.Cy - zone) / CellM); cy <= (long)Math.Floor((L.Cy + zone) / CellM); cy++)
                {
                    if (!_cells.TryGetValue(Key(cx, cy), out var list)) _cells[Key(cx, cy)] = list = new List<int>(2);
                    list.Add(_locks.Count);
                }
            _byId[b.Id] = _locks.Count;
            _locks.Add(L);
        }
        _portSuit = suits.ToArray();
        for (int p = 0; p < _suitParts.Count; p++)
        {
            _suitParts[p].Mesh.InstanceCount = _portSuit.Length;
            _suitParts[p] = (_suitParts[p].Mesh, new float[_portSuit.Length * 12]);
        }
        Fill(_padMesh, pads);
        Fill(_ringMesh, rings);
        _for = null;
        Apply(s);
    }

    /// <summary>Per snapshot: the free suits, and who is cycling or queued where.</summary>
    public void Apply(ColonySnapshot s)
    {
        if (ReferenceEquals(s, _for)) return;
        _for = s;
        bool suitsMoved = false;
        foreach (var L in _locks)
        {
            if (L.BIndex >= s.Buildings.Count || s.Buildings[L.BIndex].Lock is not { } ls) continue;
            if (L.Cycling != ls.Cycling) { L.Cycling = ls.Cycling; suitsMoved = true; }
        }
        if (suitsMoved) WriteSuits();
        int n = s.Colonists.Count;
        if (_rank.Length != n) { _rank = new int[n]; _lockOf = new int[n]; _t1 = new double[n]; _ends = new double[n * 8]; }
        foreach (var L in _locks) L.Queue.Clear();
        for (int i = 0; i < n; i++)
        {
            var c = s.Colonists[i];
            _rank[i] = -1; _lockOf[i] = -1;
            _t1[i] = c.T1;
            var (x0, y0) = Off(c.X0, c.Y0, c.Outside);
            var (x1, y1) = Off(c.X1, c.Y1, c.Outside);
            int e = i * 8;
            _ends[e] = x0; _ends[e + 1] = y0; _ends[e + 2] = x1; _ends[e + 3] = y1;
            _ends[e + 4] = c.X0; _ends[e + 5] = c.Y0; _ends[e + 6] = c.X1; _ends[e + 7] = c.Y1;
            if (c.Doing == CrewDoing.WaitingLock && c.AtId != null && _byId.TryGetValue(c.AtId, out int li)) { _lockOf[i] = li; _locks[li].Queue.Add(i); }
        }
        foreach (var L in _locks)
        {
            if (L.Queue.Count == 0) continue;
            if (L.Queue.Count > 1) L.Queue.Sort(_byArrival);
            // the first to arrive are in the suits (the sim cycles in ticket order); the rest queue, each side in its own line
            int cycling = Math.Max(0, L.Cycling), inQ = 0, outQ = 0;
            for (int k = 0; k < L.Queue.Count; k++)
            {
                int i = L.Queue[k];
                _rank[i] = k < cycling ? -2 : s.Colonists[i].Outside ? outQ++ : inQ++;
            }
        }
    }

    void WriteSuits()
    {
        var gone = new Transform3D(Basis.FromScale(Vector3.Zero), new Vector3(0, -100, 0));
        foreach (var L in _locks)
        {
            int free = Math.Max(0, L.Ports - Math.Max(0, L.Cycling));
            for (int k = 0; k < L.Drawn; k++)
            {
                var xf = k < free ? _portSuit[L.PortStart + k] : gone;
                for (int p = 0; p < _suitParts.Count; p++) Write(_suitParts[p].Buf, L.PortStart + k, xf);
            }
        }
        foreach (var (mesh, buf) in _suitParts) mesh.Buffer = buf;
    }

    static long Key(long cx, long cy) => (cx << 32) ^ (cy & 0xffffffffL);

    static void Fill(MultiMesh mm, List<Transform3D> xfs)
    {
        mm.InstanceCount = xfs.Count;
        if (xfs.Count == 0) return;
        var buf = new float[xfs.Count * 12];
        for (int i = 0; i < xfs.Count; i++) Write(buf, i, xfs[i]);
        mm.Buffer = buf;
    }

    static void Write(float[] buf, int i, Transform3D xf)
    {
        var b = xf.Basis; int o = i * 12;
        buf[o + 0] = b.Column0.X; buf[o + 1] = b.Column1.X; buf[o + 2] = b.Column2.X; buf[o + 3] = xf.Origin.X;
        buf[o + 4] = b.Column0.Y; buf[o + 5] = b.Column1.Y; buf[o + 6] = b.Column2.Y; buf[o + 7] = xf.Origin.Y;
        buf[o + 8] = b.Column0.Z; buf[o + 9] = b.Column1.Z; buf[o + 10] = b.Column2.Z; buf[o + 11] = xf.Origin.Z;
    }

    /// <summary>Colonist c (index into the newest snapshot) is in a running cycle: not drawn.</summary>
    public bool Hidden(CrewMemberSnap c) => c.Index < _rank.Length && _rank[c.Index] == -2 && _lockOf[c.Index] >= 0;

    /// <summary>Where colonist c is drawn at sim time t (sim metres): queued in the cabin or on the pad, a leg's ends moved off the lock's
    /// shell (into the cabin indoors, onto the pad outdoors), else their own place.</summary>
    public (double X, double Y) At(CrewMemberSnap c, double t)
    {
        if (_locks.Count == 0) return c.At(t);
        int i = c.Index;
        if (i < _rank.Length && _rank[i] >= 0 && _lockOf[i] >= 0)
        {
            var L = _locks[_lockOf[i]];
            int r = _rank[i];
            if (c.Outside)   // on the pad, three abreast, rows back from the hull
            {
                double a = ((r % 3) - 1) * 0.6, out_ = (r / 3) * 0.6 - 0.2;
                return (L.PadX + L.PadAx * a + L.PadNx * out_, L.PadY + L.PadAy * a + L.PadNy * out_);
            }
            double along = L.Reach + CabinInM + (r / 2) * QueueStepM, side = ((r % 2) - 0.5) * QueueStepM;
            return (L.Cx - L.OutX * along - L.OutY * side, L.Cy - L.OutY * along + L.OutX * side);
        }
        double x0, y0, x1, y1;
        int e = i * 8;
        if (i < _rank.Length && _ends[e + 4] == c.X0 && _ends[e + 5] == c.Y0 && _ends[e + 6] == c.X1 && _ends[e + 7] == c.Y1)
        { x0 = _ends[e]; y0 = _ends[e + 1]; x1 = _ends[e + 2]; y1 = _ends[e + 3]; }   // worked out with the snapshot
        else { (x0, y0) = Off(c.X0, c.Y0, c.Outside); (x1, y1) = Off(c.X1, c.Y1, c.Outside); }   // a newer snapshot than the layer's
        if (x0 == c.X0 && y0 == c.Y0 && x1 == c.X1 && y1 == c.Y1) return c.At(t);   // nowhere near a lock: their own route
        var (wx, wy, _, _) = CrewMemberSnap.Walked(x0, y0, x1, y1, c.Via, c.Fraction(t));   // the same corners, the ends moved
        return (wx, wy);
    }

    /// <summary>A spot on or in a lock's shell, moved: indoors into the docked room behind the hatch, outdoors onto the pad.</summary>
    (double X, double Y) Off(double x, double y, bool outside)
    {
        if (!_cells.TryGetValue(Key((long)Math.Floor(x / CellM), (long)Math.Floor(y / CellM)), out var near)) return (x, y);
        foreach (int li in near)
        {
            var L = _locks[li];
            double rx = x - L.Cx, ry = y - L.Cy;
            double along = rx * L.OutX + ry * L.OutY, side = -rx * L.OutY + ry * L.OutX;
            if (Math.Abs(side) > L.Across + 1.5) continue;
            if (!outside && Math.Abs(along) <= L.Reach + 0.05 && Math.Abs(side) <= L.Across + 0.05)
            {
                double a = L.Reach + CabinInM;
                return (L.Cx - L.OutX * a - L.OutY * side, L.Cy - L.OutY * a + L.OutX * side);
            }
            if (outside && along > L.Reach - 0.1 && along < L.Reach + 2.0)
            {
                double s = Math.Clamp(side, -0.6, 0.6);
                return (L.PadX + L.PadAx * s, L.PadY + L.PadAy * s);
            }
        }
        return (x, y);
    }
}
