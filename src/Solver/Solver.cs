namespace MarsColony.Solver;

public enum CutReason : byte
{
    None,
    /// <summary>The net ran dry in this band: nothing free, store empty.</summary>
    Short,
    /// <summary>The store still holds charge, but this band may not draw it under its reserve floor.</summary>
    BatteryFloor,
    /// <summary>The store could give more, but not this fast (discharge limit).</summary>
    StoreRate,
    /// <summary>Its share was under its converter's min_load, so it got nothing.</summary>
    MinLoad,
    /// <summary>Plenty here, but its converter was held back by another input.</summary>
    InputShort,
}

/// <summary>One cut: who, how much, why. Amounts are per tick (J or kg).</summary>
public struct Cut
{
    public int Demand, Owner, Net, Band;
    public double Asked, Got;
    public CutReason Reason;
    /// <summary>For MinLoad: why the band was short. For InputShort: the reason on the limiting net.</summary>
    public CutReason Cause;
    /// <summary>For InputShort: the net that held the converter back.</summary>
    public int LimitNet;
}

/// <summary>Filled anew every tick: no save holds it, and one from before it was there still loads.</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class EachTickAttribute : Attribute;

/// <summary>
/// One tick's question, as flat arrays. Each net is one resource pool: free supply (generation this tick),
/// one pooled store, and the demands on it. A demand belongs to a converter (it scales with the converter's run)
/// or stands alone (crew breathing, a lamp). Sim fills this; the solver never reads game state.
/// </summary>
public sealed class Problem
{
    public int Bands;

    public int NetCount;
    public double[] Free = Array.Empty<double>();
    public double[] StoreLevel = Array.Empty<double>();
    public double[] StoreCap = Array.Empty<double>();
    /// <summary>Most the store can deliver this tick (after losses).</summary>
    public double[] StoreOut = Array.Empty<double>();
    /// <summary>Most the store can take this tick (before losses).</summary>
    public double[] StoreIn = Array.Empty<double>();
    public double[] EffIn = Array.Empty<double>();
    public double[] EffOut = Array.Empty<double>();
    /// <summary>[net * Bands + band]: the share of capacity a band may not draw below.</summary>
    public double[] Floor = Array.Empty<double>();
    /// <summary>[net * Bands + band]: the free supply this band leaves for the store, which charges first.</summary>
    [EachTick] public double[] Charge = Array.Empty<double>();

    /// <summary>All of a converter's demands sit in one band: its building's or its part's.</summary>
    public int DemandCount;
    public int[] DNet = Array.Empty<int>();
    public int[] DBand = Array.Empty<int>();
    public int[] DConv = Array.Empty<int>();
    public int[] DOwner = Array.Empty<int>();
    /// <summary>Amount at full run (converters) or the whole ask (standalone).</summary>
    public double[] DFull = Array.Empty<double>();
    /// <summary>min_load: the least share of DFull it may run at, else nothing.</summary>
    public double[] DMin = Array.Empty<double>();

    public int ConvCount;
    /// <summary>The converter's wanted run, 0..1, from its store targets.</summary>
    public double[] ConvWant = Array.Empty<double>();

    public void Size(int nets, int demands, int convs, int bands)
    {
        Bands = bands;
        NetCount = nets; DemandCount = demands; ConvCount = convs;
        Grow(ref Free, nets); Grow(ref StoreLevel, nets); Grow(ref StoreCap, nets); Grow(ref StoreOut, nets);
        Grow(ref StoreIn, nets); Grow(ref EffIn, nets); Grow(ref EffOut, nets); Grow(ref Floor, nets * bands); Grow(ref Charge, nets * bands);
        Grow(ref DNet, demands); Grow(ref DBand, demands); Grow(ref DConv, demands); Grow(ref DOwner, demands);
        Grow(ref DFull, demands); Grow(ref DMin, demands);
        Grow(ref ConvWant, convs);
    }

    internal static void Grow<T>(ref T[] a, int n) { if (a.Length < n) Array.Resize(ref a, Math.Max(n, a.Length * 2)); }
}

