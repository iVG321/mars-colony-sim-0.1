using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The tech map (K, or the HUD's lab line): the nodes in their rows (data/tech.json), lines from parents, each drawn by its stage (dark
/// nodes dim, as the old game drew them; nodes past the fog's steps a blank "?"), and beside it the picked node's card with its Research
/// button, the lab's running job with the time left, and the experiments. It decides nothing: a button sends a LabOrder through Ordered,
/// the words come from Advice (DeckTech.cs).
/// </summary>
public sealed partial class TechMap : Control
{
    /// <summary>A lab job to send ("node:id", "exp:id"; "" cancels the running one).</summary>
    public event Action<string>? Ordered;
    public event Action? CloseWanted;

    const float NodeW = 112, NodeH = 46;

    readonly Graph _graph;
    readonly VBoxContainer _side = new();
    readonly Label _head = new();
    TechSnap? _t;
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
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        var style = new StyleBoxFlat { BgColor = new Color(0.05f, 0.065f, 0.08f, 0.97f), BorderColor = MetalPaint.GlassEdge,
            ContentMarginLeft = 16, ContentMarginRight = 16, ContentMarginTop = 10, ContentMarginBottom = 12 };
        style.SetBorderWidthAll(1); style.BorderWidthTop = 3; style.SetCornerRadiusAll(4);
        panel.AddThemeStyleboxOverride("panel", style);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        panel.OffsetLeft = 36; panel.OffsetRight = -36; panel.OffsetTop = 50; panel.OffsetBottom = -36;
        AddChild(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 8);
        panel.AddChild(v);
        var top = new HBoxContainer();
        var title = new Label { Text = "TECH MAP" };
        title.AddThemeFontOverride("font", MetalPaint.Bold);
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", MetalPaint.Teal);
        top.AddChild(title);
        _head.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _head.HorizontalAlignment = HorizontalAlignment.Right;
        _head.AddThemeColorOverride("font_color", MetalPaint.InkDim);
        top.AddChild(_head);
        var close = new Button { Text = "  ×  ", FocusMode = FocusModeEnum.None, Flat = true, TooltipText = "Close (K or Esc)" };
        close.Pressed += () => CloseWanted?.Invoke();
        top.AddChild(close);
        v.AddChild(top);
        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 14);
        v.AddChild(body);
        _graph.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _graph.SizeFlagsVertical = SizeFlags.ExpandFill;
        body.AddChild(_graph);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(380, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        _side.CustomMinimumSize = new Vector2(366, 0);
        _side.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_side);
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
    public void Refresh(TechSnap? t, GameData data)
    {
        if (!Visible || t == null) return;
        _t = t; _data = data;
        _picked ??= t.Job is { IsNode: true } j ? j.Job[5..] : t.Nodes.FirstOrDefault(n => n.Stage == TechStage.Open && n.ResearchS > 0)?.Id ?? t.Nodes[0].Id;
        string sig = string.Concat(t.Nodes.Select(n => (char)('a' + (int)n.Stage) + (n.Fogged ? "f" : "") + (int)n.Research)) + _picked + t.Samples + t.Note + t.Job?.Job
            + string.Concat(t.Experiments.Select(e => (int)e.Why)) + (t.Job != null ? Math.Floor(t.Job.DoneS / t.Job.NeedS * 50) + (double.IsNaN(t.Job.LeftS) ? "p" + (int)t.Job.Held : "") : "");
        _head.Text = string.Format(System.Globalization.CultureInfo.InvariantCulture, "samples {0}{1} · points {2:0} · clean water {3:0} kg, experiment floor {4:0} kg{5}",
            t.Samples, t.SamplesAboard > 0 ? $" (+{t.SamplesAboard} aboard)" : "", t.Points, t.CleanWaterKg, t.FloorKg, t.Labs == 0 ? " · no science lab yet" : "")
            + "\nSamples come from scouting: a rover's radar brings one home from every deposit it finds (pick the scout rover, T draws a route), a survey on foot one per find";
        _graph.QueueRedraw();
        if (sig == _sig) return;
        _sig = sig;
        BuildSide();
    }

    void Pick(string id) { _picked = id; _sig = ""; if (_t != null && _data != null) Refresh(_t, _data); }

    Label Line(string text, Color colour, int size = 14, bool bold = false)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(360, 0) };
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
        // the running job first: what the HUD's lab line says, with Cancel
        _side.AddChild(Line("LAB", MetalPaint.Teal, 13, true));
        if (t.Job is { } j)
        {
            string left = double.IsNaN(j.LeftS) ? Deck.LabHeldWords(j) : H(j.LeftS) + " left at this rate";
            _side.AddChild(Line($"{j.Label} · {Math.Min(1, j.DoneS / j.NeedS) * 100:0}% · {left}", MetalPaint.Ink, 15, true));
            var bar = new ProgressBar { MinValue = 0, MaxValue = 1, Value = Math.Min(1, j.DoneS / j.NeedS), ShowPercentage = false, CustomMinimumSize = new Vector2(360, 8) };
            _side.AddChild(bar);
            if (j.WaterKg > 0) _side.AddChild(Line($"water {j.DrawnKg:0.0} of {j.WaterKg:0} kg drawn, {j.BurnedKg:0.0} of {j.LostKg:0.#} kg burned (the rest back to the dirty tank)", MetalPaint.InkDim, 13));
            _side.AddChild(Act("Cancel job", "", true, j.IsNode ? "Stop it: the samples stay spent" : "Stop it: the water drawn stays used"));
        }
        else _side.AddChild(Line(t.Labs == 0 ? "No science lab: build one (Build ▸ Research) to research nodes and run experiments" : "Idle: research a node or start an experiment", MetalPaint.InkDim));
        if (Deck.LabNoteWords(t, data) is { Length: > 0 } note) _side.AddChild(Line(note, MetalPaint.Amber, 13));
        _side.AddChild(new HSeparator());

        // the picked node
        if (_picked != null && t.Node(_picked) is { } n)
        {
            bool hide = n.Fogged;
            _side.AddChild(Line(hide ? "?" : n.Label.ToUpperInvariant(), n.Stage == TechStage.Locked ? MetalPaint.InkDim : MetalPaint.Ink, 17, true));
            _side.AddChild(Line(n.Future ? "not in the game yet" : Deck.StageWord(n.Stage), StageInk(n), 13));
            if (!hide)
            {
                if (n.Words.Length > 0) _side.AddChild(Line(n.Words, MetalPaint.InkDim, 13));
                if (n.DarkParents.Length > 0) _side.AddChild(Line("Dark until lit: " + string.Join(", ", n.DarkParents.Select(p => t.Node(p)?.Label ?? p)), MetalPaint.Amber, 13));
                foreach (var k in n.Kinds)
                    _side.AddChild(Line($"{(k.Standing ? "■" : "□")} {k.Name}{(k.MarsMade && !k.KitWaits ? " · made on Mars: needs the research" : k.KitWaits ? " · from Earth: needs the research" : " · from Earth")}", k.Standing ? MetalPaint.Green : MetalPaint.InkDim, 13));
                if (n.ResearchS > 0)
                {
                    string cost = $"Research: {H(n.ResearchS)} at the bench" + (n.Samples > 0 ? $", {n.Samples} sample{(n.Samples == 1 ? "" : "s")}" : "");
                    _side.AddChild(Line(cost, MetalPaint.Ink, 13));
                    string why = Deck.LabWhyWords(n.Research, n.DarkParents, t, data);
                    if (n.Research is not LabWhy.Done and not LabWhy.Running) _side.AddChild(Act("Research " + n.Label, "node:" + n.Id, n.Research == LabWhy.Ok, why.Length > 0 ? why : "One job at a time; samples are used at the start"));
                    if (why.Length > 0) _side.AddChild(Line(why, n.Research == LabWhy.Done ? MetalPaint.Green : MetalPaint.InkFaint, 12));
                }
            }
        }
        _side.AddChild(new HSeparator());

        // the experiments
        _side.AddChild(Line("EXPERIMENTS · points on completion, paid as Mission Support", MetalPaint.Teal, 13, true));
        foreach (var e in t.Experiments)
        {
            var row = new HBoxContainer();
            string water = e.WaterKg > 0 ? $"{e.WaterKg:0} kg water ({e.LostKg:0.#} burned)" : "no water";
            var l = Line($"{e.Label} · {H(e.LabS)} · {water} · {e.Points:0} pts", e.Why == LabWhy.Done ? MetalPaint.Green : e.Why == LabWhy.Ok ? MetalPaint.Ink : MetalPaint.InkDim, 13);
            l.CustomMinimumSize = new Vector2(270, 0);
            l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(l);
            if (e.Why is LabWhy.Done or LabWhy.Running) row.AddChild(Line(e.Why == LabWhy.Done ? "done" : "running", e.Why == LabWhy.Done ? MetalPaint.Green : MetalPaint.Amber, 12));
            else row.AddChild(Act("Start", "exp:" + e.Id, e.Why == LabWhy.Ok, e.Why == LabWhy.Ok ? "Start it: one job at a time" : Deck.LabWhyWords(e.Why, e.Missing, t, data)));
            _side.AddChild(row);
            if (e.Why is not (LabWhy.Ok or LabWhy.Done or LabWhy.Running or LabWhy.Busy)) _side.AddChild(Line("   " + Deck.LabWhyWords(e.Why, e.Missing, t, data), MetalPaint.InkFaint, 12));
        }
    }

    static Color StageInk(TechNodeSnap n) => n.Future ? MetalPaint.InkFaint : n.Stage switch
    {
        TechStage.Locked => MetalPaint.InkFaint,
        TechStage.Open => MetalPaint.Teal,
        TechStage.FromEarth => MetalPaint.Amber,
        TechStage.Researched => MetalPaint.Green,
        TechStage.MadeOnMars => new Color(0.6f, 1f, 0.6f),
        _ => MetalPaint.Ink,
    };

    /// <summary>The node graph: rows bottom to top, slots across; click picks a node.</summary>
    sealed partial class Graph : Control
    {
        readonly TechMap _m;
        public Graph(TechMap m) { _m = m; MouseFilter = MouseFilterEnum.Stop; ClipContents = true; }

        Rect2 RectOf(TechNodeSnap n, int rows, double slots)
        {
            float x0 = 10, y0 = 10, w = Size.X - 20 - NodeW, h = Size.Y - 20 - NodeH;
            float x = x0 + (float)(slots > 0 ? n.Slot / slots : 0) * w;
            float y = y0 + (rows > 1 ? (float)(rows - n.Row) / (rows - 1) : 0) * h;
            return new Rect2(x, y, NodeW, NodeH);
        }

        public override void _GuiInput(InputEvent e)
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb || _m._t is not { } t) return;
            int rows = t.Nodes.Max(n => n.Row); double slots = t.Nodes.Max(n => n.Slot);
            foreach (var n in t.Nodes) if (RectOf(n, rows, slots).HasPoint(mb.Position)) { _m.Pick(n.Id); AcceptEvent(); return; }
        }

        public override void _Draw()
        {
            if (_m._t is not { } t || t.Nodes.Count == 0) return;
            int rows = t.Nodes.Max(n => n.Row); double slots = t.Nodes.Max(n => n.Slot);
            var at = new Dictionary<string, Rect2>(StringComparer.Ordinal);
            foreach (var n in t.Nodes) at[n.Id] = RectOf(n, rows, slots);
            // lines from parents: lit when the parent is lit
            foreach (var n in t.Nodes)
                foreach (var p in n.Parents)
                {
                    if (!at.TryGetValue(p, out var pr) || t.Node(p) is not { } pn) continue;
                    var r = at[n.Id];
                    bool lit = pn.Lit;
                    var col = n.Fogged || pn.Fogged ? new Color(1, 1, 1, 0.06f) : lit ? new Color(0.42f, 0.86f, 0.86f, 0.55f) : new Color(1, 1, 1, 0.14f);
                    DrawLine(new Vector2(pr.Position.X + NodeW / 2, pr.Position.Y), new Vector2(r.Position.X + NodeW / 2, r.End.Y), col, lit ? 2f : 1f, true);
                }
            foreach (var n in t.Nodes)
            {
                var r = at[n.Id];
                bool picked = n.Id == _m._picked, running = t.Job is { IsNode: true } j && j.Job == "node:" + n.Id;
                var ink = StageInk(n);
                bool dim = n.Stage == TechStage.Locked || n.Future;
                var fill = n.Fogged ? new Color(0.06f, 0.07f, 0.08f, 0.9f) : dim ? new Color(0.08f, 0.09f, 0.10f, 0.95f)
                    : n.Stage switch { TechStage.Open => new Color(0.06f, 0.16f, 0.17f), TechStage.FromEarth => new Color(0.20f, 0.15f, 0.06f), _ => new Color(0.07f, 0.19f, 0.09f) };
                DrawRect(r, fill);
                DrawRect(r, picked ? MetalPaint.Ink : running ? MetalPaint.Amber : ink with { A = dim ? 0.35f : 0.8f }, false, picked || running ? 2f : 1f);
                if (n.Fogged) { MetalPaint.Text(this, MetalPaint.Bold, r.Position + new Vector2(NodeW / 2 - 5, 29), "?", 18, MetalPaint.InkFaint); continue; }
                float a = dim ? 0.55f : 1f;   // the old game's dark nodes: text at 0.55
                MetalPaint.Text(this, MetalPaint.Bold, r.Position + new Vector2(7, 19), Fit(n.Label, NodeW - 12, 14), 14, MetalPaint.Ink with { A = a });
                string sub = n.Future ? "not in the game yet" : running ? $"researching {Math.Min(1, t.Job!.DoneS / t.Job.NeedS) * 100:0}%" : Deck.StageWord(n.Stage);
                MetalPaint.Text(this, MetalPaint.Face, r.Position + new Vector2(7, 37), Fit(sub, NodeW - 12, 12), 12, ink with { A = a });
                if (running) DrawRect(new Rect2(r.Position.X, r.End.Y - 3, NodeW * (float)Math.Min(1, t.Job!.DoneS / t.Job.NeedS), 3), MetalPaint.Amber);
            }
        }

        static string Fit(string s, float w, int size)
        {
            if (MetalPaint.Width(MetalPaint.Face, s, size) <= w) return s;
            while (s.Length > 1 && MetalPaint.Width(MetalPaint.Face, s + "…", size) > w) s = s[..^1];
            return s + "…";
        }
    }
}
