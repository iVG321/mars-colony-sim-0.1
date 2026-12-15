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
        Grow(ref StoreIn, nets); Grow(ref EffIn, nets); Grow(ref EffOut, nets); Grow(ref Floor, nets * bands);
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
    public int Passes;
}

/// <summary>
/// The dumb solver (ARCHITECTURE.md section 4). Per net: free supply first, then the store down to each band's floor;
/// bands in order, life support first; inside a band an equal share of what each asked (proportional, capped at
/// what it can use); min_load; no lookahead. A converter runs at the least share any of its inputs got; passes
/// repeat until no converter's run changes, so what a held-back converter does not use goes to the others.
/// The only thing that cuts.
/// </summary>
public sealed class BandSolver
{
    const int MaxPasses = 8;
    const double Eps = 1e-12;

    // scratch
    int[] _order = Array.Empty<int>(), _start = Array.Empty<int>(), _cursor = Array.Empty<int>();
    double[] _ask = Array.Empty<double>(), _base = Array.Empty<double>(), _newRun = Array.Empty<double>();
    byte[] _state = Array.Empty<byte>();
    CutReason[] _bandReason = Array.Empty<CutReason>();
    double[] _drawn = Array.Empty<double>(), _freeLeft = Array.Empty<double>();
    int[] _limD = Array.Empty<int>();
    CutReason[] _limR = Array.Empty<CutReason>(), _limCause = Array.Empty<CutReason>();

    public void Solve(Problem p, Result r)
    {
        int D = p.DemandCount, N = p.NetCount, C = p.ConvCount, B = p.Bands;
        Problem.Grow(ref r.Grant, D); Problem.Grow(ref r.Reason, D); Problem.Grow(ref r.LimitNet, D);
        Problem.Grow(ref r.ConvRun, C);
        Problem.Grow(ref r.FromFree, N); Problem.Grow(ref r.FromStore, N); Problem.Grow(ref r.ToStore, N); Problem.Grow(ref r.Curtailed, N);
        Problem.Grow(ref _ask, D); Problem.Grow(ref _base, D); Problem.Grow(ref _state, D); Problem.Grow(ref _order, D);
        Problem.Grow(ref _bandReason, D);
        Problem.Grow(ref _newRun, C); Problem.Grow(ref _limD, C); Problem.Grow(ref _limR, C); Problem.Grow(ref _limCause, C);
        Problem.Grow(ref _drawn, N); Problem.Grow(ref _freeLeft, N);
        Problem.Grow(ref _start, N * B + 1);

        // Group demands by (net, band): counting sort. Order inside a group never decides who wins.
        int keys = N * B;
        Array.Clear(_start, 0, keys + 1);
        for (int d = 0; d < D; d++) _start[p.DNet[d] * B + p.DBand[d] + 1]++;
        for (int k = 0; k < keys; k++) _start[k + 1] += _start[k];
        Problem.Grow(ref _cursor, keys);
        Array.Copy(_start, _cursor, keys);
        for (int d = 0; d < D; d++) _order[_cursor[p.DNet[d] * B + p.DBand[d]]++] = d;

        for (int c = 0; c < C; c++) { r.ConvRun[c] = Math.Clamp(p.ConvWant[c], 0, 1); _limD[c] = -1; }
        for (int d = 0; d < D; d++)
        {
            int c = p.DConv[d];
            _base[d] = c >= 0 ? p.DFull[d] * r.ConvRun[c] : p.DFull[d];
            _ask[d] = _base[d];
        }

        int pass = 0;
        while (true)
        {
            pass++;
            for (int n = 0; n < N; n++) AllocateNet(p, r, n);

            if (C == 0) break;
            for (int c = 0; c < C; c++) _newRun[c] = r.ConvRun[c];
            for (int d = 0; d < D; d++)
            {
                int c = p.DConv[d];
                if (c < 0 || p.DFull[d] <= 0) continue;
                double share = r.Grant[d] / p.DFull[d];
                if (share < _newRun[c] - Eps)
                {
                    // Runs only ever fall, so the last input to pull one down is the one that binds.
                    _newRun[c] = share; _limD[c] = d; _limR[c] = r.Reason[d]; _limCause[c] = _bandReason[d];
                }
            }
            bool changed = false;
            for (int c = 0; c < C; c++)
                if (Math.Abs(_newRun[c] - r.ConvRun[c]) > Eps) { changed = true; r.ConvRun[c] = _newRun[c]; }
            if (!changed || pass >= MaxPasses) break;
            for (int d = 0; d < D; d++)
            {
                int c = p.DConv[d];
                if (c >= 0) _ask[d] = Math.Min(_base[d], p.DFull[d] * r.ConvRun[c]);
            }
        }
        r.Passes = pass;

        // Final: a converter uses exactly run x full on every input; standalone demands keep their grant.
        for (int d = 0; d < D; d++)
        {
            int c = p.DConv[d];
            if (c >= 0) r.Grant[d] = Math.Min(r.Grant[d], p.DFull[d] * r.ConvRun[c]);
        }
        Settle(p, r);
        RecordCuts(p, r);
    }

