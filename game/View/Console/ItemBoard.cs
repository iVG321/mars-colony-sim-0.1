using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// What a plant makes, a tile an item, side by side: its picture on a small lit screen (a click: make this first), what is happening to it, what it is made of, a row of lamps
/// that is full at the level to keep, and two rubber keys that move that level. The words come from Advice (DeckStock.cs), the sizes are data (console.json "items").
/// It draws only when something on it changes.
/// </summary>
public sealed partial class ItemBoard : Control
{
    /// <summary>A key was pressed: what it sends.</summary>
    public event Action<string>? Pressed;

    sealed class Cell
    {
        public readonly RubberKey Pic = new() { Latches = false }, Less = new() { Latches = false }, Keep = new() { Latches = false }, More = new() { Latches = false };
        public ItemTile? Tile;
        public Rect2 At, Strip;
        public IEnumerable<RubberKey> Keys => new[] { Pic, Less, Keep, More };
    }
    readonly List<Cell> _cells = new();
    readonly LedBoard _leds = new();
    readonly List<(Rect2 At, string Tip)> _tips = new();
    IReadOnlyList<ItemTile> _tiles = Array.Empty<ItemTile>();
    string _laid = "";
    bool _line;     // the stock has its own line over the lamps

    static readonly ItemLook L = ConsoleLook.Items;
    static readonly CardLook G = ConsoleLook.Card;

    public ItemBoard()
    {
        MouseFilter = MouseFilterEnum.Pass;
        Visible = false;
        TooltipText = " ";
        AddChild(_leds);
        Resized += () => { _laid = ""; Lay(); };
    }

    /// <summary>The width of so many tiles, each as wide as its share of the room: whole pixels, never under what it can be read at.</summary>
    public static float Wide(int tiles, float room, bool tight = false) => tiles * (Mathf.Floor(Mathf.Clamp((room + L.Gap) / tiles - L.Gap, tight ? L.TightWide : L.LeastWide, L.MostWide)) + L.Gap) - L.Gap;
    public static float Least(int tiles) => tiles * (L.LeastWide + L.Gap) - L.Gap;

    /// <summary>How high the row of keys is in a panel with this much room, and whether the stock has a line of its own over the lamps: only where the keys stay big enough.
    /// The card's own two keys are in the same row (PickCard.cs).</summary>
    public static (float High, bool Line) KeyRow(float inner)
    {
        float left = inner - G.First - L.Picture - 2 * L.Frame - L.LampHigh - 6;
        bool line = left - L.StockHigh >= L.KeyLeast + 4;
        return (Mathf.Floor(Mathf.Clamp(left - (line ? L.StockHigh : 0), L.KeyLeast, L.KeyMost)), line);
    }

    public override string _GetTooltip(Vector2 at)
    {
        foreach (var (r, tip) in _tips) if (r.HasPoint(at)) return MetalPaint.Tip(tip);
        return "";
    }

    public void Show(IReadOnlyList<ItemTile> tiles)
    {
        _tiles = tiles;
        Lay();
        for (int i = 0; i < tiles.Count; i++)
        {
            var (c, t) = (_cells[i], tiles[i]);
            if (Same(c.Tile, t)) continue;
            c.Tile = t;
            c.Pic.Disabled = t.First == null;
            c.Pic.MouseDefaultCursorShape = t.First == null ? CursorShape.Arrow : CursorShape.PointingHand;
            c.Pic.TooltipText = MetalPaint.Tip(t.First?.Tip ?? t.Tip);
            c.Pic.Screen = (on, well, s, h) => Picture(on, well, s, t.First == null ? 0 : h, t);
            if (t is { Less: { } less, Keep: { } keep, More: { } more })
            {
                Sign(c.Less, less, false);
                Sign(c.More, more, true);
                c.Keep.TooltipText = MetalPaint.Tip(keep.Tip);
                c.Keep.Screen = (on, well, s, h) => Level(on, well, s, h, keep);
            }
            QueueRedraw();
        }
    }

    /// <summary>Records with lists in them are never equal as they are: the lists are the same when what is in them is.</summary>
    static bool Same(ItemTile? a, ItemTile b) => a != null && a.In.SequenceEqual(b.In) && a with { In = b.In } == b;

