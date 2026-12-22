namespace MarsColony.View;

/// <summary>A line Mission Support can buy: its name, its price, how many are on the manifest, whether the account can pay for one more.
/// Depot: a drop from the orbital depot, Left of them up there.</summary>
public sealed record ManifestChip(string Item, string Label, string Price, int Count, bool Afford, string Tip, bool Depot = false, int Left = 0);

/// <summary>
/// The Earth tab's shop, one shelf at a time: the orbital depot (lands within sols, paid now) or the next launch's catalogue. Each line is a key
/// with its name in full and its price, bright when the account can pay for it. A click buys one drop or adds one to the manifest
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
    const float TabH = 24, Gap = 4, LineH = 21, BarW = 8;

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

    /// <summary>The open shelf, by name.</summary>
    public string Shelf => _launch ? "launch" : "depot";

    /// <summary>The height that shows the open shelf whole at this width.</summary>
    public float WantFor(float width)
    {
        int cols = Columns(width), most = _all.Count(c => c.Depot != _launch);
        return TabH + 6 + (most + cols - 1) / cols * (LineH + 1) + 2;
    }

    public void Show(IReadOnlyList<ManifestChip> chips)
    {
        _all = chips;
        Lay();
    }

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
        _shown = _all.Where(c => c.Depot != _launch).ToList();
        _cols = Columns(Size.X);
        _rows = Math.Max(1, (int)((Size.Y - TabH - 6 + 1) / (LineH + 1)));
        int total = (_shown.Count + _cols - 1) / _cols;
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, total - _rows));
        float w1 = Mathf.Floor((Size.X - BarW - (_cols - 1) * Gap) / _cols);
        for (int i = 0; i < Math.Max(_shown.Count, _lines.Count); i++)
        {
            if (i >= _lines.Count) AddLine();
            var b = _lines[i];
            int row = i / _cols - _scroll;
            b.Visible = i < _shown.Count && row >= 0 && row < _rows;
            if (!b.Visible) continue;
            b.Position = new Vector2(i % _cols * (w1 + Gap), TabH + 6 + row * (LineH + 1));
            b.Size = new Vector2(w1, LineH);
            b.TooltipText = MetalPaint.Tip(_shown[i].Tip);
            b.QueueRedraw();
        }
        QueueRedraw();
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
        float y = b.Size.Y / 2 + 4, pw = MetalPaint.Width(MetalPaint.Bold, c.Price, 12);
        // the shelf already says kits; the hover has the whole name
        string label = c.Label.EndsWith(" kit", StringComparison.Ordinal) ? c.Label[..^4] : c.Label;
        string name = c.Depot ? $"{c.Left}× {label}" : booked ? $"{c.Count}× {label}" : label;
        var ink = gone ? MetalPaint.InkFaint with { A = 0.7f } : booked ? MetalPaint.Teal : c.Afford ? MetalPaint.Ink : MetalPaint.InkDim;
        float room = b.Size.X - pw - 17;
        int size = MetalPaint.FitSize(MetalPaint.Face, name, 13, 11, room);
        MetalPaint.Text(b, MetalPaint.Face, new Vector2(6, y), MetalPaint.Fit(MetalPaint.Face, name, size, room), size, ink);
        MetalPaint.Text(b, MetalPaint.Bold, new Vector2(b.Size.X - pw - 6, y), c.Price, 12, gone || !c.Afford ? MetalPaint.InkFaint : MetalPaint.Amber);
    }

    public override void _Draw()
    {
        int total = (_shown.Count + _cols - 1) / _cols;
        if (total <= _rows) return;
        float top = TabH + 6, h = Size.Y - top - 4, bar = Mathf.Max(18, h * _rows / total);
        DrawRect(new Rect2(Size.X - 4, top, 4, h), new Color(1, 1, 1, 0.06f));
        DrawRect(new Rect2(Size.X - 4, top + (h - bar) * _scroll / (total - _rows), 4, bar), MetalPaint.InkDim);
    }
}
