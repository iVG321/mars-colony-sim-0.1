namespace MarsColony.View;

/// <summary>A line Mission Support can buy: its name, its price, how many are on the manifest, whether the account can pay for one more.
/// Depot: a drop from the orbital depot, Left of them up there.</summary>
public sealed record ManifestChip(string Item, string Label, string Price, int Count, bool Afford, string Tip, bool Depot = false, int Left = 0)
{
    /// <summary>What it stands with: supplies, crew, or a kit's group in the build menu.</summary>
    public string Group { get; init; } = "supplies";
    /// <summary>Depot, none left: when one lands or when there are more again, in place of the price. Else "".</summary>
    public string Gone { get; init; } = "";
}

/// <summary>
/// The Earth tab's shop, one shelf at a time: the orbital depot (lands within sols, paid now) or the next launch's catalogue. Each line is a key
/// with its name in full and its price, bright when the account can pay for it; the lines stand in groups, as in the Build tab. A click buys one drop or adds one to the manifest
/// ("+ITEM"), a right click takes one off ("-ITEM"). The wheel scrolls. Buttons are reused, drawn by hand.
/// </summary>
public sealed partial class EarthList : Control
{
    public event Action<string>? ItemPressed;
    readonly List<Button> _lines = new();
    readonly Button[] _shelves = new Button[2];
    IReadOnlyList<ManifestChip> _all = Array.Empty<ManifestChip>();
    List<ManifestChip> _shown = new();
    bool _launch;       // the next launch's shelf is open, else the depot's
    int _scroll, _cols = 1, _rows = 1;
    /// <summary>How far its two keys stand over the line the heads beside it begin on: their words are level with those.</summary>
    public const float HeadUp = 4;
    /// <summary>From that line to where the first row begins.</summary>
    public const float RowsFrom = TabH + 6 - HeadUp - 2;
    public bool Small { get; set; }
    /// <summary>A key, with a pixel to the next: together a row of the columns beside it.</summary>
    float LineH => Small ? 17 : 19;
    const float TabH = 24, Gap = 4, MoreH = 20, GroupW = 72, BarW = DeckBar.Wide + 4;
    readonly DeckBar _bar = new();
    readonly List<(int Row, int Col, int Wide)> _spots = new();   // where each line stands
    readonly List<(int Row, string Group)> _heads = new();
    Button _more = null!;   // under the lines while there are more than fit: how many are below
    int _below;

    public EarthList() { MouseFilter = MouseFilterEnum.Stop; ClipContents = true; }

    public override void _Ready()
    {
        for (int i = 0; i < 2; i++)
        {
            bool launch = i == 1;
            var b = NewButton();
            b.Pressed += () => { _launch = launch; _scroll = 0; Lay(); };
            b.Draw += () => DrawShelf(b, launch);
            b.TooltipText = launch ? "What Earth can put on the next ship: it lands months after the launch" : "Supplies already in orbit: a capsule lands by the cargo pad within a few sols of buying it";
            _shelves[i] = b;
        }
        _more = NewButton();
        _more.Pressed += () => { _scroll = _below > 0 ? _scroll + Math.Max(1, _rows - 1) : 0; Lay(); };
        _more.Draw += DrawMore;
        AddChild(_bar);
        _bar.Moved += at => { _scroll = Mathf.RoundToInt(at); Lay(); };
        Resized += Lay;
    }

    Button NewButton()
    {
        var b = new Button { Flat = true, FocusMode = FocusModeEnum.None, ClipText = true, MouseDefaultCursorShape = CursorShape.PointingHand, MouseFilter = MouseFilterEnum.Pass };
        foreach (var st in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) b.AddThemeStyleboxOverride(st, new StyleBoxEmpty());
        AddChild(b);
        return b;
    }

    static int Columns(float width) => Math.Max(1, (int)((width - BarW + Gap) / (width < 620 ? 132 + Gap : 158 + Gap)));

    public void Show(IReadOnlyList<ManifestChip> chips)
    {
        _all = chips;
        Lay();
    }

