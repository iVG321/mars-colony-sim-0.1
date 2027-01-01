using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The tech map (K, or the HUD's lab line): one box in a dust storm on the first day, and a wide tree in the end. Every box the lab can take or has done is a
/// rubber key in a clear hole; the others are shapes in the dust until what stands before them is known, and then the dust opens and the page makes room.
/// Beside it the picked box in a few lines and one big key that starts it. It decides nothing: the boxes, the words and HALE-9's marks come from Advice
/// (DeckTree.cs, DeckTechPicks.cs), and a key sends a console press through Pressed.
/// </summary>
public sealed partial class TechMap : Control
{
    /// <summary>A console press: "lab:JOB", "lab:exp:E-1@3" (who goes for the sample), "lab:" (stop it), "survey:VEHICLE", "place:KIND".</summary>
    public event Action<string>? Pressed;
    public event Action? CloseWanted;

    const float SideMost = 372, SideGap = 20;
    float SideW => Math.Min(SideMost, _body.Size.X * 0.265f);
    static readonly Color Brass = new(0.86f, 0.66f, 0.36f);

    readonly ConsoleWindow _win = new("TECH MAP", closes: true, padding: 12);
    readonly Control _body = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly Page _page;
    readonly BenchPane _bench;
    readonly NotebookPane _book;
    /// <summary>Where the picture of whoever is at the bench comes from.</summary>
    public Portraits? Faces { get; set; }
    readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    readonly VBoxContainer _side = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    TechSnap? _t;
    ColonySnapshot? _s;
    GameData? _data;
    IReadOnlyList<TreeBox> _tree = Array.Empty<TreeBox>();
    IReadOnlyList<TechPick> _picks = Array.Empty<TechPick>();
    string? _picked;
    string _sig = "";

    public bool Open => Visible;

    public TechMap() { _page = new Page(this); _bench = new BenchPane(this); _book = new NotebookPane(this); }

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
        _body.AddChild(_page);
        _body.AddChild(_scroll);
        _body.AddChild(_bench);
        _body.AddChild(_book);
        _side.AddThemeConstantOverride("separation", 6);
        var clear = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };   // the scroll bar keeps off the words
        clear.AddThemeConstantOverride("margin_right", 10);
        clear.AddThemeConstantOverride("margin_top", 6);
        clear.AddChild(_side);
        _scroll.AddChild(clear);
        _body.Resized += Place;
        _side.MinimumSizeChanged += () => Callable.From(Place).CallDeferred();
    }

    void Place()
    {
        float high = _body.Size.Y, x = _body.Size.X - SideW;
        if (high < 100) return;
        _page.Position = Vector2.Zero; _page.Size = new Vector2(x - SideGap, high);
        // from the foot up: the notebook, the bench, and the picked box has the rest. A box with much to say pushes the notebook down a little
        float bench = high > 700 ? 108 : 92, need = _side.GetCombinedMinimumSize().Y + 8;
        float book = Mathf.Round(Mathf.Clamp(high - bench - 24 - need, high * 0.19f, high * 0.33f));
        _book.Position = new Vector2(x, high - book); _book.Size = new Vector2(SideW, book);
        _bench.Position = new Vector2(x, high - book - 12 - bench); _bench.Size = new Vector2(SideW, bench);
        _scroll.Position = new Vector2(x, 0); _scroll.Size = new Vector2(SideW, high - book - bench - 24);
    }

    /// <summary>Open it, on a box if one is named: a job ("exp:E-1"), or a node's id.</summary>
    public void Show(string? box)
    {
        _picked = box == null || box.Contains(':') ? box : "node:" + box;
        Visible = true;
        _sig = "";
    }

    public void Close() => Visible = false;

    /// <summary>The snapshot's tree: the page follows it, the words beside it are made again only when something in them changed.</summary>
    public void Refresh(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        if (!Visible || s.Tech is not { } t) return;
        (_s, _t, _data) = (s, t, data);
        _tree = Deck.Tree(t, data);
        _picks = Deck.TechPicks(s, f, data);
        if (t.Job != null) _picks = _picks.Take(1).ToList();   // one thing is next, not two
        // opened on nothing in particular: what the lab is at, else what HALE-9 would do, else the first it can take
        if (_picked == null || _tree.All(b => b.Job != _picked)) _picked = t.Job?.Job ?? _picks.FirstOrDefault()?.Job ?? (_tree.FirstOrDefault(b => b.Look == TreeLook.Ready) ?? _tree[0]).Job;
        _win.Note = (t.Samples == 0 ? "No rock samples" : t.Samples == 1 ? "1 rock sample" : $"{t.Samples} rock samples") + (t.SamplesAboard > 0 ? $" (+{t.SamplesAboard} on the rover)" : "");
        if (t.Selfs.Count > 0) _win.Note += " · By themselves: " + string.Join(", ", t.Selfs.Select(x => $"{x.Label}, {Deck.SelfLeft(x)}"));
        _page.Follow();
        _bench.Show(Deck.Bench(s, data));
        _book.Show(Deck.Notebook(s, data, _tree), _tree.Count);
        string held = t.Job is { } j ? j.Fetch != null || double.IsNaN(j.LeftS) ? Deck.LabHeldWords(s, data, j) : Math.Ceiling(j.LeftS / 900).ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        string sig = _picked + t.Selfs.Count + t.Samples + "+" + t.SamplesAboard + "+" + t.Labs + t.Job?.Job + held + string.Concat(_picks) + string.Concat(_tree.Select(b => (char)('a' + (int)b.Look) + ((int)b.Why).ToString()))
            + (Box is { Fetches: true, Look: TreeLook.Ready } ? string.Concat(Hands.Select(c => c.Index + Deck.HandWord(c))) : "");
        if (sig == _sig) return;
        _sig = sig;
        BuildSide();
    }

    TreeBox? Box => _tree.FirstOrDefault(b => b.Job == _picked);
    IEnumerable<CrewMemberSnap> Hands => Deck.FetchHands(_s!, _data!).Take(4);

    void Pick(string job)
    {
        _picked = job; _sig = "";
        _page.Follow(true);
        if (_s != null && _data != null) _book.Show(Deck.Notebook(_s, _data, _tree), _tree.Count);
        if (_t != null) BuildSide();
    }

    // ---- the words beside it

    static Label Line(string text, Color colour, int size = 15, bool bold = false)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(180, 0) };
        l.AddThemeColorOverride("font_color", colour);
        l.AddThemeFontSizeOverride("font_size", size);
        if (bold) l.AddThemeFontOverride("font", MetalPaint.Bold);
        return l;
    }

    static Control Gap(float px) => new() { CustomMinimumSize = new Vector2(0, px) };

    static string H(double s) => s < 3600 ? $"{s / 60:0} minutes" : Math.Round(s / 3600, 1) == 1 ? "1 hour" : $"{s / 3600:0.#} hours";
    static string Rocks(int n) => n == 1 ? "1 rock sample" : $"{n} rock samples";

    /// <summary>A big key in its plate. press null: it stands there dark.</summary>
    void Key(string word, string? press, string tip, float high = 52, int px = 19, bool lit = true)
    {
        var k = new PlateKey(high) { Name = "key" };
        k.Key.FontPx = px;
        k.Key.Heavy = high > 45;
        k.Key.Show(word, null, null, MetalPaint.Teal, null, MetalPaint.Tip(tip));
        k.Key.Disabled = press == null;
        k.Key.Lit = lit && press != null;
        if (press != null) k.Key.Pressed += () => Pressed?.Invoke(press);
        _side.AddChild(k);
    }

    void BuildSide()
    {
        foreach (var c in _side.GetChildren()) { _side.RemoveChild(c); c.QueueFree(); }
        if (_t is not { } t || _s is not { } s || _data is not { } data || Box is not { } b) return;

        if (b.Look == TreeLook.Dust)
        {
            _side.AddChild(Line("Something out there", MetalPaint.InkDim, 24, true));
            var before = b.Missing.Select(m => _tree.FirstOrDefault(x => x.Job == m)).ToList();
            _side.AddChild(Line(b.Near || before.All(x => x is { Look: not TreeLook.Dust })
                ? $"The dust will not say what. Finish {string.Join(" and ", before.Select(x => x?.Def.Label))} and it clears." : "Too far out to see. One thing at a time.", MetalPaint.InkDim));
            return;
        }

        _side.AddChild(Line(b.Def.Label, b.Look == TreeLook.Seen ? MetalPaint.InkDim : MetalPaint.Ink, 24, true));
        _side.AddChild(Line(b.Def.Line, MetalPaint.InkDim));
        _side.AddChild(Gap(6));
        if (b.Look == TreeLook.Seen)
        {
            Gives(b, s, data, "IT OPENS");
            _side.AddChild(Gap(4));
            Costs(b, t);
            _side.AddChild(Gap(6));
            _side.AddChild(Line(Deck.Stop(Deck.Sentence(Deck.LabWhyWords(LabWhy.Locked, b.Missing.Length > 0 ? b.Missing : b.Def.After.ToArray(), t, data))), MetalPaint.Amber, 15));
            return;
        }

        if (b.Look == TreeLook.Done)
        {
            _side.AddChild(Head("WHAT WE KNOW NOW", Brass));
            string found = b.Def.Found.Length > 0 ? b.Def.Found : "How it is done. The rest is work.";
            _side.AddChild(Line(found, MetalPaint.Ink));
            // how it turned out here stays to be read: what it costs, and what can be done about it
            if (t.Luck.FirstOrDefault(x => x.Job == b.Job) is { } luck)
            {
                if (Deck.ResultCost(s, data, luck.Job, luck.Id, luck.Lost) is { Length: > 0 } cost) _side.AddChild(Line(cost, MetalPaint.Amber));
                if (data.Tech.Luck.GetValueOrDefault(luck.Job)?.FirstOrDefault(o => o.Id == luck.Id) is { Way.Length: > 0 } out1) _side.AddChild(Line(out1.Way, MetalPaint.InkDim));
            }
            Gives(b, s, data, "YOURS TO BUILD");
            if (b.Again) { _side.AddChild(Gap(6)); Costs(b, t); Start(b, t, s, data, "DO IT AGAIN"); }
            return;
        }

        if (_picks.FirstOrDefault(p => p.Job == b.Job) is { Why.Length: > 0 } pick) _side.AddChild(Line((t.Job is { } on ? $"HALE-9: after {Deck.StepLabel(data, on.Job)}, this one. " : "HALE-9 would do this next. ") + Deck.Stop(pick.Why), MetalPaint.Teal));
        Gives(b, s, data, "YOU GET");
        if (b.Look == TreeLook.Running && t.Selfs.Any(x => x.Job == b.Job))
        {
            _side.AddChild(Line("It runs by itself. No hands needed, and the bench is free.", MetalPaint.Ink));
            if (b.Pays > 0) Pays(b);
            return;
        }
        if (b.Look == TreeLook.Running)
        {
            var j = t.Job!;
            // how far it is stands on the bench's own display; here only why it stands still
            if (j.Fetch is { Who: < 0 } || j.Fetch == null && double.IsNaN(j.LeftS)) _side.AddChild(Line(Deck.Stop(Deck.Sentence(Deck.LabHeldWords(s, data, j))), MetalPaint.Amber, 14));
            if (b.Pays > 0) Pays(b);
            _side.AddChild(Gap(6));
            Key("STOP", "lab:", j.IsNode ? "Stop it: the rocks stay used" : "Stop it: the water it took stays used", 42, 15, false);
            return;
        }
        _side.AddChild(Gap(4));
        Costs(b, t);
        Start(b, t, s, data, b.Fetches ? "SEND SOMEONE" : b.Job.StartsWith("node:", StringComparison.Ordinal) ? "RESEARCH" : "START");
    }

    void Costs(TreeBox b, TechSnap t)
    {
        if (b.Fetches) _side.AddChild(Line("Someone walks out for a scoop.", MetalPaint.Ink));
        if (b.LabS > 0) _side.AddChild(Line(H(b.LabS) + " in the lab.", MetalPaint.Ink));
        if (b.Sols > 0) _side.AddChild(Line(string.Format(System.Globalization.CultureInfo.InvariantCulture, b.LabS > 0 ? "Then it runs by itself for {0:0.#} sols. No hands needed." : "It runs by itself for {0:0.#} sols. No hands needed.", b.Sols), MetalPaint.Ink));
        if (b.Samples > 0) _side.AddChild(Line(Rocks(b.Samples) + (t.Samples >= b.Samples ? "." : t.Samples == 0 ? ". You have none." : $". You have {t.Samples}."), t.Samples >= b.Samples ? MetalPaint.Ink : MetalPaint.Amber));
        if (b.WaterKg >= 0.5) _side.AddChild(Line(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0} kg of water.", b.WaterKg), MetalPaint.Ink));
        if (b.Pays > 0) Pays(b);
    }

    void Pays(TreeBox b) { if (_s?.Earth is { } e) _side.AddChild(Line($"Earth pays {e.Money(b.Pays)}.", MetalPaint.Green, 15, true)); }

    /// <summary>The key that starts it, why it cannot, and for a walk outside: who may go.</summary>
    void Start(TreeBox b, TechSnap t, ColonySnapshot s, GameData data, string word)
    {
        _side.AddChild(Gap(8));
        string why = Deck.LabWhyWords(b.Why, b.Missing, t, data);
        // short of rocks with a rover that can fetch some: that is the key
        if (b.Why == LabWhy.Samples && _picks.FirstOrDefault(p => p.Job == b.Job)?.Press is { } go && go.StartsWith("survey:", StringComparison.Ordinal)) { Key("SEND THE ROVER", go, "It drives a loop past the nearest signs of ore and brings a rock home from each"); return; }
        string? press = Deck.TreePress(s, data, b);
        Key(word, press, press == null ? "" : b.Fetches ? "The bench starts when the soil is in" : b.Sols > 0 && b.LabS <= 0 ? "It does not need the bench" : "One job at a time" + (b.Samples > 0 ? ". The rocks are used up" : ""));
        if (press == null) { _side.AddChild(Line(Deck.Stop(Deck.Sentence(why)), MetalPaint.Amber, 14)); return; }
        if (!b.Fetches) return;
        var hands = Hands.ToList();
        if (hands.Count == 0) { _side.AddChild(Line(s.LocalHour < data.Tech.FetchHours.From || s.LocalHour > data.Tech.FetchHours.To ? "It is too late for a walk. Somebody goes in the morning." : "Nobody can walk out now. Somebody goes as soon as they can.", MetalPaint.InkDim, 14)); return; }
        if (hands.Count == 1) return;
        _side.AddChild(Gap(4));
        _side.AddChild(Line("Or pick who goes:", MetalPaint.InkDim, 14));
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var c in hands)
        {
            var k = new PlateKey(34, 60) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            string name = c.Name.Split(' ')[0];
            k.Key.FontPx = MetalPaint.FitSize(MetalPaint.Bold, name, 15, 10, SideW / hands.Count - 32);
            k.Key.Show(name, null, null, MetalPaint.Teal, null, MetalPaint.Tip($"{c.Name}, now {Deck.HandWord(c)}"));
            int who = c.Index;
            k.Key.Pressed += () => Pressed?.Invoke($"lab:{b.Job}@{who}");
            row.AddChild(k);
        }
        _side.AddChild(row);
    }

    /// <summary>The buildings it opens, and what they still wait for.</summary>
    void Gives(TreeBox b, ColonySnapshot s, GameData data, string head)
    {
        if (b.Opens.Count == 0) return;
        const int most = 6;
        _side.AddChild(Head(head, b.Look == TreeLook.Done ? Brass : MetalPaint.Teal));
        foreach (var k in b.Opens.Take(most))
        {
            var row = new HBoxContainer { TooltipText = data.Buildings.TryGetValue(k.Kind, out var d) ? MetalPaint.Tip(d.Blurb) : "" };
            var name = new Label { Text = k.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
            name.AddThemeFontSizeOverride("font_size", 15);
            row.AddChild(name);
            if (k.Standing) { var up = new Label { Text = "standing" }; up.AddThemeColorOverride("font_color", MetalPaint.Green); up.AddThemeFontSizeOverride("font_size", 14); row.AddChild(up); }
            _side.AddChild(row);
        }
        if (b.Opens.Count > most) _side.AddChild(Line($"and {b.Opens.Count - most} more", MetalPaint.InkDim, 14));
        // the nearest of them says what else it takes, so nobody spends a day at the bench for something they cannot build
        if (b.Opens.Where(k => !k.Standing).Select(k => (k, Lacks: Deck.LacksWords(s, data, k.Kind))).ToList() is { Count: > 0 } left && left.All(x => x.Lacks != null))
            _side.AddChild(Line($"It takes {left[0].Lacks} to build, and nothing here makes that yet.", MetalPaint.Amber, 14));
    }

    static Label Head(string text, Color ink)
    {
        var l = new Label { Text = text, CustomMinimumSize = new Vector2(0, 26), VerticalAlignment = VerticalAlignment.Bottom };
        l.AddThemeFontOverride("font", MetalPaint.Caps);
        l.AddThemeFontSizeOverride("font_size", 12);
        l.AddThemeColorOverride("font_color", ink);
        return l;
    }

    /// <summary>The metal a key sits in, and the light its lamp throws round it.</summary>
    static void Bezel(CanvasItem ci, Rect2 well)
    {
        ci.DrawColoredPolygon(MetalPaint.Chamfer(new Rect2(well.Position + new Vector2(-6, -3), well.Size + new Vector2(12, 12)), 7), new Color(0, 0, 0, 0.45f));
        MetalPaint.Plate(ci, MetalPaint.Chamfer(well.Grow(5), 5), new Color(0.62f, 0.60f, 0.57f), 1.6f);
    }

    /// <summary>One rubber key in a plate of its own, as wide as what holds it.</summary>
    sealed partial class PlateKey : Control
    {
        public RubberKey Key { get; } = new() { Latches = false };
        public PlateKey(float high, float wide = 120)
        {
            CustomMinimumSize = new Vector2(wide, high + 12);
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            MouseFilter = MouseFilterEnum.Ignore;
            AddChild(Key);
            Resized += () => { Key.Position = new Vector2(7, 6); Key.Size = Size - new Vector2(14, 12); QueueRedraw(); };
            Key.GlowChanged += QueueRedraw;
        }
        public override void _Draw()
        {
            var well = new Rect2(Key.Position, Key.Size);
            Bezel(this, well);
            if (Key.Glow > 0.01f) RubberPaint.Spill(this, well, Key.GlowInk with { A = Math.Min(1, Key.Glow) * 0.45f });
        }
    }

    // ---- the page

    /// <summary>The dust, the holes in it, the keys and the lines. It is laid out in columns and rows (data/tech.json tree "at"); how many of them it shows follows
    /// from what is known: close in on the first box, the whole tree in the end.</summary>
    sealed partial class Page : Control
    {
        const float Cols = 8, Rows = 6, CloseUp = 1.6f, MoveS = 0.45f, OpenS = 1.5f;
        const int Most = 48;   // as in the shader

        /// <summary>A box as it stands on the page. Open: how far the dust has cleared round it, 0 to 1.</summary>
        sealed class Spot { public TreeBox Box = null!; public RubberKey? Key; public float Open; public Rect2 At; }

        readonly TechMap _m;
        readonly ColorRect _dust;
        readonly ShaderMaterial _storm;
        readonly Layer _under, _light, _over;
        readonly Control _keys = new() { MouseFilter = MouseFilterEnum.Ignore };
        readonly Dictionary<string, Spot> _spots = new(StringComparer.Ordinal);
        readonly Vector4[] _box = new Vector4[Most];
        readonly Vector3[] _look = new Vector3[Most];
        Vector4 _eye, _want;    // column, row, how close, and how wide a key is, in columns: few of them may be big
        bool _placed, _wake = true;

        public Page(TechMap m)
        {
            _m = m;
            MouseFilter = MouseFilterEnum.Stop; ClipContents = true;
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

        /// <summary>The tree as it is now: new boxes get their key, and the page heads for where all of them fit.</summary>
        public void Follow(bool heard = false)
        {
            float x0 = 99, x1 = -99, y0 = 99, y1 = -99, apart = 1.6f;
            foreach (var b in _m._tree)
            {
                if (!_spots.TryGetValue(b.Job, out var spot)) _spots[b.Job] = spot = new Spot();
                spot.Box = b;
                if (b.Look == TreeLook.Dust) { spot.Open = 0; if (spot.Key is { } gone) { spot.Key = null; gone.QueueFree(); _wake = true; } continue; }
                float c = (float)b.Def.Col, r = (float)b.Def.Row;
                foreach (var o in _m._tree) if (o != b && o.Look != TreeLook.Dust && o.Def.Row == b.Def.Row) apart = Math.Min(apart, (float)Math.Abs(o.Def.Col - b.Def.Col));
                (x0, x1, y0, y1) = (Math.Min(x0, c), Math.Max(x1, c), Math.Min(y0, r), Math.Max(y1, r));
                if (spot.Key == null)
                {
                    string job = b.Job;
                    spot.Key = new RubberKey();
                    spot.Key.Pressed += () => _m.Pick(job);
                    spot.Key.GlowChanged += _light.QueueRedraw;
                    _keys.AddChild(spot.Key);
                    if (!_placed) spot.Open = 1;   // the page is opened for the first time: what is known is known
                    _wake = true;
                }
                bool can = b.Look == TreeLook.Ready && b.Why == LabWhy.Ok, picked = b.Job == _m._picked;
                var ink = Ink(b);
                spot.Key.Show(b.Def.Label, null, null, ink, b.Look == TreeLook.Seen ? MetalPaint.InkFaint : b.Look == TreeLook.Ready && !can ? MetalPaint.InkDim : ink, "", Deck.TreeWord(b, _m._t!));
                spot.Key.Lit = can || b.Look == TreeLook.Running;
                spot.Key.Latch(picked, heard);
            }
            if (x1 < x0) return;
            float close = Mathf.Clamp(Math.Min(Cols / (x1 - x0 + 1.7f), Rows / (y1 - y0 + 1.9f)), 1, CloseUp);
            // the way on is up: some of the dust above what is known stays in the picture, and the page never leaves the tree at its full size
            float up = (y0 + y1) / 2 + 0.5f, halfC = Cols / 2 / close, halfR = Rows / 2 / close;
            _want = new Vector4(close > 1.02f ? (x0 + x1) / 2 : (Cols - 1) / 2, close > 1.02f ? Math.Min(up, Math.Max(up - 0.5f, Rows + 0.65f - halfR)) : (Rows + 1) / 2, close, apart);
            if (close > 1.02f) _want.X = Mathf.Clamp(_want.X, -0.6f + halfC, Math.Max(-0.6f + halfC, Cols - 0.4f - halfC));
            if (close <= 1.02f) _want.Y = Math.Max(_want.Y, y1 + 0.9f - Rows / 2);   // more rows than the page has: the newest stay in the picture
            if (!_placed) { _eye = _want; _placed = true; _wake = true; }
            _over.QueueRedraw(); _under.QueueRedraw();
        }

        static Color Ink(TreeBox b) => b.Look switch { TreeLook.Running => MetalPaint.Amber, TreeLook.Done => Brass, TreeLook.Seen => MetalPaint.InkFaint, _ => MetalPaint.Teal };

        public override void _Process(double delta)
        {
            if (!IsVisibleInTree() || !_placed || Size.X < 10) return;
            float dt = Mathf.Min((float)delta, 0.05f);
            bool moving = _wake;
            if ((_want - _eye).Length() > 0.002f) { _eye = _eye.Lerp(_want, 1 - Mathf.Exp(-dt / MoveS)); moving = true; }
            foreach (var s in _spots.Values) if (s.Key != null && s.Open < 1) { s.Open = Math.Min(1, s.Open + dt / OpenS); moving = true; }
            if (!moving) return;
            _wake = false;
            Lay();
        }

        void Lay()
        {
            float cw = Size.X / Cols * _eye.Z, ch = Size.Y / Rows * _eye.Z;
            float w = Math.Min(Math.Min(250, cw * 0.88f * _eye.W), Math.Max(50, ch * 0.56f) / 0.36f), h = Math.Clamp(w * 0.36f, 50, Math.Max(50, ch * 0.56f)), dustW = Math.Min(w, cw * 0.88f);
            int n = 0;
            foreach (var s in _spots.Values)
            {
                var mid = new Vector2(Size.X / 2 + ((float)s.Box.Def.Col - _eye.X) * cw, Size.Y / 2 - ((float)s.Box.Def.Row - _eye.Y) * ch);
                var big = new Vector2(s.Key != null ? w : dustW, h);
                s.At = new Rect2((mid - big / 2).Round(), big.Round());
                float seen = Mathf.SmoothStep(0.25f, 0.85f, s.Open);
                if (s.Key is { } k)
                {
                    int px = Math.Clamp((int)(w * 0.098f), 13, 23);
                    k.FontPx = MetalPaint.FitSize(MetalPaint.Bold, s.Box.Def.Label, px, 11, w - 12);
                    k.UnderPx = MetalPaint.FitSize(MetalPaint.Bold, k.Under ?? "", Math.Clamp((int)(px * 0.74f), 11, 16), 9, w - 12);
                    k.Lift = Mathf.Round(h * 0.09f);
                    k.Position = s.At.Position; k.Size = s.At.Size;
                    k.Modulate = new Color(1, 1, 1, seen * (s.Box.Look == TreeLook.Seen ? 0.72f : 1));
                    k.QueueRedraw();
                }
                if (n >= Most) continue;
                _box[n] = new Vector4(mid.X, mid.Y, (s.Key != null ? w : dustW) / 2, h / 2);
                float shape = s.Box.Near ? 1 : 0.7f;
                _look[n++] = new Vector3(s.Key != null ? s.Open : 0, s.Key != null ? shape * (1 - Mathf.SmoothStep(0, 0.6f, s.Open)) : shape, s.Box.Near ? 0 : 1);
            }
            _storm.SetShaderParameter("page", Size);
            _storm.SetShaderParameter("drift", new Vector2(_eye.X * cw, -_eye.Y * ch) / _eye.Z);
            _storm.SetShaderParameter("boxes", n);
            _storm.SetShaderParameter("box", _box);
            _storm.SetShaderParameter("look", _look);
            _under.QueueRedraw(); _light.QueueRedraw(); _over.QueueRedraw();
        }

        Spot? Hit(Vector2 p)
        {
            foreach (var s in _spots.Values) if (s.Key == null && s.At.Grow(4).HasPoint(p)) return s;
            return null;
        }

        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseMotion mm) MouseDefaultCursorShape = Hit(mm.Position) != null ? CursorShape.PointingHand : CursorShape.Arrow;
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb && Hit(mb.Position) is { } s) { _m.Pick(s.Box.Job); AcceptEvent(); }
        }

        /// <summary>The lines, from a box's top to the foot of what follows it, and the plates the keys sit in.</summary>
        void DrawUnder(CanvasItem ci)
        {
            foreach (var s in _spots.Values)
            {
                if (s.Key == null) { if (s.Box.Job == _m._picked) ci.DrawRect(s.At.Grow(3), new Color(1, 1, 1, 0.16f), false, 1.5f); }
                foreach (var a in s.Box.Def.After)
                {
                    if (!_spots.TryGetValue(a, out var p) || p.Key == null) continue;
                    var from = new Vector2(p.At.GetCenter().X, p.At.Position.Y - 5).Round();
                    var to = new Vector2(s.At.GetCenter().X, s.At.End.Y + 5).Round();
                    float turn = Mathf.Round((from.Y + to.Y) / 2);
                    int apart = (int)Math.Round(s.Box.Def.Row - p.Box.Def.Row);
                    if (apart > 1) turn = Mathf.Round(from.Y - ((from.Y - to.Y + s.At.Size.Y + 10) / apart - s.At.Size.Y - 10) / 2);   // past a row between: it turns at once, and goes up between the boxes
                    if (s.Key != null)
                    {
                        bool done = s.Box.Look == TreeLook.Done, knows = p.Box.Look == TreeLook.Done;
                        var ink = (!knows ? MetalPaint.InkFaint : done ? Brass.Darkened(0.25f) : s.Box.Look == TreeLook.Running ? MetalPaint.Amber : MetalPaint.Teal) with { A = (done ? 0.75f : 0.8f) * Mathf.SmoothStep(0.2f, 0.7f, s.Open) };
                        ci.DrawPolyline([from, new Vector2(from.X, turn), new Vector2(to.X, turn), to], ink, 2);
                    }
                    else if (p.Box.Look == TreeLook.Done || p.Open >= 1)
                    {
                        // into the dust, and gone
                        var ink = (p.Box.Look == TreeLook.Done ? Brass : MetalPaint.InkDim) with { A = 0.45f };
                        ci.DrawPolylineColors([from, new Vector2(from.X, Mathf.Lerp(from.Y, turn, 0.9f))], [ink, ink with { A = 0 }], 2);
                    }
                }
            }
            foreach (var s in _spots.Values)
                if (s.Key is { } k && k.Modulate.A > 0.05f && s.At.Size.X > 0)
                {
                    ci.DrawSetTransform(Vector2.Zero);
                    if (k.Modulate.A >= 0.99f) Bezel(ci, s.At);
                    else ci.DrawColoredPolygon(MetalPaint.Chamfer(s.At.Grow(5), 5), new Color(0.24f, 0.235f, 0.23f, k.Modulate.A));
                }
        }

        void DrawLight(CanvasItem ci)
        {
            foreach (var s in _spots.Values)
                if (s.Key is { Glow: > 0.01f } k) RubberPaint.Spill(ci, s.At.Grow(3), k.GlowInk with { A = Math.Min(1, k.Glow) * k.Modulate.A * 0.55f });
        }

        /// <summary>The bar at a key's foot, the frame of the picked one, and HALE-9's plate.</summary>
        void DrawOver(CanvasItem ci)
        {
            foreach (var s in _spots.Values)
            {
                if (s.Key is not { } k) continue;
                float a = k.Modulate.A, high = Math.Clamp(Mathf.Round(s.At.Size.Y * 0.07f), 3, 6);
                bool running = s.Box.Look == TreeLook.Running, waits = s.Box.Look == TreeLook.Ready && s.Box.Why != LabWhy.Ok;
                var bar = new Rect2(s.At.Position.X + 8, s.At.End.Y - high - 6, s.At.Size.X - 16, high);
                if (running)
                {
                    var j = _m._t!.Job;
                    ci.DrawRect(bar, new Color(0, 0, 0, 0.6f * a));
                    ci.DrawRect(bar with { Size = new Vector2(bar.Size.X * (float)(_m._t.Selfs.FirstOrDefault(x => x.Job == s.Box.Job) is { } self ? self.Share : j is { NeedS: > 0 } ? Math.Min(1, j.DoneS / j.NeedS) : 0), high) }, MetalPaint.Amber with { A = a });
                }
                else ci.DrawRect(bar, Ink(s.Box) with { A = a * (waits || s.Box.Look == TreeLook.Seen ? 0.30f : 0.95f) });
                if (s.Box.Job == _m._picked) ci.DrawPolyline([.. MetalPaint.Chamfer(s.At.Grow(6), 6), MetalPaint.Chamfer(s.At.Grow(6), 6)[0]], new Color(0.95f, 0.95f, 0.93f, 0.85f * a), 1.6f);
            }
            foreach (var p in _m._picks)
                if (_spots.TryGetValue(p.Job, out var s) && s.Key is { Modulate.A: > 0.9f })
                {
                    string says = _m._t!.Job != null ? "NEXT" : "HALE-9";   // with the lab at work his mark is for after it
                    float w = MetalPaint.Width(MetalPaint.Caps, says, 11) + 12;
                    var plate = new Rect2(s.At.End.X - w - 6, s.At.Position.Y - 14, w, 16);
                    ci.DrawRect(plate, MetalPaint.Teal);
                    MetalPaint.Text(ci, MetalPaint.Caps, new Vector2(plate.Position.X + 6, plate.End.Y - 4), says, 11, MetalPaint.SteelDark);
                }
        }
    }
}
