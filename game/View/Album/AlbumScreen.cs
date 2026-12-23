using System.Threading.Tasks;
using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>Draws a photo print: white card, the picture in it, a soft shadow under it.</summary>
public static class PrintPaint
{
    static readonly Color Card = new(0.93f, 0.915f, 0.88f);
    /// <summary>The ink of what is written on the card.</summary>
    public static readonly Color Pen = new(0.20f, 0.18f, 0.17f), PenFaint = new(0.45f, 0.41f, 0.38f);

    /// <summary>r: the whole card; edge: its white rim; foot: more white under the picture. Returns where the picture went.</summary>
    public static Rect2 Draw(CanvasItem ci, Rect2 r, Texture2D? tex, float edge, float foot, bool lit = false)
    {
        for (int i = 1; i <= 4; i++) ci.DrawRect(new Rect2(r.Position + new Vector2(1, 2), r.Size).Grow(i * 1.6f), new Color(0, 0, 0, 0.10f));
        ci.DrawRect(r, lit ? Card.Lightened(0.5f) : Card);
        var pic = new Rect2(r.Position + new Vector2(edge, edge), r.Size - new Vector2(2 * edge, 2 * edge + foot));
        if (tex != null) ci.DrawTextureRect(tex, pic, false); else ci.DrawRect(pic, new Color(0.24f, 0.17f, 0.14f));
        ci.DrawRect(pic, new Color(0, 0, 0, 0.35f), false, 1);
        return pic;
    }
}

/// <summary>The prints' textures: read and shrunk on a pool thread, handed over when ready.</summary>
public sealed class PrintShelf
{
    readonly Dictionary<string, Texture2D?> _small = new(StringComparer.Ordinal);   // null: on its way
    string? _largeOf;
    Texture2D? _large;
    public const int SmallW = 300, SmallH = 200;

    /// <summary>A print's picture, small, or null while it is being read; ready is called when it is there.</summary>
    public Texture2D? Small(string file, Action ready)
    {
        if (_small.TryGetValue(file, out var got)) return got;
        _small[file] = null;
        Read(file, true, t => { _small[file] = t; ready(); });
        return null;
    }

    /// <summary>The one on the big page, or the small one while it is being read.</summary>
    public Texture2D? Large(string file, Action ready)
    {
        if (_largeOf == file && _large != null) return _large;
        if (_largeOf != file) { _largeOf = file; _large = null; Read(file, false, t => { if (_largeOf == file) { _large = t; ready(); } }); }
        return Small(file, ready);
    }

    static void Read(string file, bool small, Action<Texture2D> done) => Task.Run(() =>
    {
        var img = Image.LoadFromFile(file);
        if (img == null || img.IsEmpty()) return;
        if (small) img.Resize(SmallW, SmallH, Image.Interpolation.Lanczos);
        Callable.From(() => done(ImageTexture.CreateFromImage(img))).CallDeferred();
    });
}

/// <summary>
/// The album (F2): one print large, what HALE-9 wrote under it and who is in it beside, all of them small along the foot. Arrows turn the page.
/// It decides nothing: a click on the print or on Go there asks the session to take the camera to where it was taken.
/// </summary>
public sealed partial class AlbumScreen : Control
{
    public event Action<Print>? GoWanted;
    public event Action? CloseWanted;

    readonly ConsoleWindow _win = new("THE ALBUM", closes: true, padding: 0);
    readonly Page _page;
    IReadOnlyList<Print> _prints = Array.Empty<Print>();
    int _at;
    Func<Print, string> _file = p => p.File;
    readonly PrintShelf _shelf;

