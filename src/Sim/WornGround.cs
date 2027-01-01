using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// How worn ground LOOKS (real tracks, 24 Dec; Ivo: "It should take YEARS for a full packed road to appear for a regular route"): every pass of a vehicle or a walker, kept on the
/// line it really took. A picture only, as the footpaths are: grades, speeds and the planner stay with Roads.cs, which counts tonnes and is capped.
///
/// A way is a string of spots. A pass that goes by a spot, the same way round or back, within a stride of its line, is added to it: the spot moves to the mean line
/// and counts one more. A pass further off makes a way of its own; a way much used reaches further, so trips that never take quite the same line wear one road. So a regular route is a few hundred spots however often it is driven, and years fit in a small save.
/// Four layers at their own pace: passes (packed ground, years: the more, the slower it goes), ruts (months), loose dust (weeks), and the wind's dust over all of it, one
/// number for the colony, which a storm raises to rules.dust_storm. The last trips' own marks are a short list with their times (MarkTrack).
/// Every field may be missing from a save (the format stays): it then starts from the tracks, the graded cells and the trodden cells the save has.
/// Cost: a look in nine small cells every look_wheel_m a vehicle goes and every look_boot_m of a walk as it sets off; a pass over the spots once a sol and one copy each look_show_h.
/// </summary>
public sealed partial class Colony
{
    [SaveMayLack] WornSpot[] _gwSpot = Array.Empty<WornSpot>();
    [SaveMayLack] int _gwN, _gwVersion;
    [SaveMayLack] bool _gwBegun;                                  // false in a save from before this: seeded on the first tick
    [SaveMayLack] double _gwShownS = double.NegativeInfinity, _gwStormSol = -1, _gwDust;
    [SaveMayLack] float[] _gwAt = Array.Empty<float>();           // per vehicle: x, y and heading of its last spot
    [SaveMayLack] TrackMark[] _trackMark = Array.Empty<TrackMark>();   // where wheels went in the last sols, oldest first
    [SaveMayLack] int _tmN;

    [NotSaved] Dictionary<int, int>? _gwFirst;                    // cell to its first spot
    /// <summary>What the search needs of a spot, packed: where, which way (cos, sin) and the next in its cell. Kept as the spot moves.</summary>
    struct WornLine { public float X, Y, Dx, Dy; public int Next; public bool Boots; }
    [NotSaved] WornLine[] _gwLine = Array.Empty<WornLine>();
    [NotSaved] WornSnap? _gwSnap;
    [NotSaved] TrackMark[]? _gwMarks;
    [NotSaved] double _gwMarksS = double.NegativeInfinity;

    /// <summary>The rules a pass needs, read once: a thousand people take a hundred steps a second.</summary>
    sealed record WornReach(float BootM, float BootAsideM, float WheelM, float WheelAsideM, float WheelWornM, float Full);
    [NotSaved] WornReach? _gwReach;
    const float GwCellM = 2;

    void CopyWorn(Colony o)
    {
        _gwBegun = o._gwBegun; _gwDust = o._gwDust; _gwStormSol = o._gwStormSol; _gwVersion = o._gwVersion; _gwShownS = o._gwShownS;
        _gwSpot = (WornSpot[])o._gwSpot.Clone(); _gwN = o._gwN; _gwAt = (float[])o._gwAt.Clone(); _trackMark = (TrackMark[])o._trackMark.Clone(); _tmN = o._tmN;
        _gwSnap = o._gwSnap;   // never changed once made: shared
    }

