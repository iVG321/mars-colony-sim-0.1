using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The tech map (K, or the HUD's lab line): the nodes in their lanes and rows (data/tech.json), each drawn by its stage (locked ones dim;
/// nodes past the fog's steps a blank "?"), and beside it the picked node's card with its Research button, the lab's running job, and the
/// experiments left. It decides nothing: a button sends a LabOrder through Ordered,
/// the words and HALE-9's marks come from Advice (DeckTech.cs, DeckTechPicks.cs).
/// </summary>
public sealed partial class TechMap : Control
{
    /// <summary>A lab job to send ("node:id", "exp:id"; "" cancels the running one).</summary>
    public event Action<string>? Ordered;
    /// <summary>A step of HALE-9's that is not the lab's: a console press ("place:KIND", "survey:VEHICLE").</summary>
    public event Action<string>? Pressed;
    public event Action? CloseWanted;

    const float SideMost = 372;
    float SideW => Math.Min(SideMost, _body.Size.X * 0.27f);

    readonly ConsoleWindow _win = new("TECH MAP", closes: true, padding: 12);
    readonly Control _body = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly Graph _graph;
    readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    readonly VBoxContainer _side = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    TechSnap? _t;
    ColonySnapshot? _s;
    IReadOnlyList<TechPick> _picks = Array.Empty<TechPick>();
    string _held = "";
    GameData? _data;
    string? _picked;
    string _sig = "";

    public bool Open => Visible;

    public TechMap() { _graph = new Graph(this); }

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.55f), MouseFilter = MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);
        AddChild(_win);
        _win.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _win.OffsetLeft = 24; _win.OffsetRight = -24; _win.OffsetTop = 60; _win.OffsetBottom = -20;
        _win.CloseWanted += () => CloseWanted?.Invoke();
        _win.CloseTip = "Close (K or Esc)";
        _win.Put(_body);
        // placed by hand: the map takes all the width the card beside it does not need
        _body.AddChild(_graph);
        _body.AddChild(_scroll);
        _side.AddThemeConstantOverride("separation", 6);
        var clear = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };   // the scroll bar keeps off the numbers
        clear.AddThemeConstantOverride("margin_right", 10);
        clear.AddChild(_side);
        _scroll.AddChild(clear);
        _body.Resized += () =>
        {
            _graph.Position = Vector2.Zero; _graph.Size = new Vector2(_body.Size.X - SideW - 20, _body.Size.Y);
            _scroll.Position = new Vector2(_body.Size.X - SideW, 0); _scroll.Size = new Vector2(SideW, _body.Size.Y);
        };
    }

    /// <summary>Open it, on a node if one is named (a hint's "tech:NODE" press).</summary>
    public void Show(string? node)
    {
        if (node != null) _picked = node;
        Visible = true;
        _sig = "";
    }

    public void Close() => Visible = false;

    /// <summary>The snapshot's tech map: redrawn when it changed, the side rebuilt only then (labels are not rebuilt every frame).</summary>
    public void Refresh(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        if (!Visible || s.Tech is not { } t) return;
        (_s, _t, _data) = (s, t, data);
        _picks = Deck.TechPicks(s, f, data);
        _held = t.Job is { } job && double.IsNaN(job.LeftS) ? Deck.LabHeldWords(s, data, job) : "";
        // opened on nothing in particular: what the lab is at, else what HALE-9 would do
        _picked ??= t.Job is { IsNode: true } j ? j.Job[5..] : _picks.FirstOrDefault()?.Node ?? t.Nodes.FirstOrDefault(n => Deck.LabTag(n, t) == 1)?.Id ?? t.Nodes[0].Id;
        string sig = string.Concat(t.Nodes.Select(n => (char)('a' + (int)n.Stage) + (n.Fogged ? "f" : "") + (int)n.Research)) + _picked + t.Samples + "+" + t.SamplesAboard + t.Note + t.Job?.Job
            + string.Concat(t.Experiments.Select(e => (int)e.Why)) + (t.Job != null ? Math.Floor(t.Job.DoneS / t.Job.NeedS * 50) : "") + _held + string.Concat(_picks);
        _win.Note = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} rock sample{1}{2}{3}", t.Samples == 0 ? "No" : t.Samples, t.Samples == 1 ? "" : "s",
            t.SamplesAboard > 0 ? $" (+{t.SamplesAboard} on the rover)" : "", t.Labs == 0 ? "  ·  no science lab yet" : "");
        _graph.QueueRedraw();
        if (sig == _sig) return;
        _sig = sig;
        BuildSide();
    }

    void Pick(string id) { _picked = id; _sig = ""; _graph.QueueRedraw(); if (_t != null && _data != null) BuildSide(); }

    Label Line(string text, Color colour, int size = 14, bool bold = false)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(200, 0) };
        l.AddThemeColorOverride("font_color", colour);
        l.AddThemeFontSizeOverride("font_size", size);
        if (bold) l.AddThemeFontOverride("font", MetalPaint.Bold);
        return l;
    }

    Button Act(string text, string job, bool can, string tip)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, Disabled = !can, TooltipText = tip };
        b.Pressed += () => Ordered?.Invoke(job);
        return b;
    }

    static string H(double s) => s < 3600 ? $"{s / 60:0} min" : $"{s / 3600:0.#} h";

    void BuildSide()
    {
        foreach (var c in _side.GetChildren()) { _side.RemoveChild(c); c.QueueFree(); }
        var t = _t!; var data = _data!;

        // the picked node first: it is what the player just clicked. What research gives, then what is there already
        if (_picked != null && t.Node(_picked) is { } n)
        {
            _side.AddChild(Line(n.Fogged ? "?" : n.Label, n.Stage == TechStage.Locked ? MetalPaint.InkDim : MetalPaint.Ink, 22, true));
            if (!n.Fogged) NodeCard(n, t, data);
        }

        // the lab: the running job with its bar, or what it could do
        _side.AddChild(Head("SCIENCE LAB"));
        if (t.Job is { } j)
        {
            string left = _held.Length > 0 ? _held : H(j.LeftS) + " left";
            _side.AddChild(Pair(j.Label, $"{Math.Min(1, j.DoneS / j.NeedS) * 100:0}%", MetalPaint.Amber));
            var led = new LedMeter { CustomMinimumSize = new Vector2(0, 11) };
            led.Set(j.DoneS / j.NeedS);
            _side.AddChild(led);
            _side.AddChild(Line(Deck.Sentence(left), double.IsNaN(j.LeftS) ? MetalPaint.Amber : MetalPaint.InkDim, 13));
            _side.AddChild(Act("Cancel", "", true, j.IsNode ? "Stop it: the samples stay spent" : "Stop it: the water drawn stays used"));
        }
        else _side.AddChild(Line(t.Labs == 0 ? "Not built yet. It is in the build menu, under Research." : "Nothing running. Pick a box with a LAB tag, or run an experiment.", MetalPaint.InkDim));
        if (Deck.LabNoteWords(t, data, _s?.Earth) is { Length: > 0 } note) _side.AddChild(Line(Deck.Sentence(note), MetalPaint.InkFaint, 13));

        // the experiments still to do; the finished ones are one line
        var left_ = t.Experiments.Where(e => e.Why != LabWhy.Done).ToList();
        _side.AddChild(Head("EXPERIMENTS"));
        int done = t.Experiments.Count - left_.Count;
        _side.AddChild(Line(left_.Count == 0 ? $"All {done} done." : "Earth pays for each once its result is home." + (done > 0 ? $" {done} done." : ""), MetalPaint.InkDim, 13));
        foreach (var e in left_)
        {
            var row = new HBoxContainer();
            string water = (e.WaterKg > 0 ? $", {e.WaterKg:0} kg water" : "") + (e.Samples > 0 ? $", {e.Samples} sample{(e.Samples == 1 ? "" : "s")}" : "") + (e.ResultGb > 0 ? $", {e.ResultGb:0.#} GB to send" : "") + (e.Repeat ? ", any number of times" : "");
            var l = Line($"{e.Label}: pays {_s?.Earth?.Money(e.Points * t.PointsToMs)}\n{H(e.LabS)}{water}", e.Why == LabWhy.Ok ? MetalPaint.Ink : MetalPaint.InkDim, 14);
            l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(l);
            if (e.Why == LabWhy.Running) row.AddChild(new Label { Text = "running", Modulate = MetalPaint.Amber });
            else
            {
                var go = Act("Start", "exp:" + e.Id, e.Why == LabWhy.Ok, MetalPaint.Tip(e.Why == LabWhy.Ok ? $"Start it: one job at a time. {e.LostKg:0.#} kg of the water is lost, the rest is recycled" : Deck.Sentence(Deck.LabWhyWords(e.Why, e.Missing, t, data))));
                go.CustomMinimumSize = new Vector2(64, 30);
                go.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                row.AddChild(go);
            }
            _side.AddChild(row);
            if (e.Why is not (LabWhy.Ok or LabWhy.Running or LabWhy.Busy or LabWhy.NoLab)) _side.AddChild(Line(Deck.Sentence(Deck.LabWhyWords(e.Why, e.Missing, t, data)), MetalPaint.InkFaint, 12));
        }
        _side.AddChild(Head("WHERE SAMPLES COME FROM"));
        _side.AddChild(Line("The scout rover brings one home from every deposit its radar finds. A survey on foot brings one per find.", MetalPaint.InkDim, 13));
    }

    void NodeCard(TechNodeSnap n, TechSnap t, GameData data)
    {
        _side.AddChild(Line(Deck.LookWord(n, t), LookInk(Deck.LookOf(n, t)), 14));
        if (_picks.FirstOrDefault(p => p.Node == n.Id) is { } pick)
        {
            _side.AddChild(Line("HALE-9 would do this next. " + Deck.Stop(pick.Why), MetalPaint.Teal, 14));
            if (!pick.Research && pick.Press != null || pick.Press?.StartsWith("survey:", StringComparison.Ordinal) == true)
            {
                var b = new Button { Text = pick.Verb, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 32) };
                b.Pressed += () => Pressed?.Invoke(pick.Press!);
                _side.AddChild(b);
            }
        }
        if (n.Words.Length > 0) _side.AddChild(Line(Deck.Stop(n.Words), MetalPaint.InkDim, 14));
        if (n.DarkParents.Length > 0 || n.Stage == TechStage.Locked)
        {
            _side.AddChild(Head("TO OPEN IT"));
            foreach (var l in Deck.OpensBy(n, t, data)) _side.AddChild(Line(l, MetalPaint.Amber, 14));
        }

        bool done = n.Stage is TechStage.Researched or TechStage.MadeOnMars;
        var gains = done ? new List<TechKindSnap>() : n.Kinds.Where(Deck.WaitsForLab).ToList();
        if (gains.Count > 0)
        {
            _side.AddChild(Head("RESEARCH GIVES YOU"));
            foreach (var k in gains)
            {
                _side.AddChild(Pair(k.Name, k.KitWaits && !k.MarsMade ? "kit from Earth" : "built on Mars", MetalPaint.InkDim, data.Buildings.TryGetValue(k.Kind, out var d) ? d.Blurb : ""));
                if (Deck.LacksWords(_s!, data, k.Kind) is { } lacks) _side.AddChild(Line($"takes {lacks}: nothing here makes that yet", MetalPaint.Amber, 12));
            }
            if (n.Stage != TechStage.Locked && Deck.LabTag(n, t) > 0)
            {
                string why = Deck.LabWhyWords(n.Samples > t.Samples && n.Research == LabWhy.Busy ? LabWhy.Samples : n.Research, n.DarkParents, t, data);
                _side.AddChild(Pair("Time at the bench", H(n.ResearchS), MetalPaint.Ink));
                if (n.Samples > 0) _side.AddChild(Pair("Rock samples", $"{n.Samples} (you have {t.Samples})", t.Samples >= n.Samples ? MetalPaint.Green : MetalPaint.Amber));
                var go = Act("Research: " + n.ResearchName, "node:" + n.Id, n.Research == LabWhy.Ok, why.Length > 0 ? Deck.Sentence(why) : "One job at a time. Samples are used at the start");
                go.CustomMinimumSize = new Vector2(0, 36);
                go.AddThemeFontSizeOverride("font_size", 15);
                go.ClipText = true;
                _side.AddChild(go);
                if (why.Length > 0) _side.AddChild(Line(Deck.Sentence(why), MetalPaint.InkFaint, 13));
            }
            if (n.ResearchDoes.Length > 0) _side.AddChild(Line(Deck.Stop(n.ResearchDoes), MetalPaint.InkDim, 13));
        }

        var free = n.Kinds.Where(k => done || !Deck.WaitsForLab(k)).ToList();
        if (free.Count > 0)
        {
            _side.AddChild(Head(n.Stage == TechStage.Locked ? "ONCE IT IS OPEN" : gains.Count > 0 ? "YOURS ALREADY, NO RESEARCH" : "YOURS TO BUILD"));
            foreach (var k in free)
                _side.AddChild(Pair(k.Name, k.Standing ? "standing" : k.MarsMade ? "built on Mars" : "kit from Earth", k.Standing ? MetalPaint.Green : MetalPaint.InkDim, data.Buildings.TryGetValue(k.Kind, out var d) ? d.Blurb : ""));
        }
    }

    static Label Head(string text)
    {
        var l = new Label { Text = text, CustomMinimumSize = new Vector2(0, 26), VerticalAlignment = VerticalAlignment.Bottom };
        l.AddThemeFontOverride("font", MetalPaint.Caps);
        l.AddThemeFontSizeOverride("font_size", 12);
        l.AddThemeColorOverride("font_color", MetalPaint.Teal);
        return l;
    }

    static Control Pair(string left, string right, Color ink, string tip = "")
    {
        var row = new HBoxContainer { TooltipText = tip.Length > 0 ? MetalPaint.Tip(tip) : "" };
        var l = new Label { Text = left, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        var r = new Label { Text = right };
        r.AddThemeColorOverride("font_color", ink);
        row.AddChild(l); row.AddChild(r);
        return row;
    }

    static readonly Color Brass = new(0.86f, 0.74f, 0.50f);

    static Color LookInk(Deck.NodeLook l) => l switch
    {
        Deck.NodeLook.InLab => MetalPaint.Amber, Deck.NodeLook.NeedsLab => MetalPaint.Teal, Deck.NodeLook.NotBuilt => MetalPaint.Ink,
        Deck.NodeLook.InUse => Brass, Deck.NodeLook.Done => MetalPaint.Green, _ => MetalPaint.InkFaint,
    };

    /// <summary>The map: a lane per chain, rows bottom to top; click picks a node. The lines run in the gaps between the rows and stay faint; the
    /// picked (or pointed at) node's own are lit, back through what it needs and on to what it opens.</summary>
    sealed partial class Graph : Control
    {
        readonly TechMap _m;
        string? _over;
        public Graph(TechMap m) { _m = m; MouseFilter = MouseFilterEnum.Stop; ClipContents = true; MouseExited += () => { _over = null; QueueRedraw(); }; }

        const float LanesH = 26, KeyH = 42;
        float Step => Size.X / _cols;
        float _cols = 9;
        int _rows = 8;

        Rect2 RectOf(TechNodeSnap n)
        {
            float w = Math.Min(140, Step - 10), rowH = (Size.Y - LanesH - KeyH) / _rows, h = Math.Min(50, rowH - 18);
            return new Rect2((float)n.Slot * Step + (Step - w) / 2, LanesH + (_rows - n.Row) * rowH + (rowH - h) / 2, w, h);
        }

        string? At(Vector2 p)
        {
            if (_m._t is { } t) foreach (var n in t.Nodes) if (RectOf(n).HasPoint(p)) return n.Id;
            return null;
        }

        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseMotion mm && At(mm.Position) is var over && over != _over)
            {
                _over = over;
                MouseDefaultCursorShape = over != null ? CursorShape.PointingHand : CursorShape.Arrow;
                QueueRedraw();
            }
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb && At(mb.Position) is { } id) { _m.Pick(id); AcceptEvent(); }
        }

        /// <summary>A line from a parent's top to a child's foot: up, across in the gap under the child's row, up.</summary>
        void Link(Rect2 parent, Rect2 child, Color col, float width, float nudge)
        {
            float px = parent.GetCenter().X, cx = child.GetCenter().X + nudge, y = child.End.Y + 9;
            DrawPolyline([new Vector2(px, parent.Position.Y), new Vector2(px, y), new Vector2(cx, y), new Vector2(cx, child.End.Y)], col, width);
        }

        public override void _Draw()
        {
            if (_m._t is not { } t || t.Nodes.Count == 0) return;
            _rows = t.Nodes.Max(n => n.Row); _cols = (float)Math.Floor(t.Nodes.Max(n => n.Slot)) + 1;
            var at = new Dictionary<string, Rect2>(StringComparer.Ordinal);
            foreach (var n in t.Nodes) at[n.Id] = RectOf(n);
            // the lanes: one per chain, from its own columns (the trunk has none)
            int k = 0;
            var words = new List<(string Word, float X, float W)>();
            foreach (var lane in t.Nodes.Where(n => n.Chain != "trunk").GroupBy(n => n.Chain).OrderBy(g => g.Min(n => n.Slot)))
            {
                float x0 = (float)Math.Floor(lane.Min(n => n.Slot)) * Step, x1 = ((float)Math.Ceiling(lane.Max(n => n.Slot)) + 1) * Step;
                DrawRect(new Rect2(x0 + 1, 0, x1 - x0 - 2, Size.Y - KeyH), new Color(1, 1, 1, k++ % 2 == 0 ? 0.030f : 0.014f));
                string word = Deck.ChainWord(lane.Key).ToUpperInvariant();
                float w = MetalPaint.Width(MetalPaint.Caps, word, 12);
                words.Add((word, lane.GroupBy(n => at[n.Id].GetCenter().X).OrderByDescending(g => g.Count()).First().Key - w / 2, w));   // over the column with most of its nodes
            }
            // a lane can lie across another's: no word over the one before it
            float free = 0;
            foreach (var (word, x, w) in words.OrderBy(x => x.X))
            {
                MetalPaint.Text(this, MetalPaint.Caps, new Vector2(Math.Max(free, x), 17), word, 12, MetalPaint.InkFaint);
                free = Math.Max(free, x) + w + 14;
            }
            string? focus = _over ?? _m._picked;
            // every line faint, then the one node's own on top
            foreach (bool lit in new[] { false, true })
                foreach (var n in t.Nodes)
                    for (int i = 0; i < n.Parents.Length; i++)
                    {
                        if (!at.TryGetValue(n.Parents[i], out var pr) || t.Node(n.Parents[i]) is not { } pn) continue;
                        bool mine = n.Id == focus || pn.Id == focus;
                        if (mine != lit) continue;
                        float nudge = (i - (n.Parents.Length - 1) / 2f) * 8;
                        Link(pr, at[n.Id], !mine ? new Color(1, 1, 1, 0.055f) : n.Id == focus ? pn.Lit ? MetalPaint.Green with { A = 0.9f } : MetalPaint.Amber with { A = 0.9f } : MetalPaint.Teal with { A = 0.55f }, mine ? 2f : 1f, nudge);
                    }
            foreach (var n in t.Nodes)
            {
                var r = at[n.Id];
                bool picked = n.Id == _m._picked, running = t.Job is { IsNode: true } j && j.Job == "node:" + n.Id;
                bool dim = n.Stage == TechStage.Locked || n.Future, mark = _m._picks.Any(p => p.Node == n.Id);
                DrawRect(r.Grow(2), MetalPaint.Glass with { A = 1 });   // lines end at the key, they never run behind its words
                MetalPaint.Key(this, r, picked, n.Id == _over, dim);
                var ink = LookInk(Deck.LookOf(n, t));
                if (!n.Fogged && !dim) DrawRect(new Rect2(r.Position.X + 1, r.Position.Y + 2, 3, r.Size.Y - 5), ink);
                if (mark) DrawRect(r.Grow(2), MetalPaint.Teal, false, 2f);
                if (picked || running) DrawRect(r, picked ? MetalPaint.Ink : ink with { A = 0.7f }, false, picked ? 2f : 1f);
                if (n.Fogged) { MetalPaint.Text(this, MetalPaint.Bold, r.GetCenter() + new Vector2(-5, 6), "?", 18, MetalPaint.InkFaint); continue; }
                float w = r.Size.X - 15, mid = r.Position.Y + r.Size.Y / 2;
                int size = MetalPaint.FitSize(MetalPaint.Bold, n.Label, 15, 10, w);
                MetalPaint.Text(this, MetalPaint.Bold, new Vector2(r.Position.X + 9, mid - 3), MetalPaint.Fit(MetalPaint.Bold, n.Label, size, w), size, MetalPaint.Ink with { A = dim ? 0.5f : 1 });
                string sub = Deck.LookWord(n, t);
                if (Deck.LabTag(n, t) is var tag and > 0) 
                {
                    // beside the word where both fit, else on the box's foot
                    float tw = MetalPaint.Width(MetalPaint.Caps, "LAB", 11) + 12;
                    bool beside = MetalPaint.Width(MetalPaint.Face, sub, 11) <= w - tw;
                    if (!beside) DrawRect(new Rect2(r.End.X + 2 - tw, r.End.Y - 5, tw - 4, 14), MetalPaint.Glass with { A = 1 });
                    Tag(beside ? new Vector2(r.End.X - 6, mid + 14) : new Vector2(r.End.X - 2, r.End.Y + 6), tag == 1);
                    if (beside) w -= tw;
                }
                int ss = MetalPaint.FitSize(MetalPaint.Face, sub, 13, 10, w);
                MetalPaint.Text(this, MetalPaint.Face, new Vector2(r.Position.X + 9, mid + 14), MetalPaint.Fit(MetalPaint.Face, sub, ss, w), ss, ink with { A = dim ? 0.6f : 1 });
                if (running) DrawRect(new Rect2(r.Position.X, r.End.Y - 4, r.Size.X * (float)Math.Min(1, t.Job!.DoneS / t.Job.NeedS), 3), MetalPaint.Amber);
            }
            foreach (var p in _m._picks)
                if (at.TryGetValue(p.Node, out var pr))
                {
                    // his mark: a plate on the box's top edge
                    float pw = MetalPaint.Width(MetalPaint.Caps, "HALE-9", 11) + 10;
                    var plate = new Rect2(pr.End.X - pw - 6, pr.Position.Y - 9, pw, 15);
                    DrawRect(plate, MetalPaint.Teal);
                    MetalPaint.Text(this, MetalPaint.Caps, new Vector2(plate.Position.X + 5, plate.End.Y - 3.5f), "HALE-9", 11, MetalPaint.SteelDark);
                }
            Legend(t);
        }

        /// <summary>The small LAB tag, its right end at the spot: full when the lab can take the box, hollow while samples are short. Returns its width.</summary>
        float Tag(Vector2 rightBase, bool ready)
        {
            float w = MetalPaint.Width(MetalPaint.Caps, "LAB", 11) + 8;
            var box = new Rect2(rightBase.X - w, rightBase.Y - 11, w, 14);
            if (ready) DrawRect(box, MetalPaint.Teal with { A = 0.22f });
            DrawRect(box, ready ? MetalPaint.Teal : MetalPaint.InkFaint with { A = 0.7f }, false, 1f);
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(box.Position.X + 4, box.End.Y - 3), "LAB", 11, ready ? MetalPaint.Teal : MetalPaint.InkFaint);
            return w;
        }

        /// <summary>The legend: only what is on the map now, in the words the boxes use.</summary>
        void Legend(TechSnap t)
        {
            var seen = t.Nodes.Where(n => !n.Fogged).ToList();
            var looks = seen.Select(n => Deck.LookOf(n, t)).Distinct().OrderBy(l => l).ToList();
            var tags = seen.Select(n => Deck.LabTag(n, t)).Where(x => x > 0).Distinct().OrderBy(x => x).ToList();
            const string his = "HALE-9 would do this next";
            float tagW = MetalPaint.Width(MetalPaint.Caps, "LAB", 11) + 8;
            float all = looks.Sum(l => MetalPaint.Width(MetalPaint.Face, Deck.LegendWord(l), 13) + 27) + tags.Sum(x => MetalPaint.Width(MetalPaint.Face, Deck.LabTagWord(x, t), 13) + tagW + 24)
                + (_m._picks.Count > 0 ? MetalPaint.Width(MetalPaint.Face, his, 13) + 36 : 0);
            // one row where it fits, else two: the states, then the tags
            bool two = all > Size.X;
            float x = 4, y = Size.Y - (two ? 24 : 7);
            foreach (var l in looks)
            {
                DrawRect(new Rect2(x, y - 10, 4, 12), LookInk(l));
                x = MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 9, y), Deck.LegendWord(l), 13, MetalPaint.InkDim) + 18;
            }
            if (two) (x, y) = (4, Size.Y - 6);
            foreach (var tag in tags)
            {
                Tag(new Vector2(x + tagW, y), tag == 1);
                x = MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + tagW + 6, y), Deck.LabTagWord(tag, t), 13, MetalPaint.InkDim) + 18;
            }
            if (_m._picks.Count == 0) return;
            DrawRect(new Rect2(x + 1, y - 10, 16, 12), MetalPaint.Teal, false, 2f);
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + 24, y), his, 13, MetalPaint.InkDim);
        }
    }
}