public sealed class Result
{
    public double[] Grant = Array.Empty<double>();
    public CutReason[] Reason = Array.Empty<CutReason>();
    public int[] LimitNet = Array.Empty<int>();
    public double[] ConvRun = Array.Empty<double>();
    public double[] FromFree = Array.Empty<double>();
    public double[] FromStore = Array.Empty<double>();
    public double[] ToStore = Array.Empty<double>();
    public double[] Curtailed = Array.Empty<double>();
    public Cut[] Cuts = Array.Empty<Cut>();
    public int CutCount;
    /// <summary>How often shares were worked out this tick (0: nothing was short).</summary>
    public int Passes;
}

/// <summary>
/// The dumb solver (ARCHITECTURE.md section 4). Bands in order, life support first; a band is settled before the next one is asked.
/// Per net: free supply first (but for what the store charges with before this band), then the store down to the band's floor. Inside a band everyone's share of what they asked rises
/// together. When a net runs dry, those on it stop at the share they have and the others rise on, so what a converter held back
/// by another input does not use goes to whoever can use it, and what a whole band leaves goes to the next. min_load; no lookahead.
/// The only thing that cuts.
/// </summary>
public sealed class BandSolver
{
    const double Eps = 1e-12;
    /// <summary>Shares this close count as equal when min_load switches converters off: then the next thing about them decides, never their order.</summary>
    const double Tie = 1e-9;
    /// <summary>The share of all a net can give that is only rounding: a leftover this small is nothing, a shortage this small is none.</summary>
    const double Dust = 1e-13;

    // scratch. A taker is what gets one share: a converter (0..ConvCount), or a demand that stands alone (ConvCount + demand).
    int[] _order = Array.Empty<int>(), _start = Array.Empty<int>(), _cursor = Array.Empty<int>(), _taker = Array.Empty<int>();
    double[] _base = Array.Empty<double>(), _used = Array.Empty<double>(), _bandAsk = Array.Empty<double>();
    /// <summary>Per taker: its share of what it asked, 0..1; the net that held it back (-1: none) and why that net was short.</summary>
    double[] _share = Array.Empty<double>();
    /// <summary>And the share it keeps while shares rise: 0, or its min_load once it is asked again.</summary>
    double[] _least = Array.Empty<double>();
    int[] _limNet = Array.Empty<int>();
    CutReason[] _limWhy = Array.Empty<CutReason>();
    /// <summary>Per taker: min_load has it switched off; its net ran dry, so its share stands.</summary>
    bool[] _off = Array.Empty<bool>(), _stopped = Array.Empty<bool>();
    /// <summary>Who min_load switched off in this group, first to last; and those alike in all but age while they are sorted out, with their ages.</summary>
    int[] _gone = Array.Empty<int>(), _alike = Array.Empty<int>(), _alikeAge = Array.Empty<int>();
    int _goneCount;
    /// <summary>The demands of each converter, one after the other (only listed in a tick that is short of something).</summary>
    int[] _inputStart = Array.Empty<int>(), _input = Array.Empty<int>();
    bool _ready;
    int[] _age = Array.Empty<int>();
    // The nets that are short in the band being shared out: which net, what it has for the band, why it is no more. Nets linked by
    // a converter on both are one group, a chain from its first: groups cannot touch each other, so each is shared out by itself.
    int _shortCount;
    int[] _short = Array.Empty<int>(), _shortOf = Array.Empty<int>(), _root = Array.Empty<int>(), _next = Array.Empty<int>(), _last = Array.Empty<int>();
    double[] _pool = Array.Empty<double>();
    CutReason[] _why = Array.Empty<CutReason>();
    // and while shares rise on them: how many are not stopped, what those rising ask, what the others take, the share it runs dry at (Count)
    int[] _open = Array.Empty<int>(), _seenOn = Array.Empty<int>();
    double[] _rising = Array.Empty<double>(), _counted = Array.Empty<double>(), _taken = Array.Empty<double>(), _dryAt = Array.Empty<double>(), _left = Array.Empty<double>(), _joinsAt = Array.Empty<double>();

