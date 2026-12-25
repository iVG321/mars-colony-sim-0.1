using MarsColony.Advice;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// Three ways to show a thousand people in one strip, to choose from (docs/shots/crew-layouts): --crew-layout A the lamp board, B the line, C the cut-open base.
/// --crew-mix N: with a made-up spread of moods and N in trouble, for pictures. Tryouts: one of them stays, the rest goes.
/// </summary>
public abstract partial class CrewBoard : Control
{
    static string? Arg(string name) { var a = OS.GetCmdlineUserArgs(); int i = Array.IndexOf(a, "--" + name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
    public static CrewBoard? Asked() => Arg("crew-layout") switch { "A" => new LampBoard(), "B" => new TheLine(), "C" => new OpenBase(), _ => null };

    /// <summary>Pictures only: moods spread out as in a colony some years old.</summary>
    public static List<Soul> Mixed(List<Soul> all)
    {
        if (Arg("crew-mix") is not { } n) return all;
        int bad = int.Parse(n);
        var order = all.OrderBy(p => WornMetal.At(p.Index, 77)).Select(p => p.Index).ToList();
        var rank = order.Select((who, i) => (who, i)).ToDictionary(x => x.who, x => x.i);
        int low = Math.Max(1, (int)Math.Round(all.Count * 0.06)), by = (int)Math.Round(all.Count * 0.24);
        return all.Select(p =>
        {
            int r = rank[p.Index];
            float t = WornMetal.At(p.Index, 78);
            return r < bad ? p with { Mark = CrewMark.Danger, Mood = 0.05f + 0.1f * t, Worst = 0.2f + 0.2f * t } : r < bad + low ? p with { Mark = CrewMark.Unhappy, Mood = 0.18f + 0.15f * t }
                : r < bad + low + by ? p with { Mark = CrewMark.GettingBy, Mood = 0.38f + 0.14f * t } : p with { Mark = CrewMark.Content, Mood = 0.55f + 0.4f * t };
        }).Select(p => p with { Group = MadeUp(p.Index, all.Count).G, Outside = MadeUp(p.Index, all.Count).G == CrewGroup.Outside }).OrderBy(p => p.Mark).ThenBy(p => p.Mood).ToList();
    }
    static readonly (CrewGroup G, float Upto, (string Where, string Doing)[] At)[] Day =
    {
        (CrewGroup.Working, 0.42f, new[] { ("Farm hall", "Tending the farm hall"), ("Smelter", "Running the smelter"), ("Workshop", "Running the workshop"), ("Farm hall", "Running the farm hall"), ("Water works", "Repairing the water works"), ("Science lab", "Running the science lab"), ("Farm hall", "Tending the farm hall") }),
        (CrewGroup.Asleep, 0.69f, new[] { ("Mined gallery", "Asleep"), ("Mined gallery", "Asleep"), ("Crew quarters", "Asleep"), ("Mined gallery", "Asleep") }),
        (CrewGroup.Eating, 0.78f, new[] { ("Common room", "Eating"), ("Mined gallery", "Eating") }),
        (CrewGroup.Outside, 0.89f, new[] { ("Outside", "Building the grow module"), ("Outside", "Cleaning the solar array"), ("Outside", "Hauling a load to the workshop") }),
        (CrewGroup.FreeTime, 0.965f, new[] { ("Common room", "With the others"), ("Gym", "Working out"), ("Crew quarters", "Taking a break") }),
        (CrewGroup.Children, 1.01f, new[] { ("Common room", "Playing"), ("Mined gallery", "Playing") }),
    };
    /// <summary>Pictures only: what they are at on a working day with a night shift, and where.</summary>
    static (CrewGroup G, string Where, string Doing) MadeUp(int who, int all)
    {
        float t = WornMetal.At(who, 79); if (all <= 24) t *= 0.96f;
        var d = Day.First(x => t < x.Upto);
        var (where, doing) = d.At[(int)(WornMetal.At(who, 80) * d.At.Length * 0.999f)];
        return (d.G, where, doing);
    }
    protected (string Where, string Doing)? Made(Soul p) => Arg("crew-mix") == null ? null : MadeUp(p.Index, All.Count) is var m ? (m.Where, m.Doing) : null;
    static readonly string[] Reasons = { "Nobody to talk to", "No bunk of their own", "Short of sleep", "A cramped home", "Misses Earth" }, Worse = { "Short of air", "Radiation sickness", "Freezing" };
    protected SoulWords Say(Soul p)
    {
        var w = _words(p);
        if (Made(p) is not { } made) return w;
        w = w with { Doing = made.Doing, Where = made.Where };
        return p.Mark switch
        {
            CrewMark.Danger => w with { Mood = "In danger", Why = Worse[p.Index % Worse.Length] }, CrewMark.Unhappy => w with { Mood = p.Mood < 0.24f ? "Fed up" : "Low", Why = Reasons[p.Index % Reasons.Length] },
            CrewMark.GettingBy => w with { Mood = "Getting by", Why = "" }, _ => w with { Mood = p.Mood > 0.8f ? "In high spirits" : "Content", Why = "" },
        };
    }

    public event Action<int>? Picked;
    protected ColonySnapshot S = null!;
    protected IReadOnlyList<Soul> All = Array.Empty<Soul>();
    protected Portraits Faces = null!;
    protected IReadOnlyDictionary<string, BuildingSnap> ById = null!;
    protected int Who = -1, Over = -1;
    Func<Soul, SoulWords> _words = null!;
    readonly List<(Rect2 Rect, Soul P)> _hits = new();
    /// <summary>The player's own: the first four, till there are stars.</summary>
    protected static bool Mine(Soul p) => p.Index < 4;

    protected CrewBoard()
    {
        MouseFilter = MouseFilterEnum.Stop; TooltipText = " "; TextureRepeat = TextureRepeatEnum.Enabled; ClipContents = true;
        MouseExited += () => { Over = -1; QueueRedraw(); };
    }

    public void Show(ColonySnapshot s, IReadOnlyList<Soul> all, Func<Soul, SoulWords> words, Portraits faces, int picked, IReadOnlyDictionary<string, BuildingSnap> byId)
    {
        (S, All, _words, Faces, Who, ById) = (s, all, words, faces, picked, byId);
        QueueRedraw();
    }

    Soul? At(Vector2 p) { for (int i = _hits.Count - 1; i >= 0; i--) if (_hits[i].Rect.HasPoint(p)) return _hits[i].P; return null; }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm) { int o = At(mm.Position)?.Index ?? -1; if (o != Over) { Over = o; QueueRedraw(); } MouseDefaultCursorShape = o >= 0 ? CursorShape.PointingHand : CursorShape.Arrow; }
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb && At(mb.Position) is { } p) { Picked?.Invoke(p.Index); AcceptEvent(); }
    }
    public override string _GetTooltip(Vector2 at) => At(at) is { } p && Say(p) is var w ? MetalPaint.Tip($"{w.Name}: {w.Mood}{(w.Why.Length > 0 ? ". " + w.Why : "")}\n{w.Doing}\n{w.Where}") : "";

    public override void _Draw() { _hits.Clear(); if (All.Count > 0 && Size.X > 60) Paint(); }
    protected abstract void Paint();
    protected void Hit(Rect2 r, Soul p) => _hits.Add((r, p));

    protected static Color Ink(Soul p) => ConsoleLook.MarkInk(p.Mark);
    protected static string First(string name) => name.Split(' ')[0];
    protected static string Letters(string name) => string.Concat(name.Split(' ').Select(x => x[0]));
    protected static string N(int n) => n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
    protected static readonly (CrewGroup G, string Name)[] Groups = { (CrewGroup.Working, "WORKING"), (CrewGroup.Outside, "OUTSIDE"), (CrewGroup.Eating, "EATING"), (CrewGroup.FreeTime, "FREE TIME"), (CrewGroup.Asleep, "ASLEEP"), (CrewGroup.Children, "CHILDREN") };

    // ---- a lamp: a glass dome in a bezel
    static ImageTexture? _dome, _halo;
    static ImageTexture Round(Func<float, Vector2, Color> ink)
    {
        const int n = 64;
        var img = Image.CreateEmpty(n, n, true, Image.Format.Rgba8);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { var at = new Vector2((x + 0.5f) / n * 2 - 1, (y + 0.5f) / n * 2 - 1); img.SetPixel(x, y, ink(at.Length(), at)); }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }
    protected void Lamp(Rect2 r, Color ink, float lit)
    {
        _dome ??= Round((d, at) =>
        {
            float rim = Mathf.Clamp((0.98f - d) * 24, 0, 1), glass = Mathf.Clamp((0.80f - d) * 24, 0, 1), v = glass * (1 - 0.45f * d * d) + 0.10f * (1 - glass);
            float shine = 0.35f * Mathf.Clamp(1 - at.DistanceTo(new Vector2(-0.25f, -0.35f)) * 2.6f, 0, 1);
            return new Color(Mathf.Min(1, v + shine), Mathf.Min(1, v + shine), Mathf.Min(1, v + shine), rim);
        });
        _halo ??= Round((d, _) => new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp(1 - d, 0, 1), 2)));
        if (lit > 1) DrawTextureRect(_halo, r.Grow(r.Size.X * 0.7f), false, ink with { A = 0.75f });
        DrawTextureRect(_dome, r, false, (ink * Mathf.Min(1, lit)) with { A = 1 });
    }
    /// <summary>Content people burn low, whoever needs you burns bright.</summary>
    protected static float Lit(Soul p) => p.Mark switch { CrewMark.Danger => 1.5f, CrewMark.Unhappy => 1f, CrewMark.GettingBy => 0.62f, _ => 0.5f };

    protected void Glass(Rect2 r) => SunkDisplay.Glass(this, r);
    protected void Metal() => WornMetal.Plate(this, MetalPaint.Chamfer(new Rect2(Vector2.Zero, Size), 4), new Color(0.40f, 0.39f, 0.375f), new Vector2(1700, 90), 0.7f);
    protected void Corners(Rect2 r, Color ink)
    {
        float a = Mathf.Max(3, Mathf.Min(r.Size.X, r.Size.Y) * 0.3f);
        foreach (var (c, dx, dy) in new[] { (r.Position, 1, 1), (new Vector2(r.End.X, r.Position.Y), -1, 1), (r.End, -1, -1), (new Vector2(r.Position.X, r.End.Y), 1, -1) })
        { DrawLine(c, c + new Vector2(a * dx, 0), ink, 1.5f); DrawLine(c, c + new Vector2(0, a * dy), ink, 1.5f); }
    }
    protected void Marks(Rect2 r, Soul p)
    {
        if (Mine(p)) Corners(r, Colors.White);
        if (p.Index == Who) DrawRect(r.Grow(1), MetalPaint.Amber, false, 2);
        else if (p.Index == Over) DrawRect(r.Grow(1), new Color(1, 1, 1, 0.7f), false, 1);
    }
    /// <summary>A name on a small dark tag, its foot at a point.</summary>
    protected void Tag(Vector2 foot, string text)
    {
        float w = MetalPaint.Width(MetalPaint.Bold, text, 11) + 8, x = Mathf.Clamp(foot.X - w / 2, 0, Size.X - w);
        var r = new Rect2(Mathf.Round(x), Mathf.Round(foot.Y - 17), w, 14);
        if (r.Position.Y < 0) r.Position = new Vector2(r.Position.X, Mathf.Round(foot.Y + 14)); else DrawLine(new Vector2(foot.X, r.End.Y), foot, Colors.White, 1);
        DrawRect(r, new Color(0.03f, 0.04f, 0.045f, 0.96f)); DrawRect(r, new Color(1, 1, 1, 0.75f), false, 1);
        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(r.Position.X + 4, r.End.Y - 3), text, 11, Colors.White);
    }

    /// <summary>The biggest cell for which every group, filled column by column, fits side by side in a width. Least: how wide a group is at least.</summary>
    protected static float Cell(IReadOnlyList<int> counts, IReadOnlyList<float> least, float width, float high, float most, float aspect = 1)
    {
        float best = 4;
        for (int rows = 1; high / rows > best; rows++)
            for (float c = Mathf.Min(most, high / rows); c > best; c -= 0.25f)
            {
                float sum = 0;
                for (int i = 0; i < counts.Count; i++) sum += Mathf.Max(least[i], Mathf.CeilToInt(counts[i] / (float)rows) * c * aspect);
                if (sum <= width) { best = c; break; }
            }
        return best;
    }
}