    public bool Open => Visible;
    public AlbumScreen(PrintShelf shelf) { _shelf = shelf; _page = new Page(this); }

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.62f), MouseFilter = MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);
        AddChild(_win);
        _win.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _win.OffsetLeft = 24; _win.OffsetRight = -24; _win.OffsetTop = 60; _win.OffsetBottom = -20;
        _win.CloseWanted += () => CloseWanted?.Invoke();
        _win.CloseTip = "Close (F2 or Esc)";
        _win.Put(_page);
    }

    /// <summary>Open it at a print (its file name), else at the newest.</summary>
    public void Show(IReadOnlyList<Print> prints, Func<Print, string> file, string? at)
    {
        _prints = prints; _file = file;
        _at = prints.Count - 1;
        for (int i = 0; i < prints.Count; i++) if (prints[i].File == at) _at = i;
        Visible = true;
        Turned();
    }

    public void Close() => Visible = false;

    /// <summary>A key while it is open: true when it was one of the album's.</summary>
    public bool Key(Key k)
    {
        switch (k)
        {
            case Godot.Key.Left or Godot.Key.A: Turn(-1); return true;
            case Godot.Key.Right or Godot.Key.D: Turn(1); return true;
            case Godot.Key.Home: Turn(-_prints.Count); return true;
            case Godot.Key.End: Turn(_prints.Count); return true;
            case Godot.Key.Enter or Godot.Key.KpEnter: if (_prints.Count > 0) GoWanted?.Invoke(_prints[_at]); return true;
        }
        return false;
    }

    void Turn(int by)
    {
        int to = Math.Clamp(_at + by, 0, Math.Max(0, _prints.Count - 1));
        if (to == _at) return;
        _at = to;
        SoundDesk.Current?.Ui("click", 0.5f);
        Turned();
    }

    void Turned()
    {
        _win.Note = _prints.Count == 0 ? "" : $"{_at + 1} of {_prints.Count}  ·  kept by HALE-9";
        _page.QueueRedraw();
    }

    /// <summary>The open page, drawn whole.</summary>
    sealed partial class Page : Control
    {
        readonly AlbumScreen _a;
        readonly List<(Rect2 Rect, Action Does, string Tip)> _spots = new();
        Vector2 _mouse = new(-1, -1);
        const float StripH = 96, ThumbW = 108, ThumbH = 76, Gap = 10, SideMost = 400;

        public Page(AlbumScreen a) { _a = a; MouseFilter = MouseFilterEnum.Stop; Resized += QueueRedraw; TooltipText = " "; }

        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseMotion m)
            {
                _mouse = m.Position;
                MouseDefaultCursorShape = _spots.Any(s => s.Rect.HasPoint(_mouse)) ? CursorShape.PointingHand : CursorShape.Arrow;
                QueueRedraw();
            }
            if (e is not InputEventMouseButton { Pressed: true } b) return;
            if (b.ButtonIndex == MouseButton.WheelUp) _a.Turn(-1);
            else if (b.ButtonIndex == MouseButton.WheelDown) _a.Turn(1);
            else if (b.ButtonIndex == MouseButton.Left)
                foreach (var s in _spots) if (s.Rect.HasPoint(b.Position)) { s.Does(); break; }
            AcceptEvent();
        }

        public override string _GetTooltip(Vector2 at) => _spots.FirstOrDefault(s => s.Rect.HasPoint(at)).Tip ?? "";

        public override void _Draw()
        {
            _spots.Clear();
            var ps = _a._prints;
            if (ps.Count == 0)
            {
                Centre("No pictures yet", 22, MetalPaint.Ink, Size.Y / 2 - 12);
                Centre("HALE-9 keeps one when something happens that is worth remembering.", 15, MetalPaint.InkDim, Size.Y / 2 + 16);
                return;
            }
            var p = ps[_a._at];
            float side = Mathf.Clamp(Size.X * 0.27f, 240, SideMost), pad = 26;
            // the print: as large as the page lets it
            float roomW = Size.X - side - pad * 3, roomH = Size.Y - StripH - pad * 2;
            float w = Mathf.Min(roomW, (roomH - 24) * 1.5f + 24), h = (w - 24) / 1.5f + 24;
            var card = new Rect2(pad + (roomW - w) / 2, pad + (roomH - h) / 2, w, h);
            var pic = PrintPaint.Draw(this, card, _a._shelf.Large(_a._file(p), QueueRedraw), 12, 0);
            _spots.Add((pic, () => _a.GoWanted?.Invoke(p), "Take the camera there"));

            float x = card.End.X + pad, y = Mathf.Max(card.Position.Y, pad) + 20, wide = Size.X - x - pad;
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x, y), p.When.ToUpperInvariant(), 13, MetalPaint.Teal);
            y += 34;
            foreach (var l in MetalPaint.Wrap(MetalPaint.Bold, p.Title, 26, wide, 2)) { MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, y), l, 26, MetalPaint.Ink); y += 30; }
            y += 12;
            foreach (var l in MetalPaint.Wrap(MetalPaint.Face, p.Line, 18, wide, 9)) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), l, 18, MetalPaint.Ink); y += 25; }
            y += 4;
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), "HALE-9", 14, MetalPaint.InkFaint);
            if (p.People.Count > 0)
            {
                y += 40;
                MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x, y), "IN THE PICTURE", 12, MetalPaint.InkFaint);
                y += 22;
                foreach (var l in MetalPaint.Wrap(MetalPaint.Face, Deck.PhotoPeople(p.People), 15, wide, 6)) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), l, 15, MetalPaint.InkDim); y += 20; }
            }
            y = Mathf.Min(Mathf.Max(y + 16, card.End.Y - 34), Size.Y - StripH - 40);
            KeyAt(new Rect2(x, y, 116, 32), "Go there", "Take the camera to where this was taken (Enter)", () => _a.GoWanted?.Invoke(p), true);
            KeyAt(new Rect2(x + 126, y, 36, 32), "‹", "Older (left arrow)", () => _a.Turn(-1), _a._at > 0);
            KeyAt(new Rect2(x + 168, y, 36, 32), "›", "Newer (right arrow)", () => _a.Turn(1), _a._at < ps.Count - 1);

            // the strip: the open one in the middle of it, as far as there are prints either side
            float top = Size.Y - StripH;
            DrawRect(new Rect2(0, top, Size.X, StripH), new Color(0, 0, 0, 0.35f));
            float step = ThumbW + Gap, all = ps.Count * step - Gap, left = all <= Size.X - 2 * pad ? (Size.X - all) / 2 : Mathf.Clamp(Size.X / 2 - (_a._at + 0.5f) * step, Size.X - pad - all, pad);
            for (int i = 0; i < ps.Count; i++)
            {
                var r = new Rect2(left + i * step, top + 10 - (i == _a._at ? 4 : 0), ThumbW, ThumbH);
                if (r.End.X < 0 || r.Position.X > Size.X) continue;
                bool over = r.HasPoint(_mouse);
                PrintPaint.Draw(this, r, _a._shelf.Small(_a._file(ps[i]), QueueRedraw), 4, 0, i == _a._at || over);
                if (i == _a._at) DrawRect(new Rect2(r.Position.X, r.End.Y + 4, ThumbW, 2), MetalPaint.Teal);
                else DrawRect(r, new Color(0, 0, 0, over ? 0.05f : 0.3f));
                int at = i;
                _spots.Add((r, () => _a.Turn(at - _a._at), ps[i].Title + " · " + ps[i].When));
            }
        }

        void Centre(string t, int size, Color ink, float y) => MetalPaint.Text(this, MetalPaint.Face, new Vector2((Size.X - MetalPaint.Width(MetalPaint.Face, t, size)) / 2, y), t, size, ink);

        void KeyAt(Rect2 r, string t, string tip, Action does, bool can)
        {
            MetalPaint.Key(this, r, false, can && r.HasPoint(_mouse), !can);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(r.Position.X + (r.Size.X - MetalPaint.Width(MetalPaint.Bold, t, 15)) / 2, r.Position.Y + 21), t, 15, can ? MetalPaint.Ink : MetalPaint.InkFaint);
            if (can) _spots.Add((r, does, tip));
        }
    }
}