    /// <summary>A pass over (x, y) heading h: n passes of a vehicle this wide (0: boots), shared between the spot before it and the one after, or a new spot.</summary>
    void WearLook(double x, double y, double h, double bend, double wide, ulong who, float n)
    {
        bool boots = wide <= 0;
        var r = _gwReach ??= new WornReach((float)VR.Need("look_boot_m"), (float)VR.Need("look_boot_aside_m"), (float)VR.Need("look_wheel_m"), (float)VR.Need("look_wheel_aside_m"),
            (float)VR.Need("look_wheel_aside_worn_m"), MathF.Log(1 + (float)VR.Need("look_wheel_aside_passes")));
        float step = boots ? r.BootM : r.WheelM, aside = boots ? r.BootAsideM : r.WheelAsideM;
        const float SameWay = 0.9f, SameWide = 0.15f, MostUsed = 0.3f, MovedM = 0.7f;
        if (_gwFirst == null) IndexWorn();
        int ci = (int)Math.Floor(x / GwCellM), cj = (int)Math.Floor(y / GwCellM);
        float hx = (float)Math.Cos(h), hy = (float)Math.Sin(h);
        // the more a way is used the further it reaches: up to `far` aside, whatever the width. Of the ways in reach the pass goes to the most used
        float far = boots ? aside : r.WheelWornM, full = r.Full, most = 0, reach = MathF.Sqrt(step * step + far * far), fx = (float)x, fy = (float)y;
        int Cell(double at) => (int)Math.Floor(at / GwCellM);
        // a spot moves with its mean line but stays filed where it began, so look a little further than it reaches
        double look = reach + (boots ? 0 : MovedM);
        Span<(int K, float S)> near = stackalloc (int, float)[64]; int nears = 0;
        int back = -1, on = -1; float backS = -step, onS = step;
        for (int j = Cell(y - look); j <= Cell(y + look); j++)
            for (int i = Cell(x - look); i <= Cell(x + look); i++)
            {
                if (!_gwFirst!.TryGetValue(GwKey(i, j), out int k)) continue;
                for (; k >= 0; k = _gwLine[k].Next)
                {
                    ref var l = ref _gwLine[k];
                    float dx = fx - l.X, dy = fy - l.Y;
                    if (dx * dx + dy * dy > reach * reach || l.Boots != boots) continue;
                    float qx = l.Dx, qy = l.Dy, way = qx * hx + qy * hy;
                    if (Math.Abs(way) < SameWay) continue;
                    ref var q = ref _gwSpot[k];
                    float s = dx * qx + dy * qy, off = dy * qx - dx * qy - q.Bend * s * s / 2;
                    float used = boots ? 0 : Math.Min(1, MathF.Log(Math.Max(1, q.Passes)) / full);
                    if (Math.Abs(off) > aside + (far - aside) * used || Math.Abs(s) >= step) continue;
                    if (who != 0) { q.Who |= who; who |= q.Who; }   // a route is shared by whoever drives it, wide or narrow
                    if (Math.Abs(q.WideM - wide) > SameWide + used * wide) continue;
                    if (nears < near.Length) { near[nears++] = (k, way < 0 ? -s : s); most = Math.Max(most, q.Passes); }
                }
            }
        foreach (var (k, s) in near[..nears])
        {
            if (_gwSpot[k].Passes < most * MostUsed) continue;
            if (s >= 0 && s < onS) { on = k; onS = s; }          // the pass is past it
            if (s < 0 && s > backS) { back = k; backS = s; }
        }
        float left = n;
        if (on >= 0 && back >= 0) { float w = -backS / (onS - backS); Add(on, w * n); Add(back, (1 - w) * n); return; }
        int one = on >= 0 ? on : back;
        if (one >= 0) { float w = 1 - (on >= 0 ? onS : -backS) / step; Add(one, w * n); left = (1 - w) * n; if (w > 0.5f) return; }
        if (_gwN == _gwSpot.Length) Array.Resize(ref _gwSpot, Math.Max(1024, _gwN * 3 / 2));
        if (_gwLine.Length < _gwSpot.Length) Array.Resize(ref _gwLine, _gwSpot.Length);
        int at = _gwN++, key = GwKey(ci, cj);
        _gwSpot[at] = new WornSpot { X = (float)x, Y = (float)y, H = (float)h, Bend = (float)bend, WideM = (float)Math.Max(0, wide), Passes = left, Ruts = left, Loose = left, UsedSol = GwSol, Cell = key, Who = who };
        _gwLine[at] = LineOf(_gwSpot[at], _gwFirst!.TryGetValue(key, out int was) ? was : -1); _gwFirst[key] = at;

        void Add(int k, float w)
        {
            ref var q = ref _gwSpot[k];
            float qx = _gwLine[k].Dx, qy = _gwLine[k].Dy, way = qx * hx + qy * hy;
            float s = ((float)x - q.X) * qx + ((float)y - q.Y) * qy, off = ((float)y - q.Y) * qx - ((float)x - q.X) * qy - q.Bend * s * s / 2;
            float share = w / (Math.Min(q.Passes, 60) + w);       // an old way hardly moves
            float turn = (qx * hy - qy * hx) * Math.Sign(way) - q.Bend * s;
            q.X -= qy * off * share; q.Y += qx * off * share;
            q.H += turn * share; q.Bend += ((float)bend * Math.Sign(way) - q.Bend) * share;
            if (!boots) q.WideM += ((float)wide - q.WideM) * share;
            q.Passes += w; q.Ruts += w; q.Loose += w; q.UsedSol = GwSol;
            _gwLine[k] = LineOf(q, _gwLine[k].Next);
        }
    }

