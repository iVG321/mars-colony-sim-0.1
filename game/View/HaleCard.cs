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
/// HALE-9's one card, top right under the strip: the only thing that floats over Mars, and the only place he speaks. One thing at a time (Deck.CardOf):
/// what, its measure with a bar, why in a line or two, and the button that does it. Everything smaller is a count at its foot that opens the list
/// (N). With nothing to say and nothing to press it folds to one line. Lessons come here too (HaleTalk). It places words, it decides nothing.
/// </summary>
public sealed partial class HaleCard : Control
{
    /// <summary>A button's press id ("place:solar_tile", "talk:next").</summary>
    public event Action<string>? KeyPressed;
    /// <summary>Something to go and look at: a building's id, or the people a trouble is about ("who:4,7", one more of them with every click).</summary>
    public event Action<string>? Picked;
    /// <summary>A talk's own button was pressed (after what it does).</summary>
    public event Action<HaleTalk>? Acted;
    /// <summary>It grew, shrank or opened: what stands beside it moves.</summary>
    public event Action? Moved;

    /// <summary>The whole list is open under the main thing.</summary>
    public bool ListOpen { get; private set; }
    /// <summary>What it speaks of now.</summary>
    public OneCard Card { get; private set; } = new(CardKind.Calm, Tone.Calm, "", "") { Folded = true };
    /// <summary>The lesson or the report that is on it now, or null (none, or real trouble has the card).</summary>
    public HaleTalk? Talk { get; private set; }

    const float Rim = 7, Pad = 12, Head = 32;
    readonly Button _act = Key(), _show = Key(), _next = Key(), _skip = Key(), _foot = new() { Flat = true, FocusMode = FocusModeEnum.None };
    readonly Eye _eye = new();
    readonly NeedsList _list = new() { OneColumn = true, Visible = false };
    IReadOnlyList<Need> _rest = Array.Empty<Need>();
    IReadOnlyDictionary<string, string> _words = new Dictionary<string, string>();
    string _was = "", _whoSeen = "", _showNext = "";
    float _top, _bottom = 600;
    // the words where Lay put them
    readonly List<(Vector2 At, Font Font, int Size, string Text, Color Ink)> _runs = new();
    Rect2 _bar; float _barShare = -1; Color _tone = MetalPaint.Green;
    bool _hoverTitle;

