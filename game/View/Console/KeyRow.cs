namespace MarsColony.View;

/// <summary>A strip of worn metal with wells sunk into it. Whatever stands in the wells is a child; a rubber key's lamp lights the metal round it.
/// The metal is drawn when the strip is laid out, the light only while a lamp changes.</summary>
public partial class MetalStrip : Control
{
    /// <summary>The main kind: dark rails above and below, end caps with screws.</summary>
    public bool Heavy { get; init; }
    /// <summary>The metal showing round a well, and the rails of a heavy strip.</summary>
    public float Frame { get; set; } = 4;
    public float Rail { get; set; }
    /// <summary>How worn its metal is: 1 as the console is, 0 fresh from the crate (a card's keys wear as their building does).</summary>
    public float Worn { get => _worn; set { if (_worn == value) return; _worn = value; QueueRedraw(); } }
    float _worn = 1;
    public float Cap => Heavy ? 9 : CapLight;
    public const float CapLight = 4;

    readonly List<Rect2> _wells = new();
    readonly List<RubberKey> _lamps = new();
    readonly LightLayer _light;

    public MetalStrip()
    {
        MouseFilter = MouseFilterEnum.Pass;
        _light = new LightLayer(this) { MouseFilter = MouseFilterEnum.Ignore, Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } };
        AddChild(_light, false, InternalMode.Back);
        Resized += QueueRedraw;
    }

    public void AddKey(RubberKey key)
    {
        AddChild(key);
        _lamps.Add(key);
        key.GlowChanged += _light.QueueRedraw;
        key.VisibilityChanged += _light.QueueRedraw;
    }

    /// <summary>Where the wells are, left to right.</summary>
    public void Wells(IEnumerable<Rect2> wells)
    {
        var now = wells.ToList();
        if (now.SequenceEqual(_wells)) return;
        _wells.Clear(); _wells.AddRange(now);
        QueueRedraw(); _light.QueueRedraw();
    }

    /// <summary>Places that hold nothing: each a blank plate with its screws in. With any of them given, only these are blank.</summary>
    public IReadOnlyList<Rect2> Blanks { get => _blanks; set { if (!_blanks.SequenceEqual(value)) { _blanks = value; QueueRedraw(); } } }
    IReadOnlyList<Rect2> _blanks = Array.Empty<Rect2>();

    public override void _Draw()
    {
        if (Size.X < 4 || _wells.Count == 0 && _blanks.Count == 0) return;
        var all = new Rect2(Vector2.Zero, Size);
        var cutAt = Heavy ? new Vector2(0, 0) : new Vector2(1700, 44);
        float cut = Heavy ? 6 : 5;
        WornMetal.Plate(this, MetalPaint.Chamfer(all, cut), new Color(0.22f, 0.215f, 0.21f), cutAt, 0.6f, _worn);
        if (Heavy) Rails(cutAt);
        // a plate round every well; the metal between two that stand apart is a plate of its own
        float at = Cap, top = Rail, high = Size.Y - 2 * Rail;
        foreach (var b in _blanks) Blank(b, cutAt);
        bool gaps = _blanks.Count == 0;
        foreach (var w in _wells)
        {
            var cell = new Rect2(w.Position.X - Frame, top, w.Size.X + 2 * Frame, high);
            if (gaps && cell.Position.X - at > 6) Blank(new Rect2(at, top, cell.Position.X - at - 1, high), cutAt);
            Cell(cell, w, cutAt);
            at = cell.End.X + 1;
        }
        if (gaps && Size.X - Cap - at > 6) Blank(new Rect2(at, top, Size.X - Cap - at, high), cutAt);
        if (!Heavy) return;
        foreach (float x in new[] { 1, Size.X - Cap })
        {
            WornMetal.Plate(this, MetalPaint.Chamfer(new Rect2(x, top + 2, Cap - 2, high - 4), 2), new Color(0.60f, 0.585f, 0.57f), cutAt + new Vector2(300, 9));
            foreach (float y in new[] { top + 8, Size.Y - top - 8 }) WornMetal.Screw(this, new Vector2(x + (Cap - 2) / 2, y));
        }
    }

    void Cell(Rect2 cell, Rect2 well, Vector2 cutAt)
    {
        DrawRect(cell.Grow(0.5f), new Color(0.02f, 0.02f, 0.02f, 0.85f));
        WornMetal.Plate(this, MetalPaint.Chamfer(cell, Heavy ? 1 : 3), new Color(0.62f, 0.605f, 0.585f), cutAt, 0.8f, _worn);
        // the well's lip: dark where the metal turns down into it, bright below where it catches light
        var lip = well.Grow(1);
        DrawRect(lip, new Color(0.03f, 0.03f, 0.03f));
        WornMetal.Edge(this, new Vector2(lip.Position.X, lip.End.Y + 0.5f), lip.End + new Vector2(0, 0.5f), 0.55f, cutAt);
        if (Frame < 3.5f) return;
        float i = Heavy ? 2.2f : 2;
        foreach (var c in new[] { cell.Position + new Vector2(i, i), new Vector2(cell.End.X - i, cell.Position.Y + i), new Vector2(cell.Position.X + i, cell.End.Y - i), cell.End - new Vector2(i, i) })
        {
            DrawCircle(c, 1.2f, new Color(0, 0, 0, 0.75f), true, -1, true);
            DrawCircle(c + new Vector2(0.3f, 0.4f), 0.5f, new Color(1, 0.97f, 0.9f, 0.5f), true, -1, true);
        }
    }

    /// <summary>A stretch of plain metal: plates of uneven length, each with its screws, so a long one never looks ruled.</summary>
    void Blank(Rect2 r, Vector2 cutAt)
    {
        for (float x = r.Position.X; x < r.End.X;)
        {
            float w = 150 + 170 * WornMetal.At((int)(x / 40), 31);
            if (r.End.X - x - w < 90) w = r.End.X - x;
            var plate = new Rect2(x, r.Position.Y, w - (x + w < r.End.X ? 1 : 0), r.Size.Y);
            WornMetal.Plate(this, MetalPaint.Chamfer(plate, 1), new Color(0.56f, 0.545f, 0.53f), cutAt, 0.8f);
            if (w > 40)
                foreach (var c in new[] { plate.Position + new Vector2(6, 6), new Vector2(plate.End.X - 6, plate.Position.Y + 6), new Vector2(plate.Position.X + 6, plate.End.Y - 6), plate.End - new Vector2(6, 6) })
                    WornMetal.Screw(this, c, 1.5f);
            x += w;
        }
    }

    /// <summary>The rails above and below the keys: dark, with bolted-on pieces here and there, no two stretches alike.</summary>
    void Rails(Vector2 cutAt)
    {
        foreach (bool up in new[] { true, false })
        {
            float y0 = up ? 1 : Size.Y - Rail + 0.5f, h = Rail - 1.5f;
            int seed = up ? 41 : 42;
            for (float x = 14 + 60 * WornMetal.At(0, seed); x < Size.X - 60;)
            {
                int place = (int)x;
                float w = Mathf.Min(34 + 90 * WornMetal.At(place, seed + 2), Size.X - 20 - x);
                var pts = up
                    ? new Vector2[] { new(x + h, y0), new(x + w - h, y0), new(x + w, y0 + h), new(x, y0 + h) }
                    : new Vector2[] { new(x, y0), new(x + w, y0), new(x + w - h, y0 + h), new(x + h, y0 + h) };
                WornMetal.Plate(this, pts, new Color(0.40f, 0.39f, 0.38f), cutAt + new Vector2(90, 30), 0.6f);
                if (w > 60 && WornMetal.At(place, seed + 4) < 0.6f)
                    for (float g = x + w / 2 - 12; g < x + w / 2 + 12; g += 4) DrawRect(new Rect2(g, y0 + h / 2 - 0.5f, 2.5f, 1), new Color(0, 0, 0, 0.8f));
                x += w + 24 + 150 * WornMetal.At(place, seed + 6);
            }
        }
    }

    sealed partial class LightLayer(MetalStrip strip) : Control
    {
        public override void _Draw()
        {
            foreach (var k in strip._lamps)
                if (k.Visible && k.Glow > 0.01f) RubberPaint.Spill(this, new Rect2(k.Position, k.Size), k.GlowInk with { A = Mathf.Min(1, 0.62f * k.Glow) });
        }
    }
}