    float GwSol => (float)(_time / M.SolS);
    static int GwKey(int i, int j) => (i & 0xFFFF) | j << 16;

    void IndexWorn()
    {
        _gwFirst = new Dictionary<int, int>(_gwN);
        if (_gwLine.Length < _gwSpot.Length) _gwLine = new WornLine[_gwSpot.Length];
        for (int k = 0; k < _gwN; k++) { int key = _gwSpot[k].Cell; _gwLine[k] = LineOf(_gwSpot[k], _gwFirst.TryGetValue(key, out int was) ? was : -1); _gwFirst[key] = k; }
    }
    static WornLine LineOf(in WornSpot q, int next) => new() { X = q.X, Y = q.Y, Dx = MathF.Cos(q.H), Dy = MathF.Sin(q.H), Next = next, Boots = q.WideM <= 0 };

    /// <summary>Vehicle v goes by here: a spot every look_wheel_m, with the bend it is in.</summary>
    void WearLookBy(int v, double x, double y, double h)
    {
        if (_sealed) return;
        if (_gwAt.Length != VehicleCount * 3) { int had = _gwAt.Length; Array.Resize(ref _gwAt, VehicleCount * 3); for (int k = had; k < _gwAt.Length; k++) _gwAt[k] = float.MaxValue; }
        double dx = x - _gwAt[3 * v], dy = y - _gwAt[3 * v + 1], d = Math.Sqrt(dx * dx + dy * dy), step = VR.Need("look_wheel_m");
        if (d < step) return;
        double turn = Math.IEEERemainder(h - _gwAt[3 * v + 2], 2 * Math.PI);
        double bend = d < 2 * step ? turn / d * (dx * Math.Cos(h) + dy * Math.Sin(h) < 0 ? -1 : 1) : 0;
        _gwAt[3 * v] = (float)x; _gwAt[3 * v + 1] = (float)y; _gwAt[3 * v + 2] = (float)h;
        WearLook(x, y, h, Math.Clamp(bend, -0.1, 0.1), KindOf(v).FootprintW, 1UL << v % 64, 1);
    }

    /// <summary>A walk, once when it sets off, as WalkedOver.</summary>
    void WearLookWalk(double x0, double y0, double x1, double y1, ReadOnlySpan<double> via)
    {
        double step = VR.Need("look_boot_m"), left = step / 2, ax = x0, ay = y0;
        for (int k = 0; k <= via.Length / 2; k++)
        {
            var (bx, by) = k < via.Length / 2 ? (via[2 * k], via[2 * k + 1]) : (x1, y1);
            double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            if (len > 1e-6)
            {
                double ux = (bx - ax) / len, uy = (by - ay) / len, h = Math.Atan2(uy, ux);
                for (; left < len; left += step) WearLook(ax + ux * left, ay + uy * left, h, 0, 0, 0, 1);
                left -= len;
            }
            (ax, ay) = (bx, by);
        }
    }

