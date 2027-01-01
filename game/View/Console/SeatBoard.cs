using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The Workers panel: a key for every place at a building. A free one is rubber with somebody pressed into it and an amber plus; a taken one is their face on a small
/// screen in the same metal, with a lamp under it for how they are getting on. A few places stand in one row with names, many in two rows of small ones.
/// Sizes are data (console.json "seats"). It draws only when something on it changes.
/// </summary>
public sealed partial class SeatBoard : Control
{
    /// <summary>A place was clicked: what it sends (Advice, DeckSeats.cs).</summary>
    public event Action<string>? Pressed;
    /// <summary>Somebody's picture.</summary>
    public Func<int, Texture2D?>? FaceOf { get; set; }

    sealed class Cell { public RubberKey Key = null!, Pin = null!; public Seat? Seat; public Texture2D? Face; }
    readonly List<Cell> _cells = new();
    readonly RubberKey _auto = new() { Latches = false };
    SeatPlan? _plan;
    string _head = "", _laid = "";
    float _nightX, _split;     // where the night's keys begin, and the line between them and the day's

    public SeatBoard()
    {
        MouseFilter = MouseFilterEnum.Pass;
        Visible = false;
        AddChild(_auto);
        _auto.Pressed += () => { if (_plan?.Auto is { } k) Pressed?.Invoke(k.Id); };
        Resized += () => { _laid = ""; Lay(); };
    }

    static readonly SeatLook L = ConsoleLook.Seats;
    static readonly CardLook G = ConsoleLook.Card;
    static float Head => G.First;

    /// <summary>How big one key is and how many stand side by side, by day and by night, in a panel this high and at most so wide.</summary>
    static (Vector2 Key, int Rows, int Day, int Night) Plan(SeatPlan p, float high, float most)
    {
        int rows = p.Small ? 2 : 1, day = (p.Day.Count + rows - 1) / rows, night = (p.Night.Count + rows - 1) / rows;
        float words = p.Small ? 0 : high < L.WordsFrom ? 16 : 31;
        float h = Mathf.Floor(Mathf.Min(L.MostHigh, (high - Head - words - 2 - (rows - 1) * L.Gap) / rows)), w = Mathf.Floor(h * (p.Small ? L.SmallShape : L.BigShape));
        if (!p.Small) w = Mathf.Max(w, L.NameWide);
        int across = day + night;
        float fits = Mathf.Floor((most + (day > 0 && night > 0 ? 2 * L.Gap - L.Between : L.Gap)) / Math.Max(1, across) - L.Gap);
        return (new Vector2(Mathf.Clamp(fits, L.LeastWide, w), h), rows, day, night);
    }

    static float WideOf(int across, float key) => across == 0 ? 0 : across * (key + L.Gap) - L.Gap;

    /// <summary>The width this many places want in a panel this high.</summary>
    public static float Want(SeatPlan p, float high)
    {
        var (key, _, day, night) = Plan(p, high, 9999);
        return Mathf.Max(p.Auto != null ? L.HeadWide : L.LoneWide, WideOf(day, key.X) + (day > 0 && night > 0 ? L.Between : 0) + WideOf(night, key.X));
    }

    public void Show(string head, SeatPlan plan)
    {
        var was = _plan;
        (_head, _plan) = (head, plan);
        Lay();
        var all = plan.Day.Concat(plan.Night).ToList();
        if (_cells.Count < all.Count) return;     // no room to lay them out yet
        for (int i = 0; i < all.Count; i++)
        {
            var (cell, seat) = (_cells[i], all[i]);
            var face = seat.Who >= 0 ? FaceOf?.Invoke(seat.Who) : null;
            if (cell.Seat == seat && cell.Face == face) continue;
            (cell.Seat, cell.Face) = (seat, face);
            cell.Key.TooltipText = MetalPaint.Tip(seat.Tip);
            bool shown = seat.Who >= 0 || seat.Picture.Length > 0;
            cell.Key.Disabled = seat.Click.Length == 0;     // the robot: nothing to press
            cell.Key.MouseDefaultCursorShape = seat.Click.Length == 0 ? CursorShape.Arrow : CursorShape.PointingHand;
            cell.Key.Screen = shown ? (on, well, s, h) => Portrait(on, well, s, h, seat, face) : null;
            cell.Pin.Visible = seat.Pick.Length > 0;
            cell.Pin.TooltipText = "Give this place to somebody for good";
            cell.Key.Art = shown ? null : (on, pad, down, _) => Free(on, pad, down, seat);
            QueueRedraw();
        }
        if (plan.Auto is { } a) { _auto.Show(a.Label, null, null, MetalPaint.Amber, null, MetalPaint.Tip(a.Tip)); _auto.Lit = a.Lit; }
        if (was?.Count != plan.Count || was.NightCount != plan.NightCount) QueueRedraw();
    }