/// <summary>What one key of a row says. Print: the colour of its sign and count while unlit (null: as the word).</summary>
public sealed record KeyFace(string Id, string Word, string? Sign, string? Count, Color Lamp, Color? Print, string Tip);

/// <summary>How big a row is made: the whole strip, its rails, the metal round a well, the letters, the signs, and the rubber left and right of them.</summary>
public sealed record RowLook(float High, float Rail, float Frame, int Font, float Sign, float Pad, float Space);

/// <summary>Rubber keys side by side in a metal strip, one of them down: pressing another lets it up.</summary>
public sealed partial class KeyRow : MetalStrip
{
    /// <summary>A key was pressed: its id. The row does not latch it by itself, whoever listens does (<see cref="Hold"/>).</summary>
    public event Action<string>? Picked;

    readonly List<RubberKey> _keys = new();
    IReadOnlyList<KeyFace> _faces = Array.Empty<KeyFace>();
    string? _held;

    /// <summary>Where the last key's metal ends.</summary>
    public float KeysEnd { get; private set; }

    public void Show(IReadOnlyList<KeyFace> faces)
    {
        _faces = faces;
        for (int i = 0; i < Math.Max(faces.Count, _keys.Count); i++)
        {
            if (i >= _keys.Count)
            {
                var k = new RubberKey { Heavy = Heavy };
                int at = i;
                k.Pressed += () => { if (at < _faces.Count) Picked?.Invoke(_faces[at].Id); };
                _keys.Add(k);
                AddKey(k);
            }
            _keys[i].Visible = i < faces.Count;
            if (i < faces.Count) _keys[i].Show(faces[i].Word, faces[i].Sign, faces[i].Count, faces[i].Lamp, faces[i].Print, faces[i].Tip);
        }
        Hold(_held, false);
    }