    /// <summary>Each tick, cheap unless the hour turned: the dust falls or settles, once a sol each layer fades at its own pace, and the picture is due again.</summary>
    void FadeWorn(double tEnd)
    {
        if (_sealed) return;
        BeginWorn();
        double dt = M.Dt / M.SolS, storm = VR.Need("dust_storm"), calm = VR.Need("dust_calm");
        if (_insolation < 1)
        {
            // the thicker the air, the quicker it falls: a storm's peak covers everything in a sol or two, its edges hardly count
            double fall = 1 - Math.Exp(-dt * (1 - _insolation) / VR.Need("dust_fall_sols"));
            _gwDust += (storm - _gwDust) * fall; _gwStormSol = tEnd / M.SolS;
        }
        else _gwDust += (calm - _gwDust) * (1 - Math.Exp(-dt / VR.Need("dust_settle_sols")));
        if (tEnd - _gwShownS >= VR.Need("look_show_h") * 3600)
        {
            if (_insolation < 1 && _gwShownS > 0)
            {   // it fills the last marks in the dust
                float keep = (float)Math.Exp(-(tEnd - _gwShownS) / M.SolS * (1 - _insolation) / VR.Need("dust_fall_sols"));
                for (int k = 0; k < _gwN; k++) _gwSpot[k].Loose *= keep;
            }
            _gwShownS = tEnd; _gwVersion++;
        }
        double at = VR.Need("wear_grade_h"), was = LocalHourAt(tEnd - M.Dt), now = LocalHourAt(tEnd);
        if (_gwN == 0 || !(was < at && now >= at)) return;
        float sol = GwSol, ruts = (float)Math.Pow(0.5, 1 / VR.Need("look_ruts_half_sols")), loose = (float)Math.Pow(0.5, 1 / VR.Need("look_loose_half_sols")), old = (float)VR.Need("look_old_passes");
        float footGrace = (float)VR.Need("foot_fade_grace_sols"), footFade = 1 - (float)VR.Need("foot_fade_per_sol"), grace = (float)VR.Need("wear_fade_grace_sols"), fade = 1 - (float)VR.Need("wear_fade_per_sol");
        int keepN = 0;
        for (int k = 0; k < _gwN; k++)
        {
            var q = _gwSpot[k];
            bool boots = q.WideM <= 0;
            if (sol - q.UsedSol > (boots ? footGrace : grace)) q.Passes *= 1 - (boots ? footFade : fade) / (1 + q.Passes / old);
            q.Ruts *= ruts; q.Loose *= loose;
            if (q.Passes < 0.25f) continue;   // blown over
            _gwSpot[keepN++] = q;
        }
        int most = (int)VR.Need("look_most_spots");
        if (keepN > most)
        {   // surveys go somewhere new every day: the faintest go, and of those alike the oldest
            float Worth(in WornSpot q) => q.Passes / (1 + Math.Max(0, sol - q.UsedSol) / grace);
            var worth = new float[keepN]; for (int k = 0; k < keepN; k++) worth[k] = Worth(_gwSpot[k]);
            var sorted = (float[])worth.Clone(); Array.Sort(sorted); float least = sorted[keepN - most * 9 / 10];
            int kept = 0; for (int k = 0; k < keepN; k++) if (worth[k] > least) _gwSpot[kept++] = _gwSpot[k];
            keepN = kept;
        }
        if (keepN != _gwN) { Array.Clear(_gwSpot, keepN, _gwN - keepN); _gwN = keepN; _gwFirst = null; }
    }

    /// <summary>An older save knows no ways yet: before its first tick or its first picture, whichever comes first (it may open paused), they come from what it has.</summary>
    void BeginWorn() { if (!_gwBegun) { _gwBegun = true; SeedWorn(); _gwVersion++; } }

    WornSnap? WornPicture()
    {
        if (!_sealed) BeginWorn();
        if (_gwVersion == 0) return null;
        if (_gwSnap is { } s && s.Version == _gwVersion) return s;
        return _gwSnap = new WornSnap(_gwVersion, _gwSpot.AsSpan(0, _gwN).ToArray(), (float)_gwDust, _gwStormSol);
    }

