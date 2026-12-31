using MarsColony.Advice;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The Crew tab's people: steel drawers side by side on a rail, one face a person (rules and numbers: data/console.json "crew", CrewRules.cs). By itself the row keeps whoever
/// needs help at the front and the fullest drawer after them; the latch bolts a drawer down, its header drags it. Everything that changes place glides there: the drawers on
/// springs, a face from where it stood to where it belongs. Drawn by hand: a drawer is drawn again only when something in it changes, what moves is on a layer of its own, and
/// with nothing moving nothing runs.
/// </summary>
public sealed partial class CrewDrawers : Control
{
    /// <summary>Somebody was clicked.</summary>
    public event Action<int>? Picked;
    /// <summary>A drawer's name or a "+N" was clicked: the drawer, and the row (-1: all of it).</summary>
    public event Action<int, int>? Opened;
    /// <summary>The mouse is on somebody (-1 nobody): who, and where their face is.</summary>
    public event Action<int, Rect2>? Over;

    /// <summary>One drawer as it stands: where it is and wants to be, how wide, bolted or not, and who stands in which row.</summary>
    sealed class Tray
    {
        public int Id;
        public CrewRules.Drawer Rule = null!;
        public List<int>[] Rows = null!;
        public int[] Fits = null!;               // how many of each row are shown
        public int N;
        public bool Open, Bolted, Names, Landing;
        public float X, W, VW, ToX, ToW;         // where it is and how wide, that width's speed, and where both are going
        public float Off, VOff;                  // how far it is from its place in the row, while it changes places or hangs on the mouse
        public float NamesW, VNames, ToNames;    // the room its row names take, which comes and goes with them
        public float Bolt, VBolt, Lift, Shake;
        public double EmptyH = double.NaN, EmptyS;
        public Layer Metal = null!, Faces = null!;
        public float Up => 5 * Mathf.Sin(Mathf.Min(1, Lift) * Mathf.Pi);
        public bool Shown => W > 14;
    }

    /// <summary>Where somebody stands: drawer, row, place in the row, and whether there was room to show them.</summary>
    readonly record struct Spot(sbyte Drawer, sbyte Row, short At, bool Seen);

    /// <summary>A face on its way: it starts when its turn comes, and lands when it is there.</summary>
    sealed class Flight
    {
        public int Who;
        public Vector2 At, Off, Speed;           // where it is; how far that is from its place, which may itself be moving
        public float Wait, Left = 1, From = 1;   // seconds till it sets off, how much of the way is left, how plain to see it was where it left
        public Color FromTint, FromLight;
    }

    /// <summary>A sheet to draw on: whoever owns it draws.</summary>
    sealed partial class Layer : Control
    {
        readonly Action<Layer> _draw;
        public Layer(Action<Layer> draw) { _draw = draw; MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw() => _draw(this);
    }

    readonly Tray[] _trays;
    readonly Layer _top;
    readonly DeckBar _bar = new();
    int[] _order;
    Spot[] _spots = Array.Empty<Spot>();
    Flight?[] _flight = Array.Empty<Flight?>();
    readonly List<Flight> _flying = new();
    IReadOnlyList<Soul> _souls = Array.Empty<Soul>();
    Soul[] _soul = Array.Empty<Soul>();
    ColonySnapshot? _s;
    FaceSheet? _faces;
    bool _fresh = true;                          // nobody has seen it yet: everything stands where it belongs at once
    int _picked = -1, _hover = -1, _tier;
    float _pace = 1, _rowH = 20, _face = 18, _tile = 20, _scroll, _wide;
    float _recent;                               // how many faces set off in the last second
    int _swapA = -1, _swapB = -1;
    double _swapSince;
    Vector2 _mouse = new(-1, -1);

    // what the mouse holds: a drawer by its header
    Tray? _held;
    float _heldFrom, _heldBy, _heldX;
    bool _dragging;

    static readonly Color NoLight = new(0, 0, 0, 0);
    const float Pad = 7, Rim = 3;

    public CrewDrawers()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = false;
        TooltipText = " ";
        _trays = CrewRules.Drawers.Select((d, i) => new Tray { Id = i, Rule = d, Rows = Enumerable.Range(0, Math.Max(1, d.Rows.Count)).Select(_ => new List<int>()).ToArray(), Fits = new int[Math.Max(1, d.Rows.Count)] }).ToArray();
        var ids = CrewRules.Drawers.Select(d => d.Id).ToList();
        _order = GameSettings.CrewOrder.Select(id => ids.IndexOf(id)).Where(i => i >= 0).Distinct().Concat(Enumerable.Range(0, ids.Count)).Distinct().ToArray();
        foreach (var t in _trays)
        {
            t.Bolted = GameSettings.CrewBolts.Contains(t.Rule.Id);
            t.Bolt = t.Bolted ? 1 : 0;
            AddChild(t.Metal = new Layer(l => DrawMetal(l, t)));
            t.Metal.AddChild(t.Faces = new Layer(l => DrawFaces(l, t)) { ClipContents = true });
        }
        AddChild(_top = new Layer(DrawTop));
        AddChild(_bar);
        _bar.Moved += at => { _scroll = at; Redraw(); };
        MouseExited += () => { _mouse = new Vector2(-1, -1); Look(); };
        VisibilityChanged += () => { if (!IsVisibleInTree()) Shut(); };
        Resized += () => { _fresh = true; Lay(); QueueRedraw(); };
        SetProcess(false);
    }

    /// <summary>Nobody looks: nothing runs, and the next look finds everything in its place.</summary>
    void Shut()
    {
        _fresh = true; _held = null; _dragging = false; _mouse = new Vector2(-1, -1); _hover = -1;
        _flying.Clear(); Array.Clear(_flight);
        if (_faces != null) _faces.Hurry = false;
        SetProcess(false);
    }

    float High => Size.Y - CrewRules.Header - CrewRules.Rail - Rim;
    float RowTop(int row) => row * _rowH - _scroll;
    static double HourOf(ColonySnapshot s) => s.Sol * 24;

    /// <summary>Everybody as they are now. picked: who is selected; times: how fast the game runs.</summary>
    public void Show(ColonySnapshot s, IReadOnlyList<Soul> souls, Portraits faces, int picked, double times)
    {
        (_s, _souls, _picked) = (s, souls, picked);
        _pace = CrewRules.Pace(times);
        if (_faces != faces.Sheet) { _faces = faces.Sheet; _faces.Changed += Redraw; }
        _faces.Hurry = true;
        int n = s.Colonists.Count;
        if (_spots.Length < n)
        {
            int had = _spots.Length;
            Array.Resize(ref _spots, n + 32); Array.Resize(ref _flight, n + 32); Array.Resize(ref _soul, n + 32);
            for (int i = had; i < _spots.Length; i++) _spots[i] = new Spot(-1, 0, 0, false);
        }
        foreach (var p in souls) _soul[p.Index] = p;
        Sort();
        Lay();
    }

