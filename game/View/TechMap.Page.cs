using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

public sealed partial class TechMap
{
    /// <summary>A picture under game/art, or the sign that stands in for one nobody has painted yet: an empty place with a dashed edge.</summary>
    static void Picture(CanvasItem on, Rect2 at, TechStepDef d, Color tint)
    {
        if (UpgradePics.Of(d.Picture) is { } tex) { on.DrawTextureRect(tex, at, false, tint); return; }
        on.DrawRect(at, new Color(0.15f, 0.135f, 0.12f));
        var ink = new Color(0.81f, 0.78f, 0.71f) * tint;
        var edge = at.Grow(-Mathf.Round(at.Size.X * 0.06f));
        float dash = at.Size.X * 0.07f;
        foreach (var (a, b) in new[] { (edge.Position, new Vector2(edge.End.X, edge.Position.Y)), (new Vector2(edge.Position.X, edge.End.Y), edge.End), (edge.Position, new Vector2(edge.Position.X, edge.End.Y)), (new Vector2(edge.End.X, edge.Position.Y), edge.End) })
            on.DrawDashedLine(a, b, ink with { A = ink.A * 0.55f }, 1, dash);
        float px = Mathf.Round(at.Size.X * 0.72f);
        if (d.Sketch.Length > 0) Signs.Draw(on, d.Sketch, (at.GetCenter() - new Vector2(px, px) / 2).Round(), px, ink);
    }

    /// <summary>The head beside the page: the box's picture in the cards' frame, its name, and its lane.</summary>
    sealed partial class BoxHead : Control
    {
        const float Pic = 84;
        readonly TreeBox _b;
        readonly LaneDef _lane;
        readonly CardMetal _metal = new();

        public BoxHead(TreeBox b, LaneDef lane)
        {
            (_b, _lane) = (b, lane);
            CustomMinimumSize = new Vector2(180, Pic + 8);
            MouseFilter = MouseFilterEnum.Ignore;
            float rim = ConsoleLook.Card.Frame - ConsoleLook.Card.Out;
            (_metal.Position, _metal.Size) = (_metal.Over.Position, _metal.Over.Size) = (new Vector2(3, 2), new Vector2(Pic, Pic));
            _metal.Holes(new Rect2(rim, rim, Pic - 2 * rim, Pic - 2 * rim), []);
            var pic = new PicturePane(b.Def, b.Look == TreeLook.Seen ? new Color(0.55f, 0.55f, 0.58f) : Colors.White) { Position = _metal.Position + new Vector2(rim, rim), Size = new Vector2(Pic - 2 * rim, Pic - 2 * rim) };
            AddChild(_metal); AddChild(pic); AddChild(_metal.Over);
            Resized += QueueRedraw;
        }

        sealed partial class PicturePane : Control
        {
            readonly TechStepDef _d;
            readonly Color _tint;
            public PicturePane(TechStepDef d, Color tint) { (_d, _tint) = (d, tint); MouseFilter = MouseFilterEnum.Ignore; }
            public override void _Draw() => Picture(this, new Rect2(Vector2.Zero, Size), _d, _tint);
        }

