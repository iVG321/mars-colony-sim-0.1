using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The list on HALE-9's card (N): what needs the player, most urgent first. A row is its title and its detail, wrapped to as many lines as they take, so
/// neither is ever cut; only its button does anything but go and look, and a right click clears it (Heard.cs); what else to do about it stands under it, step by step, and what follows from it on one line that opens (Deck: DeckFold.cs); its button, if HALE-9 has one, sits at the right end; a warning or worse has its row tinted. A short list runs over the
/// whole width, a long one in two columns; what still does not fit is "+N more". Buttons are reused, the rows drawn by hand.
/// </summary>
public sealed partial class NeedsList : Control
{
    public event Action<string>? NeedPressed;
    /// <summary>The right button on a row: the player has seen it. Null: rows here stay.</summary>
    public event Action<Need>? Cleared;
    public bool Small { get; set; }
    /// <summary>Always one column over the whole width: for a list that is narrow already.</summary>
    public bool OneColumn { get; set; }
    const int Pool = 48, MostLines = 4;
    const float ColGap = 20, Pad = 3, RowGap = 3, TextX = 18, Indent = 18;

    /// <summary>A stretch of words on one line: the title in bold, the detail after it.</summary>
    readonly record struct Run(float X, int Line, string Text, bool Title);
    /// <summary>A line of the list: a need, a step of its plan or a row folded under it (Level 1), or the line that opens those (Opens: whose).</summary>
    readonly record struct Item(Need Need, int Level, string? Opens = null);
    readonly record struct Row(Item Item, List<Run> Runs, int Lines) { public Need Need => Item.Need; }

    readonly List<Button> _rows = new();
    readonly List<Row> _shown = new();
    readonly Dictionary<(string, string, string?, int, int, float), (List<Run>, int)> _flows = new();
    readonly Label _more = new() { MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Right };
    readonly Label _calm = new() { MouseFilter = MouseFilterEnum.Ignore, Text = "  Nothing else needs you." };
    IReadOnlyList<Need> _last = Array.Empty<Need>();
    readonly HashSet<string> _open = new(StringComparer.Ordinal);   // the troubles the player opened, by what they are about: they stay open while the rows change

    int FontSize => Small ? 13 : 14;
    float Line => Small ? 16 : 18;

