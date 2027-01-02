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
    readonly CardMetal _pageMetal = new(), _benchMetal = new();     // the cards' own frames, as worn as the lab is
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
    static readonly ResearchLook L = ConsoleLook.Research;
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
        _body.AddChild(_pageMetal); _body.AddChild(_page); _body.AddChild(_pageMetal.Over);
        _body.AddChild(_scroll);
        _body.AddChild(_benchMetal); _body.AddChild(_bench); _body.AddChild(_benchMetal.Over);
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
        Framed(_pageMetal, _page, new Rect2(0, 0, x - SideGap, high));
        // from the foot up: the notebook, the bench, and the picked box has the rest. A box with much to say pushes the notebook down a little
        float bench = high > 700 ? 108 : 92, need = _side.GetCombinedMinimumSize().Y + 8;
        float book = Mathf.Round(Mathf.Clamp(high - bench - 24 - need, high * 0.19f, high * 0.33f));
        _book.Position = new Vector2(x, high - book); _book.Size = new Vector2(SideW, book);
        Framed(_benchMetal, _bench, new Rect2(x, high - book - 12 - bench, SideW, bench));
        _scroll.Position = new Vector2(x, 0); _scroll.Size = new Vector2(SideW, high - book - bench - 24);
    }

    /// <summary>A panel in the heavy frame every card has.</summary>
    static void Framed(CardMetal metal, Control panel, Rect2 at)
    {
        float rim = ConsoleLook.Card.Frame - ConsoleLook.Card.Out;
        (metal.Position, metal.Size) = (metal.Over.Position, metal.Over.Size) = (at.Position, at.Size);
        metal.Holes(default, [new Rect2(rim, rim, at.Size.X - 2 * rim, at.Size.Y - 2 * rim)]);
        (panel.Position, panel.Size) = (at.Position + new Vector2(rim, rim), at.Size - 2 * new Vector2(rim, rim));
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
        double worn = s.Buildings.FirstOrDefault(b => b.Kind == "science_lab" && b.Work == null) is { } lab ? Deck.ScratchOf(lab) : 0;
        _pageMetal.Wear(worn, 0); _benchMetal.Wear(worn, 0);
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

        _side.AddChild(new BoxHead(b, data.Tech.Lanes.First(l => l.Id == b.Def.Lane)));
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
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (b.Fetches) _side.AddChild(Line("Someone walks out for a scoop.", MetalPaint.Ink));
        var row = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("h_separation", 6); row.AddThemeConstantOverride("v_separation", 6);
        if (b.LabS > 0) row.AddChild(new Chip(b.LabS <= L.QuickH * 3600 ? "research" : "book", null, H(b.LabS) + " in the lab", MetalPaint.Ink));
        if (b.Sols > 0) row.AddChild(new Chip("hourglass", null, string.Format(inv, b.LabS > 0 ? "then {0:0.#} sols by itself" : "{0:0.#} sols by itself, no hands needed", b.Sols), MetalPaint.Ink));
        if (b.Samples > 0) row.AddChild(new Chip(null, "items/rock_samples", Rocks(b.Samples) + (t.Samples >= b.Samples ? "" : t.Samples == 0 ? ", you have none" : $", you have {t.Samples}"), t.Samples >= b.Samples ? MetalPaint.Ink : MetalPaint.Amber));
        if (b.WaterKg >= 0.5) row.AddChild(new Chip(null, "items/water_clean", string.Format(inv, "{0:0} kg of water", b.WaterKg), MetalPaint.Ink));
        _side.AddChild(row);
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
        WornMetal.Plate(ci, MetalPaint.Chamfer(well.Grow(5), 5), new Color(0.62f, 0.605f, 0.585f), new Vector2(1300, 10), 0.9f, 0.5f);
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
}
