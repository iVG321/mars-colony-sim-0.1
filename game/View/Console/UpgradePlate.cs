using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The small plate over the open tile of a building's upgrades: its name, what it gives in green and costs in orange, its price as pictures with amounts, the crew's hours, why it cannot
/// be done now, and one big key. It is laid out and drawn only when what it says changes.
/// </summary>
public sealed partial class UpgradePlate : Control
{
    public event Action<string>? Pressed;

    static readonly TileLook L = ConsoleLook.Tiles;
    const float Rim = 5, Side = 14, Over = 14;
    readonly RubberKey _key = new() { Latches = false, FontPx = 15 }, _other = new() { Latches = false, FontPx = 12 };
    readonly List<(Rect2 At, string Tip)> _tips = new();
    UpgradeTile? _tile;
    string _said = "";
    int _which;
    float _tip;
    float _priceY;

    public UpgradePlate()
    {
        MouseFilter = MouseFilterEnum.Stop; TextureRepeat = TextureRepeatEnum.Enabled; Visible = false; TooltipText = " ";
        AddChild(_key); AddChild(_other);
        _key.Pressed += () => { if (Now is { No: null, Press: { } p }) Pressed?.Invoke(p); };
        _other.Pressed += () => { _which++; _said = ""; Lay(); };
    }

    TileKey? Now => _tile is { } t && t.Keys.Count > 0 ? t.Keys[_which % t.Keys.Count] : null;

    public void Close() { Visible = false; _said = ""; }

    /// <summary>x: the middle of its tile; room: the width it may stand in.</summary>
    public void Show(UpgradeTile t, float x, float room)
    {
        if (_tile?.Id != t.Id) _which = 0;
        (_tile, Visible) = (t, true);
        _x = x; _room = room;
        Lay();
    }
    float _x, _room;

    sealed record Line(string Text, Font Font, int Px, Color Ink, float X, float Y);
    readonly List<Line> _lines = new();

