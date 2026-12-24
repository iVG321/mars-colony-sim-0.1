using System.Runtime.InteropServices;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// One ground tile's wear, worked out as the target sheet was (docs/art-target/ground-wear-seven-stages.png): every way presses a load into the same ground, two lanes that stray
/// further the more they are driven until they are one road, then a bed that sinks and widens; from the sum come the colour and the height. Runs on a worker.
/// A pixel holds r how dark (1 = DarkMost), g the height (0.5 flat, HighM a unit), b how clean of the wind's dust, a how far past a road it is (0 to 1).
/// </summary>
sealed class WearBake
{
    public const float DarkMost = 0.45f, HighM = 0.16f;
    const double StepU = 0.02;
    readonly WearRules _q;
    readonly int _n, _margin, _wide;
    readonly float _px;
    readonly float[] _wobble, _lumps;     // noise that meets itself at a tile's end, so tiles meet too
    readonly Dictionary<(bool Boots, int Stage, int Gauge), Press> _presses = new();

    /// <summary>What one way does across its line, a value every StepU from its middle out: the load, the ridges, the bed and its bank.</summary>
    sealed class Press { public required float[] Load, Ridge, Bed, Bank; public float Deep, High, Late; public float Reach; }

    // the sums of one tile, used again for the next
    readonly float[] _load, _ridge, _bed, _bank, _deep, _late, _cut, _ruts, _bootLoad, _bootRidge, _bootBed, _bootLate, _bootDeep;
    readonly float[][] _sums;

    public WearBake(WearRules q)
    {
        _q = q; _n = q.Pixels; _margin = 16; _wide = _n + 2 * _margin; _px = (float)(q.TileM / _n);
        _wobble = Noise(1, 0.55f, 0.16f); _lumps = Noise(2, 0.32f, 0.9f);
        _sums = Enumerable.Range(0, 13).Select(_ => new float[_wide * _wide]).ToArray();
        (_load, _ridge, _bed, _bank, _deep, _late, _cut, _ruts, _bootLoad, _bootRidge, _bootBed, _bootLate, _bootDeep) =
            (_sums[0], _sums[1], _sums[2], _sums[3], _sums[4], _sums[5], _sums[6], _sums[7], _sums[8], _sums[9], _sums[10], _sums[11], _sums[12]);
    }

    /// <summary>How far a spot can lie past a tile's edge and still count in it.</summary>
    public double ReachM(in WornSpot s) => PressOf(s.WideM <= 0, StageOf(s), s.WideM).Reach + _margin * _px;

    /// <summary>What of a spot shows, in steps too small to see: a tile is baked again only when one of its spots took such a step.</summary>
    public int KeyOf(in WornSpot s)
    {
        int stage = StageOf(s), loose = (int)Math.Round(Math.Log(1 + s.Loose) * 4), ruts = (int)Math.Round(RutsOf(s) * 8);
        return HashCode.Combine(stage, loose, ruts, (int)MathF.Round(s.X * 30), (int)MathF.Round(s.Y * 30), (int)MathF.Round(s.H * 60), (int)MathF.Round(s.WideM * 20));
    }
    int StageOf(in WornSpot s) => (int)Math.Round((s.WideM > 0 ? _q.Wheels : _q.Boots).At(s.Passes, System.Numerics.BitOperations.PopCount(s.Who)) * 24);
    float RutsOf(in WornSpot s) => (float)Math.Min(1, s.Ruts / (0.4 * Math.Min(s.Passes, 60) + 1e-3));