/// <summary>A: one lamp a person on a metal board, in a bay for what they do. Few people: their faces; more: their letters; many: lamps alone.</summary>
public sealed partial class LampBoard : CrewBoard
{
    protected override void Paint()
    {
        Metal();
        const float head = 16, pad = 5, gap = 5;
        var bays = Groups.Select(g => (g.Name, P: All.Where(p => p.Group == g.G).ToList())).Where(b => b.P.Count > 0).ToList();
        float high = Size.Y - head - 2 * pad - 3, room = Size.X - 8 - bays.Count * (2 * pad + gap);
        var least = bays.Select(b => MetalPaint.Width(MetalPaint.Caps, b.Name, 11) + MetalPaint.Width(MetalPaint.Bold, " " + N(b.P.Count), 13) + 6).ToList();
        float c = Cell(bays.Select(b => b.P.Count).ToList(), least, room, high, Mathf.Min(high, 74), All.Count <= 24 ? 1.2f : 1), wide = All.Count <= 24 ? c * 1.2f : c;
        int rows = Math.Max(1, (int)(high / c + 0.01f));
        var w = bays.Select((b, i) => Mathf.Max(least[i], Mathf.CeilToInt(b.P.Count / (float)rows) * wide)).ToList();
        float spare = Mathf.Max(0, room - w.Sum()) / bays.Count, x = 4 + gap / 2;
        for (int i = 0; i < bays.Count; i++)
        {
            var bay = new Rect2(Mathf.Round(x), head + 1, Mathf.Round(w[i] + spare + 2 * pad), Size.Y - head - 4);
            float end = MetalPaint.Text(this, MetalPaint.Caps, new Vector2(bay.Position.X + 2, 12), bays[i].Name, 11, new Color(0.93f, 0.90f, 0.85f));
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(end + 6, 13), N(bays[i].P.Count), 13, Colors.White);
            Glass(bay);
            var at0 = bay.Position + new Vector2(pad, pad + (high - rows * c) / 2);
            for (int k = 0; k < bays[i].P.Count; k++)
            {
                var p = bays[i].P[k];
                var cell = new Rect2(at0 + new Vector2(k / rows * wide, k % rows * c), new Vector2(wide, c));
                if (c >= 44)
                {
                    float f = c - 15;
                    var r = new Rect2(cell.Position + new Vector2((wide - f) / 2, 0), new Vector2(f, f)).Grow(-2);
                    DrawTextureRect(Faces.Small(S.Colonists[p.Index]), r, false);
                    DrawRect(r.Grow(1), Ink(p), false, 2.5f);
                    if (Mine(p)) Corners(r.Grow(4), Colors.White);
                    if (p.Index == Who) DrawRect(cell, MetalPaint.Amber, false, 1.5f);
                    string name = MetalPaint.Fit(MetalPaint.Bold, First(S.Colonists[p.Index].Name), 12, wide - 4);
                    MetalPaint.Text(this, MetalPaint.Bold, new Vector2(cell.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, name, 12) / 2, cell.End.Y - 3), name, 12, p.Mark <= CrewMark.Unhappy ? Ink(p) : MetalPaint.Ink);
                }
                else
                {
                    var r = cell.Grow(-c * 0.07f);
                    Lamp(r, Ink(p), Lit(p));
                    if (c >= 20)
                    {
                        string t = Letters(S.Colonists[p.Index].Name); int px = (int)(c * 0.40f);
                        MetalPaint.Text(this, MetalPaint.Bold, new Vector2(cell.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, t, px) / 2, cell.GetCenter().Y + px * 0.36f), t, px, p.Mark >= CrewMark.GettingBy ? new Color(1, 1, 1, 0.9f) : new Color(0.08f, 0.05f, 0.02f));
                    }
                    Marks(cell, p);
                }
                Hit(cell, p);
            }
            x += w[i] + spare + 2 * pad + gap;
        }
    }
}

