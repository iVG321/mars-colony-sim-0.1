using MarsColony.Core.Suit;

namespace MarsColony.Game.View;

/// The crew on the site (cloud build, placeholder-grade): a suited figure per colonist (three MultiMeshes shared by the whole crew), walking between the places the sim
/// sends them.
public partial class ColonistView : Node3D
{
    private sealed class One
    {
        public Vector3 Pos, Prev, Target; // Pos is what is drawn: between the last two ticks' positions
        public Vector3[]? Via;            // the route waypoints walked past in the last tick: the glide follows them (null: a straight glide)
        public float YawDeg;
        public bool Dead, Snapped, Inside, Selected;
        public bool Alarm;        // unselected and in Critical: the compact icon shows over them, and nothing else
        public Color Suit;
        public int Slot = -1; // index into the label pool while this colonist has text to show
        public bool Driving;  // aboard the rover: drives, leaves no footprints
        public Vector3 PrintFrom; // where the last footprint was laid, or the walk's start: the stride is counted from here
        public int Side = -1;     // which foot the next print is: alternates left and right
        public Transform3D? Indoor; // life inside: where they are drawn in a cut-away room (null: indoors unseen, or outdoors)
        public bool Tube;           // walking the tubes between rooms: no suit
        public IndoorPose Pose;
        public readonly List<(double Share, CardTone Level, string Text)> Bars = new(); // the status bars over a suited colonist (view only)
        public int BarSlot = -1;   // index into the bar pool, while Bars has any
    }

    public Func<float, float, float>? FloorUnder { get; set; }

    private bool Seen(One p) => !_far && (!p.Inside || p.Indoor != null);

    private static Vector3 At(One p) => p.Indoor?.Origin ?? p.Pos;

    private static float LabelLiftM(One p) => p.Indoor == null ? 2.9f : p.Pose switch { IndoorPose.Lying => 1.1f, IndoorPose.Seated => 2.0f, _ => 2.5f };

    private const float StackGapM = 0.2f;

    private static float NameLiftM(One p) => p.Selected && p.Bars.Count > 0 ? BarBaseM + BarStepM * (p.Bars.Count - 1) + WorldBar.HeightM / 2 + StackGapM : LabelLiftM(p);

    private static readonly Color[] Suits =
    [
        new(0.92f, 0.92f, 0.94f), new(0.95f, 0.62f, 0.20f), new(0.35f, 0.70f, 0.95f), new(0.75f, 0.45f, 0.85f),
        new(0.45f, 0.85f, 0.50f), new(0.90f, 0.40f, 0.45f),
    ];

    private static readonly Color SelectedSuit = new(1f, 0.85f, 0.3f);
    private static readonly Color DeadSuit = new(0.3f, 0.3f, 0.3f);
    private static readonly Color SuitTint = Colors.White, SelectedSuitTint = new(1f, 0.93f, 0.68f), DeadSuitTint = new(0.42f, 0.42f, 0.42f);

    private const float SuitScale = 1.2f;
    private static readonly Basis SuitBasis = Basis.FromScale(Vector3.One * SuitScale);

    private const float TurnRate = 6f;
    private readonly List<One> _people = new();
    private readonly Dictionary<(double X, double Y), MeshInstance3D> _orderMarks = new();   // by ground spot, metres
    private readonly Dictionary<(double X, double Y), Label3D> _orderTags = new();           // "queued" or "suspended" by the spot's ring
    private readonly List<Ping> _pings = new();                                               // rings that contract and fade at an order's spot
    private MeshInstance3D? _dotted;                                                          // dotted lines from walking colonists to their spots
    private List<(Vector3 A, Vector3 B)> _dottedNow = new();
    public static readonly Color OrderGreen = new(0.35f, 0.95f, 0.45f);
    private const float FlashS = 0.8f;
    private const float RefusedS = 0.8f;
    private MeshInstance3D _selectRing = null!, _hoverRing = null!;   // the ground ring under the selected colonist, and a fainter one under the pointer
    private int? _hover;                                              // 1-based colonist under the pointer (null for none)
    private readonly List<Label3D> _pool = new();   // the name label of each colonist with a label to show (made on first use, by slot)
    private readonly List<Sprite3D> _alarmMarks = new();   // the compact Critical icon over each colonist (made on first use, by index)
    // the figures (Models.Crew.cs), one MultiMesh per part for the whole crew: the suit, its team trim and its visor outdoors; the coveralls
    // (standing or seated) and the bare head indoors
    private MultiMesh _suit = null!, _trim = null!, _visor = null!, _stand = null!, _sit = null!, _head = null!;
    private int? _selected;
    private bool _far;
    private readonly List<Sprite3D> _dots = new();   // far zoom: one dot per colonist (UpdateDots)
    private readonly List<MeshInstance3D> _groupRings = new();   // the rings of a group's members (GroupSelected)