    float[] Noise(int seed, float big, float small)
    {
        var a = new float[_n * _n];
        float metres = (float)_q.TileM;
        for (int o = 0; o < 2; o++)
        {
            int cells = Math.Max(2, (int)Math.Round(metres / (o == 0 ? big : small))); float share = o == 0 ? 0.65f : 0.35f;
            float At(int i, int j) { uint h = (uint)((i % cells + cells) % cells) * 374761393u + (uint)((j % cells + cells) % cells) * 668265263u + (uint)(seed * 7 + o) * 2246822519u; h = (h ^ h >> 13) * 1274126177u; return ((h ^ h >> 16) & 0xFFFF) / 32767.5f - 1; }
            for (int y = 0; y < _n; y++)
                for (int x = 0; x < _n; x++)
                {
                    float u = (x + 0.5f) / _n * cells, v = (y + 0.5f) / _n * cells; int i = (int)u, j = (int)v; float f = u - i, g = v - j; f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g);
                    a[x + y * _n] += share * Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), f), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), f), g);
                }
        }
        return a;
    }

    static double Bell(double x) => 0.5 * (1 + Math.Sign(x) * Math.Sqrt(1 - Math.Exp(-0.6366 * x * x)));   // the share of a bell curve left of x, near enough

    Press PressOf(bool boots, int stage, float wideM)
    {
        int gauge = boots ? 0 : (int)Math.Round(wideM * 20);
        if (_presses.TryGetValue((boots, stage, gauge), out var had)) return had;
        var k = boots ? _q.Boots : _q.Wheels;
        double s = stage / 24.0, half = boots ? k.StanceM : wideM / 2 - 0.13;   // where the model's wheels stand (Models.Rovers: gauge)
        int beds = k.Beds, a = Math.Clamp((int)Math.Floor(s), 1, k.Stages.Length), b = Math.Min(a + 1, k.Stages.Length);
        double f = Math.Clamp(s - a, 0, 1), few = Math.Min(1, s);
        // lanes: up to the road
        var la = k.Stages[Math.Min(a, beds) - 1]; var lb = k.Stages[Math.Min(b, beds) - 1];
        double load = la.Load * Math.Pow(lb.Load / la.Load, f) * few, stray = Mathf.Lerp(la.AsideM, lb.AsideM, f);
        // the bed: from the road on, wider and deeper
        double bed = Math.Clamp(s - beds, 0, 1), halfM = 0, deep = 0, bank = 0;
        if (bed > 0)
        {
            var x = k.Stages[Math.Max(a, beds + 1) - 1]; var y = k.Stages[Math.Max(b, beds + 1) - 1];
            halfM = Mathf.Lerp(x.HalfM, y.HalfM, f); deep = Mathf.Lerp(x.Deep, y.Deep, f); bank = Mathf.Lerp(x.Bank, y.Bank, f);
            if (a == beds) { double road = half + k.TyreHalfM + 1.5 * stray; halfM = Mathf.Lerp(road, x.HalfM, f); }
        }
        int m = (int)Math.Ceiling((Math.Max(half + k.RidgeAtM + 0.2 + 2.6 * stray, halfM + 1.1)) / StepU) + 2;
        if (boots) m = Math.Min(m, (int)(0.95 / StepU));
        var p = new Press { Load = new float[m], Ridge = new float[m], Bed = new float[m], Bank = new float[m], Deep = (float)(deep * bed), High = (float)bed, Late = (float)Math.Clamp((s - beds) / (k.Stages.Length - beds), 0, 1), Reach = (float)(m * StepU) };
        double soft = Math.Sqrt(stray * stray + k.SoftM * k.SoftM / 4);
        double rs = Math.Sqrt(stray * stray + k.RidgeM * k.RidgeM / 2), rh = k.RidgeM / Math.Sqrt(2) / rs;
        for (int i = 0; i < m; i++)
        {
            double u = i * StepU, l = 0, r = 0;
            foreach (int side in new[] { -1, 1 })
            {
                double v = u - side * half;
                l += Bell((v + k.TyreHalfM) / soft) - Bell((v - k.TyreHalfM) / soft);
                foreach (int e in new[] { -1, 1 }) { double w = v - e * k.RidgeAtM; r += rh * Math.Exp(-w * w / (2 * rs * rs)); }
            }
            if (boots) { double end = Math.Clamp((0.62 - u) / 0.12, 0, 1); l *= end; r *= end; }   // never wider than about a metre
            double streak = 1 + k.Streaks * Math.Min(1, s - 1) * (Streak(u / 0.17) + 0.6 * Streak(u / 0.07 + 40));
            p.Load[i] = (float)(load * l * (s > 1 ? streak : 1)); p.Ridge[i] = (float)(load * r);
            if (bed > 0)
            {
                p.Bed[i] = (float)(bed / (1 + Math.Exp((u - halfM) / 0.045)));
                int t = Math.Clamp(a - beds, 0, 2); double at = boots ? 0 : Mathf.Lerp(0.17, 0.32, Math.Clamp((s - beds - 1) / 2, 0, 1)), wd = Mathf.Lerp(0.13, 0.26, Math.Clamp((s - beds - 1) / 2, 0, 1));
                p.Bank[i] = (float)(bank * bed * Math.Exp(-Math.Pow((u - halfM - at) / wd, 2)));
            }
        }
        if (_presses.Count > 6000) _presses.Clear();
        return _presses[(boots, stage, gauge)] = p;
    }

    static double Streak(double x)
    {
        static double H(int i) { uint h = (uint)i * 2654435761u; h ^= h >> 15; h *= 2246822519u; return ((h ^ h >> 13) & 0xFFFF) / 32767.5 - 1; }
        int k = (int)Math.Floor(x); double f = x - k; f = f * f * (3 - 2 * f); return H(k) * (1 - f) + H(k + 1) * f;
    }

    /// <summary>The tile whose north-west corner is (x0, y1): its near picture (with its border and its smaller ones) and its far one.</summary>
    public (byte[] Near, byte[] Far) Bake(double x0, double y1, IReadOnlyList<int> which, WornSpot[] spots, double stepWheel, double stepBoot)
    {
        foreach (var a in _sums) Array.Clear(a);
        foreach (int k in which) Lay(spots[k], x0, y1, spots[k].WideM > 0 ? (float)stepWheel : (float)stepBoot);
        int w = _wide;
        var px = new float[w * w * 4];
        float uw = (float)_q.Wheels.UnitM, ub = (float)_q.Boots.UnitM, dw = (float)_q.Wheels.Dark, db = (float)_q.Boots.Dark;
        for (int y = 0; y < w; y++)
            for (int x = 0; x < w; x++)
            {
                int i = x + y * w, t = (x - _margin + _n) % _n + (y - _margin + _n) % _n * _n;
                float dark = 0, high = 0, late = 0;
                float load = _load[i], bed = Math.Min(1, _bed[i]);
                if (load > 0.004f || _ridge[i] > 0.004f || _bank[i] > 0.004f || bed > 0.004f)
                {
                    float worn = 1 - MathF.Exp(-load / 2.2f), pack = 1 - MathF.Exp(-load / 22), ridge = 1 - MathF.Exp(-_ridge[i] / 3), first = Math.Min(1, load);
                    float ruts = load > 0 ? Mathf.Lerp((float)_q.Slump, 1, Math.Min(1, _ruts[i] / load)) : 1, lanes = 1 - bed;
                    high = (-0.25f * first * (1 - 0.75f * pack) - pack - 0.5f * worn + 0.35f * ridge * (1 - worn)) * ruts * lanes * uw;
                    float lump = Math.Clamp(0.62f + 1.1f * _lumps[t], 0.05f, 2f);
                    high += (-1.15f * _deep[i] - 1.5f * bed + _bank[i] * lump * (1 - bed)) * uw;
                    float w2 = Math.Max(worn, bed), p2 = Math.Max(pack, bed);
                    dark = 1 - (1 - 0.24f * w2) * (1 - 0.10f * p2) * (1 + 0.10f * ridge * (1 - w2) + 0.06f * _bank[i] * (1 - bed));
                    dark *= dw; late = Math.Min(1, _late[i]) * bed;
                }
                float bl = _bootLoad[i];
                if (bl > 0.004f || _bootRidge[i] > 0.004f)
                {
                    float bb = Math.Min(1, _bootBed[i]), worn = 1 - MathF.Exp(-bl / 2f), pack = 1 - MathF.Exp(-bl / 22);
                    float h = -0.5f * Math.Min(1, bl) * (1 - 0.62f * pack) - 1.3f * pack - 0.3f * worn + 0.45f * (1 - MathF.Exp(-_bootRidge[i] / 1.5f)) * (1 - worn);
                    high += (h * (1 - 0.3f * bb) - 0.5f * _bootDeep[i]) * ub * (1 - bed);
                    dark = 1 - (1 - dark) * (1 - db * (1 - (1 - 0.24f * worn) * (1 - 0.12f * pack)));
                    late = Math.Max(late, Math.Min(1, _bootLate[i]) * bb);
                }
                float cut = 1 - MathF.Exp(-_cut[i] / (float)_q.CutLoad);
                px[4 * i] = Math.Clamp(dark / DarkMost, 0, 1); px[4 * i + 1] = Math.Clamp(0.5f + high / HighM, 0, 1); px[4 * i + 2] = (float)_q.CutMost * cut; px[4 * i + 3] = late;
            }
        int border = 4, near = _n + 2 * border;
        var a0 = new float[near * near * 4];
        for (int y = 0; y < near; y++) Array.Copy(px, 4 * ((y + _margin - border) * w + _margin - border), a0, 4 * y * near, 4 * near);
        return (Chain(a0, near, 3), Chain(Half(Half(px, w), w / 2), w / 4, 3));
    }

    void Lay(in WornSpot s, double x0, double y1, float step)
    {
        bool boots = s.WideM <= 0;
        var p = PressOf(boots, StageOf(s), s.WideM);
        var c = CutOf(boots, s.Loose, s.WideM);
        float ruts = RutsOf(s), wob = boots ? 0.10f : 0.035f + 0.05f * p.Late;
        float hx = MathF.Cos(s.H), hy = MathF.Sin(s.H);
        float mx = (float)(s.X - x0) / _px + _margin - 0.5f, my = (float)(y1 - s.Y) / _px + _margin - 0.5f;   // in pixels, y south
        float reach = Math.Max(p.Reach, c.Length * (float)StepU), ex = (Math.Abs(hx) * step + Math.Abs(hy) * reach) / _px, ey = (Math.Abs(hy) * step + Math.Abs(hx) * reach) / _px;
        int i0 = Math.Max(0, (int)(mx - ex)), i1 = Math.Min(_wide - 1, (int)(mx + ex) + 1), j0 = Math.Max(0, (int)(my - ey)), j1 = Math.Min(_wide - 1, (int)(my + ey) + 1);
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float dx = (i - mx) * _px, dy = (my - j) * _px, a = dx * hx + dy * hy, w = 1 - Math.Abs(a) / step;
                if (w <= 0) continue;
                float u = Math.Abs(dy * hx - dx * hy - s.Bend * a * a / 2), v = u;
                int t = (i - _margin + _n) % _n + (j - _margin + _n) % _n * _n;
                u = Math.Abs(u + wob * _wobble[t]);
                int q = (int)(u / (float)StepU), at = i + j * _wide, r = (int)(v / (float)StepU);
                if (r < c.Length) _cut[at] += w * c[r];
                if (q >= p.Load.Length) continue;
                if (boots) { _bootLoad[at] += w * p.Load[q]; _bootRidge[at] += w * p.Ridge[q]; _bootBed[at] += w * p.Bed[q]; _bootDeep[at] += w * p.Deep * p.Bed[q]; _bootLate[at] += w * p.Late; continue; }
                float l = w * p.Load[q];
                _load[at] += l; _ruts[at] += l * ruts; _ridge[at] += w * p.Ridge[q]; _bed[at] += w * p.Bed[q]; _deep[at] = Math.Max(_deep[at], 0) + w * p.Deep * p.Bed[q]; _bank[at] += w * p.Bank[q]; _late[at] += w * p.Late;
            }
    }

    readonly Dictionary<(bool, int, int), float[]> _cuts = new();
    /// <summary>What the last weeks' passes swept clean across a way: their own two lanes, a little wider with more of them.</summary>
    float[] CutOf(bool boots, float loose, float wideM)
    {
        int l = (int)Math.Round(Math.Log(1 + loose) * 8), gauge = boots ? 0 : (int)Math.Round(wideM * 20);
        if (_cuts.TryGetValue((boots, l, gauge), out var had)) return had;
        var k = boots ? _q.Boots : _q.Wheels;
        double n = Math.Exp(l / 8.0) - 1, half = boots ? k.StanceM : wideM / 2 - 0.13, stray = n < 1 ? 0 : (boots ? 0.10 : 0.16) * Math.Min(2.2, 0.35 * Math.Log(n) + 0.15), soft = Math.Sqrt(stray * stray + k.SoftM * k.SoftM / 4);
        var c = new float[boots ? (int)(0.7 / StepU) : (int)((half + k.TyreHalfM + 0.15 + 2.6 * stray) / StepU)];
        for (int i = 0; i < c.Length; i++)
        {
            double u = i * StepU, sum = 0;
            foreach (int side in new[] { -1, 1 }) sum += Bell((u - side * half + k.TyreHalfM) / soft) - Bell((u - side * half - k.TyreHalfM) / soft);
            c[i] = (float)(n * sum * (boots ? Math.Clamp((0.62 - u) / 0.12, 0, 1) : 1));
        }
        return _cuts[(boots, l, gauge)] = c;
    }

    static float[] Half(float[] a, int w)
    {
        int h = w / 2; var b = new float[h * h * 4];
        for (int y = 0; y < h; y++) for (int x = 0; x < h; x++) for (int c = 0; c < 4; c++)
            b[4 * (x + y * h) + c] = 0.25f * (a[4 * (2 * x + 2 * y * w) + c] + a[4 * (2 * x + 1 + 2 * y * w) + c] + a[4 * (2 * x + (2 * y + 1) * w) + c] + a[4 * (2 * x + 1 + (2 * y + 1) * w) + c]);
        return b;
    }

    /// <summary>A picture and its smaller ones, down to a pixel (the card wants them all; the shader reads the first few, where the border still holds).</summary>
    static byte[] Chain(float[] a, int w, int real)
    {
        var all = new List<byte>(w * w * 6);
        for (int level = 0; ; level++)
        {
            foreach (float v in a) all.Add((byte)(v * 255 + 0.5f));
            if (w == 1) return all.ToArray();
            if (w % 2 == 0) { a = Half(a, w); w /= 2; continue; }
            // odd: past the levels the shader reads
            int h = w / 2; var b = new float[h * h * 4];
            for (int y = 0; y < h; y++) for (int x = 0; x < h; x++) for (int c = 0; c < 4; c++) b[4 * (x + y * h) + c] = a[4 * (2 * x + 2 * y * w) + c];
            a = b; w = h;
        }
    }
}