    public override void _Ready()
    {
        for (int i = 0; i < Pool; i++)
        {
            int idx = i;
            var b = new Button { Flat = true, FocusMode = FocusModeEnum.None, ClipText = true };
            foreach (var st in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) b.AddThemeStyleboxOverride(st, new StyleBoxEmpty());
            b.Pressed += () =>
            {
                if (idx >= _shown.Count) return;
                if (_shown[idx].Item.Opens is { } whose) Toggle(whose);
                else if (IdAt(b, _shown[idx].Need) is { } id) NeedPressed?.Invoke(id);   // a hint's id is "press:" + its press
            };
            b.GuiInput += e =>
            {
                if (e is InputEventMouse m) _mouseX = m.Position.X;
                if (idx >= _shown.Count) return;
                if (e is InputEventMouseMotion) Hover(b, _shown[idx]);
                else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } && _shown[idx].Item.Opens == null && Cleared != null) { b.AcceptEvent(); Cleared(_shown[idx].Need); }
            };
            b.Draw += () => DrawRow(b, idx);
            _rows.Add(b);
            AddChild(b);
        }
        _more.AddThemeFontSizeOverride("font_size", 12);
        _more.AddThemeColorOverride("font_color", MetalPaint.InkDim);
        AddChild(_more);
        _calm.AddThemeColorOverride("font_color", MetalPaint.InkDim);
        _calm.AddThemeFontSizeOverride("font_size", 15);
        AddChild(_calm);
        Resized += () => Show(_last);
    }

    /// <summary>Open or close what follows from a trouble (the deck finds its new height at its next refresh).</summary>
    void Toggle(string whose)
    {
        if (!_open.Remove(whose)) _open.Add(whose);
        Show(_last);
    }

    static string? IdOf(Need n) => n.Press != null && n.Verb != null ? "press:" + n.Press : n.Who.Count > 0 ? "who:" + string.Join(",", n.Who.Select(w => w[5..])) : n.BuildingId;
    /// <summary>Where a click on a row's words goes: to look at what it is about, never to do or buy anything.</summary>
    static string? LookOf(Need n) => n.Press == null ? IdOf(n) : n.Who.Count > 0 ? "who:" + string.Join(",", n.Who.Select(w => w[5..])) : n.BuildingId;
    bool OnKey(Button b, Need n) => VerbOf(n) is { } v && _mouseX >= b.Size.X - ChipW(v) - 8;
    string? IdAt(Button b, Need n) => OnKey(b, n) ? IdOf(n) : LookOf(n);

    void Hover(Button b, Row r)
    {
        bool on = r.Item.Opens != null || IdAt(b, r.Need) != null;
        b.MouseDefaultCursorShape = on ? CursorShape.PointingHand : CursorShape.Arrow;
        b.QueueRedraw();
    }

    static string? VerbOf(Need n) => n.Press != null || n.Who.Count > 0 ? n.Verb : null;

    float ChipW(string? verb) => verb == null ? 0 : Mathf.Max(_chips, WordsW(verb));
    float WordsW(string verb) => MetalPaint.Width(MetalPaint.Bold, "▸ " + verb, FontSize - 1) + 18;
    float _mouseX;     // on the row the mouse is on
    float _chips;      // the buttons stand under each other, all as wide as the widest (one far too long goes its own way)

    /// <summary>The needs as lines: each with its steps, and with what follows from it folded into one line, or all of it when it is open.</summary>
    List<Item> Lines(IReadOnlyList<Need> needs)
    {
        var items = new List<Item>(needs.Count);
        foreach (var n in needs)
        {
            items.Add(new Item(n, 0));
            foreach (var x in n.Steps) items.Add(new Item(x, 1));
            if (n.Under.Count == 0) continue;
            string whose = n.Of ?? n.Cell;
            bool open = _open.Contains(whose);
            items.Add(new Item(new Need("", (open ? "▾ " : "▸ ") + n.Follows, Tone.Calm, n.Cell, null), 1, whose));
            if (open) foreach (var x in n.Under) items.Add(new Item(x, 2));
        }
        return items;
    }

    /// <summary>The words laid out over lines of a width, the title first, the detail running on after it.</summary>
    Row Flow(Item item, float width)
    {
        var n = item.Need;
        width -= item.Level * Indent;
        var key = (n.Title, n.Detail, VerbOf(n), (int)width, item.Level, _chips);
        if (_flows.TryGetValue(key, out var known)) return new Row(item, known.Item1, known.Item2);
        if (_flows.Count > 400) _flows.Clear();
        var runs = new List<Run>();
        float room = width - TextX - 6 - (VerbOf(n) is { } v ? ChipW(v) + 10 : 0), x = 0;
        int line = 0;
        foreach (var (text, title) in new[] { (n.Title, true), (n.Detail, false) })
        {
            if (text.Length == 0) continue;
            var font = title ? MetalPaint.Bold : MetalPaint.Face;
            int size = title ? FontSize : FontSize - (Small ? 0 : 1);
            if (!title && x > 0) x += 9;
            float space = MetalPaint.Width(font, " ", size), from = x;
            string run = "";
            foreach (var word in text.Split(' '))
            {
                float w = MetalPaint.Width(font, word, size);
                if (x + w > room && x > 0 && line < MostLines - 1)
                {
                    if (run.Length > 0) runs.Add(new Run(from, line, run, title));
                    run = ""; x = from = 0; line++;
                }
                run = run.Length > 0 ? run + " " + word : word;
                x += w + space;
            }
            if (run.Length > 0) runs.Add(new Run(from, line, MetalPaint.Fit(font, run, size, room - from), title));
            x = run.Length > 0 ? from + MetalPaint.Width(font, run, size) : x;
        }
        _flows[key] = (runs, line + 1);
        return new Row(item, runs, line + 1);
    }

    float HeightOf(Row r) => Math.Max(r.Lines * Line, VerbOf(r.Need) != null ? 20 : 0) + 2 * Pad;

    /// <summary>Do these rows fit a height, over one column or two.</summary>
    bool Fits(List<Row> rows, int cols, float height)
    {
        int col = 0; float y = 0;
        foreach (var r in rows)
        {
            float h = HeightOf(r);
            if (y > 0 && y + h > height) { col++; y = 0; }
            if (col >= cols || h > height) return false;
            y += h + RowGap;
        }
        return true;
    }

    /// <summary>One column over the whole width if all of it fits the height, else two.</summary>
    (List<Row> Rows, int Cols) Lay(IReadOnlyList<Need> needs, float width, float height)
    {
        var lines = Lines(needs);
        _chips = Mathf.Ceil(lines.Select(l => VerbOf(l.Need) is { } v ? WordsW(v) : 0).Where(w => w <= width * 0.36f).DefaultIfEmpty(0).Max());
        var one = lines.Select(n => Flow(n, width)).ToList();
        return OneColumn || Fits(one, 1, height) ? (one, 1) : (lines.Select(n => Flow(n, (width - ColGap) / 2)).ToList(), 2);
    }

    /// <summary>The least height, up to <paramref name="most"/>, that shows every row whole at this width.</summary>
    public float WantFor(IReadOnlyList<Need> needs, float width, float most)
    {
        if (needs.Count == 0 || width < 100) return 0;
        var (rows, cols) = Lay(needs, width, most);
        float h = rows.Max(HeightOf);
        while (h < most && !Fits(rows, cols, h)) h += 6;
        return Math.Min(h, most) + 2;
    }

    public void Show(IReadOnlyList<Need> needs)
    {
        _last = needs;
        _shown.Clear();
        _calm.Visible = needs.Count == 0;
        _calm.Position = new Vector2(0, 2);
        _calm.Size = new Vector2(Size.X, 22);
        int shown = 0, lines = 0;
        if (needs.Count > 0 && Size.X >= 100)
        {
            var (rows, cols) = Lay(needs, Size.X, Size.Y);
            lines = rows.Count;
            bool all = Fits(rows, cols, Size.Y);
            float w = cols == 1 ? Size.X : (Size.X - ColGap) / 2, y = 0;
            int col = 0;
            foreach (var r in rows)
            {
                float h = HeightOf(r), room = Size.Y - (!all && col == cols - 1 ? 16 : 0);   // the last column keeps a line for "+N more"
                if (y > 0 && y + h > room) { col++; y = 0; room = Size.Y - (!all && col == cols - 1 ? 16 : 0); }
                if (col >= cols || shown >= Pool) break;
                var b = _rows[shown++];
                _shown.Add(r);
                float inset = r.Item.Level * Indent;
                string? id = r.Item.Opens ?? IdOf(r.Need);
                b.Visible = true;
                b.Position = new Vector2(col * (w + ColGap) + inset, y);
                b.Size = new Vector2(w - inset, h);
                b.Disabled = id == null;
                Hover(b, r);
                var n = r.Need;
                b.TooltipText = r.Item.Opens != null ? "What follows from it. Click to see each one" : MetalPaint.Tip(n.Detail.Length > 0 ? $"{n.Title}: {n.Detail}" : n.Title) + (LookOf(n) != null ? "\nClick: go and look" : "") + (Cleared != null ? "\nRight click: clear it until there is something new" : "");
                b.QueueRedraw();
                y += h + RowGap;
            }
        }
        for (int i = shown; i < _rows.Count; i++) _rows[i].Visible = false;
        _more.Visible = lines > shown;
        _more.Text = $"+{lines - shown} more, less urgent";
        _more.Position = new Vector2(Size.X / 2, Size.Y - 17);
        _more.Size = new Vector2(Size.X / 2, 16);
    }

    void DrawRow(Button b, int i)
    {
        if (i >= _shown.Count) return;
        var row = _shown[i];
        var n = row.Need;
        bool over = b.IsHovered() && !b.Disabled, onKey = over && OnKey(b, n), hover = over && (row.Item.Opens != null || !onKey && LookOf(n) != null), loud = n.Tone >= Tone.Warning;
        var tone = MetalPaint.ToneInk(n.Tone, MetalPaint.InkDim);
        var r = new Rect2(Vector2.Zero, b.Size);
        if (row.Item.Opens == null) b.DrawRect(r, loud ? tone with { A = hover ? 0.20f : 0.12f } : new Color(1, 1, 1, hover ? 0.08f : 0.03f));
        else if (hover) b.DrawRect(r, new Color(1, 1, 1, 0.08f));
        if (row.Item.Opens == null) b.DrawRect(new Rect2(0, 0, 3, r.Size.Y), tone);
        if (VerbOf(n) is { } verb)
        {
            float w = ChipW(verb);
            var key = new Rect2(r.Size.X - w - 5, (r.Size.Y - 20) / 2, w, 20);
            MetalPaint.Key(b, key, true, onKey);
            if (onKey) b.DrawRect(key, MetalPaint.Teal, false, 1f);
            MetalPaint.Text(b, MetalPaint.Bold, new Vector2(key.Position.X + Mathf.Round((w - WordsW(verb)) / 2) + 9, key.Position.Y + 14), "▸ " + verb, FontSize - 1, MetalPaint.Teal.Lightened(0.25f));
        }
        float top = (r.Size.Y - row.Lines * Line) / 2;
        foreach (var run in row.Runs)
            MetalPaint.Text(b, run.Title ? MetalPaint.Bold : MetalPaint.Face, new Vector2(TextX - 6 + run.X, top + run.Line * Line + Line * 0.76f), run.Text,
                run.Title ? FontSize : FontSize - (Small ? 0 : 1), run.Title ? MetalPaint.Ink : MetalPaint.InkDim.Lightened(0.15f));
    }
}