    /// <summary>How many numbers so far were no amounts (NaN, under nothing, without end): each counted as nothing. Not 0: a fault in what fills the question.</summary>
    public long OddAmounts { get; private set; }

    /// <summary>What is no amount is nothing: one broken number must not spread to a whole net, nor keep the shares going round.</summary>
    void OnlyAmounts(Problem p)
    {
        Clean(p.Free, p.NetCount); Clean(p.StoreLevel, p.NetCount); Clean(p.StoreCap, p.NetCount);
        Clean(p.StoreOut, p.NetCount, endless: true); Clean(p.StoreIn, p.NetCount, endless: true);
        Clean(p.EffIn, p.NetCount); Clean(p.EffOut, p.NetCount); Clean(p.Floor, p.NetCount * p.Bands); Clean(p.Charge, p.NetCount * p.Bands, endless: true);
        Clean(p.DFull, p.DemandCount); Clean(p.DMin, p.DemandCount); Clean(p.ConvWant, p.ConvCount);

        void Clean(double[] a, int n, bool endless = false)
        {
            double most = endless ? double.PositiveInfinity : double.MaxValue;
            for (int i = 0; i < n; i++) if (!(a[i] >= 0 && a[i] <= most)) { a[i] = 0; OddAmounts++; }   // NaN is neither
        }
    }

    /// <summary>age: per converter its place by age, the least the oldest, no two alike. When twins cannot all run, the older one does (Ivo, 2026-12-25).</summary>
    public void Solve(Problem p, Result r, int[] age)
    {
        _age = age;
        OnlyAmounts(p);
        int D = p.DemandCount, N = p.NetCount, C = p.ConvCount, B = p.Bands, T = C + D;
        Problem.Grow(ref r.Grant, D); Problem.Grow(ref r.Reason, D); Problem.Grow(ref r.LimitNet, D);
        Problem.Grow(ref r.ConvRun, C);
        Problem.Grow(ref r.FromFree, N); Problem.Grow(ref r.FromStore, N); Problem.Grow(ref r.ToStore, N); Problem.Grow(ref r.Curtailed, N);
        Problem.Grow(ref _base, D); Problem.Grow(ref _order, D); Problem.Grow(ref _taker, D);
        Problem.Grow(ref _share, T); Problem.Grow(ref _least, T); Problem.Grow(ref _limNet, T); Problem.Grow(ref _limWhy, T); Problem.Grow(ref _off, T); Problem.Grow(ref _gone, T); Problem.Grow(ref _alike, D); Problem.Grow(ref _alikeAge, D); Problem.Grow(ref _stopped, T); Problem.Grow(ref _seenOn, T);
        Problem.Grow(ref _used, N); Problem.Grow(ref _bandAsk, N);
        Problem.Grow(ref _inputStart, C + 1); Problem.Grow(ref _input, D);
        Problem.Grow(ref _short, N); Problem.Grow(ref _shortOf, N); Problem.Grow(ref _root, N); Problem.Grow(ref _next, N); Problem.Grow(ref _last, N); Problem.Grow(ref _pool, N); Problem.Grow(ref _why, N);
        Problem.Grow(ref _open, N); Problem.Grow(ref _joinsAt, N); Problem.Grow(ref _rising, N); Problem.Grow(ref _counted, N); Problem.Grow(ref _taken, N); Problem.Grow(ref _dryAt, N); Problem.Grow(ref _left, N);

        // Group demands by (band, net): counting sort. Order inside a group never decides who wins.
        int keys = B * N;
        Problem.Grow(ref _start, keys + 1); Problem.Grow(ref _cursor, keys);
        Array.Clear(_start, 0, keys + 1);
        for (int d = 0; d < D; d++) _start[p.DBand[d] * N + p.DNet[d] + 1]++;
        for (int k = 0; k < keys; k++) _start[k + 1] += _start[k];
        Array.Copy(_start, _cursor, keys);
        for (int d = 0; d < D; d++) _order[_cursor[p.DBand[d] * N + p.DNet[d]]++] = d;

        for (int c = 0; c < C; c++) r.ConvRun[c] = Math.Clamp(p.ConvWant[c], 0, 1);
        Array.Fill(_share, 1, 0, T);
        for (int d = 0; d < D; d++)
        {
            int c = p.DConv[d];
            _taker[d] = c >= 0 ? c : C + d;
            if (c < 0) p.DMin[d] = 0;   // only a converter has a min_load
            _base[d] = c >= 0 ? p.DFull[d] * r.ConvRun[c] : p.DFull[d];
        }
        for (int n = 0; n < N; n++) _used[n] = 0;

        r.Passes = 0;
        _ready = false;
        for (int b = 0; b < B; b++)
        {
            FindShort(p, b);
            if (_shortCount == 0)
            {
                for (int n = 0; n < N; n++) _used[n] += _bandAsk[n];   // enough of everything: the band gets all it asked
                continue;
            }
            GetReady(p);
            LinkShort(p, b);
            for (int k = 0; k < _shortCount; k++) if (_root[k] == k) Share(p, r, b, k);
            for (int n = 0; n < N; n++)
                for (int i = _start[b * N + n]; i < _start[b * N + n + 1]; i++) { int d = _order[i]; _used[n] += _base[d] * _share[_taker[d]]; }
        }

        // a converter uses exactly run x full on every input
        for (int c = 0; c < C; c++) r.ConvRun[c] *= _share[c];
        for (int d = 0; d < D; d++) r.Grant[d] = p.DConv[d] is var c and >= 0 ? p.DFull[d] * r.ConvRun[c] : _base[d] * _share[_taker[d]];
        Settle(p, r);
        RecordCuts(p, r);
    }