    static void Sign(RubberKey k, RowKey key, bool plus)
    {
        k.Disabled = !key.Enabled;
        k.TooltipText = MetalPaint.Tip(key.Tip);
        k.Art = (on, pad, down, ink) =>
        {
            var mid = pad.GetCenter().Round();     // the pad moves under the finger, its sign with it
            float half = Mathf.Round(Mathf.Min(pad.Size.X, pad.Size.Y) * 0.24f), thick = Mathf.Max(3, Mathf.Round(half * 0.5f));
            on.DrawRect(new Rect2(mid.X - half, mid.Y - thick / 2, 2 * half, thick), ink);
            if (plus) on.DrawRect(new Rect2(mid.X - thick / 2, mid.Y - half, thick, 2 * half), ink);
        };
    }

    void Lay()
    {
        if (Size.X < 20) return;
        string laid = $"{Size}|{string.Join("", _tiles.Select(t => t.Less != null ? 'k' : '-'))}";
        if (laid == _laid) return;
        _laid = laid;
        while (_cells.Count < _tiles.Count)
        {
            var c = new Cell();
            _cells.Add(c);
            foreach (var k in c.Keys) AddChild(k);
            c.Pic.Pressed += () => { if (c.Tile?.First is { } k) Pressed?.Invoke(k.Id); };
            c.Less.Pressed += () => { if (c.Tile?.Less is { Enabled: true } k) Pressed?.Invoke(k.Id); };
            c.Keep.Pressed += () => { if (c.Tile?.Keep is { } k) Pressed?.Invoke(k.Id); };
            c.More.Pressed += () => { if (c.Tile?.More is { Enabled: true } k) Pressed?.Invoke(k.Id); };
        }
        int n = _tiles.Count;
        float wide = n == 0 ? 0 : Mathf.Floor(Mathf.Min(L.MostWide, (Size.X - (n - 1) * L.Gap) / n));
        for (int i = 0; i < _cells.Count; i++)
        {
            var c = _cells[i];
            c.Tile = null;     // drawn anew at its new size
            bool on = i < n, level = on && _tiles[i].Less != null;
            c.Pic.Visible = on;
            c.Less.Visible = c.Keep.Visible = c.More.Visible = level;
            if (!on) continue;
            c.At = new Rect2(i * (wide + L.Gap), 0, wide, Size.Y);
            var well = new Rect2(c.At.Position + new Vector2(L.Frame, G.First + L.Frame), new Vector2(L.Picture, L.Picture));
            (c.Pic.Position, c.Pic.Size) = (well.Position, well.Size);
            (float high, _line) = KeyRow(Size.Y);
            c.Strip = new Rect2(c.At.Position.X, Size.Y - high, wide, high);
            var inner = c.Strip.Grow(-L.Frame);
            float key = Mathf.Round(Mathf.Min(inner.Size.X * 0.29f, inner.Size.Y * 1.5f));
            (c.Less.Position, c.Less.Size) = (inner.Position, new Vector2(key, inner.Size.Y));
            (c.More.Position, c.More.Size) = (new Vector2(inner.End.X - key, inner.Position.Y), new Vector2(key, inner.Size.Y));
            (c.Keep.Position, c.Keep.Size) = (new Vector2(inner.Position.X + key + L.Frame, inner.Position.Y), new Vector2(inner.Size.X - 2 * (key + L.Frame), inner.Size.Y));
        }
        QueueRedraw();
    }

    public float Worn { get => _worn; set { if (_worn == value) return; _worn = value; QueueRedraw(); } }
    float _worn = 1;

    void Metal(CanvasItem on, Rect2 r, float seed)
    {
        on.DrawRect(r.Grow(0.5f), new Color(0.02f, 0.02f, 0.02f, 0.85f));
        WornMetal.Plate(on, MetalPaint.Chamfer(r, 3), new Color(0.62f, 0.605f, 0.585f), new Vector2(900 + seed, 40), 0.8f, _worn);
    }

    public override void _Draw()
    {
        _tips.Clear();
        _leds.Begin();
        for (int i = 0; i < _tiles.Count && i < _cells.Count; i++)
        {
            var c = _cells[i];
            if (c.Tile is not { } t) continue;
            if (i > 0) DrawRect(new Rect2(c.At.Position.X - (L.Gap + 1) / 2, 2, 1, Size.Y - 2), new Color(1, 1, 1, 0.09f));
            float x = c.At.Position.X, room = c.At.Size.X, fade = t.Dim ? 0.55f : 1;
            Color Faded(Color ink) => ink with { A = ink.A * fade };
            int px = MetalPaint.FitSize(MetalPaint.Bold, t.Name, L.NamePx, 10, room);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, G.Title), MetalPaint.Fit(MetalPaint.Bold, t.Name, px, room), px, Faded(MetalPaint.Ink));
            var pic = new Rect2(c.Pic.Position, c.Pic.Size);
            Metal(this, pic.Grow(L.Frame), i * 60);
            DrawRect(pic.Grow(1), new Color(0.03f, 0.03f, 0.03f));