    private const float BodyHalfWidthM = 0.3f, BodyHeightM = 1.8f * SuitScale, DotHeightM = 1.1f;

    public bool Far
    {
        set => _far = value;
    }

    public float PickPadM { get; set; } = 0.4f;

    public override void _Ready()
    {
        var suit = new StandardMaterial3D { Roughness = 0.85f, MetallicSpecular = 0.25f, VertexColorUseAsAlbedo = true };
        var cloth = new StandardMaterial3D { Roughness = 0.9f, VertexColorUseAsAlbedo = true };
        var visor = new StandardMaterial3D { AlbedoColor = new Color(0.78f, 0.56f, 0.2f), Metallic = 0.5f, Roughness = 0.3f };
        _suit = Part(Models.CrewSuit, suit);
        _trim = Part(Models.CrewSuitTrim, cloth);
        _visor = Part(Models.CrewVisor, visor, colours: false);
        _stand = Part(Models.CrewClothesStanding, cloth);
        _sit = Part(Models.CrewClothesSeated, cloth);
        _head = Part(Models.CrewHead, cloth);
        _selectRing = GroundRing(ViewStyle.Accent, 0.9f);
        _hoverRing = GroundRing(ViewStyle.Accent, 0.4f);
        AddChild(_selectRing);
        AddChild(_hoverRing);
        AddChild(_prints);
    }

    private static MeshInstance3D GroundRing(Color colour, float alpha) => new()
    {
        Mesh = new TorusMesh { InnerRadius = 0.45f, OuterRadius = 0.6f },
        MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = new Color(colour, alpha),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Visible = false,
    };

    public int? Selected
    {
        set => _selected = value;
    }

    private static Vector3[] Points(IReadOnlyList<(double X, double Y)> waypoints) => waypoints.Select(q => new Vector3((float)q.X, ViewGround.At(q.X, q.Y), (float)q.Y)).ToArray();

    public void Hover(int? index) => _hover = index;

    public bool ShowNames { get; set; }