    /// <summary>The nets that cannot give this band all it asks, what each has for it, and why it is no more.</summary>
    void FindShort(Problem p, int b)
    {
        int N = p.NetCount;
        _shortCount = 0;
        for (int n = 0; n < N; n++)
        {
            _shortOf[n] = -1; _bandAsk[n] = 0;
            int s = _start[b * N + n], e = _start[b * N + n + 1];
            if (s == e) continue;
            double ask = 0;
            for (int i = s; i < e; i++) ask += _base[_order[i]];
            _bandAsk[n] = ask;

            double level = p.StoreLevel[n], cap = p.StoreCap[n], effOut = p.EffOut[n];
            double drawn = Math.Max(0, _used[n] - p.Free[n]);
            double byLevel = Math.Max(0, (level - p.Floor[n * p.Bands + b] * cap) * effOut - drawn);
            double byRate = Math.Max(0, p.StoreOut[n] - drawn);
            double fresh = Math.Max(0, p.Free[n] - _used[n]), charge = Math.Min(fresh, p.Charge[n * p.Bands + b]);   // the store may charge before this band
            double pool = fresh - charge + Math.Min(byLevel, byRate);
            // what a band above drew to the last drop leaves rounding behind, not a supply
            double all = p.Free[n] + Math.Min(p.StoreOut[n], level * effOut), dust = Dust * all;
            // and the grain the bands above took too much counts here too: all bands together get one, so a net never gives more than it has
            if (pool >= ask - dust + Math.Max(0, _used[n] - all)) continue;
            if (pool <= dust) pool = 0;

            int k = _shortCount++;
            _short[k] = n; _shortOf[n] = k; _pool[k] = pool;
            _why[k] = charge > dust ? CutReason.BatteryFloor : byRate < byLevel ? CutReason.StoreRate
                : Math.Max(0, level * effOut - drawn) > byLevel + Eps * Math.Max(1, cap) ? CutReason.BatteryFloor
                : CutReason.Short;
        }
    }