    void Lay()
    {
        if (_tile is not { } t) return;
        var now = Now;
        string says = $"{t.Id}|{_x}|{_room}|{t.Note}|{string.Join("/", t.Effects.Select(e => e.Delta + e.Name + e.Was + e.Is))}|{string.Join("/", t.Notes)}|{t.OffH}|{string.Join("/", t.Price.Select(p => p.Amount + p.Here + p.Tip))}|{now?.Verb}{now?.No}{t.Keys.Count}";
        if (says == _said) return;
        _said = says;
        _lines.Clear(); _tips.Clear();
        float wide = L.PlateWide, words = wide - 2 * Side, y = Side + 13;
        void Put(string text, int px, Color ink, float gap = 4, Font? font = null, int most = 4)
        {
            foreach (var line in MetalPaint.Wrap(font ?? MetalPaint.Face, text, px, words, most)) { _lines.Add(new Line(line, font ?? MetalPaint.Face, px, ink, Side, y)); y += px + 3; }
            y += gap - 3;
        }
        float note = MetalPaint.Width(MetalPaint.Face, t.Note, 12);
        _lines.Add(new Line(MetalPaint.Fit(MetalPaint.Bold, t.Label, 18, words - note - 12), MetalPaint.Bold, 18, MetalPaint.Ink, Side, y));
        _lines.Add(new Line(t.Note, MetalPaint.Face, 12, t.State switch { TileState.Fitted => L.On, TileState.Fitting => L.Fitting, TileState.ComingOut => L.Out, _ => MetalPaint.InkDim }, wide - Side - note, y));
        y += 21;
        // a line for each thing it changes: its sign, by how much, of what, and the amount without it and with it
        _rows.Clear();
        y -= 9;
        float deltas = t.Effects.Count == 0 ? 0 : t.Effects.Max(e => MetalPaint.Width(MetalPaint.Bold, e.Delta, 15));
        foreach (var e in t.Effects)
        {
            _rows.Add((new Rect2(Side, y, words, RowHigh), e, deltas));
            _tips.Add((new Rect2(Side, y, words, RowHigh), e.Tip));
            y += RowHigh;
        }
        y += 15;
        _rule = y - 7;
        y += 4;
        // the price; the key stands beside it where both fit
        float high = L.KeyHigh, x = Side;
        _priceY = 0;
        if (t.Price.Count > 0 || t.Hours > 0)
        {
            const float pic = 28;
            _priceY = y - 4;
            _price.Clear();
            void Item(string picture, string name, string amount, bool here, string tip)
            {
                float w = pic + 4 + MetalPaint.Width(MetalPaint.Bold, amount, 14);
                if (x > Side && x + w > wide - Side) { x = Side; y += pic + 4; }
                var at = new Rect2(x, y - 4, pic, pic);
                _price.Add((at, picture, name, amount, here));
                _tips.Add((new Rect2(x, y - 4, w, pic), tip));
                x += w + 12;
            }
            // who makes what is short stands in the hover of the price
            string shorts = string.Concat(t.Notes.Select(n => "\n" + n));
            foreach (var p in t.Price) Item(p.Picture, p.Name, p.Amount, p.Here, p.Here ? p.Tip : p.Tip + shorts);
            if (t.Hours > 0) Item("people", "", $"{t.Hours:0.#} h", true, $"{t.Hours:0.#} hours of work for the crew, without the walks");
            if (t.OffH > 0) Item("power", "", $"off {t.OffH:0.#} h", false, $"It stands still for about {t.OffH:0.#} hours while they fit it");
        }
        else _price.Clear();
        bool key = now?.Verb != null, many = t.Keys.Count > 1;
        float verb = key ? Mathf.Max(MetalPaint.Width(MetalPaint.Bold, now!.Verb!.ToUpperInvariant(), 15) + 36, L.KeyWide) : 0;
        bool beside = key && !many && now!.No == null && _price.Count > 0 && y < _priceY + 8 && x + verb <= wide - Side;
        if (_price.Count > 0) y += beside ? high + 2 : 28 + 14;
        else y += 8;
        if (now?.No is { } no) Put(no, 13, MetalPaint.Amber, 6);
        _key.Visible = key; _other.Visible = key && many;
        if (key)
        {
            if (!beside) { y -= 6; }
            float ky = beside ? _priceY - 4 : y, from = beside ? wide - Side - verb : Side;
            float other = many ? 84 : 0;
            (_key.Position, _key.Size) = (new Vector2(from, ky), new Vector2(wide - Side - from - (many ? other + 6 : 0), high));
            (_other.Position, _other.Size) = (new Vector2(wide - Side - other, ky), new Vector2(other, high));
            string word = now!.Verb!.ToUpperInvariant();
            _key.FontPx = MetalPaint.FitSize(MetalPaint.Bold, word, 15, 10, _key.Size.X - 14);
            string tip = now.No ?? (now.Press is { } p ? p.StartsWith("cancel:", StringComparison.Ordinal) ? "The crew stop, and its parts go back to the stores" : p.StartsWith("unfit:", StringComparison.Ordinal) ? "The crew take it off; its parts go back to the stores"
                : p.StartsWith("upgrade:", StringComparison.Ordinal) ? "The crew build it over this one, which runs on meanwhile" : t.Stops ? "The crew carry the parts over and fit them. It stands still while they are at it" : "The crew carry the parts over and fit them. The building runs on" : "");
            _key.Show(word, null, null, MetalPaint.Amber, null, MetalPaint.Tip(tip));
            _key.Disabled = now.No != null;
            _key.Lit = now.No == null && t.State is TileState.Open;
            _key.QueueRedraw();
            _other.Show("OTHER", null, null, MetalPaint.Amber, null, "Another machine's kit: press to see the next one", "MACHINE");
            if (!beside) y += high + 6;
        }
        Size = new Vector2(wide, Mathf.Round(y + Side - 8));
        float left = Mathf.Round(Mathf.Clamp(_x - wide / 2, 0, Mathf.Max(0, _room - wide)));
        Position = new Vector2(left, -Over - Size.Y);
        _tip = Mathf.Clamp(_x - left, 16, wide - 16);
        QueueRedraw();
    }
    float _rule;
    const float RowHigh = 23;
    readonly List<(Rect2 At, EffectRow Row, float Deltas)> _rows = new();
    readonly List<(Rect2 At, string Picture, string Name, string Amount, bool Here)> _price = new();

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    public override string _GetTooltip(Vector2 at)
    {
        foreach (var (r, tip) in _tips) if (r.HasPoint(at)) return MetalPaint.Tip(tip);
        return _tile is { } t ? MetalPaint.Tip(t.Blurb) : "";
    }

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        for (int i = 1; i <= 3; i++) DrawRect(all.Grow(i * 3), new Color(0, 0, 0, 0.10f));
        var metal = new Color(0.50f, 0.485f, 0.47f);
        // it points at its tile
        DrawColoredPolygon(new[] { new Vector2(_tip - 9, Size.Y - 1), new Vector2(_tip + 9, Size.Y - 1), new Vector2(_tip, Size.Y + 9) }, metal);
        WornMetal.Plate(this, MetalPaint.Chamfer(all, 6), metal, new Vector2(2600, 30), 0.8f);
        SunkDisplay.Glass(this, all.Grow(-Rim));
        foreach (var l in _lines) MetalPaint.Text(this, l.Font, new Vector2(l.X, l.Y), l.Text, l.Px, l.Ink);
        for (int i = 0; i < _rows.Count; i++)
        {
            var (at, e, deltas) = _rows[i];
            var ink = e.Better ? L.On : L.Cost;
            float line = at.Position.Y + 17, mid = at.GetCenter().Y;
            if (i > 0) DrawRect(new Rect2(at.Position, new Vector2(at.Size.X, 1)), new Color(1, 1, 1, 0.06f));
            if (e.Sign.StartsWith("items/", StringComparison.Ordinal)) ItemPics.Draw(this, new Rect2(at.Position.X, mid - 10, 20, 20), e.Sign[6..], e.Name, Colors.White);
            else Signs.Draw(this, e.Sign, new Vector2(at.Position.X + 2, Mathf.Round(mid - 8)), 16, MetalPaint.InkDim);
            float x = at.Position.X + 28, w = MetalPaint.Width(MetalPaint.Bold, e.Delta, 15);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + deltas - w, line), e.Delta, 15, ink);
            float end = at.End.X;
            if (e.Is.Length > 0)
            {
                float iw = MetalPaint.Width(MetalPaint.Bold, e.Is, 14), ww = MetalPaint.Width(MetalPaint.Face, e.Was, 14);
                MetalPaint.Text(this, MetalPaint.Bold, new Vector2(end - iw, line), e.Is, 14, ink);
                end -= iw + 11;
                DrawColoredPolygon(new[] { new Vector2(end, mid - 4), new Vector2(end + 6, mid), new Vector2(end, mid + 4) }, MetalPaint.InkDim);
                end -= 5 + ww;
                MetalPaint.Text(this, MetalPaint.Face, new Vector2(end, line), e.Was, 14, MetalPaint.InkDim);
                end -= 8;
            }
            float from = x + deltas + 9;
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(from, line), MetalPaint.Fit(MetalPaint.Face, e.Name, 13, end - from), 13, MetalPaint.Ink);
        }
        DrawRect(new Rect2(Side, Mathf.Round(_rule), Size.X - 2 * Side, 1), new Color(1, 1, 1, 0.14f));
        foreach (var (at, picture, name, amount, here) in _price)
        {
            if (picture is "people" or "power") Signs.Draw(this, picture, at.GetCenter() - new Vector2(10, 10), 20, here ? MetalPaint.InkDim : L.Cost);
            else ItemPics.Draw(this, at, picture, name, Colors.White);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(at.End.X + 4, at.GetCenter().Y + 5), amount, 14, here ? MetalPaint.Ink : L.Short);
        }
    }
}
