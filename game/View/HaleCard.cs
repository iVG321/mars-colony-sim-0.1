using MarsColony.Advice;
using MarsColony.Data;

namespace MarsColony.View;

/// <summary>Something HALE-9 has to say that is not about the colony's state now: a lesson, a report at the end of the day. It has the card until the
/// player presses Next (or its own button does it), and gives way to real trouble. Note: small words beside his name ("3 of 10").</summary>
public sealed record HaleTalk(string Id, string Note, string Title, string Text, string? Verb, string? Press, string Next, string? Skip)
{
    /// <summary>In place of one text: short lines, each its own (the evening report), and which of them is the worry the button is for (-1: none).</summary>
    public IReadOnlyList<string> Lines { get; init; } = Array.Empty<string>();
    public int Worry { get; init; } = -1;
    public Color WorryInk { get; init; }
    /// <summary>With nothing to press: what the button goes and looks at (HaleCard.Picked).</summary>
    public string? Look { get; init; }
    /// <summary>It speaks of the very trouble that would take the card from it, with the same button, so it stays.</summary>
    public bool HasTheTrouble { get; init; }
}

/// <summary>
/// HALE-9's corner of the console, top right, the strip runs into it: the only place he speaks. One thing at a time (Deck.CardOf): what, its measure with a
/// bar, why in a line or two, and one lit key that does it. The small key beside it counts the rest and opens the whole list under the corner (N). A lesson
/// or the evening report (HaleTalk) takes the same screen, and only those may make it taller. It places words, it decides nothing.
/// </summary>
public sealed partial class HaleCard : Control
{
    /// <summary>A button's press id ("place:solar_tile", "talk:next").</summary>
    public event Action<string>? KeyPressed;
    /// <summary>Something to go and look at: a building's id, or the people a trouble is about ("who:4,7", one more of them with every click).</summary>
    public event Action<string>? Picked;
    /// <summary>A talk's own button was pressed (after what it does).</summary>
    public event Action<HaleTalk>? Acted;
    /// <summary>The right button on a row of his, on the card or in the list: the player has seen it.</summary>
    public event Action<Need>? Cleared;
    /// <summary>It grew, shrank or opened: what stands beside it moves.</summary>
    public event Action? Moved;

    /// <summary>The whole list is open under the main thing.</summary>
    public bool ListOpen { get; private set; }
    /// <summary>What it speaks of now.</summary>
    public OneCard Card { get; private set; } = new(CardKind.Calm, Tone.Calm, "", "") { Folded = true };
    /// <summary>The lesson or the report that is on it now, or null (none, or real trouble has the card).</summary>
    public HaleTalk? Talk { get; private set; }
    /// <summary>Where it ends on the screen, with its list if that is open: windows keep clear of it.</summary>
    public Vector2 Reach { get; private set; }

    const float RimL = 18, RimR = 8, RimT = 7, RimB = 16, Pad = 11, Gap = 6, Cut = 20;
    readonly RubberKey _act = Key(), _show = Key(), _next = Key(), _skip = Key(), _more = Key();
    readonly Eye _eye = new();
    readonly ListPane _pane = new() { Visible = false };
    readonly NeedsList _list = new() { OneColumn = true };
    IReadOnlyList<Need> _rest = Array.Empty<Need>();
    IReadOnlyDictionary<string, string> _words = new Dictionary<string, string>();
    string _was = "", _whoSeen = "", _showNext = "";
    float _bottom = 600;
    // the words where Lay put them
    readonly List<(Vector2 At, Font Font, int Size, string Text, Color Ink)> _runs = new();
    readonly LedBoard _leds = new();
    Rect2 _bar; float _barShare = -1; Color _tone = MetalPaint.Green;

    static RubberKey Key() => new() { Latches = false, Visible = false };