    /// <summary>The first time a tick is short of something: clean takers, and each converter's inputs in a row. A tick with enough of everything skips it.</summary>
    void GetReady(Problem p)
    {
        if (_ready) return;
        _ready = true;
        int C = p.ConvCount, D = p.DemandCount;
        for (int t = 0; t < C + D; t++) { _limNet[t] = -1; _off[t] = false; _seenOn[t] = -1; }
        Array.Clear(_inputStart, 0, C + 1);
        for (int d = 0; d < D; d++) if (p.DConv[d] >= 0) _inputStart[p.DConv[d]]++;
        for (int c = 0, at = 0; c <= C; c++) { at += _inputStart[c]; _inputStart[c] = at; }
        for (int d = D - 1; d >= 0; d--) if (p.DConv[d] >= 0) _input[--_inputStart[p.DConv[d]]] = d;
    }

    /// <summary>Chains the short nets that share a converter into groups. A group is known by its first net.</summary>
    void LinkShort(Problem p, int b)
    {
        for (int k = 0; k < _shortCount; k++) _root[k] = k;
        for (int k = 0; k < _shortCount; k++)
        {
            var (s, e) = On(p, b, k);
            for (int i = s; i < e; i++)
            {
                int d = _order[i], t = _taker[d];
                if (_base[d] <= 0) continue;
                if (_seenOn[t] < 0) { _seenOn[t] = k; continue; }
                int x = Root(_seenOn[t]), y = Root(k);
                _root[Math.Max(x, y)] = Math.Min(x, y);
            }
        }
        for (int k = 0; k < _shortCount; k++)
        {
            int root = _root[k] = Root(k);   // never after k: the first of a group is its root
            _next[k] = -1;
            if (root != k) _next[_last[root]] = k;
            _last[root] = k;
        }
    }

    int Root(int k) { while (_root[k] != k) k = _root[k] = _root[_root[k]]; return k; }

    /// <summary>
    /// Shares out one group of short nets, min_load and all. Whoever ends under its min_load is switched off, the one furthest
    /// under first (of twins the youngest), and the rest share again. Then those switched off are asked once more, last one first: if
    /// what is left by now would run them they come back, and nobody who runs is pushed under its own min_load for it.
    /// </summary>
    void Share(Problem p, Result r, int b, int first)
    {
        SwitchOffHopeless(p, b, first);
        Rise(p, r, b, first);
        _goneCount = 0;
        while (SwitchOffWorst(p, r, b, first)) { }
        while (SwitchOnWhoFits(p, b, first)) Rise(p, r, b, first, keepMin: true);
    }

    /// <summary>Everyone's share rises together from nothing (keepMin: from its min_load, which it keeps). A net that runs dry stops
    /// all who use it; the rest rise on, up to all they asked.</summary>
    void Rise(Problem p, Result r, int b, int first, bool keepMin = false)
    {
        r.Passes++;
        for (int k = first; k >= 0; k = _next[k])
        {
            var (s, e) = On(p, b, k);
            for (int i = s; i < e; i++)
            {
                int d = _order[i], t = _taker[d];
                if (_base[d] <= 0) continue;   // an input of nothing ties its converter to no net: it is settled where it does ask
                _stopped[t] = _off[t]; _share[t] = _off[t] ? 0 : 1; _least[t] = keepMin ? Least(p, d) : 0;
            }
        }
        double level = 0;
        for (int k = first; k >= 0; k = _next[k]) Count(p, b, k, level);
        while (true)
        {
            double next = 1, joins = 1;
            for (int k = first; k >= 0; k = _next[k])
            {
                if (_open[k] == 0) continue;
                if (_rising[k] < _counted[k] * 1e-3) Count(p, b, k, level);   // nearly all of a sum taken off again: what is left of it is rounding
                double rest = _pool[k] - _taken[k];
                _dryAt[k] = _rising[k] <= 0 ? 1 : rest <= Dust * _pool[k] ? level : Math.Max(level, rest / _rising[k]);
                next = Math.Min(next, _dryAt[k]); joins = Math.Min(joins, _joinsAt[k]);
            }
            if (joins < 1 && joins <= next)
            {
                level = joins;   // the common share is up to somebody's min_load: from here on they rise with the rest
                for (int k = first; k >= 0; k = _next[k]) Count(p, b, k, level);
                continue;
            }
            if (next >= 1) return;
            level = next;
            for (int k = first; k >= 0; k = _next[k])
            {
                if (_open[k] == 0 || _dryAt[k] > level + Eps) continue;   // two that run dry together (but for rounding) stop everyone on them at once
                var (s, e) = On(p, b, k);
                for (int i = s; i < e; i++) { int d = _order[i]; if (!_stopped[_taker[d]] && _base[d] > 0) Stop(p, d, k, level); }
            }
        }
    }

