using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// How the suitport airlocks read (Ivo 12-19: "crew clip into the lock and it looks like a bathtub"). View only: the sim's lock is untouched.
/// <list type="bullet">
/// <item>A suit hangs on each suitport ring on the outer hull, its back docked to the ring, grey and slack with nobody in it.</item>
/// <item>Going out (Ivo 12-22: "the game doesn't really show you this"): the suit takes its wearer's colour, its lamps come on, it unclips and
/// steps down to the pad, and the ring stays empty while they are out. Coming in is the same backwards. All of it on the sim's cycle time.</item>
/// <item>A small grate pad on the ground in front of the suit wall: the suited crew step off it and wait on it to come in.</item>
/// <item>Crew waiting to go out queue inside the room the lock docks on, behind its hatch, never in the lock's shell.</item>
/// </list>
/// Cost: the queue is sorted once per snapshot into reused lists; per frame each colonist does a lookup and a few multiplies, no allocations.
/// </summary>
public sealed partial class LockLayer : Node3D, Roofs.ILayer
{
    /// <summary>The session's lock layer, for <see cref="CrewLayer.Place"/> (every place a colonist is drawn, picked or followed agrees).</summary>
    public static LockLayer? Current { get; set; }

    sealed class Lock
    {
        public required string Id;
        public double DeckZ;           // its deck, over the map's own height
        public double Step;            // from one port to the next
        public double Cx, Cy;          // centre (sim metres)
        public double OutX, OutY;      // the way out: away from the room it docks on (as the sim's Model.AOutX/Y)
        public bool Hall;              // they wait inside it
        public double Reach, Across;   // half length along the way out, half width across it
        public double PadX, PadY;      // the pad's middle (sim metres), and its across axis
        public double PadAx, PadAy;
        public double PadNx, PadNy;    // the pad's step away from the hull (the way out)
        public float PadZ, PadRunM;    // how high its foot lies (scene metres), and how far out its steps go down
        public int Ports, PortStart, Drawn, BIndex;   // BIndex: its place in the snapshot's buildings (fixed until the layout moves)   // ports, the first of its suits, how many rings the model has for them
        public int Cycling = -1;
        public double CycleS;
        public bool[] Suit = Array.Empty<bool>();   // per ring: a suit hangs there
        public int[] Taken = Array.Empty<int>();    // per ring: the colonist climbing into it or out of it (-1 none)
        public readonly List<int> Queue = new();
        public Transform3D RoomDoor;   // the doorway to the room, facing it
        public float Open = -1;        // as its leaves are drawn
    }

    List<Lock> _locks = new();
    readonly Dictionary<string, int> _byId = new(StringComparer.Ordinal);
    readonly SeenMesh _suits;
    Transform3D[] _portSuit = Array.Empty<Transform3D>();
    bool?[] _hangs = Array.Empty<bool?>();   // as written into the meshes; null: not yet
    readonly SeenMesh _rings, _frames, _leaves, _covers, _lamps;   // the door to the room and its two leaves; per port its cover and its lamp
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
    const double LineM = 0.9, LineOutM = 0.45;   // in line outside: from one to the next, and the first row past the pad's middle: whoever comes out steps down before them
    const float PortY = 1.4f;
    const int MaxShownPorts = 16;
    readonly Mesh _ring;
    // the platforms, by how wide they are (cm): the frame and the grating in it
    readonly Dictionary<int, (SeenMesh Frame, SeenMesh Grate)> _pads = new();
    // the ports' lids as seen from inside, by the size of the port (mm); only with the roofs off
    readonly Dictionary<int, (SeenMesh Mesh, MultiMeshInstance3D Node)> _lids = new();
    (SeenMesh? Mesh, int At)[] _lidOf = Array.Empty<(SeenMesh?, int)>();
    float[] _lidAt = Array.Empty<float>();
    readonly Material _mat;
    bool _cut;
    const float HallDoorDownM = DoorFootM - 0.06f;   // a hall's floor lies on the ground

    /// <summary>A small sealed vessel, shut whatever the roofs are: people wait for it in the room it docks on. A hall (data: waiting_room) is a room like any other.</summary>
    public static bool Shut(BuildingDef def) => def.Special is { Kind: "airlock" } sp && sp.Num.GetValueOrDefault("waiting_room") == 0;
    /// <summary>Does it stay closed with the roofs off? Not if data/inside.json has its inside.</summary>
    public static bool Sealed(BuildingDef def, Models.Model model) => Shut(def) && !model.Parts.Any(p => p.Room != null);