    void Lay()
    {
        if (_plan is not { } p || Size.X < 20) return;
        string laid = $"{Size}|{p.Day.Count}|{p.Night.Count}|{p.Auto != null}|{_head}";
        if (laid == _laid) return;
        _laid = laid;
        int n = p.Day.Count + p.Night.Count;
        while (_cells.Count < n)
        {
            var cell = new Cell { Key = new RubberKey { Latches = false }, Pin = new RubberKey { Latches = false, Visible = false } };
            cell.Pin.Art = (on, pad, down, _) => Plus(on, pad.GetCenter() + new Vector2(0, down * 0.5f), pad.Size.X * 0.30f, Mathf.Max(2, pad.Size.X * 0.13f));
            cell.Pin.Pressed += () => { if (cell.Seat is { Pick.Length: > 0 } s) Pressed?.Invoke(s.Pick); };
            cell.Key.Pressed += () => { if (cell.Seat is { Click.Length: > 0 } s) Pressed?.Invoke(s.Click); };
            cell.Key.RightPressed += () => { if (cell.Seat is { Right.Length: > 0 } s) Pressed?.Invoke(s.Right); };
            _cells.Add(cell);
            AddChild(cell.Key);
            AddChild(cell.Pin);
        }
        var (key, rows, day, night) = Plan(p, Size.Y, Size.X);
        // the first key stands under the title's first letter and the last one ends where the panel does: the day's from the left, the night's to the right, the line in the middle
        // between them. With one of the two only, its keys share the whole width
        bool both = day > 0 && night > 0;
        int alone = both ? 0 : day + night;
        if (!both) key.X = Mathf.Min(Mathf.Floor((Size.X + L.Gap) / alone - L.Gap), Mathf.Max(key.X, Mathf.Min(L.LoneWide, key.Y)));
        float dayEnd = WideOf(day, key.X);
        _nightX = both ? Size.X - WideOf(night, key.X) : 0;
        _split = both ? Mathf.Floor((dayEnd + _nightX) / 2) : -1;
        float X(int at) => !both ? alone == 1 ? Mathf.Floor((Size.X - key.X) / 2) : Mathf.Round(at * (Size.X - key.X) / (alone - 1)) : at * (key.X + L.Gap);
        for (int i = 0; i < _cells.Count; i++)
        {
            var k = _cells[i].Key;
            k.Visible = i < n;
            if (i >= n) { _cells[i].Seat = null; _cells[i].Pin.Visible = false; continue; }
            bool late = i >= p.Day.Count;
            int at = late ? i - p.Day.Count : i, across = Math.Max(1, late ? night : day);
            var cell = new Rect2((late ? _nightX : 0) + X(at % across), Head + at / across * (key.Y + L.Gap), key.X, key.Y);
            var well = cell.Grow(-L.Frame);
            (k.Position, k.Size) = (well.Position, well.Size);
            // the small key that gives an open place to somebody: in the picture's lower corner, over the lamp
            float side = Mathf.Round(Mathf.Clamp(well.Size.X * 0.34f, 13, 24));
            (_cells[i].Pin.Position, _cells[i].Pin.Size) = (well.End - new Vector2(side + 2, side + 9), new Vector2(side, side));
        }
        _auto.Visible = p.Auto != null;
        _auto.FontPx = 10;
        // it ends where the last key under it does: the panel's, or the day's where the night has a title of its own
        float auto = Size.X < L.HeadWide ? 32 : 38, end = NightTitled(p, dayEnd) ? dayEnd : Size.X;
        (_auto.Position, _auto.Size) = (new Vector2(end - 1 - auto, 1), new Vector2(auto, 14));
        _titled = NightTitled(p, dayEnd);
        QueueRedraw();
    }