    /// <summary>A short net's sums: what those rising with the common share ask, what the others take of it (stopped, or kept at their
    /// min_load above the common share), how many are not stopped, and the share at which the next one kept joins the rise.</summary>
    void Count(Problem p, int b, int k, double level)
    {
        _open[k] = 0; _rising[k] = 0; _taken[k] = 0; _joinsAt[k] = 1;
        var (s, e) = On(p, b, k);
        for (int i = s; i < e; i++)
        {
            int d = _order[i], t = _taker[d];
            if (_base[d] <= 0) continue;
            if (_stopped[t]) { _taken[k] += _base[d] * _share[t]; continue; }
            _open[k]++;
            if (_least[t] > level) { _taken[k] += _base[d] * _least[t]; _joinsAt[k] = Math.Min(_joinsAt[k], _least[t]); }
            else _rising[k] += _base[d];
        }
        _counted[k] = _rising[k];
    }

    /// <summary>A demand's net ran dry: its taker's share stands, on every input it has.</summary>
    void Stop(Problem p, int d, int k, double level)
    {
        int t = _taker[d], c = p.DConv[d];
        bool kept = _least[t] > level;
        _stopped[t] = true; _share[t] = kept ? _least[t] : level; _limNet[t] = _short[k]; _limWhy[t] = _why[k];
        if (c < 0) { Leave(k, d); return; }
        for (int i = _inputStart[c]; i < _inputStart[c + 1]; i++)
            if (_shortOf[p.DNet[_input[i]]] is var j and >= 0 && _base[_input[i]] > 0) Leave(j, _input[i]);

        void Leave(int net, int input)
        {
            _open[net]--;
            if (kept) return;   // counted as taken all along
            _rising[net] -= _base[input]; _taken[net] += _base[input] * level;
        }
    }

    /// <summary>The share of what its taker asked that is its min_load.</summary>
    double Least(Problem p, int d) => Math.Min(1, p.DMin[d] * p.DFull[d] / _base[d]);

    /// <summary>Those switched off run again as far as what is left on every short net runs them at their min_load, the last to go first (so
    /// the older twin before the younger). False: nobody fits.</summary>
    bool SwitchOnWhoFits(Problem p, int b, int first)
    {
        if (_goneCount == 0) return false;
        for (int k = first; k >= 0; k = _next[k])
        {
            double took = 0;
            var (s, e) = On(p, b, k);
            for (int i = s; i < e; i++) { int d = _order[i], t = _taker[d]; if (!_off[t]) took += _base[d] * _share[t]; }
            _left[k] = _pool[k] - took + Dust * _pool[k];   // a fit to the last drop is a fit: rounding must not keep it off
        }
        bool any = false;
        for (int g = _goneCount - 1; g >= 0; g--)
        {
            int c = _gone[g], i = _inputStart[c], end = _inputStart[c + 1];
            for (; i < end; i++)
                if (Need(_input[i], out int k) is var need and > 0)
                {
                    if (need > _left[k]) break;
                    _left[k] -= need;
                }
            if (i == end) { _off[c] = false; any = true; continue; }
            while (--i >= _inputStart[c]) if (Need(_input[i], out int k) is var back and > 0) _left[k] += back;   // it does not fit: nothing taken
        }
        int still = 0;
        for (int g = 0; g < _goneCount; g++) if (_off[_gone[g]]) _gone[still++] = _gone[g];
        _goneCount = still;
        return any;

        double Need(int d, out int k) => (k = _shortOf[p.DNet[d]]) >= 0 && _base[d] > 0 ? _base[d] * Least(p, d) : 0;
    }