/// <summary>
/// A new print, as it comes out of the camera: slides in at the left under the top strip, a little askew, white at first while it develops, and
/// goes by itself. A click opens the album at it.
/// </summary>
public sealed partial class PrintCard : Control
{
    public event Action<Print>? Picked;
    readonly PrintShelf _shelf;
    Print? _print;
    string _file = "";
    double _age, _for;
    const float W = 252, H = 210, Edge = 9, Foot = 41;

    public PrintCard(PrintShelf shelf) { _shelf = shelf; }

    public override void _Ready()
    {
        Visible = false; MouseFilter = MouseFilterEnum.Stop; MouseDefaultCursorShape = CursorShape.PointingHand;
        Size = new Vector2(W, H); PivotOffset = Size / 2;
        TooltipText = "Open the album (F2)";
    }

    public void Show(Print p, string file, double seconds)
    {
        _print = p; _file = file; _age = 0; _for = seconds;
        Visible = true;
        Move();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        // it stays while the mouse is on it
        if (_age < _for - 1 || !GetGlobalRect().HasPoint(GetGlobalMousePosition())) _age += delta;
        if (_age >= _for) { Visible = false; return; }
        Move();
        QueueRedraw();
    }

    void Move()
    {
        float into = Mathf.SmoothStep(0, 1, (float)(_age / 0.45)), gone = Mathf.SmoothStep(0, 1, (float)((_age - (_for - 0.5)) / 0.5));
        Position = new Vector2(Mathf.Lerp(-W - 30, 22, into) - gone * (W + 60), 74);
        RotationDegrees = Mathf.Lerp(-9, -2.2f, into);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && _print != null) { AcceptEvent(); Visible = false; Picked?.Invoke(_print); }
    }

    public override void _Draw()
    {
        if (_print == null) return;
        var pic = PrintPaint.Draw(this, new Rect2(0, 0, W, H), _shelf.Small(_file, QueueRedraw), Edge, Foot);
        float white = 1 - Mathf.SmoothStep(0.35f, 1.5f, (float)_age);
        if (white > 0) DrawRect(pic, new Color(0.95f, 0.93f, 0.9f, white));
        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(Edge + 2, H - 27), MetalPaint.Fit(MetalPaint.Bold, _print.Title, 16, W - 2 * Edge - 4), 16, PrintPaint.Pen);
        MetalPaint.Text(this, MetalPaint.Face, new Vector2(Edge + 2, H - 10), _print.When, 13, PrintPaint.PenFaint);
    }
}