    /// <summary>Vehicle v leaves its tread here: kept with its time for rules.look_marks_sols, apart from the long ring of places.</summary>
    void MarkTrack(int v, double x, double y, double h)
    {
        if (_tmN == _trackMark.Length)
        {
            // out with the old ones first; the oldest half goes when there are more than the ring of places holds
            float since = GwSol - (float)VR.Need("look_marks_sols");
            int drop = 0; while (drop < _tmN && _trackMark[drop].Sol < since) drop++;
            if (_tmN - drop >= _trackXY.Length / 2) drop += (_tmN - drop) / 2;
            Array.Copy(_trackMark, drop, _trackMark, 0, _tmN -= drop);
            if (_tmN > _trackMark.Length / 2) Array.Resize(ref _trackMark, Math.Max(256, _trackMark.Length * 2));
            if (_trackMark.Length == 0) _trackMark = new TrackMark[256];
        }
        _trackMark[_tmN++] = new TrackMark { X = (float)x, Y = (float)y, H = (float)h, Sol = GwSol, WideM = (float)KindOf(v).FootprintW, Veh = v };
    }

    /// <summary>The marks made before time t, for a leg planned then: a save loaded on the way plans it again on the same ones, not on those the leg itself has made since.</summary>
    TrackMark[] MarksBefore(double t)
    {
        float sol = (float)(t / M.SolS); int n = _tmN;
        while (n > 0 && _trackMark[n - 1].Sol > sol) n--;
        return _trackMark.AsSpan(0, n).ToArray();
    }

    /// <summary>The marks of a save that has only the places: their headings from the places beside them, an age nobody can tell.</summary>
    TrackMark[] OldMarks()
    {
        int cap = _trackXY.Length / 2, start = _trackN < cap ? 0 : _trackHead;
        var marks = new TrackMark[_trackN];
        (double X, double Y) At(int k) { int q = (start + k) % cap; return (_trackXY[2 * q], _trackXY[2 * q + 1]); }
        double far = 3 * VR.Need("track_spacing_m");
        bool Far((double X, double Y) p, (double X, double Y) q) => (p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y) > far * far;
        float wide = VehicleCount > 0 ? (float)KindOf(0).FootprintW : 2.4f, sol = GwSol - (float)VR.Need("look_old_save_sols");
        for (int k = 0; k < _trackN; k++)
        {
            var at = At(k); var a = k > 0 ? At(k - 1) : at; var b = k + 1 < _trackN ? At(k + 1) : at;
            if (Far(a, at)) a = at;
            if (Far(b, at)) b = at;
            marks[k] = new TrackMark { X = (float)at.X, Y = (float)at.Y, H = (float)Math.Atan2(b.Y - a.Y, b.X - a.X), Sol = sol, WideM = wide, Veh = -1 };
        }
        return marks;
    }

    /// <summary>The last trips' marks, oldest first, made again at most every look_marks_s: they are not copied for each metre driven.</summary>
    TrackMark[] MarksPicture()
    {
        if (_gwMarks != null && _time - _gwMarksS < VR.Need("look_marks_s")) return _gwMarks;
        float since = GwSol - (float)VR.Need("look_marks_sols");
        int from = 0; while (from < _tmN && _trackMark[from].Sol < since) from++;
        _gwMarksS = _time;
        return _gwMarks = _trackMark.AsSpan(from, _tmN - from).ToArray();
    }

    // ---- a save from before this