    /// <summary>Who could not reach its min_load even with a net's whole pool to itself is off before anyone shares.</summary>
    void SwitchOffHopeless(Problem p, int b, int first)
    {
        for (int k = first; k >= 0; k = _next[k])
        {
            var (s, e) = On(p, b, k);
            for (int i = s; i < e; i++)
            {
                int d = _order[i], t = _taker[d];
                if (_base[d] <= 0 || p.DMin[d] <= 0) continue;
                double alone = Math.Min(1, _pool[k] / _base[d]);
                if (Under(p, d, alone) <= Eps || _off[t] && alone >= _share[t] - Eps) continue;
                _off[t] = true; _share[t] = alone; _limNet[t] = _short[k]; _limWhy[t] = _why[k];   // the net that leaves it least
            }
        }
    }

    /// <summary>How far under its min_load a demand's taker would run at this share (as a share of full; nothing when it gets all it asked).</summary>
    double Under(Problem p, int d, double share) => share >= 1 ? 0 : p.DMin[d] - share * _base[d] / p.DFull[d];

    /// <summary>The furthest anyone who runs is under its min_load; 0 when nobody is.</summary>
    double Furthest(Problem p, int b, int first)
    {
        double worst = 0;
        for (int k = first; k >= 0; k = _next[k])
        {
            var (s, e) = On(p, b, k);
            for (int i = s; i < e; i++) { int d = _order[i], t = _taker[d]; if (!_off[t] && _base[d] > 0) worst = Math.Max(worst, Under(p, d, _share[t])); }
        }
        return worst;
    }

    /// <summary>
    /// Switches off the one furthest under its min_load (of several as far, the one that throttles least, then the one that wants most, then
    /// the one that asks the largest part of a net, then the youngest) and shares again. False: nobody is under. Of many alike in all but age
    /// as many go at once, the youngest first, as must before those left are not the furthest under any more: halving finds how many, for a
    /// thousand people have hundreds alike.
    /// </summary>
    bool SwitchOffWorst(Problem p, Result r, int b, int first)
    {
        double worst = Furthest(p, b, first), min = 0, want = 0, size = 0;
        if (worst <= Eps) return false;
        int n = 0;
        for (int pick = 0; pick < 4; pick++)
            for (int k = first; k >= 0; k = _next[k])
            {
                var (s, e) = On(p, b, k);
                for (int i = s; i < e; i++)
                {
                    int d = _order[i], t = _taker[d];
                    if (_off[t] || _base[d] <= 0 || Under(p, d, _share[t]) is var under && (under <= Eps || under < worst - Tie)) continue;
                    double wants = _base[d] / p.DFull[d];
                    if (pick == 0) min = Math.Max(min, p.DMin[d]);
                    else if (p.DMin[d] < min) continue;
                    else if (pick == 1) want = Math.Max(want, wants);
                    else if (wants < want - Eps) continue;
                    else if (pick == 2) size = Math.Max(size, Size(p, d));
                    else if (Size(p, d) >= size * (1 - Tie)) { _alike[n] = d; _alikeAge[n++] = -Age(t); }
                }
            }
        Array.Sort(_alikeAge, _alike, 0, n);   // the youngest first
        int m = 0;
        for (int i = 0; i < n; i++) if (m == 0 || _taker[_alike[i]] != _taker[_alike[m - 1]]) _alike[m++] = _alike[i];   // a converter with two inputs here is one
        int go = 1, most = m, now = 0;
        while (go < most)
        {
            int half = (go + most) / 2;
            Off(half);
            int d = _alike[m - 1];
            double left = Under(p, d, _share[_taker[d]]);
            if (left > Eps && left >= Furthest(p, b, first) - Tie) go = half + 1; else most = half;
        }
        if (now != go) Off(go);
        for (int i = 0; i < go; i++) _gone[_goneCount++] = _taker[_alike[i]];
        return true;

        void Off(int count)
        {
            for (int i = 0; i < m; i++) _off[_taker[_alike[i]]] = i < count;
            now = count;
            Rise(p, r, b, first);
        }
    }