            // beside the picture: what is happening, and under it what it is made of
            float side = pic.End.X + L.Frame + 6, wide = c.At.End.X - side, top = pic.Position.Y - L.Frame, foot = pic.End.Y + L.Frame;
            bool takes = t.In.Count > 0;
            int lines = takes ? 2 : 3, line = L.StatePx + 1;
            var ink = t.Dim ? MetalPaint.InkFaint : t.Tone == Tone.Calm ? MetalPaint.InkDim : MetalPaint.ToneInk(t.Tone, MetalPaint.InkDim).Lerp(Colors.White, 0.15f);
            float y = top + L.StatePx - 1;
            if (wide >= 24)     // narrower than a word: the lamps and the hover say it
            foreach (var says in Words(t, wide, lines)) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(side, y), says, L.StatePx, ink); y += line; }
            _tips.Add((new Rect2(c.At.Position, new Vector2(c.At.Size.X, foot)), t.Tip));
            float at = side;
            if (takes && wide >= t.In.Count * (L.TakesPx + 3) + 34) at = MetalPaint.Text(this, MetalPaint.Caps, new Vector2(side, foot - L.TakesPx / 2 + 4), "FROM", 9, Faded(MetalPaint.InkFaint)) + 5;
            foreach (var into in t.In)
            {
                var spot = new Rect2(at, foot - L.TakesPx, L.TakesPx, L.TakesPx);
                if (spot.End.X > c.At.End.X) break;
                ItemPics.Draw(this, spot, into.Picture, into.Name, new Color(1, 1, 1, into.Missing ? 0.38f : 1));
                if (into.Missing) DrawRect(spot.Grow(-0.5f), MetalPaint.Amber with { A = 0.75f }, false, 1);
                _tips.Insert(0, (spot, into.Tip));
                at += L.TakesPx + 3;
            }

            // how much there is, and the lamps: full at the level
            bool level = t.Less != null;
            float here = MetalPaint.Width(MetalPaint.Bold, t.Here, L.StockPx), words = _line ? c.Strip.Position.Y - L.LampHigh - 8 : c.Strip.Position.Y - 5;
            if (_line) MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x, words), "IN STOCK", 10, Faded(MetalPaint.InkFaint));
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + room - here, words + 0.5f), t.Here, L.StockPx, Faded(MetalPaint.Ink));
            if (!level && !_line && room - here > MetalPaint.Width(MetalPaint.Caps, "IN STOCK", 10) + 4 && !t.Foot.StartsWith("Room", StringComparison.Ordinal)) MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x, words), "IN STOCK", 10, Faded(MetalPaint.InkFaint));
            var lamps = new Rect2(x, c.Strip.Position.Y - L.LampHigh - 4, _line ? room : Mathf.Max(30, room - Mathf.Max(here, 42) - 5), L.LampHigh);
            // amber while it fills, green once there is enough; with no level to reach the lamps only say how full its store is
            if (level || t.Foot.StartsWith("Room", StringComparison.Ordinal)) _leds.Put(t.Key, lamps, LedKind.Along, t.Share, level && t.Enough ? Meter.Level : Meter.Progress, level && !t.Enough ? Tone.Warning : Tone.Calm);
            if (level) Metal(this, c.Strip, i * 60 + 30);
            else MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, c.Strip.Position.Y + 14), MetalPaint.Fit(MetalPaint.Face, t.Foot, MetalPaint.FitSize(MetalPaint.Face, t.Foot, L.StatePx, 9, room), room), MetalPaint.FitSize(MetalPaint.Face, t.Foot, L.StatePx, 9, room), Faded(MetalPaint.InkDim));
        }
        _leds.End();
    }

    /// <summary>The state whole, or in short where it would be cut, or nothing where even that would: the hover has all of it.</summary>
    static IReadOnlyList<string> Words(ItemTile t, float wide, int lines)
    {
        foreach (var say in new[] { t.State, t.Brief })
            if (say.Length > 0 && MetalPaint.Wrap(MetalPaint.Face, say, L.StatePx, wide, lines) is var got && !got.Any(l => l.EndsWith('…'))) return got;
        return t.Brief.Length == 0 ? MetalPaint.Wrap(MetalPaint.Face, t.State, L.StatePx, wide, lines) : Array.Empty<string>();
    }

    /// <summary>The item on its small screen, lit from behind; an amber edge and a 1 in the corner: it is made first.</summary>
    static void Picture(RubberKey on, Rect2 well, float s, float hover, ItemTile t)
    {
        var glass = new Rect2(well.Position + new Vector2(1, 1 + s), well.Size - new Vector2(2, 2));
        on.DrawRect(glass, L.Screen.Lerp(Colors.White, 0.07f * hover));
        SunkDisplay.Backlight(on, glass, 1.6f);
        ItemPics.Draw(on, glass, t.Picture, t.Name, t.Dim ? new Color(0.5f, 0.5f, 0.55f, 0.6f) : Colors.White.Darkened(0.15f * s));
        for (int i = 0; i < 3; i++) on.DrawRect(new Rect2(glass.Position.X, glass.Position.Y + i, glass.Size.X, 1), new Color(0, 0, 0, 0.45f - 0.14f * i));
        bool first = t.First is { Lit: true };
        on.DrawRect(glass.Grow(-0.5f), first ? MetalPaint.Amber : new Color(1, 1, 1, 0.10f + 0.35f * hover), false, first ? 2 : 1);
        if (!first) return;
        var flag = new Rect2(glass.Position, new Vector2(12, 13));
        on.DrawRect(flag, MetalPaint.Amber);
        MetalPaint.Text(on, MetalPaint.Bold, flag.Position + new Vector2(3.5f, 10.5f), "1", 11, new Color(0.08f, 0.06f, 0.03f));
    }

    /// <summary>The level to keep, on a small display between the keys; over it AUTO glows while the colony picks it, KEEP stands there once the player has.</summary>
    static void Level(RubberKey on, Rect2 well, float s, float hover, RowKey keep)
    {
        SunkDisplay.Glass(on, well, new Color(0.030f, 0.040f, 0.046f).Lerp(Colors.White, 0.06f * hover));
        void Mid(string text, Font font, int px, float y, Color ink)
        {
            px = MetalPaint.FitSize(font, text, px, 8, well.Size.X - 4);
            MetalPaint.Text(on, font, new Vector2(Mathf.Round(well.GetCenter().X - MetalPaint.Width(font, text, px) / 2), y + s), text, px, ink);
        }
        bool two = well.Size.Y >= 25;
        if (two) Mid(keep.Lit ? "KEEP" : "AUTO", MetalPaint.Caps, 9, well.Position.Y + 11, keep.Lit ? MetalPaint.Ink : MetalPaint.Amber);
        Mid(keep.Label, MetalPaint.Bold, L.KeepPx, two ? well.End.Y - 4 : well.GetCenter().Y + 5, MetalPaint.Ink);
    }
}