    /// <summary>The lines in their groups, each group from a new row with its name before it; a line that is sold out takes two places, for it says when more comes.</summary>
    void Lay()
    {
        if (_shelves[0] == null) return;
        float x = 0;
        for (int i = 0; i < 2; i++)
        {
            float w = MetalPaint.Width(MetalPaint.Face, ShelfText(i == 1), 13) + 26;
            _shelves[i].Position = new Vector2(x, 0);
            _shelves[i].Size = new Vector2(w, TabH);
            _shelves[i].QueueRedraw();
            x += w + 4;
        }
        _shown = _all.Where(c => c.Depot != _launch).OrderBy(c => c.Group is "supplies" or "crew" ? -1 : Array.IndexOf(BuildMenu.Order, c.Group) is var at and >= 0 ? at : 99).ThenBy(c => c.Group, StringComparer.Ordinal).ToList();   // stable: the data's order within a group
        _cols = Columns(Size.X - GroupW);
        _spots.Clear(); _heads.Clear();
        int row = -1, col = 0; string group = "";
        foreach (var c in _shown)
        {
            int wide = c.Gone.Length > 0 ? Math.Min(2, _cols) : 1;
            if (row < 0 || c.Group != group) { row++; col = 0; group = c.Group; _heads.Add((row, group)); }
            else if (col + wide > _cols) { row++; col = 0; }
            _spots.Add((row, col, wide));
            col += wide;
        }
        int total = row + 1;
        float high = Size.Y - TabH - 6 + 1;
        _rows = Math.Max(1, (int)(high / (LineH + 1)));
        bool longer = total > _rows;
        if (longer) _rows = Math.Max(1, (int)((high - MoreH - 2) / (LineH + 1)));   // the key that says so takes a line
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, total - _rows));
        // to the last pixel, so they end where the bar for the rest does
        float room = Size.X - GroupW - BarW + Gap;
        float ColX(int k) => GroupW + Mathf.Round(room * k / _cols);
        for (int i = 0; i < Math.Max(_shown.Count, _lines.Count); i++)
        {
            if (i >= _lines.Count) AddLine();
            var b = _lines[i];
            b.Visible = i < _shown.Count && _spots[i].Row >= _scroll && _spots[i].Row < _scroll + _rows;
            if (!b.Visible) continue;
            var (r, k, wide) = _spots[i];
            b.Position = new Vector2(ColX(k), TabH + 6 + (r - _scroll) * (LineH + 1));
            b.Size = new Vector2(ColX(k + wide) - Gap - ColX(k), LineH);
            b.TooltipText = MetalPaint.Tip(_shown[i].Tip);
            b.QueueRedraw();
        }
        _below = _spots.Count(p => p.Row >= _scroll + _rows);
        _more.Visible = longer;
        _more.Position = new Vector2(GroupW, TabH + 6 + _rows * (LineH + 1) + 1);
        _more.Size = new Vector2(Size.X - GroupW - BarW, MoreH);
        _more.QueueRedraw();
        _bar.Set(new Rect2(0, TabH + 6, Size.X, Size.Y - TabH - 8), _scroll, _rows, total);
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int k = 0; k < _heads.Count; k++)
        {
            int last = k + 1 < _heads.Count ? _heads[k + 1].Row - 1 : _spots.Count > 0 ? _spots[^1].Row : 0;
            int from = Math.Max(_heads[k].Row, _scroll), to = Math.Min(last, _scroll + _rows - 1);
            if (from > to) continue;
            float y = TabH + 6 + (from - _scroll) * (LineH + 1);
            DrawRect(new Rect2(0, y, 3, (to - from + 1) * (LineH + 1) - 1), BuildMenu.Swatch(_heads[k].Group) with { A = 0.8f });   // the same colour as in the Build tab
            string name = _heads[k].Group.ToUpperInvariant();
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(8, y + LineH - 5), name, MetalPaint.FitSize(MetalPaint.Bold, name, 11, 9, GroupW - 12), MetalPaint.InkDim);
        }
    }

    void DrawMore()
    {
        MetalPaint.Key(_more, new Rect2(Vector2.Zero, _more.Size), false, _more.IsHovered());
        string says = _below > 0 ? $"{_below} more below" : "Back to the top";
        float w = MetalPaint.Width(MetalPaint.Bold, says, 12), x = (_more.Size.X - w) / 2, y = _more.Size.Y / 2;
        MetalPaint.Text(_more, MetalPaint.Bold, new Vector2(x, y + 4), says, 12, MetalPaint.Amber);
        float d = _below > 0 ? 3 : -3;
        foreach (float ax in new[] { x - 14, x + w + 14 }) _more.DrawColoredPolygon(new[] { new Vector2(ax - 5, y - d), new Vector2(ax + 5, y - d), new Vector2(ax, y + d) }, MetalPaint.Amber);
    }

    void AddLine()
    {
        int idx = _lines.Count;
        var b = NewButton();
        b.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } mb || idx >= _shown.Count || mb.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
            ItemPressed?.Invoke((mb.ButtonIndex == MouseButton.Right ? "-" : "+") + _shown[idx].Item);
            b.AcceptEvent();
        };
        b.Draw += () => DrawItem(b, idx);
        _lines.Add(b);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } mb || mb.ButtonIndex is not (MouseButton.WheelUp or MouseButton.WheelDown)) return;
        _scroll += mb.ButtonIndex == MouseButton.WheelUp ? -1 : 1;
        Lay();
        AcceptEvent();
    }

    string ShelfText(bool launch) => launch ? $"Next launch  {_all.Where(c => !c.Depot).Sum(c => c.Count)} booked" : $"Orbital depot  {_all.Where(c => c.Depot).Sum(c => c.Left)} drops";

    void DrawShelf(Button b, bool launch)
    {
        bool on = launch == _launch;
        MetalPaint.Key(b, new Rect2(Vector2.Zero, b.Size), on, b.IsHovered());
        b.DrawRect(new Rect2(2, b.Size.Y - 4, b.Size.X - 4, 2), (launch ? MetalPaint.Teal : MetalPaint.Amber) with { A = on ? 1f : 0.45f });
        MetalPaint.Text(b, MetalPaint.Face, new Vector2(13, 16), ShelfText(launch), 13, on ? Colors.White : MetalPaint.InkDim);
    }

    void DrawItem(Button b, int i)
    {
        if (i >= _shown.Count) return;
        var c = _shown[i];
        bool gone = c.Depot && c.Left <= 0, booked = c.Count > 0;
        MetalPaint.Key(b, new Rect2(Vector2.Zero, b.Size), booked, b.IsHovered(), gone || !c.Afford);
        float y = b.Size.Y - 5, pw = MetalPaint.Width(MetalPaint.Bold, gone ? c.Gone : c.Price, 12);
        // the shelf already says kits; the hover has the whole name
        string label = c.Label.EndsWith(" kit", StringComparison.Ordinal) ? c.Label[..^4] : c.Label;
        string name = gone ? label : c.Depot ? $"{c.Left}× {label}" : booked ? $"{c.Count}× {label}" : label;
        var ink = gone ? MetalPaint.InkFaint with { A = 0.7f } : booked ? MetalPaint.Teal : c.Afford ? MetalPaint.Ink : MetalPaint.InkDim;
        float room = b.Size.X - pw - 17;
        int size = MetalPaint.FitSize(MetalPaint.Face, name, 13, 11, room);
        MetalPaint.Text(b, MetalPaint.Face, new Vector2(6, y), MetalPaint.Fit(MetalPaint.Face, name, size, room), size, ink);
        MetalPaint.Text(b, MetalPaint.Bold, new Vector2(b.Size.X - pw - 6, y), gone ? c.Gone : c.Price, 12, gone ? c.Gone.StartsWith("bought", StringComparison.Ordinal) ? MetalPaint.Green : MetalPaint.InkDim : c.Afford ? MetalPaint.Amber : MetalPaint.InkFaint);
    }
}
