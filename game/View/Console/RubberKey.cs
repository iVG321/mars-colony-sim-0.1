namespace MarsColony.View;

/// <summary>A value on its way somewhere: it leaves with the speed it has and arrives at rest on time, so a change of mind halfway never jumps.</summary>
public struct Glide
{
    float _from, _to, _push, _t, _over;
    public float X { get; private set; }
    public readonly float To => _to;
    public readonly bool Moving => _t < _over;

    public void Snap(float x) { X = _from = _to = x; _push = _t = _over = 0; }

    /// <summary>Head for <paramref name="to"/>; the whole way takes <paramref name="seconds"/>, a part of it less.</summary>
    public void Go(float to, float seconds)
    {
        if (to == _to) return;
        float speed = 0, u = Moving ? _t / _over : 1;
        if (Moving) speed = ((6 * u * u - 6 * u) * (_from - _to) + (3 * u * u - 4 * u + 1) * _push) / _over;
        _from = X; _to = to; _t = 0;
        _over = seconds * Mathf.Clamp(Mathf.Abs(to - X), 0.45f, 1);
        _push = Mathf.Clamp(speed * _over, -3 * Mathf.Abs(to - X), 3 * Mathf.Abs(to - X));
    }

    public void Step(float dt)
    {
        if (!Moving) return;
        _t = Mathf.Min(_over, _t + dt);
        float u = _t / _over, h = u * u * (3 - 2 * u);
        X = _t >= _over ? _to : _from + (_to - _from) * h + _push * u * (1 - u) * (1 - u);
    }
}

/// <summary>
/// A matte rubber pad in a metal well, with a lamp round it. Any panel can use one: it fills its rectangle (the well), and whoever owns the metal
/// round it draws that (<see cref="MetalStrip"/> does, and lets the lamp spill onto it). A latching key goes down and stays down until it is let
/// up (<see cref="Latch"/>); any other goes down with the mouse and comes up again. It acts the moment it is pressed, the motion only follows,
/// on real time. It redraws only while something on it moves.
/// </summary>
public sealed partial class RubberKey : Button
{
    // the feel, in seconds: back up, the lamp swelling, the lamp cooling like a warm bulb, the flash at the lock
    const float UpS = 0.120f, SwellS = 0.085f, CoolS = 0.260f, HoverS = 0.09f, FlashInS = 0.016f, FlashOutS = 0.062f;

    /// <summary>The way down. The small switch in the sound (data/sounds.json) locks 0.012 to 0.045 s after the press: the pad is down as its last click falls.</summary>
    float DownS => Heavy ? 0.050f : 0.045f;