/// <summary>The items' pictures (game/art/items/NAME.png; the names are data, resources.json "picture"). Where there is no file yet: a plain crate with its first letters.</summary>
public static class ItemPics
{
    static readonly Dictionary<string, Texture2D?> _pics = new(StringComparer.Ordinal);

    static Texture2D? Of(string name)
    {
        if (_pics.TryGetValue(name, out var tex)) return tex;
        string path = $"res://art/items/{name}.png";
        return _pics[name] = name.Length > 0 && ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    public static void Draw(CanvasItem on, Rect2 at, string picture, string name, Color tint)
    {
        if (Of(picture) is { } tex) { on.DrawTextureRect(tex, at, false, tint); return; }
        var box = at.Grow(-at.Size.X * 0.14f);
        on.DrawRect(box, new Color(0.30f, 0.31f, 0.33f) * tint);
        on.DrawRect(box, new Color(0.55f, 0.56f, 0.58f) * tint, false, 1);
        on.DrawLine(box.Position + new Vector2(0, box.Size.Y * 0.24f), new Vector2(box.End.X, box.Position.Y + box.Size.Y * 0.24f), new Color(0.55f, 0.56f, 0.58f) * tint, 1);
        int px = Math.Max(7, (int)(box.Size.Y * 0.44f));
        string word = name.Length > 2 ? name[..2] : name;
        MetalPaint.Text(on, MetalPaint.Bold, new Vector2(box.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, word, px) / 2, box.End.Y - box.Size.Y * 0.2f), word, px, MetalPaint.Ink * tint);
    }
}