    int CellPx => Mathf.RoundToInt((Mathf.Floor(Mathf.Clamp(High / CrewRules.Rows, CrewRules.RowLeast, CrewRules.RowMost)) - 3) * GameSettings.ShownScale);

    /// <summary>While another tab is open: the faces are taken in the background, so the page opens with all of them.</summary>
    public void Prepare(ColonySnapshot s, Portraits faces) { if (High > 40) faces.Sheet.Want(CellPx, s.Colonists); }

    // ---- who stands where ------------------------------------------------------------------------------------------

    int[] _in = Array.Empty<int>();              // the drawer and row everybody is in, drawer * 100 + row; -1 nowhere

    void Sort()
    {
        if (_in.Length < _spots.Length) { int had = _in.Length; Array.Resize(ref _in, _spots.Length); for (int i = had; i < _in.Length; i++) _in[i] = -1; }
        var here = new bool[_in.Length];
        if (_fresh) { Array.Fill(_in, -1); foreach (var t in _trays) foreach (var r in t.Rows) r.Clear(); }
        foreach (var p in _souls)
        {
            here[p.Index] = true;
            var (d, r) = CrewRules.Of(p);
            int now = d * 100 + r;
            if (_in[p.Index] == now) continue;
            Leave(p.Index);
            _in[p.Index] = now;
            _trays[d].Rows[r].Add(p.Index);
        }
        for (int i = 0; i < here.Length; i++) if (!here[i] && _in[i] >= 0) Leave(i);
        foreach (var t in _trays)
        {
            if (t.Rule.Trouble) foreach (var r in t.Rows) WorstFirst(r);
            t.N = t.Rows.Sum(r => r.Count);
        }
    }

    /// <summary>The last of the row fills the gap, everybody else stays where they are.</summary>
    void Leave(int who)
    {
        if (_in[who] < 0) return;
        var row = _trays[_in[who] / 100].Rows[_in[who] % 100];
        int at = row.IndexOf(who), last = row.Count - 1;
        if (at >= 0) { row[at] = row[last]; row.RemoveAt(last); }
        _in[who] = -1;
    }

    /// <summary>The worst at the left; two that are about as badly off do not keep changing places.</summary>
    void WorstFirst(List<int> row)
    {
        for (int i = 1; i < row.Count; i++)
            for (int k = i; k > 0 && _soul[row[k]].Worst.Left < _soul[row[k - 1]].Worst.Left - (_fresh ? 0 : 0.06f); k--) (row[k], row[k - 1]) = (row[k - 1], row[k]);
    }

    // ---- the drawers' order ----------------------------------------------------------------------------------------

    bool MouseOver => _mouse.X >= 0;

    /// <summary>Which drawers are open, and in what order they stand. While the mouse is over them none changes places or closes by itself.</summary>
    void Arrange()
    {
        double h = HourOf(_s!), wall = Time.GetTicksMsec() / 1000.0;
        foreach (var t in _trays)
        {
            if (t.N > 0 || t.Bolted || _held == t) { t.EmptyH = double.NaN; if (!t.Open) OpenUp(t); continue; }
            if (!t.Open) continue;
            if (double.IsNaN(t.EmptyH)) (t.EmptyH, t.EmptyS) = (h, wall);
            var (after, least) = t.Rule.Red ? (CrewRules.CloseRedH, CrewRules.CloseRedS) : (CrewRules.CloseH, CrewRules.CloseS);
            if (_fresh || !MouseOver && h - t.EmptyH >= after && wall - t.EmptyS >= least) t.Open = false;
        }
        if (_dragging || MouseOver && !_fresh) return;
        var free = _order.Where(i => !_trays[i].Bolted && !_trays[i].Rule.Trouble).ToList();
        if (_fresh) free = free.OrderByDescending(i => _trays[i].N).ToList();
        else
        {
            var open = free.Where(i => _trays[i].Open).ToList();
            int a = -1, b = -1;
            for (int i = 0; i + 1 < open.Count && a < 0; i++)
                if (_trays[open[i + 1]].N > _trays[open[i]].N * CrewRules.Fuller + CrewRules.And) (a, b) = (open[i], open[i + 1]);
            if (a != _swapA || b != _swapB) (_swapA, _swapB, _swapSince) = (a, b, h);
            else if (a >= 0 && h - _swapSince >= CrewRules.AfterH && _trays.All(t => t.Lift <= 0))
            {
                int i = free.IndexOf(a), k = free.IndexOf(b);
                (free[i], free[k]) = (b, a);
                Raise(_trays[b]);
                _swapA = _swapB = -1;
            }
        }
        // a bolted one keeps its place in the row; whoever has something wrong first, red before amber, in the places left
        var line = new Queue<int>(_trays.Where(t => t.Rule.Trouble && !t.Bolted).OrderByDescending(t => t.Rule.Red).Select(t => t.Id).Concat(free));
        var order = _order.Select(i => _trays[i].Bolted ? i : line.Dequeue()).ToArray();
        Line(order);
    }

    /// <summary>Another order: every drawer stays where it is for now, and slides to its new place from there.</summary>
    void Line(int[] order)
    {
        _order = order;
        Places();
        foreach (var t in _trays) if (t.Shown) t.Off = t.X - _at[t.Id]; else t.Off = t.VOff = 0;
    }

    float[] _at = Array.Empty<float>();
    /// <summary>Where each drawer's place in the row begins, one after another at the widths they have right now: so one that opens or closes pushes and pulls the
    /// others along, and none lies on its neighbour but the one that rolls over it.</summary>
    void Places()
    {
        if (_at.Length == 0) _at = new float[_trays.Length];
        float x = 0;
        foreach (int i in _order) { var t = _trays[i]; _at[i] = x; x += t.W + CrewRules.Gap * Mathf.Clamp(t.W / 30, 0, 1); }
    }

    static IEnumerable<string> Ids(IEnumerable<int> of) => of.Select(i => CrewRules.Drawers[i].Id);

    void OpenUp(Tray t) { t.Open = true; if (!t.Shown) t.W = t.VW = t.Off = t.VOff = 0; }

    /// <summary>Lifted off the rail to roll over its neighbour; it is heard when it settles.</summary>
    void Raise(Tray t) { t.Lift = 1; t.Landing = true; MoveChild(t.Metal, _top.GetIndex() - 1); }