/// <summary>B: everyone in one line, the worst off at the front, as big as they need you: plates, small plates, faces, then the crowd. Above it one bar: what they all do.</summary>
public sealed partial class TheLine : CrewBoard
{
    static readonly Color[] Shade = { new(0.52f, 0.47f, 0.40f), new(0.62f, 0.38f, 0.26f), new(0.46f, 0.50f, 0.36f), new(0.36f, 0.46f, 0.52f), new(0.24f, 0.27f, 0.36f), new(0.50f, 0.40f, 0.52f) };

    void Plate(Rect2 r, Soul p, bool big)
    {
        var ink = Ink(p);
        DrawRect(r, new Color(0.11f, 0.115f, 0.125f));
        DrawRect(new Rect2(r.Position, new Vector2(3, r.Size.Y)), ink);
        float f = r.Size.Y - 6;
        var pic = new Rect2(r.Position + new Vector2(6, 3), new Vector2(f, f));
        DrawTextureRect(Faces.Small(S.Colonists[p.Index]), pic, false);
        var w = Say(p);
        float x = pic.End.X + 7, room = r.End.X - x - 4;
        if (big)
        {
            float y = r.Position.Y + r.Size.Y / 2 - 9;
            foreach (var (t, font, px, c) in new[] { (w.Name, MetalPaint.Bold, 15, MetalPaint.Ink), (w.Why.Length > 0 ? w.Why : w.Mood, MetalPaint.Bold, 13, ink), (w.Doing, MetalPaint.Face, 12, MetalPaint.InkDim) })
            { MetalPaint.Text(this, font, new Vector2(x, y), MetalPaint.Fit(font, t, px, room), px, c); y += 17; }
        }
        else
        {
            float y = r.GetCenter().Y - 2;
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, y), MetalPaint.Fit(MetalPaint.Bold, w.Name, 12, room), 12, MetalPaint.Ink);
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y + 13), MetalPaint.Fit(MetalPaint.Face, w.Why.Length > 0 ? w.Why : w.Mood, 11, room), 11, ink);
        }
        Marks(r, p); Hit(r, p);
    }

    protected override void Paint()
    {
        // what they all do, on one bar
        const float bar = 17;
        float bx = 0;
        for (int g = 0; g < Groups.Length; g++)
        {
            int n = All.Count(p => p.Group == Groups[g].G);
            if (n == 0) continue;
            var r = new Rect2(bx, 0, Size.X * n / All.Count, bar);
            DrawRect(new Rect2(r.Position, r.Size - new Vector2(2, 0)), Shade[g]);
            string t = $"{Groups[g].Name} {N(n)}";
            if (MetalPaint.Width(MetalPaint.Bold, t, 12) + 8 < r.Size.X) MetalPaint.Text(this, MetalPaint.Bold, new Vector2(bx + 6, 13), t, 12, Colors.White);
            else if (MetalPaint.Width(MetalPaint.Bold, N(n), 12) + 6 < r.Size.X) MetalPaint.Text(this, MetalPaint.Bold, new Vector2(bx + 4, 13), N(n), 12, Colors.White);
            bx += r.Size.X;
        }
        float y0 = bar + 4, high = Size.Y - y0 - 1, x = 0;
        Glass(new Rect2(0, y0 - 1, Size.X, high + 2));
        x = 3; y0 += 1; high -= 2;
        int i = 0, all = All.Count;
        // the front of the line: more plates where there is room for the rest behind them
        int bigs = all <= 24 ? 2 : 1, smalls = all <= 24 ? 4 : all <= 300 ? 8 : 4, heads = all <= 24 ? 0 : all <= 300 ? 24 : 12;
        for (; i < bigs && i < all; i++, x += 236) Plate(new Rect2(x, y0, 232, high), All[i], true);
        for (int k = 0; k < smalls && i < all; k++, i++) Plate(new Rect2(x + k / 2 * 166, y0 + k % 2 * (high / 2 + 1), 163, high / 2 - 1), All[i], false);
        x += (smalls + 1) / 2 * 166 + 2;
        float f = all <= 24 ? high - 16 : high / 3;
        int down = all <= 24 ? 1 : 3;
        if (all <= 24) heads = all - i;
        for (int k = 0; k < heads && i < all; k++, i++)
        {
            var cell = new Rect2(x + k / down * (f + (down == 1 ? 14 : 2)), y0 + k % down * f, f, f);
            DrawTextureRect(Faces.Small(S.Colonists[All[i].Index]), cell.Grow(-2), false);
            DrawRect(cell.Grow(-1.5f), Ink(All[i]), false, 2);
            if (down == 1) { string t = First(S.Colonists[All[i].Index].Name); MetalPaint.Text(this, MetalPaint.Bold, new Vector2(cell.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, t, 12) / 2, cell.End.Y + 12), t, 12, MetalPaint.Ink); }
            Marks(cell, All[i]); Hit(cell, All[i]);
        }
        x += (heads + down - 1) / down * (f + 2) + 5;
        if (i >= all) return;
        // the crowd behind them
        float c = Cell(new[] { all - i }, new[] { 0f }, Size.X - x - 4, high, high / 2);
        int rows = (int)(high / c + 0.01f), n0 = i;
        for (; i < all; i++)
        {
            var cell = new Rect2(x + (i - n0) / rows * c, y0 + (high - rows * c) / 2 + (i - n0) % rows * c, c, c);
            var p = All[i];
            Lamp(cell.Grow(-c * 0.08f), Ink(p), Lit(p));
            if (c >= 20) { string t = Letters(S.Colonists[p.Index].Name); int px = (int)(c * 0.4f); MetalPaint.Text(this, MetalPaint.Bold, new Vector2(cell.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, t, px) / 2, cell.GetCenter().Y + px * 0.36f), t, px, new Color(1, 1, 1, 0.9f)); }
            if (p.Index == Who || p.Index == Over || Mine(p)) Marks(cell, p);
            Hit(cell, p);
        }
        for (i = n0; i < all; i++) if (Mine(All[i])) Tag(new Vector2(x + ((i - n0) / rows + 0.5f) * c, y0 + (high - rows * c) / 2 + (i - n0) % rows * c), First(S.Colonists[All[i].Index].Name));
    }
}