    /// <summary>How wide the corner is in a window: the strip's displays end where it starts.</summary>
    public static float WideFor(Vector2 view) => ConsoleLook.HaleWide(view);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        TextureRepeat = TextureRepeatEnum.Enabled;
        AddChild(_leds);
        AddChild(_pane);
        foreach (var b in new[] { _act, _show, _next, _skip, _more }) AddChild(b);
        _more.Pressed += () => KeyPressed?.Invoke("tab:needs");   // the same key as N
        _more.Letter = "N";
        _act.Pressed += () =>
        {
            var told = Talk;
            if ((told != null ? told.Press : Card.Press) is { } p) KeyPressed?.Invoke(p); else if (told?.Look is { } look) Picked?.Invoke(look);
            if (told != null) Acted?.Invoke(told);
        };
        _act.RightPressed += () =>
        {
            // while he is telling something else too: it is the key that counts, not what stands over it
            if (AutoOf(Talk != null ? Talk.Press : Card.Press) is { } auto) { KeyPressed?.Invoke(auto); if (Talk is { } told) Acted?.Invoke(told); }
            else if (Talk == null && Card.From is { } from) Cleared?.Invoke(from);
        };
        _show.Pressed += Go;
        _next.Pressed += () => KeyPressed?.Invoke("talk:next");
        _skip.Pressed += () => KeyPressed?.Invoke("talk:skip");
        AddChild(_eye);
        _pane.AddChild(_list);
        _list.NeedPressed += id => { if (id.StartsWith("press:", StringComparison.Ordinal)) KeyPressed?.Invoke(id[6..]); else Picked?.Invoke(id); };
        _list.Cleared += n => Cleared?.Invoke(n);
        GetViewport().SizeChanged += () => { _was = ""; Lay(); };
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } || Talk != null || Card.From is not { } from) return;
        AcceptEvent();
        Cleared?.Invoke(from);
    }

    /// <summary>What a right click on a key that sends this does: it goes on by itself (the ice holes, the rover's look for ice). Null: nothing.</summary>
    static string? AutoOf(string? press) => press != null && (press.StartsWith("core:", StringComparison.Ordinal) || press.StartsWith("survey:", StringComparison.Ordinal)) ? "auto:" + press.Split('@')[0] : null;

    void Go()
    {
        if (Card.Who.Count > 0) { string id = "who:" + string.Join(",", Card.Who.Select(w => w[5..])); _whoSeen = id; Picked?.Invoke(id); Lay(); }
        else if (Card.BuildingId is { } b) Picked?.Invoke(b);
    }

    public void ToggleList(bool? open = null)
    {
        ListOpen = open ?? !ListOpen;
        _was = "";
        Lay();
    }

    /// <summary>A few times a second. bottom: where the console starts.</summary>
    public void Show(OneCard card, IReadOnlyList<Need> needs, HaleTalk? talk, GameData data, float bottom)
    {
        _words = data.Hale.Card; _showNext = data.Hale.People["show_next"];
        bool wasTalk = Talk != null;
        Talk = card.Kind == CardKind.Trouble && talk is not { HasTheTrouble: true } ? null : talk;
        bool turned = card.Title != Card.Title && Talk == null || wasTalk != (Talk != null);
        Card = card;
        // the row it speaks for is on the card already: the list goes on with what else to do about it and what follows from it, then the other rows
        _rest = needs.SelectMany(n => ReferenceEquals(n, card.From) && Talk == null ? n.Steps.Concat(n.Under) : new[] { n }).ToList();
        _bottom = bottom;
        Lay();
        if (turned && IsVisibleInTree()) _eye.Blink();
    }

    bool _dark;
    /// <summary>One thing glows at a time: his key goes dark while the build menu lights the same thing, and while the player has something else in hand. Trouble stays lit.</summary>
    public void Quiet(bool on)
    {
        on &= Card.Kind != CardKind.Trouble && Talk == null;
        if (on == _dark) return;
        _dark = on;
        if (_act.Visible) _act.Lit = !on;
    }

    string W(string key) => _words.GetValueOrDefault(key, "");

    void Lay()
    {
        if (!IsInsideTree() || _words.Count == 0) return;
        var view = GetViewportRect().Size;
        var c = Card; var t = Talk;
        float w = WideFor(view), least = ConsoleLook.HaleHigh(view);
        int fs = view.Y >= 1000 ? 15 : view.Y < 800 ? 12 : 13;
        string key = $"{Deck.CardLine(c)}|{c.Bar:0.000}|{t}|{(t == null ? "" : string.Join("/", t.Lines))}|{ListOpen}|{w}|{least}|{fs}|{_bottom}|{_whoSeen}|{c.BuildingId}|{_rest.Count}" + (ListOpen ? "|" + string.Join("|", _rest.Select(n => n.Title + n.Detail + n.Press + n.Under.Count)) : "");
        if (key == _was) return;
        _was = key;
        _tone = t != null ? MetalPaint.Teal : c.Tone >= Tone.Warning ? MetalPaint.ToneInk(c.Tone, MetalPaint.Green) : c.Kind is CardKind.Goal or CardKind.News ? MetalPaint.Teal : c.Kind == CardKind.Todo ? MetalPaint.ToneInk(Tone.Notice, MetalPaint.Teal) : MetalPaint.Teal;
        _runs.Clear(); _barShare = -1;
        float x = RimL + Pad, room = w - x - RimR - Pad, line = fs + 3, keyH = Mathf.Round(fs * 2.3f), floor = least - RimB - Pad + 3;

        // his name, and what kind of thing it is, over a thin line
        float headY = RimT + fs + 6;
        // its rim stands on the edge everything under it stands on, its middle level with his name
        _eye.Position = new Vector2(x - 10 + Eye.Rim, headY - Mathf.Round((fs + 1) * 0.355f) - 10); _eye.Size = new Vector2(20, 20);
        _eye.Look(_tone, c.Tone == Tone.Critical && t == null ? 0.55f : c.Tone == Tone.Warning && t == null ? 1.1f : 2.6f);
        _runs.Add((new Vector2(x + 16, headY), MetalPaint.Bold, fs + 1, "HALE-9", MetalPaint.Teal));
        string state = (t != null ? t.Note : c.State).ToUpperInvariant() + (t == null && _rest.Count > 0 && c.Kind != CardKind.Calm ? $"  1 of {_rest.Count + 1}" : "");
        _runs.Add((new Vector2(x + room - MetalPaint.Width(MetalPaint.Face, state, fs - 1), headY), MetalPaint.Face, fs - 1, state, t == null && c.Tone >= Tone.Warning ? _tone : MetalPaint.InkDim));
        float y = headY + 7;
        _ruleY = y;

        void Words(string text, Font font, int size, Color ink, int most, float gap)
        {
            if (text.Length == 0 || most <= 0) return;
            foreach (var l in MetalPaint.Wrap(font, text, size, room, most)) { y += size + 3; _runs.Add((new Vector2(x, y), font, size, l, ink)); }
            y += gap;
        }
        var dim = MetalPaint.InkDim.Lightened(0.12f);
        y += 3;
        bool keys2 = t is { Verb: not null };      // a talk with a button of its own: that one, and Next under it
        float keysTop = floor - keyH - (keys2 ? keyH + Gap : 0);
        // the lines that still fit over the keys; a talk takes what it needs and grows
        int Left(float gap = 0) => Math.Max(0, (int)Mathf.Floor((keysTop - 4 - y - gap) / line));
        Words(t?.Title ?? c.Title, MetalPaint.Bold, fs + 3, t != null ? MetalPaint.Amber : MetalPaint.Ink, 2, 1);
        if (t == null && (c.Left.Length > 0 || c.Right.Length > 0))
        {
            y += line;
            var ink = c.Tone >= Tone.Warning ? _tone.Lightened(0.2f) : MetalPaint.Ink;
            float rightW = MetalPaint.Width(MetalPaint.Bold, c.Right, fs);
            _runs.Add((new Vector2(x, y), MetalPaint.Bold, fs, MetalPaint.Fit(MetalPaint.Bold, c.Left, fs, room - rightW - 8), ink));
            _runs.Add((new Vector2(x + room - rightW, y), MetalPaint.Bold, fs, c.Right, c.Kind is CardKind.Goal or CardKind.News ? MetalPaint.Amber : dim));
            y += 4;
            if (c.Bar is { } share) { _bar = new Rect2(x, y - 1, room, 13); _barShare = (float)Math.Clamp(share, 0, 1); y += 11; }
        }
        string tip = "";
        if (t is { Lines.Count: > 0 })
            for (int i = 0; i < t.Lines.Count; i++) Words(t.Lines[i], MetalPaint.Face, fs, i == t.Worry ? t.WorryInk.Lightened(0.35f) : dim, 5, i < t.Lines.Count - 1 ? 4 : 3);
        else if (t != null) Words(t.Text, MetalPaint.Face, fs, dim, 12, 3);
        else
        {
            // a line or two, as many as stand over the key; the whole of it is in the hover
            int why = Math.Clamp(Left(), 1, 2);
            var fit = MetalPaint.Wrap(MetalPaint.Face, c.Why, fs, room, why);
            Words(c.Why, MetalPaint.Face, fs, dim, why, 0);
            bool aside = c.Aside.Length > 0 && MetalPaint.Wrap(MetalPaint.Face, c.Aside, fs, room, 9).Count <= Left();
            if (aside) Words(c.Aside, MetalPaint.Face, fs, MetalPaint.InkFaint, Left(), 0);
            string whole = c.From?.Detail is { } d && d.Length > c.Why.Length ? d : fit.Count > 0 && fit[^1].EndsWith('…') ? c.Why : "";
            tip = string.Join("\n", new[] { whole, aside ? "" : c.Aside, c.After }.Where(p => p.Length > 0));
        }
        TooltipText = tip.Length > 0 ? string.Join("\n", tip.Split('\n').SelectMany(p => MetalPaint.Wrap(MetalPaint.Face, p, 14, 420, 12))) : "";
        y = Mathf.Max(keysTop, y + 6);

        void Put(RubberKey k, string? text, float bx, float bw, bool lit, string say = "")
        {
            k.Visible = text != null;
            if (text == null) return;
            string word = text.ToUpperInvariant(); string? under = null;
            k.FontPx = MetalPaint.FitSize(MetalPaint.Bold, word, lit ? fs + 1 : fs - 1, 11, bw - 16);
            k.Even = true;
            if (MetalPaint.Width(MetalPaint.Bold, word, k.FontPx) > bw - 16) { var two = MetalPaint.Wrap(MetalPaint.Bold, word, k.FontPx, bw - 12, 2); (word, under) = (two[0], two.Count > 1 ? two[1] : null); }
            k.Show(word, null, null, MetalPaint.Amber, null, MetalPaint.Tip(say), under);
            k.Lit = lit;
            k.Position = new Vector2(bx, y); k.Size = new Vector2(bw, keyH);
            k.QueueRedraw();
        }
        // the rest of what he has: a small key at the right end of the last row
        bool more = _rest.Count > 0 || ListOpen;
        float moreW = more ? Mathf.Round(fs * 3.6f) : 0, rowW = room - (more ? moreW + Gap : 0);
        if (t != null)
        {
            _show.Visible = false;
            Put(_act, t.Verb, x, room, true, t.Verb ?? "");
            _act.Auto = AutoOf(t.Press) != null ? false : null;
            if (keys2) y += keyH + Gap;
            float skipW = t.Skip != null ? Mathf.Floor((rowW - Gap) * 0.45f) : 0;
            Put(_skip, t.Skip, x, skipW, false, "No more lessons. The menu's settings bring them back");
            Put(_next, t.Next, x + (skipW > 0 ? skipW + Gap : 0), rowW - (skipW > 0 ? skipW + Gap : 0), t.Verb == null);
        }
        else
        {
            _next.Visible = _skip.Visible = false;
            // the one lit key; to go and look is that key when there is nothing to press, and a smaller one beside it when it is about people
            string? look = c.Who.Count > 0 ? (c.Who.Count > 1 && _whoSeen.Length > 0 ? _showNext : c.ShowVerb) : c.Press == null && c.BuildingId != null ? W("go") : null;
            bool act = c.Press != null && c.Verb != null;
            float lookW = look == null ? 0 : act ? Mathf.Floor(rowW * 0.34f) : rowW;
            Put(_act, act ? c.Verb : null, x, rowW - (look != null ? lookW + Gap : 0), !_dark, act && c.After.Length > 0 ? c.Verb + "\n" + c.After : c.Verb ?? "");
            Put(_show, look, x + rowW - lookW, lookW, !act);
            _act.Auto = AutoOf(c.Press) != null ? false : null;
        }
        _more.Lit = ListOpen;
        _more.Visible = more;
        if (more)
        {
            _more.FontPx = fs - 1;
            _more.Show(ListOpen ? "▴" : "+" + _rest.Count, null, null, MetalPaint.Amber, null, ListOpen ? W("close") : (c.MoreWords.Length > 0 && t == null ? c.MoreWords : W("whole")) + " (N)");
            _more.Position = new Vector2(x + room - moreW, y); _more.Size = new Vector2(moreW, keyH);
            _more.QueueRedraw();
        }
        y += keyH;
        Set(view, w, Mathf.Max(least, y + Pad - 3 + RimB), fs);
    }

    float _ruleY;

    void Set(Vector2 view, float w, float h, int fs)
    {
        var size = new Vector2(w, Mathf.Ceil(h));
        Position = new Vector2(view.X - w, 0);
        Size = size;
        _pane.Visible = ListOpen;
        float listW = 0, listH = 0;
        if (ListOpen)
        {
            // the list hangs under the corner, wider than it
            _list.Small = view.Y < 1000;
            listW = Mathf.Min(view.X - 24, w + Mathf.Round(Mathf.Min(200, view.X * 0.11f)));
            float inner = listW - 2 * ListPane.Rim - 12, most = Mathf.Max(60, _bottom - size.Y - 2 * ListPane.Rim - 22);
            float want = _rest.Count == 0 ? 24 : _list.WantFor(_rest, inner, most);
            listH = want + 2 * ListPane.Rim + 10;
            _pane.Position = new Vector2(w - listW - 8, size.Y + 4);
            _pane.Size = new Vector2(listW, listH);
            _list.Position = new Vector2(ListPane.Rim + 6, ListPane.Rim + 5); _list.Size = new Vector2(inner, want);
            _list.Show(_rest);
        }
        QueueRedraw();
        var reach = new Vector2(Mathf.Max(w, listW + 8), size.Y + (ListOpen ? listH + 4 : 0));
        if (reach == Reach) return;
        Reach = reach;
        Moved?.Invoke();
    }

    public override void _Draw()
    {
        if (Size.X < 60 || Size.Y < 60) return;   // not laid out yet: a plate this small has no shape
        var all = new Rect2(Vector2.Zero, Size);
        var plate = MetalPaint.Chamfer(all, Cut, tl: false, tr: false, br: false, bl: true);
        for (int i = 1; i <= 3; i++) DrawColoredPolygon(MetalPaint.Chamfer(all.Grow(i * 2), Cut, tl: false, tr: false, br: false, bl: true), new Color(0, 0, 0, 0.12f));
        MetalPaint.Plate(this, plate, MetalPaint.Steel, 2f);
        MetalPaint.Hazard(this, new Rect2(Cut + 4, Size.Y - 11, Size.X - Cut - 8, 6), 8f, 0.8f);
        MetalPaint.Grill(this, new Rect2(6, Size.Y * 0.32f, 6, Size.Y * 0.42f), false, 2f, 4f);
        // the screen in its worn frame
        var screen = new Rect2(RimL, RimT, Size.X - RimL - RimR, Size.Y - RimT - RimB);
        DrawRect(screen.Grow(1), new Color(0.02f, 0.02f, 0.02f, 0.9f));
        WornMetal.Plate(this, MetalPaint.Chamfer(screen, 2), new Color(0.62f, 0.605f, 0.585f), new Vector2(900, 20), 0.8f);
        var glass = screen.Grow(-3);
        SunkDisplay.Glass(this, glass, null, Talk == null && Card.Tone >= Tone.Warning ? _tone with { A = 0.7f } : null);
        DrawLine(new Vector2(RimL + Pad, _ruleY + 0.5f), new Vector2(Size.X - RimR - Pad, _ruleY + 0.5f), new Color(1, 1, 1, 0.14f), 1f);
        foreach (var (at, font, size, text, ink) in _runs) MetalPaint.Text(this, font, at, text, size, ink);
        _leds.Begin();
        // his measure is progress, or how long there is left: one colour, and his alarm's when there is one
        if (_barShare >= 0) _leds.Put("bar", _bar, LedKind.Along, _barShare, Meter.Progress, Card.Tone >= Tone.Warning ? Card.Tone : Tone.Calm);
        _leds.End();
    }

    /// <summary>The plate the list hangs on, under the corner.</summary>
    sealed partial class ListPane : Control
    {
        public const float Rim = 7;
        public ListPane() { MouseFilter = MouseFilterEnum.Stop; TextureRepeat = TextureRepeatEnum.Enabled; }

        public override void _Draw()
        {
            if (Size.X < 30 || Size.Y < 30) return;
            var all = new Rect2(Vector2.Zero, Size);
            for (int i = 1; i <= 3; i++) DrawRect(all.Grow(i * 3), new Color(0, 0, 0, 0.10f));
            MetalPaint.Plate(this, MetalPaint.Chamfer(all, 8), MetalPaint.SteelDark.Lightened(0.06f));
            SunkDisplay.Glass(this, all.Grow(-Rim));
        }
    }

    /// <summary>His eye: a light that breathes, faster when something is wrong.</summary>
    sealed partial class Eye : Control
    {
        Color _ink; float _beat; Tween? _breath;

        public const float Rim = 5;
        public Eye() { MouseFilter = MouseFilterEnum.Ignore; }

        public void Look(Color ink, float beatS)
        {
            if (ink == _ink && beatS == _beat) return;
            (_ink, _beat) = (ink, beatS);
            QueueRedraw();
            _breath?.Kill();
            _breath = CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine);
            _breath.TweenProperty(this, "modulate:a", 0.45f, beatS / 2);
            _breath.TweenProperty(this, "modulate:a", 1f, beatS / 2);
        }

        /// <summary>Something new is on the screen.</summary>
        public void Blink() { Scale = Vector2.One; PivotOffset = Size / 2; var t = CreateTween(); t.TweenProperty(this, "scale", Vector2.One * 1.7f, 0.12f); t.TweenProperty(this, "scale", Vector2.One, 0.25f); }

        public override void _Draw()
        {
            var c = Size / 2;
            DrawCircle(c, 7.5f, _ink with { A = 0.18f });
            DrawCircle(c, Rim, _ink with { A = 0.45f });
            DrawCircle(c, 3f, _ink.Lightened(0.35f));
        }
    }
}