    void AllocateNet(Problem p, Result r, int n)
    {
        int B = p.Bands;
        double freeLeft = p.Free[n], drawn = 0;
        double level = p.StoreLevel[n], cap = p.StoreCap[n], effOut = p.EffOut[n], rate = p.StoreOut[n];
        for (int b = 0; b < B; b++)
        {
            int s = _start[n * B + b], e = _start[n * B + b + 1];
            if (s == e) continue;
            double sumAsk = 0;
            for (int i = s; i < e; i++) { int d = _order[i]; sumAsk += _ask[d]; r.Reason[d] = CutReason.None; _bandReason[d] = CutReason.None; }

            double byLevel = Math.Max(0, (level - p.Floor[n * B + b] * cap) * effOut - drawn);
            double byRate = Math.Max(0, rate - drawn);
            double storeAvail = Math.Min(byLevel, byRate);
            double pool = freeLeft + storeAvail;

            double given;
            if (pool >= sumAsk)
            {
                for (int i = s; i < e; i++) { int d = _order[i]; r.Grant[d] = _ask[d]; }
                given = sumAsk;
            }
            else
            {
                CutReason why;
                if (byRate < byLevel) why = CutReason.StoreRate;
                else if (Math.Max(0, level * effOut - drawn) > byLevel + Eps * Math.Max(1, cap)) why = CutReason.BatteryFloor;
                else why = CutReason.Short;
                given = ShareBand(r, s, e, pool, why, p);
            }
            double fromFree = Math.Min(freeLeft, given);
            freeLeft -= fromFree;
            drawn += given - fromFree;
        }
        _freeLeft[n] = freeLeft;
        _drawn[n] = drawn;
    }

    /// <summary>Equal share of the pool, as a share of what each asked at its wanted run; capped at its ask; min_load drops.</summary>
    double ShareBand(Result r, int s, int e, double pool, CutReason why, Problem p)
    {
        for (int i = s; i < e; i++) { int d = _order[i]; _state[d] = _ask[d] > 0 ? (byte)0 : (byte)3; r.Grant[d] = 0; }
        double g = 0;
        while (true)
        {
            double capped = 0, wsum = 0;
            for (int i = s; i < e; i++)
            {
                int d = _order[i];
                if (_state[d] == 1) capped += _ask[d];
                else if (_state[d] == 0) wsum += _base[d];
            }
            if (wsum <= 0) break;
            g = Math.Max(0, pool - capped) / wsum;
            bool changed = false;
            for (int i = s; i < e; i++)
            {
                int d = _order[i];
                if (_state[d] == 0 && _ask[d] <= g * _base[d]) { _state[d] = 1; changed = true; }
            }
            if (changed) continue;
            for (int i = s; i < e; i++)
            {
                int d = _order[i];
                if (_state[d] == 0 && g * _base[d] < p.DMin[d] * p.DFull[d] - Eps) { _state[d] = 2; changed = true; }
            }
            if (!changed) break;
        }
        double given = 0;
        for (int i = s; i < e; i++)
        {
            int d = _order[i];
            switch (_state[d])
            {
                case 1: r.Grant[d] = _ask[d]; break;
                case 0: r.Grant[d] = g * _base[d]; r.Reason[d] = why; break;
                case 2: r.Grant[d] = 0; r.Reason[d] = CutReason.MinLoad; _bandReason[d] = why; break;
                default: r.Grant[d] = 0; break;
            }
            given += r.Grant[d];
        }
        return given;
    }

    /// <summary>Per net: what was really used comes from free supply first, then the store; spare free supply charges the store.</summary>
    void Settle(Problem p, Result r)
    {
        int N = p.NetCount, D = p.DemandCount;
        for (int n = 0; n < N; n++) _drawn[n] = 0;
        for (int d = 0; d < D; d++) _drawn[p.DNet[d]] += r.Grant[d];
        for (int n = 0; n < N; n++)
        {
            double used = _drawn[n];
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
            int c = p.DConv[d];
            if (c < 0)
            {
                cut.Reason = r.Reason[d];
                cut.Cause = _bandReason[d];
            }
            else if (_limD[c] == d)
            {
                cut.Reason = _limR[c];
                cut.Cause = _limCause[c];
            }
            else
            {
                cut.Reason = CutReason.InputShort;
                int ld = _limD[c];
                cut.LimitNet = ld >= 0 ? p.DNet[ld] : -1;
                cut.Cause = ld >= 0 ? (_limR[c] == CutReason.MinLoad ? _limCause[c] : _limR[c]) : CutReason.Short;
            }
            if (cut.Reason == CutReason.None) cut.Reason = CutReason.Short; // cannot happen: a share below the ask always has a reason
            r.Reason[d] = cut.Reason;
            r.LimitNet[d] = cut.LimitNet;
            Problem.Grow(ref r.Cuts, r.CutCount + 1);
            r.Cuts[r.CutCount++] = cut;
        }
    }
}