        public override void _Draw()
        {
            float x = Pic + 18, room = Size.X - x - 2;
            int px = MetalPaint.Wrap(MetalPaint.Bold, _b.Def.Label, 24, room, 9).Count > 2 ? 20 : 24;
            var lines = MetalPaint.Wrap(MetalPaint.Bold, _b.Def.Label, px, room, 2);
            float y = lines.Count > 1 ? 24 : 36;
            foreach (var l in lines) { MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, y), l, px, _b.Look == TreeLook.Seen ? MetalPaint.InkDim : MetalPaint.Ink); y += px + 2; }
            LaneTag(this, new Vector2(x, y - px + 8), _lane);
        }
    }

    /// <summary>A lane's sign and name on its colour.</summary>
    static void LaneTag(CanvasItem on, Vector2 at, LaneDef lane)
    {
        var r = new Rect2(at, new Vector2(MetalPaint.Width(MetalPaint.Bold, lane.Label, 13) + 34, 20));
        on.DrawRect(r, new Color(lane.Colour));
        Signs.Draw(on, lane.Sign, at + new Vector2(7, 3), 14, OnColour);
        MetalPaint.Text(on, MetalPaint.Bold, at + new Vector2(26, 15), lane.Label, 13, OnColour);
    }
    static readonly Color OnColour = new(0.07f, 0.05f, 0.035f);

    /// <summary>One thing a box asks for, with its sign or its picture, on a small display.</summary>
    sealed partial class Chip : Control
    {
        readonly string? _sign, _picture;
        readonly string _text;
        readonly Color _ink;
        public Chip(string? sign, string? picture, string text, Color ink)
        {
            (_sign, _picture, _text, _ink) = (sign, picture, text, ink);
            MouseFilter = MouseFilterEnum.Ignore;
            CustomMinimumSize = new Vector2(Mathf.Ceil(MetalPaint.Width(MetalPaint.Bold, text, 15)) + 42, 30);
        }
        public override void _Draw()
        {
            SunkDisplay.Glass(this, new Rect2(Vector2.Zero, Size), null, new Color(1, 1, 1, 0.12f));
            if (_sign != null) Signs.Draw(this, _sign, new Vector2(8, 6), 18, _ink);
            else if (_picture != null && UpgradePics.Of(_picture) is { } tex) DrawTextureRect(tex, new Rect2(5, 3, 24, 24), false);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(33, 20.5f), _text, 15, _ink);
        }
    }

    // ---- the page

    /// <summary>The five lanes, the dust over them and the boxes in it (data/tech.json lanes and tree). A box always stands at its place, one row above what it comes after. Its frame says what kind
    /// of work it is, the plate beside its picture how it stands. What is not known yet is a shape in the dust, and the dust opens round a box once it can be read.</summary>
    sealed partial class Page : Control
    {
        const float OpenS = 1.5f;
        const int Most = 48;   // as in the shader

        enum Work { Quick, Long, Self }

        /// <summary>A box as it stands on the page. Open: how far the dust has cleared round it, 0 to 1. Said: what its key shows, so it is drawn anew only when that changes.</summary>
        sealed class Spot
        {
            public TreeBox Box = null!; public LaneDef Lane = null!; public RubberKey? Key; public float Open; public Rect2 At; public string Said = "";
            public Color Colour, Dark; public Work Work;
        }

        readonly TechMap _m;
        readonly ColorRect _dust;
        readonly ShaderMaterial _storm;
        readonly Layer _under, _light, _over;
        readonly Control _keys = new() { MouseFilter = MouseFilterEnum.Ignore };
        readonly Dictionary<string, Spot> _spots = new(StringComparer.Ordinal);
        readonly List<(Rect2 At, Spot Need, Spot For)> _needs = new();     // the small signs: a need in another lane
        readonly HashSet<string> _path = new(StringComparer.Ordinal);      // what stands before the picked box, all the way down
        readonly Vector4[] _box = new Vector4[Most];
        readonly Vector3[] _look = new Vector3[Most];
        float _k = 1;    // this page against the one the measures are for
        bool _placed, _wake = true;

        public Page(TechMap m)
        {
            _m = m;
            MouseFilter = MouseFilterEnum.Stop; ClipContents = true; TextureRepeat = TextureRepeatEnum.Mirror;
            _storm = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/dust_map.gdshader") };
            _dust = new ColorRect { Material = _storm, MouseFilter = MouseFilterEnum.Ignore };
            _under = new Layer(DrawUnder); _light = new Layer(DrawLight) { Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } }; _over = new Layer(DrawOver);
            foreach (var c in new Control[] { _dust, _under, _light, _keys, _over }) AddChild(c);
            Resized += () => { foreach (var c in new Control[] { _dust, _under, _light, _keys, _over }) c.Size = Size; _wake = true; };
        }

        sealed partial class Layer : Control
        {
            readonly Action<CanvasItem> _draw;
            public Layer(Action<CanvasItem> draw) { _draw = draw; MouseFilter = MouseFilterEnum.Ignore; }
            public override void _Draw() => _draw(this);
        }

        IReadOnlyList<LaneDef> Lanes => _m._data!.Tech.Lanes;
        static bool CanStart(TreeBox b) => b.Look == TreeLook.Ready && b.Why is LabWhy.Ok;
        /// <summary>It waits for something other than the bench.</summary>
        static bool Lacks(TreeBox b) => b.Look == TreeLook.Ready && b.Why is not (LabWhy.Ok or LabWhy.Busy or LabWhy.NoLab or LabWhy.Full or LabWhy.Sending);
        bool OnPath(Spot s) => s.Box.Job == _m._picked || _path.Contains(s.Box.Job);

        /// <summary>The tree as it is now: new boxes get their key.</summary>
        public void Follow(bool heard = false)
        {
            _path.Clear();
            void Before(string job) { if (_m._data!.Tech.StepOf.TryGetValue(job, out var d)) foreach (var a in d.After) if (_path.Add(a)) Before(a); }
            if (_m._picked is { } at && _m._tree.Any(b => b.Job == at && b.Told)) Before(at);
            foreach (var b in _m._tree)
            {
                if (!_spots.TryGetValue(b.Job, out var spot))
                {
                    var lane = Lanes.First(l => l.Id == b.Def.Lane);
                    _spots[b.Job] = spot = new Spot { Lane = lane, Colour = new Color(lane.Colour), Dark = new Color(lane.Dark), Work = b.Sols > 0 ? Work.Self : b.LabS <= L.QuickH * 3600 ? Work.Quick : Work.Long };
                }
                spot.Box = b;
                if (b.Look == TreeLook.Dust) { spot.Open = 0; if (spot.Key is { } gone) { spot.Key = null; gone.QueueFree(); _wake = true; } continue; }
                if (spot.Key == null)
                {
                    string job = b.Job;
                    spot.Key = new RubberKey();
                    spot.Key.Pressed += () => _m.Pick(job);
                    spot.Key.GlowChanged += _light.QueueRedraw;
                    _keys.AddChild(spot.Key);
                    if (!_placed) spot.Open = 1;   // the page is opened for the first time: what is known is known
                    spot.Said = "";
                    _wake = true;
                }
                spot.Key.Show("", null, null, b.Look == TreeLook.Running ? MetalPaint.Amber : spot.Colour, null, MetalPaint.Tip($"{b.Def.Label}: {Small(Deck.TreeWord(b, _m._t!))}"));
                spot.Key.Lit = CanStart(b) || b.Look == TreeLook.Running;
                spot.Key.Latch(b.Job == _m._picked, heard);
                Face(spot);
            }
            _placed = true;
            _over.QueueRedraw(); _under.QueueRedraw();
        }

        static string Small(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

        /// <summary>How far a running one is, 0 to 1.</summary>
        double Share(TreeBox b) => _m._t!.Selfs.FirstOrDefault(x => x.Job == b.Job) is { } self ? self.Share : _m._t.Job is { NeedS: > 0 } j && j.Job == b.Job ? Math.Min(1, j.DoneS / j.NeedS) : 0;

        static string Time(TreeBox b) => string.Format(System.Globalization.CultureInfo.InvariantCulture, b.Sols > 0 ? b.Sols == 1 ? "{0:0.#} sol" : "{0:0.#} sols" : "{1:0.#} h", b.Sols, b.LabS / 3600);

        void Face(Spot s)
        {
            var b = s.Box;
            int share = (int)Math.Round(Share(b) * 100), have = _m._t!.Samples;
            string said = $"{b.Look}|{b.Why}|{(b.Look == TreeLook.Running ? share : 0)}|{Math.Min(have, b.Samples)}|{b.Samples}|{_k}";
            if (said == s.Said) return;
            s.Said = said;
            s.Key!.Screen = (on, well, sink, hover) => Paint(on, well, sink, hover, s, share, have);
        }

        float Rim(Spot s) => Mathf.Round(_k * (s.Work switch { Work.Quick => L.Quick, Work.Self => L.Self, _ => L.Long }));

        /// <summary>A box's outline: cut corners, or round ones where it runs by itself.</summary>
        static Vector2[] Outline(Rect2 r, float corner, bool round)
        {
            if (!round) return MetalPaint.Chamfer(r, corner);
            const int steps = 6;
            var p = new List<Vector2>(4 * (steps + 1));
            var mids = new[] { r.Position + new Vector2(corner, corner), new Vector2(r.End.X - corner, r.Position.Y + corner), r.End - new Vector2(corner, corner), new Vector2(r.Position.X + corner, r.End.Y - corner) };
            for (int c = 0; c < 4; c++) for (int i = 0; i <= steps; i++) p.Add(mids[c] + corner * Vector2.FromAngle(Mathf.Pi * (1 + c / 2f + i / (2f * steps))));
            return p.ToArray();
        }
        Vector2[] Outline(Spot s, float grow) => Outline(s.At.Grow(grow), (s.Work == Work.Self ? 3.2f * Rim(s) : s.Work == Work.Quick ? 2 * Rim(s) : Rim(s)) + grow * 0.6f, s.Work == Work.Self);

        public override void _Process(double delta)
        {
            if (!IsVisibleInTree() || !_placed || Size.X < 10) return;
            float dt = Mathf.Min((float)delta, 0.05f);
            bool moving = _wake;
            foreach (var s in _spots.Values) if (s.Key != null && s.Open < 1) { s.Open = Math.Min(1, s.Open + dt / OpenS); moving = true; }
            if (!moving) return;
            _wake = false;
            Lay();
        }

        float LaneX(int i, float cw) => 4 * _k + Lanes[i].From * cw + i * L.Gap * _k;

        float ColumnW => (Size.X - 8 * _k - (Lanes.Count - 1) * L.Gap * _k) / (Lanes.Max(l => l.To) + 1);

        void Lay()
        {
            _k = Mathf.Min(Size.X / L.Page.X, Size.Y / L.Page.Y);
            float cw = ColumnW, foot = 11 * _k, ch = (Size.Y - foot - L.Head * _k) / (float)_m._tree.Max(b => b.Def.Row);
            var tile = (L.Tile * _k).Round();
            int n = 0;
            _needs.Clear();
            foreach (var s in _spots.Values)
            {
                int lane = Lanes.TakeWhile(l => l != s.Lane).Count();
                var mid = new Vector2(LaneX(lane, cw) + ((float)s.Box.Def.Col - s.Lane.From + 0.5f) * cw, Size.Y - foot - ((float)s.Box.Def.Row - 0.5f) * ch);
                s.At = new Rect2((mid - tile / 2).Round(), tile);
                if (s.Key is { } k)
                {
                    float rim = Rim(s);
                    k.Position = s.At.Position + new Vector2(rim, rim); k.Size = s.At.Size - 2 * new Vector2(rim, rim);
                    k.Modulate = new Color(1, 1, 1, Mathf.SmoothStep(0.25f, 0.85f, s.Open));
                    Face(s);
                    foreach (var a in s.Box.Def.After)
                        if (_spots.TryGetValue(a, out var need) && need.Lane != s.Lane && need.Box.Look != TreeLook.Done)
                            _needs.Add((new Rect2(s.At.Position.X, s.At.End.Y + 2 * _k, s.At.Size.X, Mathf.Round(L.Need * _k)), need, s));
                }
                if (n >= Most) continue;
                _box[n] = new Vector4(mid.X, mid.Y, tile.X / 2 * (s.Key != null ? 0.84f : 0.94f), tile.Y / 2 * (s.Key != null ? 0.84f : 0.94f));
                float shape = s.Box.Near ? 1 : 0.7f;
                _look[n++] = new Vector3(s.Key != null ? s.Open : 0, s.Key != null ? shape * (1 - Mathf.SmoothStep(0, 0.6f, s.Open)) : shape, s.Box.Near ? 0 : 1);
            }
            _storm.SetShaderParameter("page", Size);
            _storm.SetShaderParameter("boxes", n);
            _storm.SetShaderParameter("box", _box);
            _storm.SetShaderParameter("look", _look);
            _under.QueueRedraw(); _light.QueueRedraw(); _over.QueueRedraw();
        }

        /// <summary>A shape in the dust, or the need a small sign names.</summary>
        string? Hit(Vector2 p)
        {
            foreach (var (at, need, _) in _needs) if (at.HasPoint(p)) return need.Box.Job;
            foreach (var s in _spots.Values) if (s.Key == null && s.At.HasPoint(p)) return s.Box.Job;
            return null;
        }

        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseMotion mm) MouseDefaultCursorShape = Hit(mm.Position) != null ? CursorShape.PointingHand : CursorShape.Arrow;
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb && Hit(mb.Position) is { } job) { _m.Pick(job); AcceptEvent(); }
        }

        /// <summary>What is on a box's glass: its picture, the plate that says how it stands, and its name.</summary>
        void Paint(CanvasItem on, Rect2 well, float sink, float hover, Spot s, int share, int have)
        {
            var b = s.Box;
            bool later = b.Look == TreeLook.Seen, done = b.Look == TreeLook.Done, runs = b.Look == TreeLook.Running, lacks = Lacks(b);
            on.DrawRect(well, ConsoleLook.Tiles.Screen.Lerp(Colors.White, 0.07f * hover));
            SunkDisplay.Backlight(on, well, later ? 0.6f : 1.4f);
            float pic = Mathf.Round(L.Picture * _k), plate = Mathf.Round(L.Plate * _k), x = Mathf.Round(well.Position.X + (well.Size.X - pic - plate) / 2), y = well.Position.Y + Mathf.Max(1, Mathf.Round(4 * _k - Rim(s) * 0.5f)) + sink;
            var at = new Rect2(x, y, pic, pic);
            Picture(on, at, b.Def, later ? new Color(0.42f, 0.42f, 0.45f, 0.9f).Lerp(Colors.White, 0.3f * hover) : done ? new Color(0.78f, 0.78f, 0.78f) : Colors.White);
            var side = new Rect2(at.End.X, y, plate, pic);
            int px = Mathf.RoundToInt(L.Word * _k);
            if (!later) on.DrawRect(side, done || lacks ? s.Dark : s.Colour);
            var ink = done ? MetalPaint.Ink : lacks ? MetalPaint.Amber : later ? s.Colour.Lerp(MetalPaint.InkDim, 0.35f) : OnColour;
            void Say(string text, float foot, Color c)
            {
                int fit = MetalPaint.FitSize(MetalPaint.Bold, text, px, 8, side.Size.X - 2);
                MetalPaint.Text(on, MetalPaint.Bold, new Vector2(Mathf.Round(side.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, text, fit) / 2), foot), text, fit, c);
            }
            void Sign(string name, float size, float mid, Color c) => Signs.Draw(on, name, (new Vector2(side.GetCenter().X, mid) - new Vector2(size, size) / 2).Round(), size, c);
            string kind = s.Work switch { Work.Quick => "research", Work.Self => "hourglass", _ => "book" };
            float signAt = y + pic * 0.31f, wordAt = Mathf.Round(y + pic * 0.86f);
            if (done) Sign("tick", Mathf.Round(24 * _k), side.GetCenter().Y, ink);
            else if (lacks && b.Why is LabWhy.Samples or LabWhy.Core or LabWhy.Floor)
            {
                string what = b.Why switch { LabWhy.Samples => "items/rock_samples", LabWhy.Core => "items/ice", _ => "items/water_clean" };
                float big = Mathf.Round(25 * _k);
                if (UpgradePics.Of(what) is { } tex) on.DrawTextureRect(tex, new Rect2(Mathf.Round(side.GetCenter().X - big / 2), y + 1, big, big), false);
                Say(b.Why switch { LabWhy.Samples => have == 0 ? $"need {b.Samples}" : $"{have} of {b.Samples}", LabWhy.Core => "core", _ => "water" }, wordAt, ink);
            }
            else if (runs) { Sign(kind, Mathf.Round(17 * _k), y + pic * 0.26f, ink); Say($"{share}%", Mathf.Round(y + pic * 0.77f), ink); }
            else { Sign(kind, Mathf.Round(18 * _k), signAt, ink); Say(Time(b), wordAt, ink); }
            if (b.Look == TreeLook.Ready && !lacks && b.Samples > 0)
            {
                // it takes rocks, and they are here
                float r = Mathf.Round(16 * _k), w = r + MetalPaint.Width(MetalPaint.Bold, $"{b.Samples}", px) + 4;
                on.DrawRect(new Rect2(at.Position.X, at.End.Y - r, w, r), new Color(0.03f, 0.03f, 0.03f, 0.88f));
                if (UpgradePics.Of("items/rock_samples") is { } rock) on.DrawTextureRect(rock, new Rect2(at.Position.X, at.End.Y - r, r, r), false);
                MetalPaint.Text(on, MetalPaint.Bold, new Vector2(at.Position.X + r + 1, at.End.Y - 3 * _k), $"{b.Samples}", px, MetalPaint.Ink);
            }
            if (runs)
            {
                float high = Mathf.Round(5 * _k);
                var bar = new Rect2(x, at.End.Y - high, pic + plate, high);
                on.DrawRect(bar.GrowIndividual(0, 1, 0, 0), new Color(0.02f, 0.02f, 0.02f));
                on.DrawRect(bar with { Size = new Vector2(Mathf.Round(bar.Size.X * share / 100f), high) }, MetalPaint.Amber);
            }
            // the name, on two lines where it takes them, as big as they let it
            float top = at.End.Y, room = well.Size.X - 4, left = well.End.Y - top;
            int name = Mathf.RoundToInt(L.Name * _k);
            while (name > 8 && (MetalPaint.Wrap(MetalPaint.Bold, b.Def.Label, name, room, 9) is var got && (got.Count > 2 || (got.Count - 1) * (name - 0.5f) + 0.86f * name > left || got.Any(l => MetalPaint.Width(MetalPaint.Bold, l, name) > room)))) name--;
            var lines = MetalPaint.Wrap(MetalPaint.Bold, b.Def.Label, name, room, 2);
            float pitch = name - 0.5f, line = top + (left - (lines.Count - 1) * pitch - 0.86f * name) / 2 + name * 0.72f;
            foreach (var l in lines) { MetalPaint.Text(on, MetalPaint.Bold, new Vector2(Mathf.Round(well.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, l, name) / 2), Mathf.Round(line)), l, name, (later ? MetalPaint.InkDim : done ? MetalPaint.InkDim.Lerp(MetalPaint.Ink, 0.4f) : MetalPaint.Ink).Lerp(Colors.White, 0.4f * hover)); line += pitch; }
        }

        /// <summary>The lanes, the lines from a box's top to the foot of what follows it, and the frames the keys sit in.</summary>
        void DrawUnder(CanvasItem ci)
        {
            if (Size.X < 10 || _m._data == null) return;
            float cw = ColumnW, head = Mathf.Round(L.Head * _k);
            for (int i = 0; i < Lanes.Count; i++)
            {
                var lane = Lanes[i];
                Color ink = new(lane.Colour);
                var all = new Rect2(Mathf.Round(LaneX(i, cw) - 2 * _k), 0, Mathf.Round((lane.To - lane.From + 1) * cw + 4 * _k), Size.Y);
                ci.DrawRect(all, ink with { A = 0.075f });
                foreach (float x in new[] { all.Position.X, all.End.X - 1 }) ci.DrawRect(new Rect2(x, head, 1, Size.Y - head), ink with { A = 0.16f });
                // its name, on a metal strip with the lane's colour at its foot
                var strip = new Rect2(all.Position, new Vector2(all.Size.X, head));
                WornMetal.Plate(ci, MetalPaint.Chamfer(strip, 0), new Color(0.40f, 0.39f, 0.38f), new Vector2(500 + 40 * i, 20), 0.6f, 0.5f);
                ci.DrawRect(strip.GrowIndividual(-3, -3, -3, -2), new Color(lane.Dark) with { A = 0.92f });
                ci.DrawRect(new Rect2(strip.Position.X, strip.End.Y - 2, strip.Size.X, Mathf.Round(3 * _k)), ink);
                float sign = Mathf.Round(16 * _k), wide = MetalPaint.FitSize(MetalPaint.Bold, lane.Label, Mathf.RoundToInt(15 * _k), 9, strip.Size.X - sign - 14) is var px ? sign + 6 + MetalPaint.Width(MetalPaint.Bold, lane.Label, px) : 0, at = Mathf.Round(strip.GetCenter().X - wide / 2);
                Signs.Draw(ci, lane.Sign, new Vector2(at, Mathf.Round((head - sign) / 2 - 1)), sign, ink.Lerp(Colors.White, 0.25f));
                MetalPaint.Text(ci, MetalPaint.Bold, new Vector2(at + sign + 6, Mathf.Round(head / 2 + px * 0.36f - 1)), lane.Label, px, MetalPaint.Ink);
            }
            // the picked box's own way last, so it lies on the others
            foreach (bool lit in new[] { false, true })
                foreach (var s in _spots.Values)
                {
                    if (lit && !OnPath(s)) continue;
                    foreach (var a in s.Box.Def.After)
                    {
                        if (!_spots.TryGetValue(a, out var p) || p.Key == null || p.Lane != s.Lane) continue;
                        var from = new Vector2(p.At.GetCenter().X, p.At.Position.Y + 1).Round();
                        var to = new Vector2(s.At.GetCenter().X, s.At.End.Y - 1).Round();
                        float turn = Mathf.Round((from.Y + to.Y) / 2), wide = Mathf.Max(2, Mathf.Round(L.Line * _k));
                        bool knows = p.Box.Look == TreeLook.Done;
                        if (s.Key == null)
                        {
                            // into the dust, and gone
                            var gone = (knows ? s.Colour : MetalPaint.InkDim) with { A = 0.45f };
                            if (!lit && (knows || p.Open >= 1)) ci.DrawPolylineColors([from, new Vector2(from.X, turn)], [gone, gone with { A = 0 }], wide);
                            continue;
                        }
                        float seen = Mathf.SmoothStep(0.2f, 0.7f, s.Open);
                        Vector2[] way = [from, new Vector2(from.X, turn), new Vector2(to.X, turn), to];
                        if (lit) { ci.DrawPolyline(way, new Color(0, 0, 0, 0.6f * seen), wide + 4); ci.DrawPolyline(way, new Color(0.97f, 0.96f, 0.93f, seen), wide + 1); }
                        else if (knows) ci.DrawPolyline(way, s.Colour with { A = 0.9f * seen }, wide);
                        else for (int i = 0; i < 3; i++) if (way[i].DistanceTo(way[i + 1]) > 1) ci.DrawDashedLine(way[i], way[i + 1], MetalPaint.InkFaint with { A = 0.75f * seen }, wide - 1, 4 * _k);
                    }
                }
            foreach (var s in _spots.Values)
                if (s.Key is { } k && k.Modulate.A > 0.05f && s.At.Size.X > 0) Frame(ci, s, k.Modulate.A);
        }

        /// <summary>The metal a box sits in, always from its own place on the sheet: dull for what is done, dark for later, the lane's colour where the way to the picked box still has to be walked.</summary>
        void Frame(CanvasItem ci, Spot s, float seen)
        {
            ci.DrawColoredPolygon(Outline(new Rect2(s.At.Position + new Vector2(-2, 0), s.At.Size + new Vector2(4, 5)), 2.5f * Rim(s), s.Work == Work.Self), new Color(0, 0, 0, 0.4f * seen));
            var tint = MetalOf(s);
            if (seen < 0.99f) { ci.DrawColoredPolygon(Outline(s, 0), tint.Darkened(0.35f) with { A = seen }); return; }
            WornMetal.Plate(ci, Outline(s, 0), tint, new Vector2(900 + s.At.Position.X * 0.7f, 10), s.Box.Look == TreeLook.Seen ? 0.35f : 0.9f, 0.45f);
        }

        Color MetalOf(Spot s)
        {
            if (_path.Contains(s.Box.Job) && s.Box.Look != TreeLook.Done) return s.Colour.Lightened(0.12f);
            return s.Box.Look switch { TreeLook.Seen => new Color(0.34f, 0.335f, 0.325f), TreeLook.Done => new Color(0.46f, 0.45f, 0.435f), TreeLook.Running => new Color(0.86f, 0.85f, 0.83f), _ => Lacks(s.Box) ? new Color(0.62f, 0.605f, 0.585f) : new Color(0.86f, 0.85f, 0.83f) };
        }

        void DrawLight(CanvasItem ci)
        {
            foreach (var s in _spots.Values)
                if (s.Key is { Glow: > 0.01f } k) RubberPaint.Spill(ci, s.At.Grow(-0.55f * Rim(s)), k.GlowInk with { A = Math.Min(1, k.Glow) * k.Modulate.A * 0.5f });
        }

        /// <summary>What lies on the boxes: the inner corners of the round frames, the small signs, the picked one's line and HALE-9's plate.</summary>
        void DrawOver(CanvasItem ci)
        {
            foreach (var s in _spots.Values)
            {
                if (s.Key == null && s.Box.Job == _m._picked) ci.DrawRect(s.At, new Color(1, 1, 1, 0.3f), false, 1.5f);     // a shape in the dust
                if (s.Key is not { Modulate.A: > 0.9f }) continue;
                if (s.Work == Work.Self)
                {
                    var inner = s.At.Grow(-Rim(s));
                    float r = 1.9f * Rim(s);
                    var ink = MetalOf(s).Darkened(0.32f);
                    for (int c = 0; c < 4; c++)
                    {
                        float sx = c is 0 or 3 ? 1 : -1, sy = c < 2 ? 1 : -1;
                        var corner = new Vector2(sx > 0 ? inner.Position.X : inner.End.X, sy > 0 ? inner.Position.Y : inner.End.Y);
                        var mid = corner + new Vector2(sx * r, sy * r);
                        for (int i = 0; i < 5; i++)
                        {
                            Vector2 On(int step) => mid - new Vector2(sx * Mathf.Cos(step * Mathf.Pi / 10), sy * Mathf.Sin(step * Mathf.Pi / 10)) * r;
                            ci.DrawColoredPolygon([corner, On(i), On(i + 1)], ink);
                        }
                    }
                }
                if (s.Box.Job == _m._picked) { var line = Outline(s, 3 * _k); ci.DrawPolyline([.. line, line[0]], new Color(0.97f, 0.96f, 0.93f, 0.95f), Mathf.Max(1.6f, 2 * _k), true); }
            }
            foreach (var (at, need, whose) in _needs)
            {
                if (whose.Key is not { Modulate.A: > 0.9f }) continue;
                bool lit = OnPath(whose);
                ci.DrawRect(at.Grow(1), lit ? new Color(0.97f, 0.96f, 0.93f) : new Color(0.02f, 0.02f, 0.02f, 0.85f));
                ci.DrawRect(at, need.Colour);
                float sign = Mathf.Round(11 * _k);
                string name = need.Box.Def.Label;
                int px = MetalPaint.FitSize(MetalPaint.Bold, name, Mathf.RoundToInt(11.5f * _k), 8, at.Size.X - sign - 7);
                float x = Mathf.Round(at.GetCenter().X - (sign + 3 + MetalPaint.Width(MetalPaint.Bold, name, px)) / 2);
                Signs.Draw(ci, need.Lane.Sign, new Vector2(x, Mathf.Round(at.GetCenter().Y - sign / 2)), sign, OnColour);
                MetalPaint.Text(ci, MetalPaint.Bold, new Vector2(x + sign + 3, Mathf.Round(at.GetCenter().Y + px * 0.36f)), name, px, OnColour);
            }
            foreach (var p in _m._picks)
                if (_spots.TryGetValue(p.Job, out var s) && s.Key is { Modulate.A: > 0.9f })
                {
                    string says = _m._t!.Job != null ? "NEXT" : "HALE-9";   // with the lab at work his mark is for after it
                    int px = Mathf.RoundToInt(11 * _k);
                    float w = MetalPaint.Width(MetalPaint.Caps, says, px) + 12, h = Mathf.Round(15 * _k);
                    var plate = new Rect2(s.At.End.X - w - 4, s.At.Position.Y - Mathf.Round(10 * _k), w, h);
                    ci.DrawRect(plate, MetalPaint.Teal);
                    MetalPaint.Text(ci, MetalPaint.Caps, new Vector2(plate.Position.X + 6, plate.GetCenter().Y + px * 0.36f), says, px, MetalPaint.SteelDark);
                }
        }
    }
}