    // ---- how wide, how high, who is shown --------------------------------------------------------------------------

    void Lay()
    {
        if (_s == null || Size.X < 80 || Size.Y < 40 || !IsVisibleInTree()) return;
        Arrange();
        float rows = CrewRules.Rows, high = High;
        _rowH = Mathf.Clamp(high / rows, CrewRules.RowLeast, CrewRules.RowMost);
        bool scrolls = _rowH * rows > high + 0.5f;
        _scroll = scrolls ? Mathf.Clamp(_scroll, 0, _rowH * rows - high) : 0;
        _wide = Size.X - (scrolls ? DeckBar.Wide + 3 : 0);
        _bar.Set(new Rect2(0, CrewRules.Header, Size.X, high), _scroll, high, _rowH * rows);
        _face = Mathf.Floor(_rowH) - 3;
        _faces?.Want(CellPx, _s.Colonists);
        // names beside the faces while the crew is small enough: by their number alone, so it does not change through the day
        int alive = _souls.Count, tier = alive * CrewRules.DoingWide <= _wide * CrewRules.Spread / 2 ? 2 : alive * CrewRules.NameWide <= _wide * CrewRules.Spread ? 1 : 0;
        if (tier != _tier) { _tier = tier; _fresh = true; }
        _tile = tier == 2 ? Mathf.Clamp(_wide / 4 - 25, CrewRules.DoingLeast, CrewRules.DoingWide) : tier == 1 ? CrewRules.NameWide : _face + 2.5f;

        var open = _order.Where(i => _trays[i].Open).Select(i => _trays[i]).ToList();
        for (int i = 0; i < open.Count; i++)
        {
            var t = open[i];
            // HELP NOW and KEEP AN EYE ON share their rows: side by side, the names stand once
            t.Names = !t.Rule.Crowd && !(t.Rule.Trouble && i > 0 && open[i - 1].Rule.Trouble && open[i - 1].Names);
            t.ToNames = t.Names ? NamesWide(t.Rule) : 0;
        }
        Widths(open);
        float x = 0;
        foreach (var t in open) { t.ToX = x; x += t.ToW + CrewRules.Gap; }
        foreach (var t in _trays)
        {
            if (!t.Open) { t.ToW = 0; if (_fresh) t.W = 0; }
            if (_fresh) { (t.W, t.NamesW, t.Bolt) = (t.ToW, t.ToNames, t.Bolted ? 1 : 0); t.Off = t.VOff = t.VW = t.VNames = t.VBolt = t.Lift = t.Shake = 0; t.Landing = false; }
            if (t.W < 1 && t.Open) t.NamesW = t.ToNames;
            for (int r = 0; r < t.Rows.Length; r++) t.Fits[r] = FitsIn(t, r);
        }
        Places();
        foreach (var t in _trays) t.X = _at[t.Id] + t.Off;
        Stand();
        _fresh = false;
        Redraw();
        Look();
        QueueRedraw();
        Wake();
    }

    readonly Dictionary<int, float> _namesWide = new();
    float NamesWide(CrewRules.Drawer d)
    {
        int key = NamePx * 100 + (d.Trouble ? 0 : CrewRules.Drawers.ToList().IndexOf(d));
        if (!_namesWide.TryGetValue(key, out float w)) _namesWide[key] = w = Mathf.Ceil(d.Rows.Max(r => MetalPaint.Width(MetalPaint.Bold, r, NamePx))) + 11;
        return w;
    }
    int NamePx => _rowH >= 20 ? 12 : _rowH >= 17 ? 11 : 10;
    const int HeadPx = 13;

    float TileOf(Tray t) => _tier > 0 ? _tile : t.Rule.Red ? CrewRules.NameWide : t.Rule.Trouble ? _face + 5 : _tile;
    float MoreW => 30;

    /// <summary>How wide a drawer has to be to show everybody in it.</summary>
    float Need(Tray t)
    {
        int most = t.Rule.Crowd ? (t.N + CrewRules.Rows - 1) / CrewRules.Rows : t.Rows.Max(r => r.Count);
        return Pad * 2 + t.ToNames + most * TileOf(t);
    }

    float Least(Tray t) => Mathf.Max(22 + MetalPaint.Width(MetalPaint.Bold, t.Rule.Name, HeadPx) + MetalPaint.Width(MetalPaint.Bold, t.N.ToString(), HeadPx) + 24, t.Rule.Red ? Pad * 2 + t.ToNames + TileOf(t) : 0);

    /// <summary>What each drawer gets of the width: everyone their least, HELP NOW what it needs, the rest by how many stand in each and never more than it needs while another goes short.</summary>
    void Widths(List<Tray> open)
    {
        if (open.Count == 0) return;
        float all = _wide - (open.Count - 1) * CrewRules.Gap;
        var want = open.Select(Least).ToArray();
        float sum = want.Sum();
        if (sum > all) { for (int i = 0; i < want.Length; i++) want[i] *= all / sum; sum = all; }
        for (int i = 0; i < want.Length; i++)
            if (open[i].Rule.Red) { float more = Mathf.Min(Mathf.Min(Need(open[i]), all * CrewRules.HelpMost) - want[i], all - sum); if (more > 0) { want[i] += more; sum += more; } }
        float Ask(Tray t) => t.Rule.Red ? 0 : t.Rule.Weight * Mathf.Pow(Mathf.Max(t.N, 0.4f), 0.6f);
        var needy = Enumerable.Range(0, open.Count).Where(i => Ask(open[i]) > 0 && Need(open[i]) > want[i]).ToList();
        while (needy.Count > 0 && all - sum > 1)
        {
            float room = all - sum, asks = needy.Sum(i => Ask(open[i]));
            foreach (int i in needy.ToList())
            {
                float got = Mathf.Min(room * Ask(open[i]) / asks, Need(open[i]) - want[i]);
                want[i] += got; sum += got;
                if (Need(open[i]) - want[i] < 0.5f) needy.Remove(i);
            }
        }
        // everybody is shown and there is room to spare: by head count again, to the drawers with rows, which fill from one moment to the next
        float Spare(Tray t) => t.Rule.Crowd && open.Any(o => !o.Rule.Crowd && !o.Rule.Red) ? 0 : Ask(t);
        float over = all - sum, heads = open.Sum(Spare);
        if (over > 0.5f && heads > 0) for (int i = 0; i < want.Length; i++) want[i] += over * Spare(open[i]) / heads;
        else if (over > 0.5f) want[^1] += over;
        // a head more or less does not make the whole row shuffle
        bool same = !_fresh && open.All(t => t.ToW > 0) && open.Select((t, i) => Mathf.Abs(want[i] - t.ToW)).Max() < _face + 6 && !open.Where((t, i) => Need(t) > t.ToW + 0.5f && want[i] > t.ToW + 2).Any() && Mathf.Abs(open.Sum(t => t.ToW) - all) < 2;
        if (same) return;
        float left = 0;
        for (int i = 0; i < want.Length; i++) { float w = i == want.Length - 1 ? all - left : Mathf.Round(want[i]); open[i].ToW = w; left += w; }
    }