    /// <summary>This key down, every other up (null: all up). <paramref name="heard"/>: the player pressed it.</summary>
    public void Hold(string? id, bool heard)
    {
        _held = id;
        for (int i = 0; i < _faces.Count; i++) _keys[i].Latch(_faces[i].Id == id, heard);
    }

    /// <summary>Lays the keys out over a width, all alike and to the last pixel, in letters that fit the longest word.</summary>
    public void LayEven(float width, float high, float frame, int font)
    {
        (Rail, Frame) = (0, frame);
        int n = Math.Max(1, _faces.Count);
        float room = width - 2 * Cap - (n - 1), least = Mathf.Floor(room / n) - 2 * frame;
        foreach (var f in _faces) font = Math.Min(font, MetalPaint.FitSize(MetalPaint.Bold, f.Word, font, 8, least - 8));
        for (int i = 0; i < _faces.Count; i++)
        {
            float from = Mathf.Round(room * i / n) + i, to = Mathf.Round(room * (i + 1) / n) + i;
            (_keys[i].FontPx, _keys[i].SignPx, _keys[i].Space) = (font, 0, 0);
            (_keys[i].Position, _keys[i].Size) = (new Vector2(Cap + from + frame, frame), new Vector2(to - from - 2 * frame, high - 2 * frame));
            _keys[i].QueueRedraw();
        }
        KeysEnd = width - Cap;
        Wells(_keys.Take(_faces.Count).Select(k => new Rect2(k.Position, k.Size)));
    }

    /// <summary>Lays the keys out from the left, squeezing them if they would pass <paramref name="most"/>: the rubber beside the words, then the signs go, then the letters shrink; returns the width taken.
    /// <paramref name="more"/>: the wells of whatever else stands in the strip, right of the keys. <paramref name="shrink"/> off: only the rubber gives way.</summary>
    public float Lay(RowLook look, float most, IEnumerable<Rect2>? more = null, bool shrink = true)
    {
        (Rail, Frame) = (look.Rail, look.Frame);
        float metal = 2 * Cap + _faces.Count * (2 * look.Frame + 1), inner = Fit(look.Font, look.Sign);
        // no room even with the least rubber beside the words: the signs go first, then the letters shrink
        bool Over(float side) => metal + inner + 2 * side * _faces.Count > most;
        bool tight = shrink && Over(5);
        if (tight) inner = Fit(look.Font, 0);
        for (int font = look.Font - 1; tight && font >= 9 && Over(3); font--) inner = Fit(font, 0);
        float pad = Mathf.Clamp(Mathf.Floor((most - metal - inner) / (2 * Math.Max(1, _faces.Count))), Mathf.Min(tight ? 3 : 5, look.Pad), look.Pad), x = Cap;
        float Fit(int font, float sign)
        {
            float sum = 0;
            foreach (var k in _keys.Take(_faces.Count))
            {
                (k.FontPx, k.SignPx, k.Space) = (font, sign, look.Space);
                sum += Mathf.Ceil(k.Inner);
            }
            return sum;
        }
        for (int i = 0; i < _faces.Count; i++)
        {
            float w = Mathf.Ceil(_keys[i].Inner) + 2 * pad;
            _keys[i].Position = new Vector2(x + look.Frame, look.Rail + look.Frame);
            _keys[i].Size = new Vector2(w, look.High - 2 * (look.Rail + look.Frame));
            _keys[i].QueueRedraw();
            x += w + 2 * look.Frame + 1;
        }
        KeysEnd = x - 1;
        Wells(_keys.Take(_faces.Count).Select(k => new Rect2(k.Position, k.Size)).Concat(more ?? Array.Empty<Rect2>()));
        return KeysEnd + Cap;
    }
}