    private MultiMesh Part(Mesh mesh, Material material, bool colours = true)
    {
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = colours, Mesh = mesh };
        var node = new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = material, ExtraCullMargin = 4000 }; // spans the site; never cull by the origin
        AddChild(node);
        return multi;
    }

    private const int MaxGlideTicks = 3;
    private double _syncT = double.NaN;
    private double _simT;   // the sim time of the last tick: the prints' fade is measured from it

    // footprints (view only): a print each stride walked on the ground, a stride a step, the prints a hair off the centre line
    private const float PrintStrideM = 0.75f, PrintSideM = 0.1f, PrintLiftM = 0.14f;   // above the wear sheets (0.05 in the zone, 0.12 outside)
    private const float PrintTeleportM = 12f;   // a move this long between prints is a snap or a respawn, not a walk: no prints for it
    private readonly Footprints _prints = new();
    private Func<double, double, double>? _ground;   // the terrain under layout (x, y), for the prints' height

    public void Build(Sim sim)
    {
        _ground = (x, y) => ViewGround.At(x, y);   // terrain slice 3: the ground as drawn, pads levelled
        _prints.SetFade(TrailTiming.PrintFadeS(sim.SolS));   // footprints fade in two sols (TrailTiming.PrintFadeSols)
    }

    public float TickAlpha { get; set; }

    public void Sync(IReadOnlyList<ColonistStatus> crew, int? selected, double simT, double tickS, IReadOnlyList<IndoorPlace>? indoor = null, Func<IndoorPlace, Transform3D?>? indoorAt = null, SuitLifeRates? rates = null, IReadOnlySet<int>? critical = null)
    {
        _selected = selected;
        while (_people.Count < crew.Count) _people.Add(new One());
        bool newTick = simT != _syncT;
        bool jump = double.IsNaN(_syncT) || simT < _syncT || simT - _syncT > MaxGlideTicks * tickS;
        if (!double.IsNaN(_syncT) && simT < _syncT) _prints.Clear();   // a restart or a rewind: the old prints mean nothing now
        _syncT = _simT = simT;
        int needed = 0, barsUsed = 0;
        // each indoor place by its colonist, built once: a scan of every place per colonist was quadratic at 1000 colonists
        Dictionary<int, IndoorPlace>? indoorOf = null;
        if (indoor != null && indoorAt != null)
        {
            indoorOf = new Dictionary<int, IndoorPlace>(indoor.Count);
            foreach (var place in indoor) indoorOf.TryAdd(place.Colonist, place);
        }
        for (int i = 0; i < crew.Count; i++)
        {
            var c = crew[i];
            var p = _people[i];
            if (newTick) p.Prev = p.Target; // the tick just run becomes the glide's start; syncs within one tick leave it alone
            p.Target = new Vector3((float)c.X, ViewGround.At(c.X, c.Y), (float)c.Y);   // terrain slice 3: on the ground as drawn
            p.Via = c.Via is { Count: > 0 } via ? Points(via) : null;
            if (!p.Snapped || jump || c.Inside != null || p.Inside)
            {
                // inside a module nobody is seen, so a colonist who stepped out of the airlock appears at its door, not where they last were seen walking a tube
                p.Prev = p.Pos = p.Target;
                p.PrintFrom = p.Target;
                p.Snapped = true;
                p.Via = null;
            }
            p.Dead = c.Activity == Activity.Dead;
            p.Driving = c.Activity == Activity.Driving;
            p.Selected = selected == c.Index;
            p.Alarm = !p.Selected && !p.Dead && critical?.Contains(c.Index) == true;
            p.Suit = p.Dead ? DeadSuit : p.Selected ? SelectedSuit : Suits[i % Suits.Length];
            p.Inside = c.Inside != null; // sitting in a module slot: not on the site
            p.Tube = c.InTube && !c.InSuit;
            p.Indoor = null;
            if (p.Inside && indoorOf != null && indoorOf.TryGetValue(c.Index, out var place)) { p.Indoor = indoorAt!(place); p.Pose = place.Pose; }
            p.Bars.Clear();
            if (c.Gauge is { } gauge && rates != null) SuitBars(p, gauge, rates);
            p.BarSlot = barsUsed;
            foreach (var (share, level, text) in p.Bars)
            {
                var bar = BarAt(barsUsed++);
                bar.Show(share, level, text);
                bar.Visible = !_far && p.Selected;
            }
            bool name = Seen(p) && (p.Selected || ShowNames && !p.Driving);   // a name shows while its colonist is selected, or while N shows all names (not the crew seated in a vehicle: its own label speaks for them)
            if (!name) { p.Slot = -1; continue; }
            p.Slot = needed++;
            while (_pool.Count < needed) _pool.Add(MakeLabel());
            SetLabelText(_pool[p.Slot], (p.Selected ? "▶ " : "") + c.Name + ", " + c.Role + (c.InSuit ? " (in suit)" : "") + "\n" + c.Doing + (c.Day == null ? "" : "\n" + c.Day));
            _pool[p.Slot].Visible = true;
        }
        for (int s = needed; s < _pool.Count; s++) _pool[s].Visible = false;
        for (int s = barsUsed; s < _barPool.Count; s++) _barPool[s].Visible = false;
        for (int i = crew.Count; i < _people.Count; i++) _people[i].Slot = -1;
        SyncOrderMarks(crew);
    }

    private void SyncOrderMarks(IReadOnlyList<ColonistStatus> crew)
    {
        var wanted = crew.Where(c => c.OrderAt != null).Select(c => c.OrderAt!.Value).ToHashSet();
        var shown = crew.Where(c => c.OrderAt != null && c.Index == _selected).Select(c => c.OrderAt!.Value).ToHashSet();   // an order's ring and words are the selected colonist's
        var away = crew.Where(c => c.OrderAt != null).GroupBy(c => c.OrderAt!.Value).ToDictionary(g => g.Key, g => g.All(c => c.AwayAtMeal));
        var tags = new Dictionary<(double X, double Y), string>();
        foreach (var c in crew.Where(c => c.OrderAt != null))
        {
            var at = c.OrderAt!.Value;
            string? tag = c.OrderPaused ?? (c.OrderQueued ? "queued until back inside" : null);
            if (tag != null) tags[at] = tag;
        }
        foreach (var at in wanted)
        {
            if (!_orderMarks.TryGetValue(at, out var mark))
            {
                mark = new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 0.7f, OuterRadius = 0.95f },
                    MaterialOverride = new StandardMaterial3D { AlbedoColor = ViewStyle.Accent, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                AddChild(mark);
                _orderMarks[at] = mark;
            }
            mark.Position = new Vector3((float)at.X, 0.12f + ViewGround.At(at.X, at.Y), (float)at.Y);
            mark.Visible = !away[at] && shown.Contains(at);
            if (!_orderTags.TryGetValue(at, out var tag))
            {
                tag = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 40, PixelSize = 0.01f, OutlineSize = 8, NoDepthTest = true };
                AddChild(tag);
                _orderTags[at] = tag;
            }
            tag.Position = new Vector3((float)at.X, 2.2f + ViewGround.At(at.X, at.Y), (float)at.Y);
            tag.Text = tags.TryGetValue(at, out var words) ? words : "";
            tag.Visible = tag.Text.Length > 0 && !away[at] && shown.Contains(at);
        }
        foreach (var (at, mark) in _orderMarks) if (!wanted.Contains(at)) mark.Visible = false;
        foreach (var (at, tag) in _orderTags) if (!wanted.Contains(at)) tag.Visible = false;
        SyncDotted(crew);
    }

    private void SyncDotted(IReadOnlyList<ColonistStatus> crew)
    {
        var lines = new List<(Vector3 A, Vector3 B)>();
        foreach (var c in crew)
        {
            if (c.OrderAt is not { } at || c.Activity != Activity.Walking || c.Activity == Activity.Dead || c.Index != _selected) continue;
            var a = new Vector3((float)c.X, 0.15f + ViewGround.At(c.X, c.Y), (float)c.Y);
            var b = new Vector3((float)at.X, 0.15f + ViewGround.At(at.X, at.Y), (float)at.Y);
            if (a.DistanceTo(b) > 0.5f) lines.Add((a, b));
        }
        if (lines.SequenceEqual(_dottedNow)) return;
        _dottedNow = lines;
        if (lines.Count == 0)
        {
            if (_dotted != null) _dotted.Visible = false;
            return;
        }
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        foreach (var (a, b) in lines)
        {
            // a dash of 0.8 m, then a gap of 0.8 m: dotted, not solid
            var dir = (b - a).Normalized();
            float length = a.DistanceTo(b);
            for (float t = 0; t < length; t += 1.6f)
            {
                mesh.SurfaceAddVertex(a + dir * t);
                mesh.SurfaceAddVertex(a + dir * Mathf.Min(t + 0.8f, length));
            }
        }
        mesh.SurfaceEnd();
        _dotted ??= new MeshInstance3D { MaterialOverride = new StandardMaterial3D { AlbedoColor = ViewStyle.Accent, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        if (_dotted.GetParent() == null) AddChild(_dotted);
        _dotted.Mesh = mesh;
        _dotted.Visible = true;
    }

    public void Flash(double x, double y) => Mark(x, y, OrderGreen, FlashS, startScale: 1.6f);

    public void Refused(double x, double y) => Mark(x, y, ViewStyle.Alarm, RefusedS, startScale: 1.3f);

    /// One marker: a torus at the spot, animated in <see cref="AnimatePings"/> and freed when its life is up.
    private sealed class Ping
    {
        public MeshInstance3D Node = null!;
        public StandardMaterial3D Material = null!;
        public Color Colour;
        public float AgeS, LifeS, StartScale;
    }

    private void Mark(double x, double y, Color colour, float lifeS, float startScale)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = colour,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = true,   // a move into a module lands under its hull: the marker still shows
        };
        var node = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.7f, OuterRadius = 0.95f },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3((float)x, 0.2f + ViewGround.At(x, y), (float)y),
            Scale = Vector3.One * startScale,
        };
        AddChild(node);
        _pings.Add(new Ping { Node = node, Material = material, Colour = colour, LifeS = lifeS, StartScale = startScale });
    }

    private void AnimatePings(double delta)
    {
        for (int f = _pings.Count - 1; f >= 0; f--)
        {
            var p = _pings[f];
            p.AgeS += (float)delta;
            float t = Mathf.Clamp(p.AgeS / p.LifeS, 0f, 1f);
            if (t >= 1f) { p.Node.QueueFree(); _pings.RemoveAt(f); continue; }
            p.Node.Scale = Vector3.One * Mathf.Lerp(p.StartScale, 1f, Mathf.Min(t / 0.25f, 1f));
            p.Material.AlbedoColor = new Color(p.Colour, 1f - t * t);
        }
    }

    private void UpdateRings()
    {
        _selectRing.Visible = RingAt(_selected, _selectRing);
        _hoverRing.Visible = _hover != _selected && RingAt(_hover, _hoverRing);
        // a group's members each wear a ring (click picking spec G-R3)
        int shown = 0;
        foreach (int index in GroupSelected)
        {
            if (shown == _groupRings.Count)
            {
                _groupRings.Add(GroundRing(ViewStyle.Accent, 0.9f));
                AddChild(_groupRings[shown]);
            }
            _groupRings[shown].Visible = RingAt(index, _groupRings[shown]);
            shown++;
        }
        for (int k = shown; k < _groupRings.Count; k++) _groupRings[k].Visible = false;
    }

    private bool RingAt(int? index, MeshInstance3D ring)
    {
        if (_far || index is not int i || i < 1 || i > _people.Count) return false;
        var p = _people[i - 1];
        if (!Seen(p) || p.Dead) return false;
        ring.Position = At(p) + new Vector3(0, 0.08f, 0);
        return true;
    }

    private static (float Lateral, float Along) PrintJitter(int index)
    {
        uint h = (uint)index * 2654435761u;   // Knuth's multiplicative hash, then a xorshift-multiply mix
        h ^= h >> 15;
        h *= 2246822519u;
        h ^= h >> 13;
        float lateral = ((h & 0xFFFF) / 32767.5f - 1f) * PrintJitterSideM;
        float along = ((h >> 16) / 32767.5f - 1f) * PrintJitterStrideM;
        return (lateral, along);
    }

    private const float PrintJitterSideM = 0.06f, PrintJitterStrideM = 0.1f;   // the print scatter, each way (job 4)

    private void PlacePrints(One p)
    {
        Vector3 moved = new(p.Pos.X - p.PrintFrom.X, 0, p.Pos.Z - p.PrintFrom.Z);
        float d = moved.Length();
        if (p.Inside || p.Tube || p.Dead || p.Driving || d > PrintTeleportM) { p.PrintFrom = p.Pos; return; }
        if (d < PrintStrideM || _ground == null) return;
        Vector3 forward = moved / d;
        Vector3 right = forward.Cross(Vector3.Up);   // the walker's right-hand side, flat
        while (d >= PrintStrideM)
        {
            p.PrintFrom += forward * PrintStrideM;
            d -= PrintStrideM;
            p.Side = -p.Side;
            float ground = (float)_ground(p.PrintFrom.X, p.PrintFrom.Z) + PrintLiftM;
            var (lateral, along) = PrintJitter(_prints.Placed);
            float side = PrintSideM * p.Side + lateral;
            var at = new Vector3(p.PrintFrom.X + right.X * side + forward.X * along, ground, p.PrintFrom.Z + right.Z * side + forward.Z * along);
            _prints.Place(at, forward, _simT);
        }
    }

    public override void _Process(double delta)
    {
        AnimatePings(delta);
        float k = 1f - Mathf.Exp(-TurnRate * (float)delta);
        _nSuit = _nStand = _nSit = _nHead = 0;
        int count = _people.Count;
        EnsureCapacity(count);
        _prints.SetNow(_simT);
        _prints.Visible = !_far;
        for (int i = 0; i < count; i++)
        {
            var p = _people[i];
            var step = p.Target - p.Prev; // this tick's walk
            if (step.LengthSquared() > 0.0004f) // ease the heading round so turns at route corners don't snap
                p.YawDeg = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(p.YawDeg), Mathf.Atan2(step.X, step.Z), k));
            p.Pos = Glide.Along(p.Prev, p.Via, p.Target, TickAlpha);
            if (p.Tube && FloorUnder != null) p.Pos.Y = FloorUnder(p.Pos.X, p.Pos.Z);   // life inside: on an open room's floor, not under it
            if (p.Slot >= 0)
            {
                _pool[p.Slot].Position = At(p) + new Vector3(0, NameLiftM(p), 0);
            }
            for (int b = 0; b < p.Bars.Count; b++) _barPool[p.BarSlot + b].Position = p.Pos + new Vector3(0, BarBaseM + BarStepM * b, 0);
            PlacePrints(p);
            UpdateAlarmMark(i, p);
            if (p.Inside)
            {
                if (Seen(p)) DrawIndoor(p, i);
                continue;
            }
            if (_far) continue;
            var yaw = new Basis(Vector3.Up, Mathf.DegToRad(p.YawDeg));
            if (p.Tube)
            {
                p.Indoor = new Transform3D(yaw, p.Pos);   // drawn as indoors: no suit (and the rings, labels and picks follow the floor)
                p.Pose = IndoorPose.Standing;
                DrawIndoor(p, i);
                p.Indoor = null;
                continue;
            }
            // a dead colonist lies on their back on the ground; the living stand, life size times the suit's readability scale
            var root = p.Dead ? new Transform3D(yaw * DeadBasis * SuitBasis, p.Pos + yaw * new Vector3(0, 0.4f * SuitScale, -0.85f * SuitScale))
                              : new Transform3D(yaw * SuitBasis, p.Pos);
            int n = _nSuit++;
            _suit.SetInstanceTransform(n, root);
            _suit.SetInstanceColor(n, p.Dead ? DeadSuitTint : p.Selected ? SelectedSuitTint : SuitTint);
            _trim.SetInstanceTransform(n, root);
            _trim.SetInstanceColor(n, p.Suit);
            _visor.SetInstanceTransform(n, root);
        }
        _suit.VisibleInstanceCount = _trim.VisibleInstanceCount = _visor.VisibleInstanceCount = _nSuit;
        _stand.VisibleInstanceCount = _nStand;
        _sit.VisibleInstanceCount = _nSit;
        _head.VisibleInstanceCount = _nHead;
        UpdateRings();
        UpdateDots();
        NudgeLabels();
    }

    public Func<int, Pictogram?>? MarkPicture { get; set; }

    public int? MarkUnder(Camera3D camera, Vector2 screen)
    {
        for (int i = 0; i < _alarmMarks.Count; i++)
            if (Glyphs.Under(_alarmMarks[i], camera, screen)) return i + 1;
        return null;
    }

    private void UpdateAlarmMark(int i, One p)
    {
        if (!p.Alarm && i >= _alarmMarks.Count) return;
        while (_alarmMarks.Count <= i)
        {
            var mark = Glyphs.MakeMark();
            AddChild(mark);
            _alarmMarks.Add(mark);
        }
        bool shown = p.Alarm && Seen(p);
        var m = _alarmMarks[i];
        if (!shown && !m.Visible) return;   // hidden and staying hidden: nothing to write (at 1000 colonists, writing every mark every frame cost ~60 ms)
        m.Position = At(p) + new Vector3(0, BarBaseM, 0);
        Glyphs.ShowCritical(m, shown, shown ? MarkPicture?.Invoke(i + 1) : null);
    }

    // life inside: the figure in its place's frame (+z the way it faces).
    private int _nSuit, _nStand, _nSit, _nHead;   // instances written this frame, per MultiMesh
    private static readonly Basis DeadBasis = new(new Vector3(-1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 1, 0));
    private static readonly Transform3D StandHead = new(Basis.Identity, new Vector3(0, 1.6f, 0));
    private static readonly Transform3D SitHead = new(Basis.Identity, new Vector3(0, 1.25f, -0.03f));
    private static readonly Transform3D LieBody = new(DeadBasis, new Vector3(0, 0.11f, -0.92f));
    private static readonly Transform3D LieHead = new(DeadBasis, new Vector3(0, 0.12f, 0.68f));

    private void DrawIndoor(One p, int i)
    {
        var root = p.Indoor!.Value;
        var clothes = p.Suit;
        if (p.Pose == IndoorPose.Seated)
        {
            _sit.SetInstanceTransform(_nSit, root);
            _sit.SetInstanceColor(_nSit++, clothes);
        }
        else
        {
            _stand.SetInstanceTransform(_nStand, p.Pose == IndoorPose.Lying ? root * LieBody : root);
            _stand.SetInstanceColor(_nStand++, clothes);
        }
        var head = p.Pose switch { IndoorPose.Seated => SitHead, IndoorPose.Lying => LieHead, _ => StandHead };
        _head.SetInstanceTransform(_nHead, root * head);
        var skin = ViewStyle.Skin[i % ViewStyle.Skin.Length];
        _head.SetInstanceColor(_nHead++, p.Dead ? skin.Darkened(0.5f) : skin);
    }

    // The on-screen box of a label is its text measured in the label's font (a name has two lines: who, then what they are doing), plus the outline,
    // at the label's fixed pixel size; the boxes held fixed sizes before, too small for most two-line names, so labels overlapped (Ivo 2026-10-22)
    private const float LabelGapPx = 4;
    private readonly Font _labelFont = ThemeDB.FallbackFont;
    private readonly Dictionary<Label3D, (string Text, Vector2 SizeFontPx)> _measured = new();
    private readonly List<(Label3D Label, Rect2 Box)> _nudgeBoxes = new();
    private readonly List<Rect2> _nudgePlaced = new();
    private static readonly Comparison<(Label3D Label, Rect2 Box)> ByTop = (a, b) => a.Box.Position.Y.CompareTo(b.Box.Position.Y);

    private void NudgeLabels()
    {
        foreach (var name in _pool) name.Offset = Vector2.Zero;
        var cam = GetViewport()?.GetCamera3D();
        if (_far || cam == null) return;
        _nudgeBoxes.Clear();
        float viewScale = GetViewport().GetVisibleRect().Size.Y / 900f;   // the fixed pixel size is set for a 900 px tall view
        foreach (var p in _people)
        {
            if (p.Slot < 0) continue;
            var name = _pool[p.Slot];
            if (name.Visible) AddNudgeBox(cam, name, viewScale);
        }
        _nudgeBoxes.Sort(ByTop);
        _nudgePlaced.Clear();
        foreach (var (label, box) in _nudgeBoxes)
        {
            var moved = box;
            // push below each placed box it still touches; every push lands under that box, so this ends (the bound is for float
            // rounding: a box pushed to exactly the gap can still read as touching by one ulp, and would be pushed to the same place forever)
            int pushes = 0;
            for (int hit = FirstNudgeHit(moved); hit >= 0 && pushes <= _nudgePlaced.Count; hit = FirstNudgeHit(moved), pushes++)
                moved.Position = new Vector2(moved.Position.X, _nudgePlaced[hit].End.Y + LabelGapPx);
            _nudgePlaced.Add(moved);
            LabelBoard.Add(moved);   // the device and flow labels yield to a name on screen
            // the offset is in the label's font pixels, with y up; the push is in screen pixels, down
            label.Offset = new Vector2(0, -(moved.Position.Y - box.Position.Y) / ScreenPxPerFontPx(label, viewScale));
        }
    }

    private void SetLabelText(Label3D label, string text)
    {
        if (_measured.TryGetValue(label, out var m) && m.Text == text) return;
        label.Text = text;
        var size = _labelFont.GetMultilineStringSize(text, HorizontalAlignment.Center, -1, label.FontSize);
        _measured[label] = (text, size + Vector2.One * 2 * label.OutlineSize);
    }

    private static float ScreenPxPerFontPx(Label3D label, float viewScale) => ViewStyle.IconLabelPx / label.FontSize * viewScale;

    private void AddNudgeBox(Camera3D cam, Label3D label, float viewScale)
    {
        if (cam.IsPositionBehind(label.GlobalPosition) || !_measured.TryGetValue(label, out var m)) return;
        var size = m.SizeFontPx * ScreenPxPerFontPx(label, viewScale);
        var at = cam.UnprojectPosition(label.GlobalPosition); // the label hangs up from its anchor
        _nudgeBoxes.Add((label, new Rect2(at.X - size.X / 2, at.Y - size.Y, size.X, size.Y)));
    }

    private int FirstNudgeHit(Rect2 box)
    {
        for (int i = 0; i < _nudgePlaced.Count; i++)
            if (box.Intersects(_nudgePlaced[i].Grow(LabelGapPx))) return i;
        return -1;
    }

    private void EnsureCapacity(int count)
    {
        if (_suit.InstanceCount >= count) return;
        int n = Mathf.Max(count, _suit.InstanceCount * 2);
        foreach (var multi in new[] { _suit, _trim, _visor, _stand, _sit, _head }) multi.InstanceCount = n;
    }

    public IEnumerable<(int Index, Vector3 Pos)> Drawn()
    {
        if (_far) yield break;
        for (int i = 0; i < _people.Count; i++)
            if (Seen(_people[i]) && !_people[i].Dead) yield return (i + 1, At(_people[i]));
    }

    public IEnumerable<(int Index, float Dist, bool Dead)> PickScreen(Camera3D camera, Vector2 screen, float viewHeightPx)
    {
        if (_far) yield break;
        for (int i = 0; i < _people.Count; i++)
        {
            var p = _people[i];
            if (!Seen(p)) continue;
            var corners = new List<(double X, double Y)>(8);
            foreach (float y in new[] { 0f, BodyHeightM })
                foreach (float x in new[] { -BodyHalfWidthM, BodyHalfWidthM })
                    foreach (float z in new[] { -BodyHalfWidthM, BodyHalfWidthM })
                    {
                        var world = At(p) + new Vector3(x, y, z);
                        if (camera.IsPositionBehind(world)) continue;
                        var s = camera.UnprojectPosition(world);
                        corners.Add((s.X, s.Y));
                    }
            if (corners.Count == 0) continue;
            var rect = PickRules.BodyRect(corners, viewHeightPx, ViewStyle.BodyMarginPx, ViewStyle.BodyPickMinWPx, ViewStyle.BodyPickMinHPx);
            if (rect.Contains(screen.X, screen.Y)) yield return (i + 1, camera.GlobalPosition.DistanceTo(At(p)), p.Dead);
        }
    }

    public IEnumerable<(int Index, float Dist, bool Dead)> PickDots(Camera3D camera, Vector2 screen, float pickPx)
    {
        if (!_far) yield break;
        for (int i = 0; i < _people.Count; i++)
        {
            var p = _people[i];
            if (p.Inside) continue;
            var at = p.Pos + new Vector3(0, DotHeightM, 0);
            if (camera.IsPositionBehind(at)) continue;
            var s = camera.UnprojectPosition(at);
            if (PickRules.WithinIconPick(s.X - screen.X, s.Y - screen.Y, pickPx)) yield return (i + 1, camera.GlobalPosition.DistanceTo(at), p.Dead);
        }
    }

    public IEnumerable<(int Index, float Dist, bool Dead)> PickAll(Vector3 from, Vector3 dir)
    {
        if (_far) yield break;
        for (int i = 0; i < _people.Count; i++)
        {
            if (!Seen(_people[i])) continue;
            var at = At(_people[i]);
            var box = new Aabb(new Vector3(at.X - 0.3f - PickPadM, at.Y, at.Z - 0.3f - PickPadM), new Vector3(0.6f + 2 * PickPadM, BodyHeightM + PickPadM, 0.6f + 2 * PickPadM));
            if (SiteView.RayDistance(box, from, dir) is { } d) yield return (i + 1, d, _people[i].Dead);
        }
    }

    public IEnumerable<(int Index, double X, double Y)> BodyCentres(Camera3D camera)
    {
        if (_far) yield break;
        for (int i = 0; i < _people.Count; i++)
        {
            var p = _people[i];
            if (!Seen(p)) continue;
            var at = At(p) + new Vector3(0, BodyHeightM / 2, 0);
            if (camera.IsPositionBehind(at)) continue;
            var s = camera.UnprojectPosition(at);
            yield return (i + 1, s.X, s.Y);
        }
    }

    public IReadOnlySet<int> GroupSelected { get; set; } = new HashSet<int>();

    private void UpdateDots()
    {
        while (_dots.Count < _people.Count)
        {
            var dot = Icons.MakeDot();
            _dots.Add(dot);
            AddChild(dot);
        }
        for (int i = 0; i < _dots.Count; i++)
        {
            var dot = _dots[i];
            dot.Visible = i < _people.Count && _far && !_people[i].Inside;
            if (!dot.Visible) continue;
            var p = _people[i];
            dot.Position = p.Pos + new Vector3(0, DotHeightM, 0);
            dot.Modulate = p.Suit;
            dot.Texture = Icons.DotTexture(p.Selected);
        }
    }

    private const float BarBaseM = 2.4f, BarStepM = 0.2f;   // bars stand this high over the ground, one above the other

    private readonly List<WorldBar> _barPool = new();

    private WorldBar BarAt(int slot)
    {
        while (_barPool.Count <= slot)
        {
            var bar = new WorldBar();
            AddChild(bar);
            _barPool.Add(bar);
        }
        return _barPool[slot];
    }

    private static void SuitBars(One p, SuitGauge g, SuitLifeRates r)
    {
        var o2Level = g.O2Empty ? CardTone.Critical : g.O2ClockS <= r.TimerReserveS ? CardTone.Warning : CardTone.Ok;
        p.Bars.Add((g.O2Share, o2Level, $"O₂ {g.O2Share * 100:F0}% · {g.O2ClockS / 60:F0} min"));
        if (g.Co2Pa < r.Co2WarnPa) return;
        var co2Level = g.Co2Pa > r.Co2HarmPa ? CardTone.Critical : CardTone.Warning;
        p.Bars.Add((Math.Min(1, g.Co2Pa / r.Co2HarmPa), co2Level, $"CO₂ {g.Co2Pa:F0} Pa"));
    }

    private Label3D MakeLabel()
    {
        var name = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FixedSize = true,
            PixelSize = Icons.FixedPixelSize(ViewStyle.IconLabelPx, 32),
            VerticalAlignment = VerticalAlignment.Bottom,
            FontSize = 32,
            OutlineSize = 10,
            NoDepthTest = true,
            RenderPriority = 11,
            OutlineRenderPriority = 10,
            Visible = false,
        };
        AddChild(name);
        return name;
    }
}