    public float Worn { get => _worn; set { if (_worn == value) return; _worn = value; QueueRedraw(); } }
    float _worn = 1;

    bool _titled;
    static bool NightTitled(SeatPlan p, float dayEnd) => p.Small && p.Night.Count > 0 && dayEnd >= L.HeadWide;

    public override void _Draw()
    {
        if (_plan is not { } p) return;
        // the title never runs under the AUTO key: beside a shop's five tiles there is room for a short word only, and none for the count
        float till = _auto.Visible ? _auto.Position.X - 4 : Size.X;
        string head = MetalPaint.Width(MetalPaint.Caps, _head, 10) <= till ? _head : "CREW";
        float x = MetalPaint.Text(this, MetalPaint.Caps, new Vector2(0, G.Title), head, MetalPaint.FitSize(MetalPaint.Caps, head, 11, 9, till), MetalPaint.InkFaint);
        if (x + 7 + MetalPaint.Width(MetalPaint.Bold, p.Count, 13) <= till) MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + 7, G.Title), p.Count, 13, MetalPaint.Ink);
        if (p.Night.Count > 0)
        {
            if (_split >= 0) DrawRect(new Rect2(_split, Head, 1, Size.Y - Head), new Color(1, 1, 1, 0.10f));
            if (_titled)
            {
                float room = Size.X - _nightX;
                string says = p.NightCount.Length > 0 ? p.NightCount : "off", word = MetalPaint.Width(MetalPaint.Caps, "NIGHT SHIFT", 11) + 8 + MetalPaint.Width(MetalPaint.Bold, says, 13) <= room ? "NIGHT SHIFT" : "NIGHT";
                float end = MetalPaint.Text(this, MetalPaint.Caps, new Vector2(_nightX, G.Title), word, 11, MetalPaint.InkFaint);
                MetalPaint.Text(this, MetalPaint.Bold, new Vector2(end + 7, G.Title), says, 13, MetalPaint.Ink);
            }
        }
        foreach (var c in _cells)
        {
            if (c.Seat is not { } seat || !c.Key.Visible) continue;
            var well = new Rect2(c.Key.Position, c.Key.Size);
            var cell = well.Grow(L.Frame);
            DrawRect(cell.Grow(0.5f), new Color(0.02f, 0.02f, 0.02f, 0.85f));
            WornMetal.Plate(this, MetalPaint.Chamfer(cell, 3), new Color(0.62f, 0.605f, 0.585f), new Vector2(700, 12), 0.8f, _worn);
            DrawRect(well.Grow(1), new Color(0.03f, 0.03f, 0.03f));
            if (p.Small) continue;
            float wide = cell.Size.X, mid = cell.GetCenter().X, y = cell.End.Y + 13;
            void Say(string text, Font font, int px, float line, Color ink)
            {
                px = MetalPaint.FitSize(font, text, px, 9, wide);
                text = MetalPaint.Fit(font, text, px, wide);
                MetalPaint.Text(this, font, new Vector2(Mathf.Max(0, Mathf.Round(mid - MetalPaint.Width(font, text, px) / 2)), line), text, px, ink);
            }
            bool free = seat.State is SeatIs.Free && !seat.Moon;
            string name = seat.Moon && MetalPaint.Width(MetalPaint.Bold, seat.Name, 9) > wide ? seat.Name.Split(' ')[0] : seat.Name;
            Say(name, MetalPaint.Bold, 13, y, free ? MetalPaint.Amber : seat.Who >= 0 || seat.Picture.Length > 0 ? MetalPaint.Ink : MetalPaint.InkDim);
            if (seat.Word.Length > 0 && seat.Word != "working" && y + 14 <= Size.Y) Say(seat.Word, MetalPaint.Face, 12, y + 14, seat.Who >= 0 || seat.Picture.Length > 0 ? Lamp(seat.State).Lerp(Colors.White, 0.25f) : MetalPaint.InkDim);
        }
        if (_auto.Visible) DrawRect(new Rect2(_auto.Position, _auto.Size).Grow(1), new Color(0.40f, 0.39f, 0.37f));
    }

    static Color Lamp(SeatIs s) => s switch { SeatIs.Working => L.Working, SeatIs.Coming => L.Coming, SeatIs.Asleep => L.Asleep, _ => L.Break };

    /// <summary>Their face on a small old screen, the lamp of how they are under it. It gives a little when it is pressed.</summary>
    static void Portrait(RubberKey on, Rect2 well, float s, float hover, Seat seat, Texture2D? face)
    {
        var glass = new Rect2(well.Position + new Vector2(1.5f, 1.5f + s), well.Size - new Vector2(3, 3));
        float lampH = Mathf.Clamp(glass.Size.Y * 0.06f, 3.4f, 5.5f);
        var pic = new Rect2(glass.Position, glass.Size - new Vector2(0, lampH + 3));
        var tint = seat.State switch { SeatIs.Asleep => L.AsleepTint, SeatIs.Break => new Color(0.70f, 0.72f, 0.76f), _ => Colors.White };
        tint = tint.Lerp(Colors.White, 0.18f * hover).Darkened(0.15f * s);
        if (face != null)
        {
            // the middle of the picture, as much of it as the glass has the shape for
            var ts = face.GetSize();
            float shape = pic.Size.X / pic.Size.Y, w = shape < 1 ? ts.X * shape : ts.X, h = shape < 1 ? ts.Y : ts.Y / shape;
            on.DrawTextureRectRegion(face, pic, new Rect2((ts.X - w) / 2, 0, w, h), tint with { A = 1 });
        }
        else if (seat.Picture.Length > 0)
        {
            on.DrawRect(pic, ConsoleLook.Items.Screen);
            float side = Mathf.Min(pic.Size.X, pic.Size.Y);
            ItemPics.Draw(on, new Rect2((pic.GetCenter() - new Vector2(side, side) / 2).Round(), new Vector2(side, side)), seat.Picture, seat.Name, tint);
        }
        else Somebody(on, pic, new Color(0.35f, 0.40f, 0.45f));
        for (float y = Mathf.Round(pic.Position.Y); y < pic.End.Y; y += 3) on.DrawRect(new Rect2(pic.Position.X, y, pic.Size.X, 1), new Color(0, 0, 0, 0.13f));
        for (int i = 0; i < 3; i++) on.DrawRect(new Rect2(pic.Position.X, pic.Position.Y + i, pic.Size.X, 1), new Color(0, 0, 0, 0.45f - 0.14f * i));
        on.DrawRect(pic.Grow(-0.5f), new Color(1, 1, 1, 0.10f + 0.25f * hover), false, 1);
        LampPaint.Lit(on, new Rect2(glass.Position.X + 2, glass.End.Y - lampH - 0.5f, glass.Size.X - 4, lampH), Lamp(seat.State), 1);
        if (seat.Shift.Length > 0) Band(on, pic, seat.Shift);
    }

    /// <summary>Which shift the place is of, on a dark band over the head.</summary>
    static void Band(CanvasItem on, Rect2 r, string word)
    {
        int px = r.Size.X < 44 ? 8 : 10;
        on.DrawRect(new Rect2(r.Position, new Vector2(r.Size.X, px + 4)), new Color(0, 0, 0, 0.62f));
        MetalPaint.Text(on, MetalPaint.Caps, new Vector2(Mathf.Round(r.GetCenter().X - MetalPaint.Width(MetalPaint.Caps, word, px) / 2), r.Position.Y + px + 1), word, px, word == "NIGHT" ? L.MoonInk : MetalPaint.Amber);
    }

    /// <summary>A click on the words under a face or a free place: what the place itself is asked for.</summary>
    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } mb || mb.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
        foreach (var c in _cells)
        {
            if (c.Seat is not { } seat || !c.Key.Visible || !new Rect2(c.Key.Position.X - L.Frame, c.Key.Position.Y + c.Key.Size.Y, c.Key.Size.X + 2 * L.Frame, 34).HasPoint(mb.Position)) continue;
            string id = mb.ButtonIndex == MouseButton.Right ? seat.Right : seat.Pick.Length > 0 ? seat.Pick : seat.Click;
            if (id.Length == 0) return;
            AcceptEvent();
            Pressed?.Invoke(id);
            return;
        }
    }

    /// <summary>A free place: somebody pressed into the rubber, and what a click does.</summary>
    static void Free(RubberKey on, Rect2 pad, float down, Seat seat)
    {
        var r = new Rect2(pad.Position + new Vector2(0, Mathf.Max(0, down) * 0.5f), pad.Size);
        bool closed = seat.State == SeatIs.Closed;
        if (seat.Moon && !closed && r.Size.Y >= 56)
        {
            // the night shift is a switch: the moon over it, its lamp burns while one is on
            float high = Mathf.Round(r.Size.Y * 0.52f), wide = Mathf.Round(Mathf.Min(r.Size.X * 0.5f, high * 0.62f)), top = Mathf.Round(r.Position.Y + r.Size.Y * 0.37f);
            Moon(on, new Vector2(Mathf.Round(r.GetCenter().X), Mathf.Round(r.Position.Y + r.Size.Y * 0.20f)), r.Size.Y * 0.115f);
            SwitchPaint.Toggle(on, new Rect2(Mathf.Round(r.GetCenter().X - wide / 2), top, wide, high), seat.Word != "off", 0, false);
            return;
        }
        Somebody(on, new Rect2(r.Position + new Vector2(0, 0.8f), r.Size), new Color(1, 1, 1, closed ? 0.05f : 0.10f));     // the light on the lower edge of the hollow
        Somebody(on, r, new Color(0.045f, 0.045f, 0.045f, closed ? 0.7f : 0.95f));
        var mid = r.GetCenter() + new Vector2(0, r.Size.Y * 0.05f);
        float size = Mathf.Min(r.Size.X, r.Size.Y) * 0.17f;
        if (closed) on.DrawLine(new Vector2(r.Position.X + r.Size.X * 0.2f, r.End.Y - r.Size.Y * 0.16f), new Vector2(r.End.X - r.Size.X * 0.2f, r.Position.Y + r.Size.Y * 0.16f), new Color(0.66f, 0.49f, 0.24f), 2.4f, true);
        else if (seat.Moon) Moon(on, mid, size * 1.1f);
        else Plus(on, mid, size, Mathf.Max(2.4f, size * 0.36f));
        if (seat.Shift.Length > 0 && !closed) Band(on, r, seat.Shift);
    }

    /// <summary>The picture on the key that leaves it to the colony.</summary>
    internal static readonly Action<CanvasItem, Rect2> Anyone = (on, r) => { Somebody(on, r, new Color(0.24f, 0.24f, 0.24f)); Plus(on, r.GetCenter() + new Vector2(0, 2), r.Size.Y * 0.16f, 2.6f); };

    static void Plus(CanvasItem on, Vector2 at, float half, float thick)
    {
        on.DrawRect(new Rect2(at.X - half - 1, at.Y - thick / 2 - 1, 2 * half + 2, thick + 2), new Color(0, 0, 0, 0.6f));
        on.DrawRect(new Rect2(at.X - thick / 2 - 1, at.Y - half - 1, thick + 2, 2 * half + 2), new Color(0, 0, 0, 0.6f));
        on.DrawRect(new Rect2(at.X - half, at.Y - thick / 2, 2 * half, thick), MetalPaint.Amber);
        on.DrawRect(new Rect2(at.X - thick / 2, at.Y - half, thick, 2 * half), MetalPaint.Amber);
    }

    static void Moon(CanvasItem on, Vector2 at, float r)
    {
        var points = new List<Vector2>();
        for (int i = 0; i <= 18; i++) points.Add(at + Vector2.FromAngle(Mathf.DegToRad(10 + 250f * i / 18)) * r);          // round the outside, from the upper right
        var (a, b) = (points[^1], points[0]);
        Vector2 inner = at + (points[0] + points[^1] - 2 * at) * 0.42f;
        float from = (a - inner).Angle(), to = (b - inner).Angle(), wide = (a - inner).Length();
        while (to > from) to -= Mathf.Tau;
        for (int i = 1; i < 14; i++) points.Add(inner + Vector2.FromAngle(Mathf.Lerp(from, to, i / 14f)) * wide);
        on.DrawColoredPolygon(points.ToArray(), L.MoonInk);
    }

    /// <summary>A head and shoulders.</summary>
    static void Somebody(CanvasItem on, Rect2 r, Color ink)
    {
        float u = Mathf.Min(r.Size.X, r.Size.Y * 0.8f), cx = r.GetCenter().X, top = r.GetCenter().Y - u * 0.46f;
        on.DrawCircle(new Vector2(cx, top + u * 0.19f), u * 0.18f, ink, true, -1, true);
        var body = new List<Vector2>();
        float half = u * 0.33f, y = top + u * 0.42f, foot = top + u * 0.92f;
        for (int i = 0; i <= 12; i++) { float a = Mathf.Pi + Mathf.Pi * i / 12; body.Add(new Vector2(cx + Mathf.Cos(a) * half, y + u * 0.22f + Mathf.Sin(a) * u * 0.22f)); }
        body.Add(new Vector2(cx + half, foot)); body.Add(new Vector2(cx - half, foot));
        on.DrawColoredPolygon(body.ToArray(), ink);
    }
}