    public LockLayer()
    {
        var mat = _mat = BuildingLayer.VertexMaterial();
        var hung = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = Models.Models.CrewFigure(suit: true, detail: true) };
        AddChild(new MultiMeshInstance3D { Multimesh = hung, MaterialOverride = CrewLayer.Figure(suit: true, detail: true) });
        _suits = new SeenMesh(hung, Transform3D.Identity);
        var lk = ViewStyle.Lock;
        var k = ViewStyle.Kit;
        // one ring, built once in its own frame (facing +z), drawn as instances
        var axisZ = new Basis(Vector3.Right, Mathf.Pi / 2);   // a cylinder's axis is y: lay it along z
        var ringMesh = MeshMerge.Build(new List<(Mesh, Transform3D, Color)>
        {
            (new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 0.08f, RadialSegments = 16, Rings = 1 }, new Transform3D(axisZ, Vector3.Zero), k.Dark.Lightened(0.1f)),
            (new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.22f, Height = 0.06f, RadialSegments = 16, Rings = 1 }, new Transform3D(axisZ, new Vector3(0, 0, 0.03f)), k.Steel),
        });
        SeenMesh Many(Mesh mesh) => this.Many(mesh, mat).Mesh;
        _rings = Many(ringMesh); _ring = ringMesh;
        // the door to the room, facing +z: a frame with a dark way through and two leaves that slide apart over it
        const float dh = DoorH, foot = DoorFootM;
        var steel = ViewStyle.HullFrame;
        var frame = new List<(Mesh, Transform3D, Color)> { (new BoxMesh { Size = new Vector3(DoorW, dh, 0.02f) }, new Transform3D(Basis.Identity, new Vector3(0, foot + dh / 2, 0.03f)), new Color(0.05f, 0.05f, 0.055f, HullLook.Matte)) };
        foreach (float s in new[] { -1f, 1f })
        {
            frame.Add((new BoxMesh { Size = new Vector3(0.09f, dh + 0.18f, 0.12f) }, new Transform3D(Basis.Identity, new Vector3(s * (DoorW / 2 + 0.045f), foot + dh / 2, 0.05f)), steel));
            frame.Add((new BoxMesh { Size = new Vector3(2 * DoorW, 0.09f, 0.15f) }, new Transform3D(Basis.Identity, new Vector3(0, foot + dh / 2 + s * (dh / 2 + 0.045f), 0.06f)), s > 0 ? lk.Band : steel));   // the rails the leaves run on
        }
        _frames = Many(MeshMerge.Build(frame));
        var leaf = new List<(Mesh, Transform3D, Color)>
        {
            (new BoxMesh { Size = new Vector3(DoorW / 2 - 0.004f, dh - 0.01f, 0.05f) }, new Transform3D(Basis.Identity, new Vector3(DoorW / 4, foot + dh / 2, 0.085f)), ViewStyle.HullWhite),
            (new BoxMesh { Size = new Vector3(0.035f, dh - 0.02f, 0.06f) }, new Transform3D(Basis.Identity, new Vector3(0.02f, foot + dh / 2, 0.085f)), lk.Hazard),
            (new BoxMesh { Size = new Vector3(0.14f, 0.34f, 0.06f) }, new Transform3D(Basis.Identity, new Vector3(DoorW / 4 + 0.02f, foot + dh / 2, 0.085f)), new Color(0.05f, 0.08f, 0.10f, HullLook.Glass)),
            (new BoxMesh { Size = new Vector3(DoorW / 2 - 0.06f, 0.03f, 0.06f) }, new Transform3D(Basis.Identity, new Vector3(DoorW / 4 + 0.01f, foot + dh * 0.2f, 0.085f)), steel),
            (new BoxMesh { Size = new Vector3(DoorW / 2 - 0.06f, 0.03f, 0.06f) }, new Transform3D(Basis.Identity, new Vector3(DoorW / 4 + 0.01f, foot + dh * 0.8f, 0.085f)), steel),
        };
        _leaves = Many(MeshMerge.Build(leaf));
        // a port's cover, hung by its top edge: it lies over the port when no suit is there and flips up out of the way of one
        var cover = new List<(Mesh, Transform3D, Color)>
        {
            (new CylinderMesh { TopRadius = 0.265f, BottomRadius = 0.285f, Height = 0.05f, RadialSegments = 20, Rings = 1 }, new Transform3D(axisZ, new Vector3(0, -CoverDropM, 0.025f)), ViewStyle.HullWhite),
            (new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.10f, Height = 0.03f, RadialSegments = 14, Rings = 1 }, new Transform3D(axisZ, new Vector3(0, -CoverDropM, 0.06f)), lk.Band),
            (new BoxMesh { Size = new Vector3(0.05f, 0.24f, 0.03f) }, new Transform3D(Basis.Identity, new Vector3(0, -0.10f, 0.055f)), steel),
            (new BoxMesh { Size = new Vector3(0.20f, 0.05f, 0.06f) }, new Transform3D(Basis.Identity, new Vector3(0, 0, 0.02f)), steel),
        };
        _covers = Many(MeshMerge.Build(cover));
        var lamp = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new BoxMesh { Size = new Vector3(0.16f, 0.045f, 0.05f) } };
        AddChild(new MultiMeshInstance3D { Multimesh = lamp, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true } });
        _lamps = new SeenMesh(lamp, Transform3D.Identity);
        _byArrival = (a, b) => _t1[a] != _t1[b] ? _t1[a].CompareTo(_t1[b]) : a.CompareTo(b);
    }

    (SeenMesh Mesh, MultiMeshInstance3D Node) Many(Mesh mesh, Material look)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
        var node = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = look };
        AddChild(node);
        return (new SeenMesh(mm, Transform3D.Identity), node);
    }

    /// <summary>The platform before a bank of ports so wide (x across, z out): a frame of angle steel, a striped lip where one steps down, open grating in it. What it stands on: PadFooting.cs.</summary>
    (SeenMesh Frame, SeenMesh Grate) Platform(float wide)
    {
        var lk = ViewStyle.Lock;
        const float deep = (float)PadDeepM, top = PadTopM, rail = 0.05f;
        var parts = new List<(Mesh, Transform3D, Color)>();
        void Box(float sx, float sy, float sz, float x, float y, float z, Color c) => parts.Add((new BoxMesh { Size = new Vector3(sx, sy, sz) }, new Transform3D(Basis.Identity, new Vector3(x, y, z)), c));
        foreach (float s in new[] { -1f, 1f })
        {
            Box(rail, top, deep, s * (wide - rail) / 2, top / 2 + 0.004f, 0, ViewStyle.HullFrame);
            Box(wide - 2 * rail, top, rail, 0, top / 2 + 0.002f, s * (deep - rail) / 2, ViewStyle.HullFrame);
        }
        int bays = Math.Max(1, (int)Mathf.Round(wide / 1.5f));
        for (int i = 1; i < bays; i++) Box(0.04f, top - 0.004f, deep - 2 * rail, (i / (float)bays - 0.5f) * wide, top / 2, 0, ViewStyle.HullFrame);
        int stripes = (int)(wide / 0.19f); float each = (wide - 0.06f) / stripes;
        for (int i = 0; i < stripes; i++) Box(each * 0.94f, 0.012f, rail - 0.006f, (i + 0.5f - stripes / 2f) * each, top + 0.006f, (deep - rail) / 2, i % 2 == 0 ? lk.Hazard : ViewStyle.HullFrame);
        var sheet = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/grate.gdshader") };
        var size = new Vector2(wide - 2 * rail, deep - 2 * rail);
        sheet.SetShaderParameter("half_size", size / 2); sheet.SetShaderParameter("steel", lk.Grate); sheet.SetShaderParameter("dusty", Inside.Book.PadDust);
        if (Loose != null) sheet.SetShaderParameter("dust", Loose.Regolith.First(r => r.Item1 == "soil_dusty").Item2 * Inside.Book.PadDustTone);   // the dirt it stands on
        Light(sheet);
        var grate = Many(new PlaneMesh { Size = size, CenterOffset = new Vector3(0, top - 0.006f, 0) }, sheet);
        return (Many(MeshMerge.Build(parts), _mat).Mesh, grate.Mesh);
    }
    const float PadTopM = 0.06f, PadLiftM = 0.3f;

    public int Made { get; private set; }

    public void PiecesOf(int building, List<Roofs.Piece> into)
    {
        foreach (var L in _locks)
            if (L.BIndex == building)
                for (int at = L.PortStart; at < L.PortStart + L.Drawn && at < _lidOf.Length; at++)
                    if (_lidOf[at] is { Mesh: { } lid, At: var k }) into.Add(new Roofs.Piece(lid, k, _mat, GeometryInstance3D.ShadowCastingSetting.Off, false, false));
    }

    /// <summary>With the roofs off one sees the lids of the ports from inside.</summary>
    public void SetCutaway(bool on) { if (_cut == on) return; _cut = on; foreach (var (_, node) in _lids.Values) node.Visible = on; }

    /// <summary>Where a walk outside begins and ends at each airlock: before its outer door (sim metres).</summary>
    public IEnumerable<(double X, double Y)> Doors() => _locks.Select(l => (l.Cx + l.OutX * (l.Reach + 1.2), l.Cy + l.OutY * (l.Reach + 1.2)));

    /// <summary>On a layout change: where each lock, its ports, its suits and its pad are.</summary>
    public void Build(ColonySnapshot s, GameData data)
    {
        var before = _locks;
        _locks = new(); _byId.Clear();
        var suits = new List<Transform3D>();
        var pads = new Dictionary<int, List<Transform3D>>();
        var stood = new List<(string, Transform3D, float)>();
        var lids = new List<int>();   // per port the size of its lid, 0 for none
        var rings = new List<Transform3D>();
        _cells.Clear();
        var lk = ViewStyle.Lock;
        for (int bi = 0; bi < s.Buildings.Count; bi++)
        {
            var b = s.Buildings[bi];
            if (b.Lock is not { } ls || !data.Buildings.TryGetValue(b.Kind, out var def)) continue;
            var L = new Lock { Id = b.Id, Cx = b.X, Cy = b.Y, Ports = ls.Ports, PortStart = suits.Count, BIndex = bi, Hall = !Shut(def) };
            // the way out, as the sim finds it: away from the nearest room of its site, along the axis the two do not overlap on
            BuildingSnap? room = null; double best = double.PositiveInfinity;
            foreach (var r in s.Buildings)
            {
                if (ReferenceEquals(r, b) || !r.Indoor || r.Lock != null || r.Site != b.Site) continue;
                double gap = r.Box.GapTo(b.Box).Gap;
                if (gap < best) { best = gap; room = r; }
            }
            var by = (room ?? b).Box;
            var (dx, dy) = room != null ? by.Local(b.X, b.Y) : (1, 0);   // in the room's own frame, as in the sim
            var (rx, ry) = by.Reach(b.Box);
            bool alongX = room == null || Math.Abs(dx) - by.Hx - rx > Math.Abs(dy) - by.Hy - ry;
            (L.OutX, L.OutY) = alongX ? by.Out(dx >= 0 ? 1 : -1, 0) : by.Out(0, dy >= 0 ? 1 : -1);
            L.Reach = b.Box.Wall(L.OutX, L.OutY);
            L.Across = b.Box.Wall(-L.OutY, L.OutX);
            // the outer end, away from the room: a ring per port across it at chest height, a suit on each, the pad on the ground before it
            var outW = new Vector3((float)L.OutX, 0, (float)-L.OutY);         // the way out, in the scene
            var acrossW = Vector3.Up.Cross(outW);
            var faceW = new Vector3((float)b.X, (float)b.Z, (float)-b.Y) + outW * (float)(L.Reach + 0.1);
            int n = Math.Clamp(ls.Ports, 1, MaxShownPorts);
            L.Drawn = n;
            L.CycleS = ls.CycleS;
            if (before.Find(o => o.Id == b.Id && o.Drawn == n) is { } was) { L.Suit = was.Suit; L.Taken = was.Taken; }
            else
            {
                int out_ = s.Colonists.Count(c => c.Alive && c.Outside && c.AirlockId == b.Id);
                L.Suit = Enumerable.Range(0, n).Select(k => k < n - out_).ToArray();
                L.Taken = Enumerable.Repeat(-1, n).ToArray();
            }
            float step = Models.Models.PortStep(n, 2 * (float)L.Across);
            L.DeckZ = b.Z + Models.Models.LockDeckY; L.Step = step;
            int lid = !L.Hall && !Sealed(def, BuildingLayer.ModelOf(def, data)) ? (int)Mathf.Round(1000 * Mathf.Min(0.30f, step * 0.46f)) : 0;
            for (int k = 0; k < n; k++) lids.Add(lid);
            var suitBasis = new Basis(Vector3.Up.Cross(outW), Vector3.Up, outW);   // a figure faces +z: out, its back to the hull
            for (int k = 0; k < n; k++)
            {
                var at = faceW + acrossW * ((k - (n - 1) / 2f) * step);
                suits.Add(new Transform3D(suitBasis, at + outW * 0.22f + new Vector3(0, PortY - 1.08f, 0)));
                rings.Add(new Transform3D(suitBasis, at + new Vector3(0, PortY, 0)));
            }
            L.RoomDoor = new Transform3D(new Basis(Vector3.Up.Cross(-outW), Vector3.Up, -outW), new Vector3((float)b.X, (float)b.Z, (float)-b.Y) - outW * (float)(L.Reach - 0.02) - new Vector3(0, L.Hall ? HallDoorDownM : 0, 0));
            float padW = 2 * (float)L.Across, padAt = (float)(PadOutM + PadDeepM / 2);
            var padBasis = new Basis(acrossW, Vector3.Up, outW);
            var padMid = faceW + outW * padAt;
            // it lies on the highest of the ground under it: the bank where the levelled ground ends may begin here
            float lift = 0;
            for (int i = -2; i <= 2; i++)
                foreach (float z in new[] { -0.5f, 0f, 0.5f })
                {
                    var on = padMid + acrossW * (padW * i / 4) + outW * (z * (float)PadDeepM);
                    lift = Mathf.Max(lift, OnLand.At(on.X, -on.Z) - padMid.Y + 0.01f);
                }
            padMid.Y += Mathf.Min(lift, PadLiftM);
            int cm = (int)Mathf.Round(padW * 100);
            if (!pads.TryGetValue(cm, out var wide)) pads[cm] = wide = new();
            wide.Add(new Transform3D(padBasis, padMid));
            L.PadX = padMid.X; L.PadY = -padMid.Z; L.PadZ = padMid.Y; L.PadRunM = 2 * Inside.Book.Footing.StepRunM;
            stood.Add((b.Id, new Transform3D(padBasis, padMid), padW));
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
        _suits.Resize(_portSuit.Length);
        _hangs = new bool?[_portSuit.Length];
        Foot(stood);
        foreach (int cm in pads.Keys) if (!_pads.ContainsKey(cm)) _pads[cm] = Platform(cm / 100f);
        foreach (var (cm, (frame, grate)) in _pads) { var at = pads.GetValueOrDefault(cm) ?? new(); Fill(frame, at); Fill(grate, at); }
        _lidOf = new (SeenMesh?, int)[lids.Count]; _lidAt = Enumerable.Repeat(-1f, lids.Count).ToArray();
        foreach (int size in lids.Where(x => x > 0).Distinct()) if (!_lids.ContainsKey(size)) { var made = Many(Models.Models.PortLid(size / 1000f), _mat); made.Node.Visible = _cut; made.Node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; _lids[size] = made; }
        foreach (var (size, (mesh, _)) in _lids)
        {
            int n = 0;
            for (int k = 0; k < lids.Count; k++) if (lids[k] == size) _lidOf[k] = (mesh, n++);
            mesh.Resize(n);
        }
        Fill(_rings, rings);
        _portRing = rings.ToArray();
        _coverAt = Enumerable.Repeat(-1f, _portRing.Length).ToArray(); _lampAt = Enumerable.Repeat(-1, _portRing.Length).ToArray();
        _covers.Resize(_portRing.Length); _lamps.Resize(_portRing.Length);
        _leaves.Resize(2 * _locks.Count);
        Fill(_frames, _locks.Select(l => l.RoomDoor).ToList());
        _for = null; Made++;
        Apply(s);
    }

    /// <summary>Per snapshot: the free suits, and who is cycling or queued where.</summary>
    public void Apply(ColonySnapshot s)
    {
        if (ReferenceEquals(s, _for)) return;
        _for = s;
        foreach (var L in _locks)
            if (L.BIndex < s.Buildings.Count && s.Buildings[L.BIndex].Lock is { } ls) L.Cycling = ls.Cycling;
        int n = s.Colonists.Count;
        if (_rank.Length != n)
        {
            int old = _rank.Length;
            _rank = new int[n]; _lockOf = new int[n]; _t1 = new double[n]; _ends = new double[n * 8];
            Array.Resize(ref _trips, n);
            for (int i = old; i < n; i++) _trips[i] = new Trip(-1, -1, 0, false, s.Colonists[i].Outside);
            foreach (var L in _locks) for (int k = 0; k < L.Drawn; k++) if (L.Taken[k] >= n) L.Taken[k] = -1;
        }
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
        for (int i = 0; i < n; i++) Follow(i, s.Colonists[i], s.TimeS);
        WriteSuits(s.TimeS);
    }

    // ---- a trip through a suitport. Per colonist: the lock and ring they use, when it began, which way; and which side they were on last
    readonly record struct Trip(int Lock, int Ring, double FromS, bool Out, bool WasOutside, Vector3 From = default, float Yaw = 0);
    Trip[] _trips = Array.Empty<Trip>();

    /// <summary>Per snapshot: colonist i takes a ring when their cycle starts, and leaves it as they found it, less or plus a suit.</summary>
    void Follow(int i, CrewMemberSnap c, double now)
    {
        var trip = _trips[i];
        bool cycling = _rank[i] == -2 && _lockOf[i] >= 0;
        if (trip.Ring >= 0 && (!cycling || trip.Lock != _lockOf[i] || trip.Lock >= _locks.Count))   // done
        {
            if (trip.Lock < _locks.Count && _locks[trip.Lock] is var L && trip.Ring < L.Drawn && L.Taken[trip.Ring] == i)
            {
                L.Taken[trip.Ring] = -1;
                L.Suit[trip.Ring] = !c.Outside;
            }
            trip = trip with { Ring = -1, WasOutside = c.Outside };
        }
        else if (!cycling && trip.WasOutside != c.Outside && c.AirlockId != null && _byId.TryGetValue(c.AirlockId, out int at))
        {
            // the game ran so fast that the cycle fell between two snapshots: the suit is gone, or back, all the same
            int k = FreeRing(_locks[at], withSuit: c.Outside, i);
            if (k >= 0) _locks[at].Suit[k] = !c.Outside;
        }
        if (cycling && trip.Ring < 0)
        {
            var L = _locks[_lockOf[i]];
            int k = FreeRing(L, withSuit: !c.Outside, i);
            if (k < 0) k = FreeRing(L, withSuit: c.Outside, i);   // no ring as they would like it: a suit handed through from inside, or a spare moved over
            if (k >= 0) { L.Taken[k] = i; trip = new Trip(_lockOf[i], k, now, !c.Outside, c.Outside, StandsAt(L, k, i, out float yaw), yaw); }
        }
        _trips[i] = trip with { WasOutside = c.Outside };
    }

    /// <summary>Where somebody stands who is about to step back to ring k, and the way they look: as they were drawn last, or on the pad before it.</summary>
    Vector3 StandsAt(Lock L, int k, int i, out float yaw)
    {
        var hung = _portSuit[L.PortStart + k];
        yaw = Mathf.Atan2(-hung.Basis.Z.X, -hung.Basis.Z.Z);
        var feet = CrewLayer.FeetNow;
        var pad = hung.Origin + hung.Basis.Z * StepOutM;
        return i < feet.Length && new Vector2(feet[i].X - pad.X, feet[i].Z - pad.Z).Length() < 3 ? feet[i] : pad;
    }
    const float StepOutM = (float)(PadOutM + PadDeepM / 2 - 0.12);

    /// <summary>How far a trip is through its cycle at time t, 0 to 1. Those who start together are a moment apart.</summary>
    static double Gone(in Trip trip, Lock L, int who, double t)
    {
        if (L.CycleS <= 0) return 1;
        double late = Machines.Book.PortSpread * (who * 0.618034 % 1);
        return Math.Clamp(((t - trip.FromS) / L.CycleS - late) / (1 - Machines.Book.PortSpread), 0, 1);
    }

    /// <summary>The way somebody in line at a lock looks: at its door. Null for anybody else.</summary>
    public float? Faces(CrewMemberSnap c)
    {
        if (c.Index >= _rank.Length || _rank[c.Index] < 0 || _lockOf[c.Index] < 0) return null;
        var L = _locks[_lockOf[c.Index]];
        double s = c.Outside ? -1 : 1;
        return Mathf.Atan2((float)(s * L.OutX), (float)(-s * L.OutY));
    }

    static int FreeRing(Lock L, bool withSuit, int i)
    {
        for (int k = 0; k < L.Drawn; k++)
        {
            int r = (k + i) % L.Drawn;
            if (L.Taken[r] < 0 && L.Suit[r] == withSuit) return r;
        }
        return -1;
    }

    // the trip as shares of its cycle: they climb in through the back and the suit wakes, a moment to check it over, then off the ring and down
    // to the pad. Coming in: a turn, their back to the ring, a few careful steps back to it, then they stand still while they climb out through the pack.
    // When the steps fall is data/machines.json's
    const double WakeFrom = 0.10, WakeTo = 0.40;   // at a hall, where one does not see them walk to their port

    /// <summary>Is whoever makes this trip still inside, on the way to their suit or out of it (their suit hangs empty)?</summary>
    bool Indoors(in Trip trip, Lock L, int who, double t)
    {
        if (L.Hall) return false;
        double gone = Gone(trip, L, who, t);
        return (trip.Out ? gone : 1 - gone) < Machines.Book.ClimbIn.To;
    }

    /// <summary>Colonist c in a running cycle and still inside the lock at time t: where they are between the room's door and their port.</summary>
    public bool Within(CrewMemberSnap c, double t, out Transform3D at, out float phase, out bool walking)
    {
        at = Transform3D.Identity; phase = 0; walking = false;
        if (!Hidden(c) || c.Index >= _trips.Length || _trips[c.Index] is not { Ring: >= 0 } trip || trip.Lock >= _locks.Count) return false;
        var L = _locks[trip.Lock];
        if (trip.Ring >= L.Drawn || !Indoors(trip, L, c.Index, t)) return false;
        var book = Machines.Book;
        double gone = Gone(trip, L, c.Index, t);
        float u = (float)(trip.Out ? gone : 1 - gone), way = Mathf.SmoothStep(book.WalkIn.From, book.WalkIn.To, u), climb = Mathf.SmoothStep(book.ClimbIn.From, book.ClimbIn.To, u);
        walking = way > 0 && way < 1;
        // along the way out from the lock's middle, and across it: single file from the door, then each to their own port
        double side = (trip.Ring - (L.Drawn - 1) / 2.0) * L.Step, near = Math.Clamp(side, -DeckHalfM, DeckHalfM);
        double from = -(L.Reach - 0.55), to = L.Reach - 0.85, along = from + (to - from) * way + ClimbInM * climb;
        double fan = Mathf.SmoothStep(0.35f, 1f, way), across = near * (0.15 + 0.85 * fan) + (side - near) * climb;
        var outW = new Vector3((float)L.OutX, 0, (float)-L.OutY); var acrossW = Vector3.Up.Cross(outW);
        var p = new Vector3((float)L.Cx, (float)L.DeckZ + ClimbUpM * climb, (float)-L.Cy) + outW * (float)along + acrossW * (float)across;
        float far = (float)(to - from);
        phase = Mathf.PosMod(way * Mathf.Max(2, Mathf.Round(far / (float)Motions.Book.Stroll.StepM)) * Mathf.Pi, Mathf.Tau);
        var looks = trip.Out || climb > 0 ? outW : -outW;   // out of the suit backwards, then round and off to the room
        at = new Transform3D(new Basis(Vector3.Up.Cross(looks), Vector3.Up, looks), p);
        return true;
    }
    const float DeckHalfM = 0.55f, ClimbUpM = 0.32f, ClimbInM = 0.55f;

    /// <summary>Colonist c in a running cycle at time t: where their suit is, its walk's phase, and how awake it is (0 hangs empty, 1 somebody is in it).</summary>
    public bool Suited(CrewMemberSnap c, double t, out Transform3D at, out float phase, out bool walking, out float awake)
    {
        at = Transform3D.Identity; phase = 0; walking = false; awake = 1;
        if (!Hidden(c) || c.Index >= _trips.Length || _trips[c.Index] is not { Ring: >= 0 } trip || trip.Lock >= _locks.Count) return false;
        var L = _locks[trip.Lock];
        if (trip.Ring >= L.Drawn) return false;
        if (Indoors(trip, L, c.Index, t)) return false;
        double gone = Gone(trip, L, c.Index, t), u = trip.Out ? gone : 1 - gone;
        var (wakes, woke) = L.Hall ? (WakeFrom, WakeTo) : (Machines.Book.Wake.From, Machines.Book.Wake.To);
        awake = (float)Math.Clamp((u - wakes) / (woke - wakes), 0, 1);
        var hung = _portSuit[L.PortStart + trip.Ring];
        var book = Machines.Book;
        var pad = trip.Out ? hung.Origin + hung.Basis.Z * StepOutM : trip.From;
        pad.Y = PadTop(pad.X, -pad.Z, OnLand.At(pad.X, -pad.Z));
        var (from, to) = trip.Out ? book.StepOut : book.StepBack;
        float part = Mathf.SmoothStep(from, to, (float)gone), off = trip.Out ? part : 1 - part;   // 0 on the ring, 1 at the pad
        walking = part > 0 && part < 1;
        var careful = Motions.Book.Careful;
        float far = new Vector2(pad.X - hung.Origin.X, pad.Z - hung.Origin.Z).Length();
        phase = Mathf.PosMod(off * Mathf.Max(2, Mathf.Round(far / (float)careful.StepM)) * Mathf.Pi, Mathf.Tau);   // stepping back, the legs go back with them
        var p = hung.Origin.Lerp(pad, off);
        p.Y = Mathf.Lerp(hung.Origin.Y, pad.Y, Mathf.SmoothStep(0, 0.4f, off));   // a step down from the ring, a step up to it
        var turned = hung.Basis;
        if (!trip.Out)
        {
            float ring = Mathf.Atan2(hung.Basis.Z.X, hung.Basis.Z.Z), u1 = Mathf.SmoothStep(book.TurnRound.From, book.TurnRound.To, (float)gone);
            turned = new Basis(Vector3.Up, Mathf.LerpAngle(trip.Yaw, ring, u1));
        }
        at = new Transform3D(turned, p);
        return true;
    }

    void WriteSuits(double t)
    {
        var gone = new Transform3D(Basis.FromScale(Vector3.Zero), new Vector3(0, -100, 0));
        foreach (var L in _locks)
            for (int k = 0; k < L.Drawn; k++)
            {
                int who = L.Taken[k];
                bool hangs = who < 0 ? L.Suit[k] : who < _trips.Length && _trips[who] is { Ring: >= 0 } trip && Indoors(trip, L, who, t);   // one with somebody in it is drawn with the crew
                int at = L.PortStart + k;
                if (_hangs[at] == hangs) continue;
                _hangs[at] = hangs;
                Write(_suits.All, at, hangs ? _portSuit[at] : gone, 16);
                var empty = CrewLayer.HangsEmpty(at * 0.618f % 1);
                (_suits.All[at * 16 + 12], _suits.All[at * 16 + 13], _suits.All[at * 16 + 14], _suits.All[at * 16 + 15]) = (empty.R, empty.G, empty.B, empty.A);
                _suits.Changed();
            }
    }

    // ---- the doors (data/machines.json, airlock)

    const float DoorW = 0.80f, DoorH = 1.44f, DoorFootM = 0.60f, CoverDropM = 0.285f;
    Transform3D[] _portRing = Array.Empty<Transform3D>();
    float[] _coverAt = Array.Empty<float>();   // how far down each cover is drawn
    int[] _lampAt = Array.Empty<int>();        // each lamp's colour: 0 a suit is ready, 1 somebody is at it, 2 the same between two blinks, 3 empty
    static readonly Color[] LampColours = { new(0.10f, 0.85f, 0.35f), new(1.0f, 0.55f, 0.05f), new(0.25f, 0.13f, 0.02f), new(0.45f, 0.05f, 0.04f) };

    /// <summary>What the ports let off this frame.</summary>
    public readonly List<(Machines.Spray What, Vector3 At, float PerS)> Sprays = new();

    /// <summary>Once a frame, before See: every door where the sim's cycle has it at time t. blink: seconds of view time.</summary>
    public void Move(double t, double blink)
    {
        WriteSuits(t);
        Sprays.Clear();
        var book = Machines.Book;
        bool leaves = false, covers = false, lamps = false;
        for (int l = 0; l < _locks.Count; l++)
        {
            var L = _locks[l];
            float open = 0;
            for (int k = 0; k < L.Drawn; k++)
            {
                int at = L.PortStart + k, who = L.Taken[k];
                float down = L.Suit[k] ? 0 : 1, swung = 0;
                int lamp = L.Suit[k] ? 0 : 3;
                if (who >= 0 && who < _trips.Length && _trips[who] is { Ring: >= 0 } trip)
                {
                    float u = (float)Gone(trip, L, who, t);
                    if (!trip.Out) u = 1 - u;
                    open = Mathf.Max(open, book.RoomDoor[u]);
                    down = book.PortCover[u];
                    swung = Mathf.SmoothStep(book.ClimbIn.From - 0.05f, book.ClimbIn.From, u) * (1 - Mathf.SmoothStep(book.ClimbIn.To, book.ClimbIn.To + 0.05f, u));
                    lamp = blink % book.BlinkS < book.BlinkS * 0.6f ? 1 : 2;
                    if (u >= book.VentFrom && u <= book.VentTo) Sprays.Add((Machines.Spray.Vapour, _portRing[at].Origin + _portRing[at].Basis.Z * 0.12f, book.VentPerS));
                }
                if (_lidOf[at].Mesh is { } lid && _lidAt[at] != swung)
                {
                    _lidAt[at] = swung;
                    float rim = Mathf.Min(0.30f, (float)L.Step * 0.46f);
                    Write(lid.All, _lidOf[at].At, _portRing[at] * new Transform3D(new Basis(Vector3.Up, Mathf.Pi - Mathf.DegToRad(105) * swung), new Vector3(rim, 0, -LidInM)));
                    lid.Changed();
                }
                if (_coverAt[at] != down)
                {
                    _coverAt[at] = down; covers = true;
                    var hinge = _portRing[at] * new Transform3D(new Basis(Vector3.Right, -Mathf.DegToRad(book.CoverUpDeg) * (1 - down)), new Vector3(0, CoverDropM, 0.065f));
                    Write(_covers.All, at, hinge);
                }
                if (_lampAt[at] != lamp)
                {
                    _lampAt[at] = lamp; lamps = true;
                    Write(_lamps.All, at, _portRing[at] * new Transform3D(Basis.Identity, new Vector3(0, -0.40f, 0.0f)), 16);
                    var c = LampColours[lamp]; int o = at * 16 + 12;
                    (_lamps.All[o], _lamps.All[o + 1], _lamps.All[o + 2], _lamps.All[o + 3]) = (c.R, c.G, c.B, 1);
                }
            }
            if (L.Open == open) continue;
            L.Open = open; leaves = true;
            Write(_leaves.All, 2 * l, L.RoomDoor * new Transform3D(Basis.Identity, new Vector3(open * DoorW * 0.46f, 0, 0)));
            Write(_leaves.All, 2 * l + 1, L.RoomDoor * new Transform3D(new Basis(Vector3.Back, Mathf.Pi), new Vector3(-open * DoorW * 0.46f, 2 * DoorFootM + DoorH, 0)));
        }
        if (leaves) _leaves.Changed();
        if (covers) _covers.Changed();
        if (lamps) _lamps.Changed();
    }

    const float LidInM = 0.36f;   // from the ring on the hull in to the lid on the wall's other face

    /// <summary>Once a frame: only the locks in view are drawn.</summary>
    public void See()
    {
        _frames.See(); _leaves.See(); _covers.See(); _lamps.See();
        _suits.See();
        foreach (var (frame, grate) in _pads.Values) { frame.See(); grate.See(); }
        if (_cut) foreach (var (lid, _) in _lids.Values) lid.See();
        _rings.See();
    }

    static long Key(long cx, long cy) => (cx << 32) ^ (cy & 0xffffffffL);

    static void Fill(SeenMesh mesh, List<Transform3D> xfs)
    {
        mesh.Resize(xfs.Count);
        for (int i = 0; i < xfs.Count; i++) Write(mesh.All, i, xfs[i]);
        mesh.Changed();
    }

    static void Write(float[] buf, int i, Transform3D xf, int stride = 12)
    {
        var b = xf.Basis; int o = i * stride;
        buf[o + 0] = b.Column0.X; buf[o + 1] = b.Column1.X; buf[o + 2] = b.Column2.X; buf[o + 3] = xf.Origin.X;
        buf[o + 4] = b.Column0.Y; buf[o + 5] = b.Column1.Y; buf[o + 6] = b.Column2.Y; buf[o + 7] = xf.Origin.Y;
        buf[o + 8] = b.Column0.Z; buf[o + 9] = b.Column1.Z; buf[o + 10] = b.Column2.Z; buf[o + 11] = xf.Origin.Z;
    }

    /// <summary>Colonist c (index into the newest snapshot) is in a running cycle: in the suit on its ring (<see cref="Suited"/>).</summary>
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
            int abreast = Math.Max(3, L.Drawn / 2);
            double a = (r % abreast - (abreast - 1) / 2.0) * LineM;
            if (c.Outside)   // at the pad, three abreast (more at a wide bank), rows back from the hull
            {
                double out_ = LineOutM + (r / abreast) * LineM;
                return (L.PadX + L.PadAx * a + L.PadNx * out_, L.PadY + L.PadAy * a + L.PadNy * out_);
            }
            if (L.Hall)      // the same inside, rows back from the ports
            {
                int row = r / abreast;
                if (row >= 3) row++;   // not on the benches
                if (row >= 6) row += 2;   // full: on in the room it docks on, past the wall between them
                double in_ = L.Reach - 1.25 - row * QueueStepM;
                return (L.Cx + L.OutX * in_ - L.OutY * a, L.Cy + L.OutY * in_ + L.OutX * a);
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
            if (!outside && !L.Hall && Math.Abs(along) <= L.Reach + 0.05 && Math.Abs(side) <= L.Across + 0.05)
            {
                double a = L.Reach + CabinInM;
                return (L.Cx - L.OutX * a - L.OutY * side, L.Cy - L.OutY * a + L.OutX * side);
            }
            if (outside && along > L.Reach - 0.1 && along < L.Reach + 2.0)
            {
                double w = L.Across - 0.9, s = Math.Clamp(side, -w, w);
                return (L.PadX + L.PadAx * s, L.PadY + L.PadAy * s);
            }
        }
        return (x, y);
    }

    /// <summary>For a card's picture: a suit on every port of an airlock that stands by itself (its outer end is the model's west).</summary>
    public static void Hang(Node3D on, BuildingDef def)
    {
        if (Current is not { } me || def.Special is not { Kind: "airlock" } sp) return;
        int n = (int)sp.Need("suitports");
        var figure = Models.Models.CrewFigure(suit: true, detail: true);
        foreach (bool suit in new[] { false, true })
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = suit ? figure : me._ring, InstanceCount = n };
            for (int k = 0; k < n; k++)
            {
                var at = new Vector3(-(float)def.FootprintW / 2 - 0.1f, PortY, (k - (n - 1) / 2f) * Models.Models.PortStep(n, (float)def.FootprintD));
                mm.SetInstanceTransform(k, new Transform3D(new Basis(Vector3.Up, -Mathf.Pi / 2), suit ? at + new Vector3(-0.22f, -1.08f, 0) : at));
                mm.SetInstanceCustomData(k, suit ? CrewLayer.HangsEmpty(k * 0.618f % 1) : new Color(0, 1, 0, 0));
            }
            on.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = suit ? CrewLayer.Figure(suit: true, detail: true) : BuildingLayer.VertexMaterial() });
        }
    }
}