    /// <summary>The bigger, heavier kind: it sinks deeper and sounds lower.</summary>
    public bool Heavy { get; set; }
    public bool Latches { get; set; } = true;
    public string Word { get; private set; } = "";
    public string? Sign { get; private set; }
    public string? Count { get; private set; }
    /// <summary>A second, smaller line under the word, in <see cref="Print"/>.</summary>
    public string? Under { get; private set; }
    /// <summary>The lamp's colour.</summary>
    public Color Lamp { get; private set; } = MetalPaint.Amber;
    /// <summary>What the sign and the count are printed in while unlit; null: as the word.</summary>
    public Color? Print { get; private set; }
    /// <summary>The word is in <see cref="Print"/> too, not only what stands beside or under it.</summary>
    public bool PrintWord { get; set; }
    public int FontPx { get; set; } = 14;
    /// <summary>The size of the line under the word (0: a touch smaller than the word), and how far both lines stand above the middle, for something at the key's foot.</summary>
    public int UnderPx { get; set; }
    public float Lift { get; set; }
    public float SignPx { get; set; } = 18;     // 0: no room for one
    bool HasSign => Sign != null && SignPx > 0;
    /// <summary>From the word's sign to the word, and from the word to its count.</summary>
    public float Space { get; set; } = 7;
    /// <summary>How bright the lamp burns now, over 1 in its flash; the strip round the key asks to light its metal.</summary>
    public float Glow => Burn * (1 + 0.55f * _flash);
    public Color GlowInk => Burning;
    public event Action? GlowChanged;
    /// <summary>The keyboard's key for it, small and amber in the corner.</summary>
    public string Letter { get => _letter; set { if (_letter == value) return; _letter = value; QueueRedraw(); } }
    string _letter = "";
    /// <summary>A right click on it sets it going by itself: a small mark in its other corner, dim while it only can, lit while it does. Null: it can't.</summary>
    public bool? Auto { get => _auto; set { if (_auto == value) return; _auto = value; QueueRedraw(); } }
    bool? _auto;
    /// <summary>An arrow that goes round, the same on every key.</summary>
    void DrawAuto(Vector2 mid, bool on)
    {
        const float r = 4.2f;
        var ink = on ? MetalPaint.Amber : MetalPaint.InkDim with { A = 0.62f };
        if (on) DrawCircle(mid, r + 3.5f, MetalPaint.Amber with { A = 0.22f });
        DrawArc(mid, r, -0.35f * Mathf.Pi, 1.25f * Mathf.Pi, 20, ink, on ? 2.0f : 1.6f, antialiased: true);
        var tip = mid + r * Vector2.FromAngle(-0.35f * Mathf.Pi);   // its head, back towards where it began
        DrawColoredPolygon(new[] { tip + new Vector2(-3.8f, -0.4f), tip + new Vector2(1.4f, -3.2f), tip + new Vector2(1.6f, 2.8f) }, ink);
    }
    /// <summary>Both lines of a two-line word in one size (a key of the pad: "SWITCH / OFF").</summary>
    public bool Even { get; set; }
    /// <summary>The word stands in the middle whatever is in the corner: keys side by side keep one line.</summary>
    public bool LetterBeside { get; init; }
    /// <summary>The lamp burns with the key up: the one thing to press now, or something that is on.</summary>
    public bool Lit
    {
        get => _lit;
        set
        {
            if (_lit == value) return;
            _lit = value;
            if (!IsVisibleInTree()) { if (!_down) { _lamp.Snap(value ? 1 : 0); _warm = 0; QueueRedraw(); GlowChanged?.Invoke(); } }
            else if (!_down) Wake(ref _lamp, value ? 1 : 0, value ? SwellS * 2 : CoolS);
        }
    }
    bool _lit;
    /// <summary>A card on the key: a picture at the left, the name on up to two lines beside it, its state under that.
    /// Dim: it cannot be used yet. Tick: a small green tick on the picture, it stands already.</summary>
    public sealed record Face(Texture2D? Picture, string State, Color StateInk, bool Locked, bool Dim = false, bool Tick = false, Action<CanvasItem, Rect2>? Drawn = null);
    public Face? Card { get => _card; set { if (_card == value) return; _card = value; QueueRedraw(); } }
    Face? _card;