/// <summary>Who shall have the place: the colony's pick and a dozen faces to choose from, on rubber keys over the console.</summary>
public sealed partial class SeatPicker : Control
{
    public event Action<string>? Pressed;
    readonly List<RubberKey> _keys = new();
    IReadOnlyList<SeatChoice> _list = Array.Empty<SeatChoice>();
    string _title = "", _note = "";
    const float Rim = 6, KeyW = 158, KeyH = 46, Gap = 5, Top = 26, Over = 20;
    /// <summary>The most it shows.</summary>
    public const int Most = 12;

    public SeatPicker() { MouseFilter = MouseFilterEnum.Stop; TextureRepeat = TextureRepeatEnum.Enabled; Visible = false; }

    public void Close() => Visible = false;

    /// <summary>x: where the places are; room: the width it may use.</summary>
    public void Show(string title, IReadOnlyList<SeatChoice> list, int more, Func<int, Texture2D?>? face, float x, float room)
    {
        (_list, _title) = (list, title);
        _note = more > 0 ? $"{more} more: pick one on the map, then right click the building" : list.All(c => c.Who < 0) ? "Nobody else is here" : "";
        int across = Mathf.Clamp((int)((room - 2 * Rim - 10) / (KeyW + Gap)), 1, 4), rows = (list.Count + across - 1) / across;
        Size = new Vector2(2 * Rim + 10 + Math.Min(across, Math.Max(2, list.Count)) * (KeyW + Gap) - Gap, 2 * Rim + Top + rows * (KeyH + Gap) + (_note.Length > 0 ? 20 : 4));
        Position = new Vector2(Mathf.Round(Mathf.Clamp(x, 0, Mathf.Max(0, room - Size.X))), -Over - Size.Y);
        while (_keys.Count < list.Count)
        {
            int at = _keys.Count;
            var k = new RubberKey { Latches = false, FontPx = 13 };
            k.Pressed += () => { if (at < _list.Count) Pressed?.Invoke(_list[at].Id); };
            _keys.Add(k);
            AddChild(k);
        }
        for (int i = 0; i < _keys.Count; i++)
        {
            var k = _keys[i];
            k.Visible = i < list.Count;
            if (i >= list.Count) continue;
            var c = list[i];
            (k.Position, k.Size) = (new Vector2(Rim + 5 + i % across * (KeyW + Gap), Rim + Top + i / across * (KeyH + Gap)), new Vector2(KeyW, KeyH));
            k.Show(c.Name, null, null, MetalPaint.Amber, null, MetalPaint.Tip(c.Tip));
            k.Card = new RubberKey.Face(c.Who >= 0 ? face?.Invoke(c.Who) : null, c.Doing, c.Who < 0 ? MetalPaint.Amber : MetalPaint.InkDim, false, c.Busy, Drawn: c.Who < 0 ? SeatBoard.Anyone : null);
        }
        Visible = true;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        for (int i = 1; i <= 3; i++) DrawRect(all.Grow(i * 3), new Color(0, 0, 0, 0.10f));
        WornMetal.Plate(this, MetalPaint.Chamfer(all, 6), new Color(0.50f, 0.485f, 0.47f), new Vector2(2600, 30), 0.8f);
        SunkDisplay.Glass(this, all.Grow(-Rim));
        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(Rim + 7, Rim + 17), MetalPaint.Fit(MetalPaint.Bold, _title, 14, Size.X - 2 * Rim - 14), 14, MetalPaint.Amber);
        if (_note.Length > 0) MetalPaint.Text(this, MetalPaint.Face, new Vector2(Rim + 7, Size.Y - Rim - 7), MetalPaint.Fit(MetalPaint.Face, _note, 12, Size.X - 2 * Rim - 14), 12, MetalPaint.InkDim);
    }
}