    /// <summary>How many of a row there is room for at the width the drawer is going to have; with some left over their number needs room too.</summary>
    int FitsIn(Tray t, int row)
    {
        float room = t.ToW - 2 * Pad - t.ToNames + 2, tile = TileOf(t);
        int n = t.Rows[row].Count, lines = t.Rule.Crowd ? CrewRules.Rows : 1, fit = Math.Max(0, (int)(room / tile)) * lines;
        return n <= fit ? n : Math.Max(0, (int)((room - MoreW - (t.Rule.Crowd ? 8 : 0)) / tile)) * lines;
    }

    /// <summary>A place in a row, inside its drawer's display, not counting the room the names take.</summary>
    Vector2 Slot(Tray t, int row, int at)
    {
        float tile = TileOf(t);
        if (t.Rule.Crowd) return new Vector2(Pad - Rim + at / CrewRules.Rows * tile, RowTop(at % CrewRules.Rows));
        return new Vector2(Pad - Rim + at * tile, RowTop(row));
    }

    /// <summary>Where in a tile the face is.</summary>
    Vector2 FaceIn(Tray t) => new(t.Rule.Red || t.Rule.Trouble && _tier > 0 ? 9 : t.Rule.Trouble ? 1.5f : 0, Mathf.Round((_rowH - _face) / 2) - (t.Rule.Light != null && !t.Rule.Red ? 1 : 0));

    Vector2 FaceAt(Tray t, Spot p) => new Vector2(t.X + Rim + t.NamesW, CrewRules.Header - t.Up) + (p.Seen ? Slot(t, p.Row, p.At) : new Vector2(Mathf.Max(0, t.ToW - 2 * Rim - t.ToNames - MoreW), RowTop(t.Rule.Crowd ? CrewRules.Rows / 2 : p.Row))) + FaceIn(t);

    Color TintOf(Spot p) => p.Drawer < 0 ? Colors.White : _trays[p.Drawer].Rule.Dim;
    Color LightOf(Spot p) => p.Drawer < 0 ? NoLight : _trays[p.Drawer].Rule.Light ?? NoLight;

    /// <summary>Everybody to their place: who changed theirs sets off for it.</summary>
    void Stand()
    {
        var off = new List<Flight>();
        for (int i = 0; i < _spots.Length; i++)
        {
            var was = _spots[i];
            if (_in[i] < 0) { if (was.Drawer >= 0) { _spots[i] = new Spot(-1, 0, 0, false); Land(i); } continue; }
        }
        for (int d = 0; d < _trays.Length; d++)
            for (int r = 0; r < _trays[d].Rows.Length; r++)
            {
                var row = _trays[d].Rows[r];
                for (int k = 0; k < row.Count; k++)
                {
                    int who = row[k];
                    var was = _spots[who];
                    var now = new Spot((sbyte)d, (sbyte)r, (short)k, k < _trays[d].Fits[r]);
                    if (now == was) continue;
                    _spots[who] = now;
                    if (_fresh || !was.Seen && !now.Seen) { Land(who); continue; }
                    var f = _flight[who];
                    // seen or not seen any more where they stand: they only fade
                    bool stays = was.Drawer == now.Drawer && was.Row == now.Row && was.At == now.At;
                    Vector2 from = f?.At ?? (was.Drawer < 0 ? FaceAt(_trays[d], now) : stays && !was.Seen ? FaceAt(_trays[d], now) : stays ? FaceAt(_trays[d], was) : FaceAt(_trays[was.Drawer], was));
                    if (f == null) { f = new Flight { Who = who }; off.Add(f); }
                    f.Off = from - FaceAt(_trays[d], now);
                    (f.At, f.From, f.FromTint, f.FromLight) = (from, f.Left < 1 && was.Seen ? 1 : was.Seen ? 1 : 0, TintOf(was), LightOf(was));
                    f.Left = 1;
                }
            }
        if (off.Count == 0) return;
        // one after another; many at once set off as one soft wave, from the left
        _recent += off.Count;
        bool wave = _recent > CrewRules.Wave;
        off.Sort((a, b) => a.At.X.CompareTo(b.At.X));
        for (int i = 0; i < off.Count; i++)
        {
            off[i].Wait = (wave ? CrewRules.WaveS * i / off.Count : Mathf.Min(CrewRules.WaveS, i * 0.08f)) / _pace;
            _flight[off[i].Who] = off[i];
            _flying.Add(off[i]);
        }
    }

    void Land(int who)
    {
        if (_flight[who] is not { } f) return;
        _flight[who] = null;
        _flying.Remove(f);
    }

    // ---- motion ----------------------------------------------------------------------------------------------------

    void Wake() { if (IsVisibleInTree()) SetProcess(true); }