/// <summary>The best of the album on the end screen: a row of prints in the order they were taken.</summary>
public sealed partial class PrintRow : Control
{
    public event Action<Print>? Picked;
    readonly PrintShelf _shelf;
    IReadOnlyList<Print> _prints = Array.Empty<Print>();
    Func<Print, string> _file = p => p.File;
    const float H = 118, Edge = 5, Foot = 20, Gap = 14, W = (H - 2 * Edge - Foot) * 1.5f + 2 * Edge;
    public const int Most = 5;

    public PrintRow(PrintShelf shelf) { _shelf = shelf; }

    public void Show(IReadOnlyList<Print> prints, Func<Print, string> file)
    {
        // the ones most worth keeping, back in the order they happened
        _prints = prints.OrderByDescending(p => p.Keep).ThenByDescending(p => p.Sol).Take(Most).OrderBy(p => p.Sol).ToList();
        _file = file;
        Visible = _prints.Count > 0;
        CustomMinimumSize = new Vector2(_prints.Count * (W + Gap) - Gap, H + 8);
        MouseDefaultCursorShape = CursorShape.PointingHand;
        QueueRedraw();
    }

    Rect2 At(int i) => new(i * (W + Gap) + Mathf.Max(0, (Size.X - _prints.Count * (W + Gap) + Gap) / 2), 3, W, H);

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } b)
            for (int i = 0; i < _prints.Count; i++) if (At(i).HasPoint(b.Position)) { AcceptEvent(); Picked?.Invoke(_prints[i]); return; }
    }

    public override void _Draw()
    {
        for (int i = 0; i < _prints.Count; i++)
        {
            var r = At(i);
            PrintPaint.Draw(this, r, _shelf.Small(_file(_prints[i]), QueueRedraw), Edge, Foot);
            string when = _prints[i].When.Split('·')[0].Trim();
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(r.Position.X + Edge + 1, r.End.Y - 8), MetalPaint.Fit(MetalPaint.Face, when, 13, W - 12), 13, PrintPaint.PenFaint);
        }
    }
}