    /// <summary>What is pressed into the rubber in place of a word: (on, the pad, how far it is down, the print's colour).</summary>
    public Action<RubberKey, Rect2, float, Color>? Art { get => _art; set { _art = value; QueueRedraw(); } }
    Action<RubberKey, Rect2, float, Color>? _art;
    /// <summary>A small screen in the well in place of the pad: (on, the well, how far it is pressed, how far the mouse is on it).</summary>
    public Action<RubberKey, Rect2, float, float>? Screen { get => _screen; set { _screen = value; QueueRedraw(); } }
    Action<RubberKey, Rect2, float, float>? _screen;
    /// <summary>The right button on it.</summary>
    public event Action? RightPressed;

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } || RightPressed == null) return;
        AcceptEvent();
        Thunk(0.6f);
        RightPressed();
    }

    Glide _sink, _lamp, _hover;
    float _warm;               // how red the bulb goes as it dims: eased in and out, a key caught halfway keeps its colour
    float _spark, _flash;      // the flash: a spark struck at the lock, and the lamp following it
    bool _down, _primed;

    public RubberKey()
    {
        FocusMode = FocusModeEnum.None;
        ActionMode = ActionModeEnum.Press;
        ProcessMode = ProcessModeEnum.Always;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        ClipText = true;
        foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        SetProcess(false);
        MouseEntered += () => Wake(ref _hover, 1, HoverS);
        MouseExited += () => Wake(ref _hover, 0, HoverS * 2);
        Pressed += () => { if (!Latches) Down(true); };
    }

    public void Show(string word, string? sign, string? count, Color lamp, Color? print, string tip, string? under = null)
    {
        if (under == Under && word == Word && sign == Sign && count == Count && lamp == Lamp && print == Print && tip == TooltipText) return;
        (Word, Sign, Count, Lamp, Print, TooltipText, Under) = (word, sign, count, lamp, print, tip, under);
        QueueRedraw();
    }

    /// <summary>What it needs beside the rubber's own edges to show all it says.</summary>
    public float Inner => (HasSign ? SignPx + Space : 0) + Mathf.Max(MetalPaint.Width(MetalPaint.Bold, Word, FontPx), Under == null ? 0 : MetalPaint.Width(MetalPaint.Bold, Under, FontPx - 1)) + (Count != null ? Space + 2 + CountW : 0);
    float CountW => MetalPaint.Width(MetalPaint.Bold, Count!, FontPx);

    /// <summary>Down for good, or let up again. <paramref name="heard"/>: the player did this, so it thunks.</summary>
    public void Latch(bool down, bool heard)
    {
        if (!_primed || !IsVisibleInTree())
        {
            // nobody saw it move
            if (_primed && down == _down) return;
            _primed = true; _down = down; _spark = _flash = 0;
            _sink.Snap(down ? 1 : 0); _lamp.Snap(down || _lit ? 1 : 0);
            QueueRedraw(); GlowChanged?.Invoke();
            if (down && heard) Thunk(1);
            return;
        }
        if (down == _down) { if (down && heard) Thunk(0.4f); return; }     // it is down already: the finger only meets rubber
        if (down) { Down(heard); return; }
        Up();
    }

    void Down(bool heard)
    {
        _primed = true; _down = true;
        Wake(ref _sink, 1, DownS);
        if (heard) Thunk(1);
    }

    void Up()
    {
        _down = false; _spark = 0;
        Wake(ref _sink, 0, UpS);
        Wake(ref _lamp, _lit ? 1 : 0, CoolS);
    }

    void Thunk(float gain) => SoundDesk.Current?.Ui(Heavy ? "key_heavy" : "key_light", gain);

    void Wake(ref Glide g, float to, float seconds)
    {
        g.Go(to, seconds);
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.034f);     // a frame that hung must not swallow the motion
        bool falling = _sink.Moving && _down;
        float glow = Glow;
        _sink.Step(dt); _lamp.Step(dt); _hover.Step(dt);
        if (_down && _sink.X > 0.5f) _lamp.Go(1, SwellS);     // the contact closes on the way down
        if (falling && !_sink.Moving) _spark = 1;              // locked
        _flash += (_spark - _flash) * (1 - Mathf.Exp(-dt / FlashInS));
        _spark *= Mathf.Exp(-dt / FlashOutS);
        _warm = Mathf.MoveToward(_warm, _down || _lit ? 0 : 0.45f, dt / 0.15f);
        if (_spark < 0.004f && _flash < 0.004f) _spark = _flash = 0;
        if (_down && !Latches && !_sink.Moving && !IsPressed()) Up();
        QueueRedraw();
        if (glow != Glow) GlowChanged?.Invoke();
        if (!_sink.Moving && !_lamp.Moving && !_hover.Moving && _spark == 0 && _flash == 0 && (Latches || !_down)) SetProcess(false);
    }

    float Burn => Mathf.Pow(Mathf.Max(0, _lamp.X), 1.7f);
    /// <summary>The lamp's colour now: a bulb going out turns redder before it is gone.</summary>
    Color Burning
    {
        get
        {
            float warm = _warm * (1 - _lamp.X);
            return new Color(Lamp.R, Lamp.G * (1 - warm * 0.55f), Lamp.B * (1 - warm)).Lerp(Colors.White, 0.35f * _flash);
        }
    }

    public override void _Draw()
    {
        var well = new Rect2(Vector2.Zero, Size);
        float s = Mathf.Clamp(_sink.X, 0, 1), burn = Burn, travel = Heavy ? 3 : 2, h = _hover.X;
        var glow = Burning;
        DrawRect(well, new Color(0.012f, 0.012f, 0.014f));
        if (_screen is { } screen) { screen(this, well, s, h); return; }
        // the lamp sits at the bottom of the well: its light stands in the gap round the pad
        if (burn > 0.01f)
        {
            RubberPaint.Ring(this, well, glow with { A = Mathf.Min(1, burn) });
            if (_flash > 0.01f) RubberPaint.Ring(this, well, Colors.White with { A = 0.5f * _flash * burn });
        }
        // up, the pad stands proud on its own thickness and throws a shadow below; down, it is level with the metal and the shadow has closed
        float gap = Heavy ? 3 : 2.5f;
        var pad = new Rect2(gap, gap - 1.5f + s * (travel - 0.5f), well.Size.X - 2 * gap, well.Size.Y - 2 * gap + 1.5f - travel + 0.5f);
        if (s < 1)
        {
            RubberPaint.Pad(this, new Rect2(pad.Position + new Vector2(-1, (1 - s) * (travel + 1)), pad.Size + new Vector2(2, 1)), new Color(0, 0, 0, 0.75f * (1 - s)));
            RubberPaint.Pad(this, new Rect2(pad.Position + new Vector2(0, (1 - s) * travel), pad.Size), new Color(0.58f, 0.57f, 0.56f));
        }
        var face = new Color(1, 1, 1).Darkened(0.10f * s).Lerp(new Color(1.28f, 1.27f, 1.25f), h * (1 - burn));
        face = face.Lerp(new Color(0.75f + 1.15f * glow.R, 0.75f + 1.15f * glow.G, 0.75f + 1.15f * glow.B), 0.62f * Mathf.Min(1.5f, burn * (1 + 0.5f * _flash)));
        RubberPaint.Pad(this, pad, face with { A = 1 });
        RubberPaint.Grain(this, pad.Grow(-2));
        if (burn > 0.01f) RubberPaint.Inside(this, pad, glow with { A = Mathf.Min(1, burn * (0.30f + 0.3f * _flash)) });

        // what is printed on it moves with it; at rest it stands on whole pixels
        float down = s * travel - (travel - 1), mid = well.Size.Y / 2 + (s is 0 or 1 ? Mathf.Round(down) : down);
        var rest = new Color(0.80f, 0.775f, 0.74f).Lerp(Colors.White, 0.35f * h);
        var lit = glow.Lerp(Colors.White, 0.42f + 0.3f * _flash);
        float on = Mathf.Min(1, burn);
        if (PrintWord && Print is { } all) rest = all.Lerp(Colors.White, 0.25f * h);
        if (Disabled) rest = rest with { A = 0.45f };
        if (_art is { } art) { art(this, pad, down - 1, rest.Lerp(lit, on)); return; }
        if (_card is { } card) { DrawCard(card, pad, down - 1, rest.Lerp(lit, on)); return; }
        if (_auto is { } auto) DrawAuto(new Vector2(pad.Position.X + 10, pad.Position.Y + 10), auto);
        if (_letter.Length > 0)
        {
            int px = Math.Max(9, FontPx - 2);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(pad.End.X - 5 - MetalPaint.Width(MetalPaint.Bold, _letter, px), pad.Position.Y + px + 1), _letter, px, MetalPaint.Amber with { A = Disabled ? 0.35f : 0.9f });
            if (!LetterBeside) mid += Mathf.Round(Mathf.Min(px * 0.55f, well.Size.Y * 0.14f));
        }
        float x = Mathf.Round((well.Size.X - Inner) / 2);
        if (_auto != null && Under == null) x = Mathf.Round(Mathf.Max(x, Mathf.Min(pad.Position.X + 21, pad.End.X - Inner - 4)));   // a word in one line stands clear of the mark
        if (HasSign)
        {
            Signs.Draw(this, Sign!, new Vector2(x, SignTop(mid)), SignPx, (Print is { } p ? p.Lerp(Colors.White, 0.2f * h) : rest).Lerp(lit, on));
            x += SignPx + Space;
        }
        if (Under != null)
        {
            // two lines, in the middle, cut to the pad if they must be
            float most = well.Size.X - (Even ? 8 : 12), first = mid - 1 - Lift, second = mid + (UnderPx > 0 ? UnderPx + 3 : FontPx) + 0.5f - Lift;
            int px2 = UnderPx > 0 ? UnderPx : Even ? FontPx : FontPx - 1;
            // two lines of one size stand as far from the pad's top as from its foot; under a letter in the corner they keep clear of it
            if (UnderPx == 0 && _letter.Length == 0) { first = mid + (FontPx * CapHigh - FontPx - 1.5f) / 2 - Lift; second = first + FontPx + 1.5f; }
            if (s is 0 or 1) (first, second) = (Mathf.Round(first), Mathf.Round(second));
            foreach (var (text, size, y, ink) in new[] { (Word, FontPx, first, rest), (Under, px2, second, Print ?? rest) })
            {
                string t = MetalPaint.Fit(MetalPaint.Bold, text, size, most);
                MetalPaint.Text(this, MetalPaint.Bold, new Vector2(Mathf.Round((well.Size.X - MetalPaint.Width(MetalPaint.Bold, t, size)) / 2), y), t, size, ink.Lerp(lit, on));
            }
            return;
        }
        float line = mid + FontPx * CapHigh / 2;
        if (s is 0 or 1) line = Mathf.Round(line);
        float after = MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, line), Word, FontPx, rest.Lerp(lit, on));
        if (Count != null)
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(after + Space + 2, line), Count, FontPx, (Print is { } q ? Count == "0" ? q.Lerp(new Color(0.4f, 0.4f, 0.4f), 0.4f) : q : rest).Lerp(lit, on));
        float SignTop(float m) => s is 0 or 1 ? Mathf.Round(m - SignPx / 2) : m - SignPx / 2;
    }

    /// <summary>How high a capital letter stands, of the letters' size.</summary>
    const float CapHigh = 0.71f;
    /// <summary>The biggest letters two lines of which stand on a key this high.</summary>
    public static int TwoLines(float high) => Math.Max(9, (int)((high - 8.5f) / (1 + CapHigh)));

    /// <summary>A key's word as it is cut in: whole, or its two halves on two lines where it is too wide, cut where they are most alike, in letters that fit.</summary>
    public static (string Word, string? Under, int Px) Cut(string word, int px, float room)
    {
        int at = word.IndexOf(' ');
        for (int next = at; next >= 0; next = word.IndexOf(' ', next + 1))
            if (Math.Max(next, word.Length - next) < Math.Max(at, word.Length - at)) at = next;
        if (at < 0 || MetalPaint.Width(MetalPaint.Bold, word, px) <= room) return (word, null, MetalPaint.FitSize(MetalPaint.Bold, word, px, 8, room));
        string first = word[..at], rest = word[(at + 1)..];
        return (first, rest, Math.Min(MetalPaint.FitSize(MetalPaint.Bold, first, px, 8, room), MetalPaint.FitSize(MetalPaint.Bold, rest, px, 8, room)));
    }

    void DrawCard(Face card, Rect2 pad, float down, Color ink)
    {
        // the name comes first: on a high key the picture takes no more of the width, and stands as far from the side as from top and foot
        float pic = Mathf.Round(Mathf.Min(pad.Size.Y - 2 * Mathf.Clamp(pad.Size.Y * 0.09f, 4, 8), pad.Size.X * 0.4f)), edge = Mathf.Round((pad.Size.Y - pic) / 2);
        var well = new Rect2(new Vector2(pad.Position.X + edge, pad.Position.Y + edge).Round(), new Vector2(pic, pic).Round());
        DrawRect(well.Grow(1), new Color(0, 0, 0, 0.55f));
        if (card.Picture is { } tex) DrawTextureRect(tex, well, false, card.Locked || card.Dim ? new Color(0.5f, 0.5f, 0.55f, 0.7f) : Colors.White);
        card.Drawn?.Invoke(this, well);
        if (card.Tick) MetalPaint.Tick(this, new Vector2(well.End.X - 9, well.End.Y - 9));
        float x = well.End.X + 8, room = pad.End.X - x - 4;
        int name = MetalPaint.Wrap(MetalPaint.Bold, Word, FontPx, room, 9).Count > 2 ? FontPx - 1 : FontPx, small = FontPx - 1;
        var lines = MetalPaint.Wrap(MetalPaint.Bold, Word, name, room, 2);
        // a name of one line leaves room for two of the state
        var says = MetalPaint.Wrap(MetalPaint.Bold, card.State, small, room - (card.Locked ? 13 : 0), Math.Max(pad.Size.Y >= 2 * (name + 3) + 2 * (small + 1) + 8 ? 2 : 1, 3 - lines.Count));
        float pitch = name + 3, high = lines.Count * pitch + says.Count * (small + 1), y = Mathf.Round(pad.Position.Y + (pad.Size.Y - high) / 2 + name - 1);
        foreach (var line in lines) { MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, y), line, name, card.Locked || card.Dim ? ink with { A = 0.6f } : ink); y += pitch; }
        if (card.Locked) { MetalPaint.Padlock(this, new Vector2(x + 4, y - 5), card.StateInk); x += 13; }
        foreach (var line in says) { MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, y), line, small, card.StateInk); y += small + 1; }
    }
}