    /// <summary>A taker's place by age (what stands alone has none, and no min_load either).</summary>
    int Age(int t) => t < _age.Length ? _age[t] : -1;

    /// <summary>The largest part of what a short net has that a demand's taker asks.</summary>
    double Size(Problem p, int d)
    {
        int c = p.DConv[d];
        if (c < 0) return Part(d);
        double size = 0;
        for (int i = _inputStart[c]; i < _inputStart[c + 1]; i++) size = Math.Max(size, Part(_input[i]));
        return size;

        double Part(int x) => _shortOf[p.DNet[x]] is var k and >= 0 && _base[x] > 0 ? _base[x] / _pool[k] : 0;
    }

    (int S, int E) On(Problem p, int b, int k) { int key = b * p.NetCount + _short[k]; return (_start[key], _start[key + 1]); }

    /// <summary>Per net: what was really used comes from free supply first, then the store; spare free supply charges the store.</summary>
    void Settle(Problem p, Result r)
    {
        int N = p.NetCount, D = p.DemandCount;
        for (int n = 0; n < N; n++) _used[n] = 0;
        for (int d = 0; d < D; d++) _used[p.DNet[d]] += r.Grant[d];
        for (int n = 0; n < N; n++)
        {
            double used = _used[n];
            double fromFree = Math.Min(p.Free[n], used);
            double fromStore = used - fromFree;
            // Guard the store's own bounds exactly: never more than it holds or may give.
            double maxOut = Math.Min(p.StoreOut[n], p.StoreLevel[n] * p.EffOut[n]);
            if (fromStore > maxOut)
            {
                if (fromStore > maxOut + 1e-12 * Math.Max(1, used)) throw new InvalidOperationException($"solver gave net {n} more than its store holds: used {used} free {p.Free[n]} fromStore {fromStore} maxOut {maxOut} level {p.StoreLevel[n]} rate {p.StoreOut[n]} passes {r.Passes}");
                fromStore = maxOut; // rounding only
            }
            r.FromFree[n] = fromFree;
            r.FromStore[n] = fromStore;
            double surplus = p.Free[n] - fromFree;
            double room = p.EffIn[n] > 0 ? Math.Max(0, (p.StoreCap[n] - p.StoreLevel[n]) / p.EffIn[n]) : 0;
            double toStore = Math.Min(surplus, Math.Min(p.StoreIn[n], room));
            r.ToStore[n] = toStore;
            r.Curtailed[n] = surplus - toStore;
        }
    }

    void RecordCuts(Problem p, Result r)
    {
        int D = p.DemandCount;
        r.CutCount = 0;
        for (int d = 0; d < D; d++)
        {
            r.LimitNet[d] = -1;
            double asked = _base[d];
            double got = r.Grant[d];
            if (asked <= 0 || got >= asked * (1 - 1e-9)) { r.Reason[d] = CutReason.None; continue; }
            var cut = new Cut { Demand = d, Owner = p.DOwner[d], Net = p.DNet[d], Band = p.DBand[d], Asked = asked, Got = got, LimitNet = -1 };
            int t = _taker[d];
            if (_limNet[t] != p.DNet[d])
            {
                cut.Reason = CutReason.InputShort;
                cut.Cause = _limWhy[t];
                cut.LimitNet = _limNet[t];
            }
            else if (_off[t]) { cut.Reason = CutReason.MinLoad; cut.Cause = _limWhy[t]; }
            else cut.Reason = _limWhy[t];
            r.Reason[d] = cut.Reason;
            r.LimitNet[d] = cut.LimitNet;
            Problem.Grow(ref r.Cuts, r.CutCount + 1);
            r.Cuts[r.CutCount++] = cut;
        }
    }
}