    void SeedWorn()
    {
        if (_gwN > 0) return;
        // the wheels' real lines first, then what the graded cells say of how often
        if (_trackN > 0)
        {
            var marks = OldMarks();
            if (_tmN == 0) { _trackMark = marks[^Math.Min(marks.Length, (int)VR.Need("look_old_save_marks"))..]; _tmN = _trackMark.Length; }
            double step = VR.Need("look_wheel_m"), far = 3 * VR.Need("track_spacing_m");
            for (int k = 0; k + 1 < _trackN; k++)
            {
                var a = marks[k]; var b = marks[k + 1];
                double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
                if (len > far || len < 0.5) continue;
                double turn = Math.IEEERemainder(b.H - a.H, 2 * Math.PI);
                for (double s = 0; s < len; s += step) WearLook(a.X + dx * s / len, a.Y + dy * s / len, a.H + turn * s / len, turn / len, a.WideM, 1, 1);
            }
        }
        if (_rdN > 0)
        {
            double cell = VR.Need("wear_cell_m"), pass = VR.Need("look_pass_t"); var w = M.World;
            int gw = (int)Math.Ceiling(w.WidthM / cell);
            var most = new Dictionary<int, float>();
            int CellOf(in WornSpot q) => (int)Math.Floor((q.X - w.X0) / cell) + (int)Math.Floor((w.Y1 - q.Y) / cell) * gw;
            for (int k = 0; k < _gwN; k++) { int c = CellOf(_gwSpot[k]); most[c] = Math.Max(most.GetValueOrDefault(c), _gwSpot[k].Passes); }
            var driven = new Dictionary<int, double>(); for (int k = 0; k < _rdN; k++) driven[_rdCell[k]] = _rdWear[k];
            for (int k = 0; k < _gwN; k++)
            {
                ref var q = ref _gwSpot[k]; int c = CellOf(q);
                if (driven.TryGetValue(c, out double t)) q.Passes = q.Ruts = Math.Max(q.Passes, (float)(t / pass) * q.Passes / most[c]);
            }
            float wide = VehicleCount > 0 ? (float)KindOf(0).FootprintW : 2.4f;
            // only where wheels went: a cell the boots alone packed is far under a pass here and shows in the trodden cells below
            SeedCells(_rdCell, k => _rdWear[k] / pass, _rdN, gw, w.X0, w.Y1, cell, wide, c => !most.ContainsKey(c), VR.Need("wear_prints_t") / pass);
        }
        if (_ftN > 0) { var (gx, gy, cell, n) = FootGrid(); SeedCells(_ftCell, k => _ftWalks[k], _ftN, n, gx, gy, cell, 0, _ => true, 1); }
        float grace = (float)VR.Need("look_old_save_sols");
        for (int k = 0; k < _gwN; k++) { ref var q = ref _gwSpot[k]; q.UsedSol = GwSol - grace; q.Loose = Math.Min(q.Loose, 2); }
    }

    /// <summary>Ways through cells that only know how often: each cell worn in a line, by the cells about it, gives its passes to the way along that line.</summary>
    void SeedCells(int[] cells, Func<int, double> passes, int n, int gw, double x0, double y1, double cell, double wide, Func<int, bool> take, double least)
    {
        var had = new Dictionary<int, double>(n);
        for (int k = 0; k < n; k++) had[cells[k]] = passes(k);
        for (int k = 0; k < n; k++)
        {
            int c = cells[k]; double own = passes(k);
            if (own < least || !take(c)) continue;
            double sum = 0, mx = 0, my = 0, xx = 0, yy = 0, xy = 0;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                    if (had.TryGetValue(c + i + j * gw, out double w)) { sum += w; mx += w * i; my -= w * j; }
            if (sum <= 0) continue;
            mx /= sum; my /= sum;
            for (int j = -2; j <= 2; j++)
                for (int i = -2; i <= 2; i++)
                    if (had.TryGetValue(c + i + j * gw, out double w)) { double dx = i - mx, dy = -j - my; xx += w * dx * dx; yy += w * dy * dy; xy += w * dx * dy; }
            double one = Math.Sqrt((xx - yy) * (xx - yy) + 4 * xy * xy) / (xx + yy + 1e-9);   // 1: all in a line, 0: trodden all about
            if (one < 0.3) continue;
            double h = 0.5 * Math.Atan2(2 * xy, xx - yy), cx = x0 + (c % gw + 0.5) * cell, cy = y1 - (c / gw + 0.5) * cell;
            // onto the line through the middle of what lies about it
            double off = (-mx * Math.Sin(h) + my * Math.Cos(h)) * cell;
            cx -= Math.Sin(h) * off; cy += Math.Cos(h) * off;
            float share = (float)(own / Math.Max(1, Math.Ceiling(cell / VR.Need(wide > 0 ? "look_wheel_m" : "look_boot_m"))));
            for (double s = -cell / 2 + 0.25 * cell; s < cell / 2; s += cell / 2) WearLook(cx + Math.Cos(h) * s, cy + Math.Sin(h) * s, h, 0, wide, wide > 0 ? 1UL : 0, Math.Max(0.5f, wide > 0 ? (float)own / 2 : share / 2));
        }
    }
}