/// <summary>The rubber and the light: a few small textures, made once, stretched over their middle only, so edges and corners stay as they are.</summary>
public static class RubberPaint
{
    static StyleBoxTexture? _pad, _ring, _spill, _inside;
    static ImageTexture? _grain;

    /// <summary>How far a lamp's light reaches past the well.</summary>
    public const int Reach = 15;

    /// <summary>A nine-patch from a picture of (how deep inside the rounded edge, how far down): positive inside.</summary>
    static StyleBoxTexture Make(int margin, float outside, float corner, Func<float, float, Color> ink)
    {
        int n = margin * 2 + 4;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        float half = n / 2f - outside;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - n / 2f) - half + corner, qy = Mathf.Abs(y + 0.5f - n / 2f) - half + corner;
                float d = -(new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).Length() + Mathf.Min(Mathf.Max(qx, qy), 0) - corner);
                img.SetPixel(x, y, ink(d, (y + 0.5f) / n));
            }
        var box = new StyleBoxTexture { Texture = ImageTexture.CreateFromImage(img) };
        box.SetTextureMarginAll(margin);
        return box;
    }

    static void Draw(CanvasItem ci, StyleBoxTexture box, Rect2 r, Color ink)
    {
        box.ModulateColor = ink;
        ci.DrawStyleBox(box, r);
    }

    /// <summary>The pad: charcoal, its rim rounded off, catching a little light above.</summary>
    public static void Pad(CanvasItem ci, Rect2 r, Color ink) => Draw(ci, _pad ??= Make(8, 0, 3.2f, (d, down) =>
    {
        float rim = Mathf.Clamp(1 - Mathf.Abs(d - 1.2f) / 1.3f, 0, 1), v = 0.178f - 0.022f * down + rim * Mathf.Lerp(0.115f, 0.02f, down);
        return new Color(v, v * 0.985f, v * 0.965f, Mathf.Clamp(d + 0.5f, 0, 1));
    }), r, ink);

    /// <summary>The line of light in the gap round the pad, and its soft inner glow.</summary>
    public static void Ring(CanvasItem ci, Rect2 r, Color ink) => Draw(ci, _ring ??= Make(9, 0, 2.5f, (d, _) =>
        new Color(1, 1, 1, Mathf.Clamp(Mathf.Clamp(1.4f - Mathf.Abs(d - 1.3f), 0, 1) + 0.4f * Mathf.Exp(-Mathf.Max(0, d - 1.5f) / 2), 0, 1))), r, ink);

    /// <summary>Lamp light falling on the pad from its rim inward.</summary>
    public static void Inside(CanvasItem ci, Rect2 r, Color ink) => Draw(ci, _inside ??= Make(9, 0, 3.2f, (d, _) =>
        new Color(1, 1, 1, Mathf.Clamp(d + 0.5f, 0, 1) * Mathf.Exp(-Mathf.Max(0, d) / 3.2f))), r, ink);

    /// <summary>What the lamp throws on the metal round a well, for a layer that adds light. The well itself stays clear.</summary>
    public static void Spill(CanvasItem ci, Rect2 well, Color ink) => Draw(ci, _spill ??= Make(Reach + 9, Reach, 3, (d, _) =>
        d >= 0 ? new Color(1, 1, 1, 0) : new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp(1 + d / Reach, 0, 1), 2) * (0.55f + 0.45f * Mathf.Exp(d / 3)))), well.Grow(Reach), ink);

    /// <summary>A soft light all round something, for the meters: a box of its own, so a caller may keep its colour.</summary>
    public static StyleBoxTexture Soft() => Make(9, 5, 2, (d, _) => new Color(1, 1, 1, d >= 0 ? 1 : Mathf.Pow(Mathf.Clamp(1 + d / 5, 0, 1), 1.8f)));

    /// <summary>The fine tooth of rubber.</summary>
    public static void Grain(CanvasItem ci, Rect2 r)
    {
        if (_grain == null)
        {
            var img = Image.CreateEmpty(128, 64, false, Image.Format.Rgba8);
            var rnd = new Random(77);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 128; x++) { double v = rnd.NextDouble() - 0.5; img.SetPixel(x, y, v > 0 ? new Color(1, 1, 1, (float)v * 0.065f) : new Color(0, 0, 0, (float)-v * 0.17f)); }
            _grain = ImageTexture.CreateFromImage(img);
        }
        ci.DrawTextureRect(_grain, new Rect2(r.Position.Round(), r.Size.Round()), true);
    }
}