    static Button Key() => new() { FocusMode = FocusModeEnum.None, Visible = false, ClipText = true, MouseDefaultCursorShape = CursorShape.PointingHand };

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        TextureRepeat = TextureRepeatEnum.Enabled;
        foreach (var b in new[] { _act, _show, _next, _skip, _foot }) AddChild(b);
        foreach (var st in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) _foot.AddThemeStyleboxOverride(st, new StyleBoxEmpty());
        _foot.MouseDefaultCursorShape = CursorShape.PointingHand;
        _foot.Draw += DrawFoot;
        _foot.Pressed += () => KeyPressed?.Invoke("tab:needs");   // the same key as N
        _act.AddThemeColorOverride("font_color", MetalPaint.Teal.Lightened(0.2f));
        _act.AddThemeColorOverride("font_hover_color", MetalPaint.Teal.Lightened(0.45f));
        _act.AddThemeFontOverride("font", MetalPaint.Bold);
        _act.Pressed += () =>
        {
            var told = Talk;
            if ((told != null ? told.Press : Card.Press) is { } p) KeyPressed?.Invoke(p); else if (told?.Look is { } look) Picked?.Invoke(look);
            if (told != null) Acted?.Invoke(told);
        };
        _show.Pressed += Go;
        _next.Pressed += () => KeyPressed?.Invoke("talk:next");
        _skip.Pressed += () => KeyPressed?.Invoke("talk:skip");
        AddChild(_eye);
        AddChild(_list);
        _list.NeedPressed += id => { if (id.StartsWith("press:", StringComparison.Ordinal)) KeyPressed?.Invoke(id[6..]); else Picked?.Invoke(id); };
        GetViewport().SizeChanged += () => { _was = ""; Lay(); };
    }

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

    /// <summary>A few times a second. top and bottom: the band between the strip and the console.</summary>
    public void Show(OneCard card, IReadOnlyList<Need> needs, HaleTalk? talk, GameData data, float top, float bottom)
    {
        _words = data.Hale.Card; _showNext = data.Hale.People["show_next"];
        bool wasTalk = Talk != null;
        Talk = card.Kind == CardKind.Trouble && talk is not { HasTheTrouble: true } ? null : talk;
        bool turned = card.Title != Card.Title && Talk == null || wasTalk != (Talk != null);
        Card = card;
        // the row it speaks for is on the card already: the list goes on with what else to do about it and what follows from it, then the other rows
        _rest = needs.SelectMany(n => ReferenceEquals(n, card.From) && Talk == null ? n.Steps.Concat(n.Under) : new[] { n }).ToList();
        (_top, _bottom) = (top, bottom);
        Lay();
        if (turned && IsVisibleInTree())
        {
            Modulate = new Color(1, 1, 1, 0.35f);
            CreateTween().TweenProperty(this, "modulate:a", 1f, 0.35f);
        }
    }

    string W(string key) => _words.GetValueOrDefault(key, "");

    void Lay()
    {
        if (!IsInsideTree() || _words.Count == 0) return;
        var view = GetViewportRect().Size;
        var c = Card; var t = Talk;
        bool folded = c.Folded && t == null && !ListOpen;
        float w = Mathf.Round(Mathf.Clamp(view.X * 0.2f, 300, 384)) + (ListOpen ? Mathf.Round(Mathf.Min(200, view.X * 0.11f)) : 0);
        int fs = view.Y >= 1000 ? 15 : view.Y < 800 ? 13 : 14;
        string key = $"{Deck.CardLine(c)}|{c.Bar:0.000}|{t}|{(t == null ? "" : string.Join("/", t.Lines))}|{ListOpen}|{w}|{fs}|{_top}|{_bottom}|{_whoSeen}|{c.BuildingId}" + (ListOpen ? "|" + string.Join("|", _rest.Select(n => n.Title + n.Detail + n.Press + n.Under.Count)) : "");
        if (key == _was) return;
        _was = key;
        // the card says the first of it; the whole reason is in its hover
        string whole = t == null && c.From?.Detail is { } d && d.Length > c.Why.Length ? d : "";
        TooltipText = whole.Length > 0 ? string.Join("\n", MetalPaint.Wrap(MetalPaint.Face, whole, 14, 420, 12)) : "";
        _tone = t != null ? MetalPaint.Teal : c.Tone >= Tone.Warning ? MetalPaint.ToneInk(c.Tone, MetalPaint.Green) : c.Kind is CardKind.Goal or CardKind.News ? MetalPaint.Teal : c.Kind == CardKind.Todo ? MetalPaint.ToneInk(Tone.Notice, MetalPaint.Teal) : MetalPaint.Green;
        _runs.Clear(); _barShare = -1;
        float x = Rim + Pad, room = w - 2 * x, line = fs + 4;

        // his name, what kind of thing it is, and folded his one calm line in between
        float nameW = MetalPaint.Width(MetalPaint.Bold, "HALE-9", 15);
        if (folded)   // one line, and the whole of it: his calm lines are longer than the card is wide on a small window
            w = Mathf.Clamp(Mathf.Ceil(28 + nameW + 10 + MetalPaint.Width(MetalPaint.Face, c.Title, fs) + 14 + (c.More > 0 ? MetalPaint.Width(MetalPaint.Bold, $"+{c.More}", 13) + 8 : 0)), w, Mathf.Max(w, view.X * 0.4f));
        _runs.Add((new Vector2(28, 21), MetalPaint.Bold, 15, "HALE-9", MetalPaint.Teal));
        _eye.Position = new Vector2(8, 5); _eye.Size = new Vector2(20, 22);
        _eye.Look(_tone, c.Tone == Tone.Critical && t == null ? 0.55f : c.Tone == Tone.Warning && t == null ? 1.1f : 2.6f);
        string state = (t != null ? t.Note : c.State).ToUpperInvariant();
        float stateW = MetalPaint.Width(MetalPaint.Caps, state, 11);
        if (!folded) _runs.Add((new Vector2(w - 14 - stateW, 20), MetalPaint.Caps, 11, state, _tone));
        float y;
        if (folded)
        {
            string more = c.More > 0 ? $"+{c.More}" : "";
            float left = 28 + nameW + 10, right = w - 14 - (more.Length > 0 ? MetalPaint.Width(MetalPaint.Bold, more, 13) + 8 : 0);
            _runs.Add((new Vector2(left, 21), MetalPaint.Face, MetalPaint.FitSize(MetalPaint.Face, c.Title, fs, 11, right - left), MetalPaint.Fit(MetalPaint.Face, c.Title, MetalPaint.FitSize(MetalPaint.Face, c.Title, fs, 11, right - left), right - left), MetalPaint.InkDim.Lightened(0.15f)));
            if (more.Length > 0) _runs.Add((new Vector2(right + 8, 21), MetalPaint.Bold, 13, more, MetalPaint.InkDim));
            foreach (var b in new[] { _act, _show, _next, _skip }) b.Visible = false;
            _list.Visible = false;
            _foot.Visible = true; _foot.Position = Vector2.Zero; _foot.Size = new Vector2(w, Head);
            _foot.TooltipText = "Everything he has on his list (N)";
            Set(view, w, Head);
            return;
        }

        y = Head + 6;
        void Words(string text, Font font, int size, Color ink, int most, float gap)
        {
            if (text.Length == 0) return;
            foreach (var l in MetalPaint.Wrap(font, text, size, room, most)) { y += size + 4; _runs.Add((new Vector2(x, y), font, size, l, ink)); }
            y += gap;
        }
        Words(t?.Title ?? c.Title, MetalPaint.Bold, fs + 3, t != null ? MetalPaint.Amber : MetalPaint.Ink, 3, 6);
        if (t == null && (c.Left.Length > 0 || c.Right.Length > 0))
        {
            y += fs + 3;
            var ink = c.Tone >= Tone.Warning ? _tone.Lightened(0.2f) : MetalPaint.Ink;
            _runs.Add((new Vector2(x, y), MetalPaint.Bold, fs, c.Left, ink));
            _runs.Add((new Vector2(x + room - MetalPaint.Width(MetalPaint.Bold, c.Right, fs), y), MetalPaint.Bold, fs, c.Right, c.Kind is CardKind.Goal or CardKind.News ? MetalPaint.Amber : MetalPaint.InkDim.Lightened(0.15f)));
            y += 6;
            if (c.Bar is { } share) { _bar = new Rect2(x, y, room, 5); _barShare = (float)Math.Clamp(share, 0, 1); y += 5; }
            y += 6;
        }
        if (t is { Lines.Count: > 0 })
            for (int i = 0; i < t.Lines.Count; i++)
                Words(t.Lines[i], MetalPaint.Face, fs, i == t.Worry ? t.WorryInk.Lightened(0.35f) : MetalPaint.Ink.Darkened(0.08f), 5, i < t.Lines.Count - 1 ? 7 : 5);
        else Words(t?.Text ?? c.Why, MetalPaint.Face, fs, MetalPaint.Ink.Darkened(0.08f), t != null ? 12 : 6, 7);
        if (t == null) Words(c.Aside, MetalPaint.Face, fs, MetalPaint.InkDim, 4, 7);

        y += 4;   // the words end at a baseline, the key starts at its rim
        float keyH = fs + 15;
        void Put(Button b, string? text, float bx, float bw, string tip = "")
        {
            b.Visible = text != null;
            if (text == null) return;
            var font = b == _act ? MetalPaint.Bold : MetalPaint.Face;
            b.AddThemeFontSizeOverride("font_size", MetalPaint.FitSize(font, text, fs, 11, bw - 14));
            b.Text = text; b.TooltipText = tip;
            b.Position = new Vector2(bx, y); b.Size = new Vector2(bw, keyH);
        }
        if (t != null)
        {
            _show.Visible = false;
            float half = t.Verb != null ? room : 0;
            Put(_act, t.Verb != null ? "▸ " + t.Verb : null, x, half);
            if (t.Verb != null) y += keyH + 6;
            float skipW = t.Skip != null ? Mathf.Floor((room - 6) / 2) : 0;
            Put(_skip, t.Skip, x, skipW, "No more lessons. The menu's settings bring them back");
            Put(_next, t.Next, x + (skipW > 0 ? skipW + 6 : 0), room - (skipW > 0 ? skipW + 6 : 0));
            y += keyH + 8;
        }
        else
        {
            _next.Visible = _skip.Visible = false;
            // the one button; to go and look is the button when there is nothing to press, and a smaller one under it when it is about people
            string? look = c.Who.Count > 0 ? (c.Who.Count > 1 && _whoSeen.Length > 0 ? _showNext : c.ShowVerb) : c.Press == null && c.BuildingId != null ? W("go") : null;
            Put(_act, c.Press != null && c.Verb != null ? "▸ " + c.Verb : null, x, room, c.Verb ?? "");
            if (_act.Visible) y += keyH + 6;
            Put(_show, look, x, room);
            if (look != null) y += keyH + 6;
            Words(c.After, MetalPaint.Face, fs - 1, MetalPaint.InkFaint, 2, 6);
            y += 3;
        }

        // the foot: how much else there is, and the list
        bool foot = _rest.Count > 0 || ListOpen;
        _foot.Visible = foot;
        if (foot)
        {
            _footText = ListOpen ? W("close") : t != null ? _rest.Count == 1 ? W("more_one") : W("more_many").Replace("{n}", _rest.Count.ToString()) : c.MoreWords.Length > 0 ? c.MoreWords : W("whole");
            _foot.Position = new Vector2(Rim, y); _foot.Size = new Vector2(w - 2 * Rim, fs + 14); _foot.TooltipText = "";
            _footSize = fs - 1;
            _foot.QueueRedraw();
            y += fs + 14;
        }
        _list.Visible = ListOpen;
        if (ListOpen)
        {
            y += 4;
            _list.Small = view.Y < 1000;
            float most = Mathf.Max(60, _bottom - _top - y - Rim - 8), lw = w - 2 * Rim - 12;
            float want = _rest.Count == 0 ? 24 : _list.WantFor(_rest, lw, most);
            _list.Position = new Vector2(Rim + 6, y); _list.Size = new Vector2(lw, want);
            _list.Show(_rest);
            y += want + 6;
        }
        Set(view, w, y + Rim);
    }

    string _footText = ""; int _footSize = 13;

    void Set(Vector2 view, float w, float h)
    {
        var size = new Vector2(w, Mathf.Ceil(h));
        var at = new Vector2(view.X - w - 12, _top + 10);
        bool moved = size != Size || at != Position;
        Size = size; Position = at;
        QueueRedraw();
        if (moved) Moved?.Invoke();
    }

    void DrawFoot()
    {
        if (Card.Folded && Talk == null && !ListOpen) return;
        bool hover = _foot.IsHovered();
        _foot.DrawLine(new Vector2(4, 0.5f), new Vector2(_foot.Size.X - 4, 0.5f), new Color(1, 1, 1, 0.10f));
        if (hover) _foot.DrawRect(new Rect2(0, 1, _foot.Size.X, _foot.Size.Y - 1), new Color(1, 1, 1, 0.06f));
        float y = _foot.Size.Y / 2 + _footSize * 0.36f + 1;
        MetalPaint.Text(_foot, MetalPaint.Face, new Vector2(Pad, y), (ListOpen ? "▴ " : "▾ ") + _footText, _footSize, hover ? MetalPaint.Ink : MetalPaint.InkDim.Lightened(0.1f));
        MetalPaint.Text(_foot, MetalPaint.Bold, new Vector2(_foot.Size.X - Pad - MetalPaint.Width(MetalPaint.Bold, "N", 12), y), "N", 12, MetalPaint.Amber with { A = 0.85f });
    }

    public override void _Draw()
    {
        if (Size.X < 24 || Size.Y < 24) return;   // not laid out yet: a plate this small has no shape
        var all = new Rect2(Vector2.Zero, Size);
        for (int i = 1; i <= 3; i++) DrawRect(all.Grow(i * 3), new Color(0, 0, 0, 0.10f));
        MetalPaint.Plate(this, MetalPaint.Chamfer(all, 8), MetalPaint.SteelDark.Lightened(0.06f));
        bool folded = Size.Y <= Head + 1;
        if (!folded)
        {
            MetalPaint.Inset(this, new Rect2(Rim, Head, Size.X - 2 * Rim, Size.Y - Head - Rim));
            DrawRect(new Rect2(Rim, Head, 3, Size.Y - Head - Rim), _tone with { A = Talk == null && Card.Tone >= Tone.Warning ? 0.95f : 0.45f });   // how serious, down its side
        }
        foreach (var (at, font, size, text, ink) in _runs) MetalPaint.Text(this, font, at, text, size, ink);
        if (_barShare >= 0)
        {
            DrawRect(_bar, new Color(1, 1, 1, 0.12f));
            DrawRect(new Rect2(_bar.Position, new Vector2(_bar.Size.X * _barShare, _bar.Size.Y)), _tone);
        }
    }

    /// <summary>His eye: a light that breathes, faster when something is wrong.</summary>
    sealed partial class Eye : Control
    {
        Color _ink; float _beat; Tween? _breath;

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

        public override void _Draw()
        {
            var c = Size / 2;
            DrawCircle(c, 7.5f, _ink with { A = 0.18f });
            DrawCircle(c, 5f, _ink with { A = 0.45f });
            DrawCircle(c, 3f, _ink.Lightened(0.35f));
        }
    }
}