/// <summary>C: the base cut open: a room for every place people are in, and in it small figures that lie, sit, work or stand as they really do, in the colour of how they are.</summary>
public sealed partial class OpenBase : CrewBoard
{
    static readonly Color Wall = new(0.46f, 0.45f, 0.43f), Air = new(0.105f, 0.115f, 0.13f), Soil = new(0.34f, 0.16f, 0.09f), Sky = new(0.40f, 0.24f, 0.16f);

    protected override void Paint()
    {
        string Place(Soul p) { if (Made(p) is { } made) return made.Where; var c = S.Colonists[p.Index]; return p.Outside || c.Doing == CrewDoing.Driving ? "Outside" : ById.TryGetValue(c.AtId, out var b) ? b.Name : "Indoors"; }
        var rooms = All.GroupBy(Place).Select(g => (Name: g.Key, P: g.OrderBy(p => p.Mark).ToList())).OrderByDescending(r => r.Name == "Outside").ThenByDescending(r => r.P.Count).ToList();
        const float foot = 15, pad = 5, gap = 4;
        int most = Math.Max(3, (int)(Size.X / 125));
        if (rooms.Count > most) { var rest = rooms.Skip(most - 1).SelectMany(r => r.P).OrderBy(p => p.Mark).ToList(); rooms = rooms.Take(most - 1).Append((Name: "Other rooms", P: rest)).ToList(); }
        float high = Size.Y - foot - 7, room = Size.X - rooms.Count * (2 * pad + gap);
        var least = rooms.Select(r => Mathf.Min(MetalPaint.Width(MetalPaint.Caps, r.Name.ToUpperInvariant(), 10), 104) + MetalPaint.Width(MetalPaint.Bold, " " + N(r.P.Count), 12) + 2).ToList();
        bool few = All.Count <= 24;
        float names = few ? 13 : 0, aspect = few ? 1.0f : 0.62f, h = Cell(rooms.Select(r => r.P.Count).ToList(), least, room, high, few ? high : high / 2, aspect);
        int decks = Math.Max(1, (int)(high / h + 0.01f));
        var w = rooms.Select((r, i) => Mathf.Max(least[i], Mathf.CeilToInt(r.P.Count / (float)decks) * h * aspect)).ToList();
        float spare = Mathf.Max(0, room - w.Sum()) / rooms.Count, x = gap / 2;
        var tags = new List<(Vector2, string)>();
        for (int i = 0; i < rooms.Count; i++)
        {
            bool outside = rooms[i].Name == "Outside";
            var box = new Rect2(Mathf.Round(x), 1, Mathf.Round(w[i] + spare + 2 * pad), Size.Y - foot - 1);
            float deck = (box.Size.Y - 6) / decks;
            if (outside) { DrawRect(box, Sky); DrawRect(new Rect2(box.Position, new Vector2(box.Size.X, box.Size.Y * 0.3f)), Sky.Lightened(0.08f)); }
            else { DrawRect(box, Wall); DrawRect(box.Grow(-3), Air); }
            for (int d = 0; d < decks; d++)
            {
                float fy = box.Position.Y + 3 + (d + 1) * deck;
                DrawRect(new Rect2(box.Position.X + (outside ? 0 : 3), fy - 1.5f, box.Size.X - (outside ? 0 : 6), outside ? (d == decks - 1 ? 5 : 1) : 1.5f), outside ? Soil : Wall.Darkened(0.35f));
            }
            // everybody stands spread over the whole room
            int cols = Mathf.CeilToInt(rooms[i].P.Count / (float)decks);
            float step = Mathf.Min((box.Size.X - 2 * pad) / Math.Max(1, cols), h * aspect * 1.6f);
            for (int k = 0; k < rooms[i].P.Count; k++)
            {
                var p = rooms[i].P[k];
                var c = S.Colonists[p.Index];
                var cell = new Rect2(box.Position.X + pad + k / decks * step, box.Position.Y + 3 + k % decks * deck, step, deck);
                float px = Mathf.Min(h, deck) - names - 1;
                string pose = p.Outside ? "person_suit" : p.Group switch { CrewGroup.Asleep => "person_lie", CrewGroup.Eating => "person_sit", CrewGroup.Working => "person_work", CrewGroup.Children => "person_child", _ => c.Doing is CrewDoing.Resting or CrewDoing.Meeting || Made(p)?.Doing == "With the others" ? "person_sit" : "person_stand" };
                var ink = Ink(p);
                if (p.Mark == CrewMark.Danger) Halo(cell.GetCenter(), px * 0.9f, ink);
                Signs.Draw(this, pose, new Vector2(cell.GetCenter().X - px / 2, cell.End.Y - px - 1.5f), px, p.Mark == CrewMark.Content ? ink.Darkened(0.12f) : ink);
                if (few)
                {
                    string t = MetalPaint.Fit(MetalPaint.Bold, First(c.Name), 12, step - 2);
                    MetalPaint.Text(this, MetalPaint.Bold, new Vector2(cell.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, t, 12) / 2, cell.Position.Y + 11), t, 12, p.Mark <= CrewMark.Unhappy ? ink : MetalPaint.Ink);
                }
                if (few && Mine(p)) Corners(cell.Grow(-1), Colors.White);
                else if (Mine(p)) tags.Add((new Vector2(cell.GetCenter().X, cell.End.Y - px), First(c.Name)));
                if (p.Index == Who) DrawRect(cell, MetalPaint.Amber, false, 1.5f); else if (p.Index == Over) DrawRect(cell, new Color(1, 1, 1, 0.6f), false, 1);
                Hit(cell, p);
            }
            float nw = MetalPaint.Width(MetalPaint.Bold, N(rooms[i].P.Count), 12);
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(box.Position.X + 2, Size.Y - 3), MetalPaint.Fit(MetalPaint.Caps, rooms[i].Name.ToUpperInvariant(), 10, box.Size.X - nw - 6), 10, MetalPaint.InkDim);
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(box.End.X - nw - 2, Size.Y - 3), N(rooms[i].P.Count), 12, MetalPaint.Ink);
            x += w[i] + spare + 2 * pad + gap;
        }
        foreach (var (at, name) in tags) Tag(at, name);
    }

    void Halo(Vector2 c, float r, Color ink) { for (int i = 3; i > 0; i--) DrawCircle(c, r * i / 3, ink with { A = 0.13f }, true, -1, true); }
}