    static void Spring(ref float at, ref float speed, float to, float dt, float f, float z)
    {
        speed += (f * f * (to - at) - 2 * z * f * speed) * dt;
        at += speed * dt;
    }

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.05f);
        bool busy = false;
        _recent = Mathf.Max(0, _recent - _recent * dt - 0.5f * dt);
        foreach (var t in _trays)
        {
            float w = t.W, names = t.NamesW, bolt = t.Bolt, shake = t.Shake;
            bool held = _dragging && _held == t;
            float up = t.Up;
            // two small steps a frame: the stiff springs stay calm at a slow frame
            for (int i = 0; i < 2; i++)
            {
                Spring(ref t.Off, ref t.VOff, held ? _heldX - _at[t.Id] : 0, dt / 2 * (held ? 1 : _pace), held ? CrewRules.Drag : CrewRules.Slide, 0.92f);
                Spring(ref t.W, ref t.VW, t.ToW, dt / 2 * _pace, CrewRules.Width, 1);
                Spring(ref t.NamesW, ref t.VNames, t.ToNames, dt / 2 * _pace, CrewRules.Width, 1);
                Spring(ref t.Bolt, ref t.VBolt, t.Bolted ? 1 : 0, dt / 2, CrewRules.Bolt, 0.7f);
            }
            if (t.Lift > 0 && !held) t.Lift = Mathf.Max(0, t.Lift - dt * _pace / CrewRules.LiftS);
            t.Shake = Mathf.Max(0, t.Shake - dt * 3);
            if (held) busy = true;
            else if (Mathf.Abs(t.Off) < 0.3f && Mathf.Abs(t.VOff) < 4) t.Off = t.VOff = 0;
            else busy = true;
            if (Mathf.Abs(t.W - t.ToW) < 0.3f && Mathf.Abs(t.VW) < 4) { t.W = t.ToW; t.VW = 0; } else busy = true;
            if (Mathf.Abs(t.NamesW - t.ToNames) < 0.3f && Mathf.Abs(t.VNames) < 4) { t.NamesW = t.ToNames; t.VNames = 0; } else busy = true;
            if (Mathf.Abs(t.Bolt - (t.Bolted ? 1 : 0)) < 0.004f && Mathf.Abs(t.VBolt) < 0.05f) { t.Bolt = t.Bolted ? 1 : 0; t.VBolt = 0; } else busy = true;
            busy |= t.Lift > 0 || t.Shake > 0;
            if (t.Landing && t.Lift <= 0.12f && Mathf.Abs(t.Off) < 3) { t.Landing = false; SoundDesk.Current?.Ui("deck_land"); }
            if (w != t.W || bolt != t.Bolt || up != t.Up) t.Metal.QueueRedraw();
            if (names != t.NamesW) t.Faces.QueueRedraw();
        }
        Places();
        foreach (var t in _trays) { t.X = _at[t.Id] + t.Off; Put(t); }
        for (int i = _flying.Count - 1; i >= 0; i--)
        {
            var f = _flying[i];
            var p = _spots[f.Who];
            var t = _trays[p.Drawer];
            var to = FaceAt(t, p);
            if (f.Wait > 0) { f.Wait -= dt; f.Off = f.At - to; continue; }
            for (int k = 0; k < 2; k++)
            {
                Spring(ref f.Off.X, ref f.Speed.X, 0, dt / 2 * _pace, CrewRules.Glide, 1);
                Spring(ref f.Off.Y, ref f.Speed.Y, 0, dt / 2 * _pace, CrewRules.Glide, 1);
            }
            f.At = to + f.Off;
            f.Left = Mathf.Max(0, f.Left - dt * _pace * 0.85f);
            if (f.Left > 0 || f.Off.LengthSquared() > 0.8f) continue;
            Land(f.Who);
            t.Faces.QueueRedraw();
        }
        busy |= _flying.Count > 0 || _recent > 0;
        _top.QueueRedraw();
        if (!busy) SetProcess(false);
    }

    /// <summary>The drawer's two sheets where the drawer is.</summary>
    void Put(Tray t)
    {
        t.Metal.Visible = t.Shown;
        if (!t.Shown) return;
        float shake = t.Shake > 0 ? Mathf.Sin(t.Shake * 40) * t.Shake * 1.4f : 0;
        t.Metal.Position = new Vector2(t.X + shake, -t.Up);
        var size = new Vector2(t.W, Size.Y - CrewRules.Rail);
        if (t.Metal.Size != size) t.Metal.Size = size;
        t.Faces.Position = new Vector2(Rim, CrewRules.Header);
        var glass = new Vector2(Mathf.Max(0, t.W - 2 * Rim), High);
        if (t.Faces.Size != glass) { t.Faces.Size = glass; t.Faces.QueueRedraw(); }
    }

    void Redraw()
    {
        _top.Size = Size;
        foreach (var t in _trays) { Put(t); t.Metal.QueueRedraw(); t.Faces.QueueRedraw(); }
        _top.QueueRedraw();
    }

    // ---- the mouse -------------------------------------------------------------------------------------------------

    Tray? TrayAt(Vector2 p) => p.Y < 0 || p.Y > Size.Y ? null : _trays.FirstOrDefault(t => t.Shown && p.X >= t.X && p.X < t.X + t.W);
    bool OnLatch(Tray t, Vector2 p) => p.Y < CrewRules.Header + 1 && p.X > t.X + t.W - 24;

    /// <summary>Who or what is under a point: somebody, or the row whose "+N" it is (-1 none).</summary>
    (int Who, int More) At(Tray t, Vector2 p)
    {
        float y = p.Y - CrewRules.Header + _scroll, x = p.X - t.X - Rim - t.NamesW - (Pad - Rim), tile = TileOf(t);
        if (p.Y < CrewRules.Header || p.Y > CrewRules.Header + High || x < 0) return (-1, -1);
        int line = (int)(y / _rowH), col = (int)(x / tile), row = t.Rule.Crowd ? 0 : line;
        if (line >= CrewRules.Rows || row >= t.Rows.Length) return (-1, -1);
        int at = t.Rule.Crowd ? col * CrewRules.Rows + line : col, fit = t.Fits[row];
        if (at < fit && at < t.Rows[row].Count) return (t.Rows[row][at], -1);
        return (-1, t.Rows[row].Count > fit && p.X > t.X + t.W - MoreW - 8 ? row : -1);
    }

    int _overMore = -1;
    Tray? _overTray;

    /// <summary>What the mouse is on now.</summary>
    void Look()
    {
        var t = _mouse.X < 0 || _dragging ? null : TrayAt(_mouse);
        var (who, more) = t == null ? (-1, -1) : At(t, _mouse);
        MouseDefaultCursorShape = _dragging ? CursorShape.Drag : who >= 0 || more >= 0 || t != null && OnLatch(t, _mouse) ? CursorShape.PointingHand : t != null && _mouse.Y < CrewRules.Header ? CursorShape.Drag : CursorShape.Arrow;
        if (who != _hover || who >= 0) Over?.Invoke(who, who < 0 ? default : new Rect2(FaceAt(_trays[_spots[who].Drawer], _spots[who]), new Vector2(_face, _face)));
        if (who == _hover && more == _overMore && t == _overTray) return;
        var last = _overTray;
        (_hover, _overMore, _overTray) = (who, more, t);
        last?.Faces.QueueRedraw(); t?.Faces.QueueRedraw();
        last?.Metal.QueueRedraw(); t?.Metal.QueueRedraw();
        _top.QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm)
        {
            _mouse = mm.Position;
            if (_held != null) Pull();
            Look();
            return;
        }
        if (e is not InputEventMouseButton mb) return;
        if (mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            if (!_bar.Visible) return;
            if (mb.Pressed) { _scroll += mb.ButtonIndex == MouseButton.WheelUp ? -_rowH : _rowH; Lay(); }
            AcceptEvent();
            return;
        }
        if (mb.ButtonIndex != MouseButton.Left) return;
        AcceptEvent();
        _mouse = mb.Position;
        if (!mb.Pressed) { LetGo(); return; }
        if (TrayAt(mb.Position) is not { } t) return;
        if (OnLatch(t, mb.Position)) { Fasten(t, !t.Bolted); return; }
        if (mb.Position.Y < CrewRules.Header) { (_held, _heldFrom, _heldBy, _dragging) = (t, mb.Position.X, mb.Position.X - t.X, false); return; }
        var (who, more) = At(t, mb.Position);
        if (who >= 0) Picked?.Invoke(who);
        else if (more >= 0) Opened?.Invoke(t.Id, t.Rule.Crowd ? -1 : more);
    }

    void Fasten(Tray t, bool on)
    {
        if (t.Bolted == on) return;
        t.Bolted = on; t.Shake = 1;
        SoundDesk.Current?.Ui(on ? "deck_bolt" : "deck_free");
        Keep();
        Lay();
    }

    void Keep() => GameSettings.SetCrewDrawers(Ids(_order), Ids(_trays.Where(t => t.Bolted).Select(t => t.Id)));

    /// <summary>A header is held and the mouse moves: past a few pixels the drawer comes along, and the others make room.</summary>
    void Pull()
    {
        var t = _held!;
        if (!_dragging)
        {
            if (Mathf.Abs(_mouse.X - _heldFrom) < 7) return;
            _dragging = true;
            t.Bolted = false; t.Lift = 0.5f;
            MoveChild(t.Metal, _top.GetIndex() - 1);
            SoundDesk.Current?.Ui("deck_grab");
        }
        _heldX = Mathf.Clamp(_mouse.X - _heldBy, -4, Mathf.Max(0, _wide - t.W + 4));
        int a = Array.IndexOf(_order, t.Id);
        foreach (var o in _trays)
        {
            if (o == t || !o.Open || o.ToW < 30) continue;
            float mid = o.ToX + o.ToW / 2;
            int b = Array.IndexOf(_order, o.Id);
            if (!(a < b && _heldX + t.W > mid + 20 || a > b && _heldX < mid - 20)) continue;
            var order = _order.ToList();
            order.RemoveAt(a);
            order.Insert(order.IndexOf(o.Id) + (a < b ? 1 : 0), t.Id);
            Line(order.ToArray());
            Lay();
            break;
        }
        Wake();
    }

    void LetGo()
    {
        if (_held is not { } t) return;
        bool dragged = _dragging;
        (_held, _dragging) = (null, false);
        if (!dragged) { Opened?.Invoke(t.Id, -1); return; }
        // it bolts itself where it is dropped
        t.Bolted = true; t.Shake = 1;
        SoundDesk.Current?.Ui("deck_bolt");
        Keep();
        Lay();
    }

    public override string _GetTooltip(Vector2 at)
    {
        if (_dragging || TrayAt(at) is not { } t) return "";
        if (OnLatch(t, at)) return t.Bolted ? "Bolted down: it keeps this place and stays open.\nClick to free it." : "Click to bolt this drawer down:\nit keeps its place and stays open.";
        if (at.Y < CrewRules.Header) return $"{t.Rule.Name}: click for the whole list,\ndrag to move the drawer.";
        return At(t, at).More is var r and >= 0 ? $"{t.Rows[r].Count - t.Fits[r]} more. Click for all {t.Rows[r].Count}." : "";
    }

    // ---- paint -----------------------------------------------------------------------------------------------------

    static StyleBoxTexture? _soft;
    static void Shine(CanvasItem ci, Rect2 r, Color ink, float reach = 5) { _soft ??= RubberPaint.Soft(); _soft.ModulateColor = ink; ci.DrawStyleBox(_soft, r.Grow(reach)); }

    /// <summary>The rail they run on, under all of them.</summary>
    public override void _Draw()
    {
        if (_s == null) return;
        float y = Size.Y - CrewRules.Rail, h = CrewRules.Rail - 1;
        DrawRect(new Rect2(0, 0, Size.X, y), new Color(0, 0, 0, 0.45f));
        WornMetal.Plate(this, MetalPaint.Chamfer(new Rect2(0, y, Size.X, h), 1), new Color(0.34f, 0.33f, 0.32f), new Vector2(500, 70), 0.7f);
        for (float x = 12; x < Size.X - 14; x += 38) DrawRect(new Rect2(x, y + 2, 12, 2), new Color(0, 0, 0, 0.8f));
    }

    void DrawMetal(Layer on, Tray t)
    {
        var all = new Rect2(0, 0, t.W, Size.Y - CrewRules.Rail);
        if (!t.Shown) return;
        bool lifted = t.Up > 0.05f || _dragging && _held == t;
        if (lifted) { float l = _dragging && _held == t ? 1 : t.Up / 5; Shine(on, new Rect2(all.Position + new Vector2(2, 6), all.Size), new Color(0, 0, 0, 0.6f * l), 11); }
        on.DrawRect(all.Grow(0.5f), new Color(0.02f, 0.02f, 0.02f));
        var cut = new Vector2(700 + t.Id * 610, 12);
        bool over = _overTray == t && _mouse.Y >= 0 && _mouse.Y < CrewRules.Header || _held == t;
        WornMetal.Plate(on, MetalPaint.Chamfer(all, 2), over ? new Color(0.72f, 0.705f, 0.68f) : new Color(0.62f, 0.605f, 0.585f), cut, 0.8f);
        var glass = new Rect2(Rim, CrewRules.Header, Mathf.Max(0, t.W - 2 * Rim), High);
        on.DrawRect(glass.Grow(1), new Color(0.02f, 0.02f, 0.02f));
        WornMetal.Edge(on, new Vector2(glass.Position.X, glass.End.Y + 1), new Vector2(glass.End.X, glass.End.Y + 1), 0.4f, cut);
        float line = Mathf.Round(CrewRules.Header / 2 + HeadPx * 0.36f), room = t.W - 34;
        string name = MetalPaint.Fit(MetalPaint.Bold, t.Rule.Name, HeadPx, room);
        if (t.W > 40)
        {
            MetalPaint.Text(on, MetalPaint.Bold, new Vector2(9, line + 1), name, HeadPx, new Color(0, 0, 0, 0.6f));
            float x = MetalPaint.Text(on, MetalPaint.Bold, new Vector2(8, line), name, HeadPx, MetalPaint.Ink) + 6;
            string n = t.N.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
            if (x + MetalPaint.Width(MetalPaint.Bold, n, HeadPx) < t.W - 25)
            {
                MetalPaint.Text(on, MetalPaint.Bold, new Vector2(x + 1, line + 1), n, HeadPx, new Color(0, 0, 0, 0.6f));
                MetalPaint.Text(on, MetalPaint.Bold, new Vector2(x, line), n, HeadPx, t.N == 0 ? MetalPaint.InkFaint : t.Rule.Ink);
            }
        }
        if (t.W >= 60) DrawLatch(on, t);
    }

    /// <summary>The latch at the end of the header, and the two bolts it drives into the rail.</summary>
    void DrawLatch(Layer on, Tray t)
    {
        float b = Mathf.Clamp(t.Bolt, 0, 1.15f), foot = Size.Y - CrewRules.Rail, r = CrewRules.Header / 2 - 2;
        var amber = new Color(1, 0.66f, 0.24f);
        foreach (float x in new[] { 14f, t.W - 20 })
        {
            float h = 1.5f + b * (CrewRules.Rail - 2);
            on.DrawRect(new Rect2(x - 1, foot, 8, h + 1), new Color(0.07f, 0.065f, 0.05f));
            on.DrawRect(new Rect2(x, foot - 2, 6, h + 1), new Color(0.42f, 0.40f, 0.37f));
            on.DrawRect(new Rect2(x + 1.5f, foot - 2, 2, h + 1), new Color(0.84f, 0.81f, 0.76f));
            if (b > 0.5f) on.DrawRect(new Rect2(x, foot + h - 2, 6, 1.4f), amber with { A = Mathf.Min(1, (b - 0.5f) * 2) });
        }
        var c = new Vector2(t.W - 13, CrewRules.Header / 2);
        on.DrawCircle(c, r + 0.8f, new Color(0.06f, 0.055f, 0.05f), true, -1, true);
        if (b > 0.5f) Shine(on, new Rect2(c - new Vector2(r, r) * 0.7f, new Vector2(r, r) * 1.4f), amber with { A = 0.5f * (b - 0.5f) * 2 });
        on.DrawArc(c, r, 0, Mathf.Tau, 24, new Color(0.48f, 0.46f, 0.42f), 1, true);
        if (b > 0.02f) on.DrawArc(c, r - 1.8f, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * Mathf.Min(1, b), 20, b > 0.5f ? amber : new Color(0.4f, 0.38f, 0.34f), 1.6f, true);
        // the handle turns a quarter as the bolts go down
        on.DrawSetTransform(c, b * Mathf.Pi / 2);
        on.DrawRect(new Rect2(-r + 0.5f, -2, 2 * r - 1, 5), new Color(0.13f, 0.12f, 0.11f));
        on.DrawRect(new Rect2(-r + 0.5f, -2, 2 * r - 1, 2.2f), b > 0.5f ? new Color(1, 0.81f, 0.49f) : new Color(0.79f, 0.76f, 0.71f));
        on.DrawRect(new Rect2(-r + 0.5f, 0.2f, 2 * r - 1, 1.8f), b > 0.5f ? new Color(0.79f, 0.48f, 0.11f) : new Color(0.44f, 0.42f, 0.38f));
        on.DrawSetTransform(Vector2.Zero);
    }

    static readonly Color Wall = new(0.13f, 0.16f, 0.18f);

    /// <summary>One face: its cell of the sheet, or a dark plate till it is taken.</summary>
    void Face(CanvasItem on, int who, Rect2 at, Color tint)
    {
        if (_faces is { Texture: { } sheet } f && f.Has(who)) on.DrawTextureRectRegion(sheet, at, f.Cell(who), tint);
        else on.DrawRect(at, Wall * tint);
    }

    void DrawFaces(Layer on, Tray t)
    {
        var all = new Rect2(Vector2.Zero, on.Size);
        if (_s == null || all.Size.X < 4) return;
        SunkDisplay.Glass(on, all);
        float x0 = t.NamesW, tile = TileOf(t);
        for (int r = 1; r < CrewRules.Rows; r += 2) on.DrawRect(new Rect2(0, RowTop(r), all.Size.X, _rowH), new Color(0.75f, 0.85f, 0.95f, 0.035f));
        // the row's name: red while somebody in it needs help now, faint while nobody is in it
        var red = _trays.FirstOrDefault(x => x.Rule.Red);
        if (!t.Rule.Crowd && x0 > 6)
            for (int r = 0; r < t.Rows.Length; r++)
            {
                bool help = t.Rule.Trouble && red != null && red.Rows[r].Count > 0, any = help || t.Rows[r].Count > 0 || t.Rule.Trouble && _trays.Any(o => o.Rule.Trouble && o.Rows[r].Count > 0);
                var ink = help ? red!.Rule.Ink : any ? t.Rule.Light != null ? MetalPaint.Ink : MetalPaint.InkDim : new Color(0.40f, 0.43f, 0.46f);
                MetalPaint.Text(on, MetalPaint.Bold, new Vector2(5 - (t.ToNames == 0 ? NamesWide(t.Rule) - x0 : 0), Baseline(r, NamePx)), t.Rule.Rows[r], NamePx, ink);
            }
        var inset = FaceIn(t);
        bool keys = t.Rule.Trouble, named = t.Rule.Red || _tier > 0;
        // the rubber first, then every face, then every light: each kind in one go
        for (int r = 0; keys && r < t.Rows.Length; r++)
            for (int k = 0; k < t.Fits[r]; k++)
            {
                var at = Slot(t, r, k) + new Vector2(x0, 1);
                var key = new Rect2(at, new Vector2(named ? tile - 4 : _face + 3, _rowH - 2));
                bool lit = t.Rows[r][k] == _hover;
                on.DrawRect(key.Grow(0.6f), new Color(0.01f, 0.01f, 0.012f));
                RubberPaint.Pad(on, key, lit ? new Color(1.35f, 1.33f, 1.3f) : Colors.White);
            }
        for (int r = 0; r < t.Rows.Length; r++)
            for (int k = 0; k < t.Fits[r]; k++)
            {
                int who = t.Rows[r][k];
                if (_flight[who] == null) Face(on, who, new Rect2(Slot(t, r, k) + new Vector2(x0, 0) + inset, new Vector2(_face, _face)), t.Rule.Dim);
            }
        if (t.Rule.Light is { } light)
            for (int r = 0; r < t.Rows.Length; r++)
                for (int k = 0; k < t.Fits[r]; k++)
                    if (_flight[t.Rows[r][k]] == null) Lamp(on, t.Rule, Slot(t, r, k) + new Vector2(x0, 0) + inset, light);
        if (named) Names(on, t, x0 + inset.X + _face + 5, tile - inset.X - _face - 11);
        for (int r = 0; r < t.Rows.Length; r++)
        {
            int more = t.Rows[r].Count - t.Fits[r];
            if (more <= 0) continue;
            bool hot = _overTray == t && _overMore == r;
            string n = "+" + more.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var ink = hot ? Colors.White : t.Rule.Trouble ? t.Rule.Ink : MetalPaint.InkDim.Lerp(MetalPaint.Ink, 0.5f);
            if (t.Rule.Crowd)
            {
                // a key of its own the whole height of the display: "+232 ALL"
                var key = new Rect2(all.End.X - MoreW - 7, 2, MoreW + 5, all.Size.Y - 4);
                on.DrawRect(key.Grow(0.6f), new Color(0.01f, 0.01f, 0.012f));
                RubberPaint.Pad(on, key, hot ? new Color(1.35f, 1.33f, 1.3f) : Colors.White);
                int px = MetalPaint.FitSize(MetalPaint.Bold, n, 13, 9, key.Size.X - 6);
                float mid = key.GetCenter().Y;
                MetalPaint.Text(on, MetalPaint.Bold, new Vector2(Mathf.Round(key.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, n, px) / 2), Mathf.Round(mid - 2)), n, px, ink);
                MetalPaint.Text(on, MetalPaint.Bold, new Vector2(Mathf.Round(key.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, "ALL", 10) / 2), Mathf.Round(mid + 11)), "ALL", 10, MetalPaint.InkDim);
            }
            else MetalPaint.Text(on, MetalPaint.Bold, new Vector2(all.End.X - 5 - MetalPaint.Width(MetalPaint.Bold, n, NamePx), Baseline(r, NamePx)), n, NamePx, ink);
        }
    }

    float Baseline(int row, int px) => Mathf.Round(RowTop(row) + _rowH / 2 + px * 0.36f);

    /// <summary>The small light on somebody: a line under the face, or for a key the red bar beside it.</summary>
    void Lamp(CanvasItem on, CrewRules.Drawer d, Vector2 face, Color ink)
    {
        bool bar = d.Red || d.Trouble && _tier > 0;
        var line = bar ? new Rect2(face.X - 5, face.Y + 0.5f, 2.5f, _face - 1) : new Rect2(face.X + 0.5f, face.Y + _face, _face - 1, 1.6f);
        on.DrawRect(line.Grow(1.2f), ink with { A = 0.22f * ink.A });
        on.DrawRect(line, ink);
    }

    void Names(Layer on, Tray t, float x, float room)
    {
        int px = _rowH >= 19 ? 13 : 12;
        var tint = t.Rule.Trouble || t.Rule.Light != null ? MetalPaint.Ink : t.Rule.Crowd ? new Color(0.46f, 0.52f, 0.68f) : MetalPaint.InkDim;
        bool doing = _tier == 2;
        for (int r = 0; r < t.Rows.Length; r++)
            for (int k = 0; k < t.Fits[r]; k++)
            {
                int who = t.Rows[r][k];
                var at = Slot(t, r, k);
                float y = Mathf.Round(at.Y + _rowH / 2 + px * 0.36f);
                string name = MetalPaint.Fit(MetalPaint.Bold, _s!.Colonists[who].Name, px, room);
                float end = MetalPaint.Text(on, MetalPaint.Bold, new Vector2(at.X + x, y), name, px, who == _hover ? Colors.White : tint);
                if (!doing || Words?.Invoke(_soul[who]) is not { } w) continue;
                // how rested they are, small, beside the name: amber and red where the meter on their card turns
                float rest = (float)_s.Colonists[who].Rested;
                end = MetalPaint.Text(on, MetalPaint.Face, new Vector2(end + 7, y), $"rest {Mathf.RoundToInt(rest * 100)}%", px - 2, rest < CrewRules.RestRed ? MetalPaint.Red : rest < CrewRules.RestAmber ? MetalPaint.Amber : MetalPaint.InkDim);
                string say = w.Ills.Count > 0 ? w.Why : w.Doing;
                float left = at.X + x + room - end - 8;
                if (left > 30) MetalPaint.Text(on, MetalPaint.Face, new Vector2(end + 8, y), MetalPaint.Fit(MetalPaint.Face, say, px - 1, left), px - 1, w.Ills.Count > 0 ? t.Rule.Ink : tint with { A = 0.7f });
            }
    }

    /// <summary>What somebody is doing in words, for the tiles that have room for it.</summary>
    public Func<Soul, SoulWords>? Words { get; set; }

    /// <summary>Over everything: the faces on their way, who is picked and who the mouse is on.</summary>
    void DrawTop(Layer on)
    {
        foreach (var f in _flying)
        {
            var now = _spots[f.Who];
            float go = 1 - f.Left, ease = go * go * (3 - 2 * go), lift = f.Wait > 0 ? 0 : Mathf.Sin(Mathf.Min(1, f.Left) * Mathf.Pi), seen = Mathf.Lerp(f.From, now.Seen ? 1 : 0, ease);
            if (seen < 0.02f) continue;
            var at = f.At - new Vector2(0, 3 * lift);
            if (lift > 0.05f) on.DrawRect(new Rect2(at + new Vector2(-1, 2 + 4 * lift), new Vector2(_face + 2, _face + 1)), new Color(0, 0, 0, 0.45f * lift * seen));
            var tint = f.FromTint.Lerp(TintOf(now), ease);
            Face(on, f.Who, new Rect2(at, new Vector2(_face, _face)), tint with { A = seen });
            var ink = LightOf(now);
            if (f.FromLight.A > 0 && go < 1) Lamp(on, CrewRules.Drawers[now.Drawer], at, f.FromLight with { A = (1 - ease) * seen });
            if (ink.A > 0) Lamp(on, CrewRules.Drawers[now.Drawer], at, ink with { A = ease * seen });
        }
        foreach (var (who, ink) in new[] { (_picked, new Color(1, 0.82f, 0.28f)), (_hover, new Color(1, 1, 1, 0.85f)) })
        {
            if (who < 0 || who >= _spots.Length || _spots[who] is not { Drawer: >= 0, Seen: true } p || _flight[who] != null) continue;
            var t = _trays[p.Drawer];
            var at = new Rect2(FaceAt(t, p), new Vector2(_face, _face));
            if (at.End.X > t.X + t.W - Rim || at.Position.Y < CrewRules.Header - 2 || at.End.Y > CrewRules.Header + High + 1) continue;
            on.DrawRect(at.Grow(0.5f), ink, false, 1.5f);
        }
    }

    /// <summary>Everybody in a drawer, or in one row of it, the worst off first.</summary>
    public List<Soul> In(int drawer, int row) => _souls.Where(p => _in[p.Index] >= 0 && _in[p.Index] / 100 == drawer && (row < 0 || _in[p.Index] % 100 == row)).ToList();
}
