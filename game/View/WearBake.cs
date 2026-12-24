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
    readonly Dictionary<(int Stage, int Gauge), Press> _presses = new();

    /// <summary>What one way does across its line, a value every StepU from its middle out: the load, the ridges, the bed and its bank.</summary>
    sealed class Press { public required float[] Load, Ridge, Bed, Bank; public float Deep, High, Late; public float Reach; }

    // the sums of one tile, used again for the next
    readonly float[] _load, _ridge, _bed, _bank, _deep, _late, _cut, _ruts, _bootIn, _bootStage, _bootOf, _bootDark, _bootDeep, _rock;
    readonly float[][] _sums;

    public WearBake(WearRules q)
    {
        _q = q; _n = q.Pixels; _margin = 16; _wide = _n + 2 * _margin; _px = (float)(q.TileM / _n);
        _wobble = Noise(1, 0.55f, 0.16f); _lumps = Noise(2, 0.32f, 0.9f);
        _sums = Enumerable.Range(0, 14).Select(_ => new float[_wide * _wide]).ToArray();
        (_load, _ridge, _bed, _bank, _deep, _late, _cut, _ruts, _bootIn, _bootStage, _bootOf, _bootDark, _bootDeep, _rock) =
            (_sums[0], _sums[1], _sums[2], _sums[3], _sums[4], _sums[5], _sums[6], _sums[7], _sums[8], _sums[9], _sums[10], _sums[11], _sums[12], _sums[13]);
    }

    /// <summary>How far a spot can lie past a tile's edge and still count in it.</summary>
    public double ReachM(in WornSpot s) => (s.WideM <= 0 ? BootReachM : PressOf(StageOf(s), s.WideM).Reach) + _margin * _px;

    /// <summary>What of a spot shows, in steps too small to see: a tile is baked again only when one of its spots took such a step.</summary>
    public int KeyOf(in WornSpot s)
    {
        int stage = StageOf(s), loose = (int)Math.Round(Math.Log(1 + s.Loose) * 4), ruts = (int)Math.Round(RutsOf(s) * 8);
        return HashCode.Combine(stage, loose, ruts, (int)MathF.Round(s.X * 30), (int)MathF.Round(s.Y * 30), (int)MathF.Round(s.H * 60), (int)MathF.Round(s.WideM * 20));
    }
    int StageOf(in WornSpot s) => (int)Math.Round((s.WideM > 0 ? _q.Wheels.At(s.Passes, System.Numerics.BitOperations.PopCount(s.Who)) : _q.Boots.At(s.Passes)) * 24);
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

    Press PressOf(int stage, float wideM)
    {
        int gauge = (int)Math.Round(wideM * 20);
        if (_presses.TryGetValue((stage, gauge), out var had)) return had;
        var k = _q.Wheels;
        double s = stage / 24.0, half = wideM / 2 - 0.13;   // where the model's wheels stand (Models.Rovers: gauge)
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
        var p = new Press { Load = new float[m], Ridge = new float[m], Bed = new float[m], Bank = new float[m], Deep = (float)(deep * bed), High = (float)bed, Late = (float)Math.Clamp((s - beds) / (k.Stages.Length - beds), 0, 1), Reach = (float)(m * StepU) };
        double soft = Math.Sqrt(stray * stray + k.SoftM * k.SoftM / 4);
        double rs = Math.Sqrt(stray * stray + k.RidgeM * k.RidgeM / 2), rh = k.RidgeM / Math.Sqrt(2) / rs;
        for (int i = 0; i < m; i++)
        {
            double u = i * StepU, l = 0, r = 0;
            foreach (int side in new[] { -1, 1 })
            {
                double v = u - side * half;
                // the drivers keep to it: a lane ends within a hand's width, not in a long thin tail. Between the lanes they stray more, so a road closes over its middle
                double ends = Math.Clamp((k.TyreHalfM + (side * v > 0 ? 1.5 : 2.2) * stray + k.EdgeM - Math.Abs(v)) / k.EdgeM, 0, 1); ends *= ends * (3 - 2 * ends);
                l += ends * (Bell((v + k.TyreHalfM) / soft) - Bell((v - k.TyreHalfM) / soft));
                foreach (int e in new[] { -1, 1 }) { double w = v - e * k.RidgeAtM; r += rh * Math.Exp(-w * w / (2 * rs * rs)); }
            }
            double streak = 1 + k.Streaks * Math.Min(1, s - 1) * (Streak(u / 0.17) + 0.6 * Streak(u / 0.07 + 40));
            p.Load[i] = (float)(load * l * (s > 1 ? streak : 1)); p.Ridge[i] = (float)(load * r);
            if (bed > 0)
            {
                p.Bed[i] = (float)(bed / (1 + Math.Exp((u - halfM) / 0.045)));
                int t = Math.Clamp(a - beds, 0, 2); double at = Mathf.Lerp(0.17, 0.32, Math.Clamp((s - beds - 1) / 2, 0, 1)), wd = Mathf.Lerp(0.13, 0.26, Math.Clamp((s - beds - 1) / 2, 0, 1));
                p.Bank[i] = (float)(bank * bed * Math.Exp(-Math.Pow((u - halfM - at) / wd, 2)));
            }
        }
        if (_presses.Count > 6000) _presses.Clear();
        return _presses[(stage, gauge)] = p;
    }

    static double Streak(double x)
    {
        static double H(int i) { uint h = (uint)i * 2654435761u; h ^= h >> 15; h *= 2246822519u; return ((h ^ h >> 13) & 0xFFFF) / 32767.5 - 1; }
        int k = (int)Math.Floor(x); double f = x - k; f = f * f * (3 - 2 * f); return H(k) * (1 - f) + H(k + 1) * f;
    }

    /// <summary>The tile whose north-west corner is (x0, y1): its near picture (with its border and its smaller ones), the paths' share of that one (empty: none
    /// goes through; a pixel holds r how far inside a path, 0.5 at its edge and BootEdgeM either way of it, g its stage of the most, b how dark and a how high the path alone makes it), and its far one.</summary>
    public (byte[] Near, byte[] Boots, byte[] Far) Bake(double x0, double y1, IReadOnlyList<int> which, WornSpot[] spots, double stepWheel, double stepBoot)
    {
        foreach (var a in _sums) Array.Clear(a);
        foreach (int k in which) Lay(spots[k], x0, y1, spots[k].WideM > 0 ? (float)stepWheel : (float)stepBoot);
        int w = _wide;
        var px = new float[w * w * 4];
        float uw = (float)_q.Wheels.UnitM, dw = (float)_q.Wheels.Dark;
        var bx = new float[w * w * 4]; bool any = false;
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
                float bootHigh = 0, bootDark = 0;
                if (_bootOf[i] > 0.004f)
                {
                    any = true;
                    float stage = _bootStage[i] / _bootOf[i];
                    bootDark = Math.Min(BootDarkMost, _bootDark[i]) * (1 - bed); bootHigh = -Math.Min(BootDeepMost, _bootDeep[i]) * (1 - bed);
                    high += bootHigh; dark = 1 - (1 - dark) * (1 - bootDark);
                    late = Math.Max(late, Math.Clamp(_rock[i] / _bootOf[i], 0, 1) * (1 - bed));
                    bx[4 * i] = Math.Min(1, _bootIn[i]) * (1 - bed); bx[4 * i + 1] = stage / _q.Boots.Stages.Length;
                }
                bx[4 * i + 2] = bootDark / DarkMost; bx[4 * i + 3] = 0.5f + bootHigh / HighM;
                float cut = 1 - MathF.Exp(-_cut[i] / (float)_q.CutLoad);
                px[4 * i] = Math.Clamp(dark / DarkMost, 0, 1); px[4 * i + 1] = Math.Clamp(0.5f + high / HighM, 0, 1); px[4 * i + 2] = (float)_q.CutMost * cut; px[4 * i + 3] = late;
            }
        int border = 4, near = _n + 2 * border;
        var a0 = new float[near * near * 4];
        for (int y = 0; y < near; y++) Array.Copy(px, 4 * ((y + _margin - border) * w + _margin - border), a0, 4 * y * near, 4 * near);
        var b0 = any ? new float[near * near * 4] : Array.Empty<float>();
        if (any) for (int y = 0; y < near; y++) Array.Copy(bx, 4 * ((y + _margin - border) * w + _margin - border), b0, 4 * y * near, 4 * near);
        return (Chain(a0, near, 3), any ? Chain(b0, near, 3) : Array.Empty<byte>(), Chain(Half(Half(px, w), w / 2), w / 4, 3));
    }

    /// <summary>A path across its line, a value every StepU: how far inside, how dark, how deep. A shallow hollow with a soft edge: boots throw up no banks.</summary>
    sealed record Walked(float[] In, float[] Dark, float[] Deep);
    readonly Dictionary<int, Walked> _walked = new();
    public const float BootEdgeM = 0.25f;
    const float BootReachM = 0.95f, BootDarkMost = 0.3f, BootDeepMost = 0.045f;
    const float RockEdgeM = 0.6f;
    float LateOf(float stage) => MathF.Pow(Math.Clamp((stage - 5) / (_q.Boots.Stages.Length - 5), 0, 1), 0.6f);

    /// <summary>Half the width of the bedrock that lies open in a path at this spot, and how far to the left of its middle: under nothing where dust covers it. The spots between them
    /// give long patches that follow the path, wide here, tapering out there.</summary>
    (float HalfM, float AsideM) RockOf(in WornSpot s, float stage)
    {
        var b = _q.Boots; float late = LateOf(stage); if (late <= 0) return (-1, 0);
        float open = Lumps(s.X / (float)b.RockLongM, s.Y / (float)b.RockLongM, 71), least = 1 - (float)b.RockShown * late;
        return ((float)b.RockHalfM * Math.Clamp((open - least) / 0.25f, -1.2f, 1) , (float)b.RockAsideM * (2 * Lumps(s.X / (float)b.RockLongM, s.Y / (float)b.RockLongM, 72) - 1));
    }
    /// <summary>Slow noise, spread evenly over 0 to 1.</summary>
    static float Lumps(float x, float y, int seed)
    {
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); float f = x - i, g = y - j; f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g);
        float At(int a, int b) => Hash(a * 7919 + b, seed);
        float v = Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), f), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), f), g) - 0.5f;
        return Math.Clamp(0.5f + v * 1.45f, 0, 1);
    }

    Walked BootOf(int stage)
    {
        if (_walked.TryGetValue(stage, out var had)) return had;
        var b = _q.Boots.Mid(stage / 24.0); int m = (int)(BootReachM / StepU);
        var o = new Walked(new float[m], new float[m], new float[m]);
        for (int i = 0; i < m; i++)
        {
            double u = i * StepU, soft = 0.12;
            o.In[i] = (float)Math.Clamp(0.5 + 0.5 * (b.HalfM - u) / BootEdgeM, 0, 1);
            o.Dark[i] = (float)(b.Dark / (1 + Math.Exp((u - b.HalfM) / 0.04)));
            double d = Math.Clamp(1 - u / (b.HalfM + soft), 0, 1); o.Deep[i] = (float)(b.DeepM * d * d * (3 - 2 * d));
        }
        return _walked[stage] = o;
    }

    void Lay(in WornSpot s, double x0, double y1, float step)
    {
        bool boots = s.WideM <= 0;
        var p = boots ? null : PressOf(StageOf(s), s.WideM); var walk = boots ? BootOf(StageOf(s)) : null; float stageNow = StageOf(s) / 24f;
        var c = CutOf(boots, s.Loose, s.WideM); var (rockHalf, rockAside) = boots ? RockOf(s, stageNow) : (-1, 0);
        float ruts = RutsOf(s), wob = boots ? 0.07f : 0.035f + 0.05f * p!.Late;
        float hx = MathF.Cos(s.H), hy = MathF.Sin(s.H);
        float mx = (float)(s.X - x0) / _px + _margin - 0.5f, my = (float)(y1 - s.Y) / _px + _margin - 0.5f;   // in pixels, y south
        float reach = Math.Max(p?.Reach ?? BootReachM, c.Length * (float)StepU), ex = (Math.Abs(hx) * step + Math.Abs(hy) * reach) / _px, ey = (Math.Abs(hy) * step + Math.Abs(hx) * reach) / _px;
        int i0 = Math.Max(0, (int)(mx - ex)), i1 = Math.Min(_wide - 1, (int)(mx + ex) + 1), j0 = Math.Max(0, (int)(my - ey)), j1 = Math.Min(_wide - 1, (int)(my + ey) + 1);
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float dx = (i - mx) * _px, dy = (my - j) * _px, a = dx * hx + dy * hy, w = 1 - Math.Abs(a) / step;
                if (w <= 0) continue;
                float left = dy * hx - dx * hy - s.Bend * a * a / 2, u = Math.Abs(left), v = u;
                int t = (i - _margin + _n) % _n + (j - _margin + _n) % _n * _n;
                u = Math.Abs(u + wob * _wobble[t]);
                int q = (int)(u / (float)StepU), at = i + j * _wide, r = (int)(v / (float)StepU);
                if (r < c.Length) _cut[at] += w * c[r];
                if (walk != null)
                {
                    if (q >= walk.In.Length) continue;
                    _bootIn[at] += w * walk.In[q]; _bootDark[at] += w * walk.Dark[q]; _bootDeep[at] += w * walk.Deep[q] * Mathf.Lerp((float)_q.Slump, 1, ruts);
                    float much = w * Math.Max(0.02f, walk.In[q]); _bootOf[at] += much; _bootStage[at] += much * stageNow;
                    // 0.5 at the patch's edge; a spot may point either way along the path, the patch lies to one side of the ground
                    if (rockHalf > -1) { float off = Math.Abs(left - (hx * 0.8f + hy * 0.6f < 0 ? -rockAside : rockAside) + wob * _wobble[t]); _rock[at] += much * Math.Clamp(0.5f + (rockHalf - off) / RockEdgeM, 0, 1); }
                    continue;
                }
                if (q >= p!.Load.Length) continue;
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
        var k = _q.Wheels; double tyre = boots ? 0.06 : k.TyreHalfM;
        double n = Math.Exp(l / 8.0) - 1, half = boots ? _q.Boots.StanceM : wideM / 2 - 0.13, stray = n < 1 ? 0 : (boots ? 0.10 : 0.16) * Math.Min(2.2, 0.35 * Math.Log(n) + 0.15), soft = Math.Sqrt(stray * stray + k.SoftM * k.SoftM / 4);
        var c = new float[boots ? (int)(0.7 / StepU) : (int)((half + tyre + 0.15 + 2.6 * stray) / StepU)];
        for (int i = 0; i < c.Length; i++)
        {
            double u = i * StepU, sum = 0;
            foreach (int side in new[] { -1, 1 }) sum += Bell((u - side * half + tyre) / soft) - Bell((u - side * half - tyre) / soft);
            c[i] = (float)(n * sum * (boots ? Math.Clamp((0.62 - u) / 0.12, 0, 1) : 1));
        }
        return _cuts[(boots, l, gauge)] = c;
    }

    /// <summary>The single prints of a tile's paths, for a MultiMesh (a transform and a colour each). They are walks: a few people who went along the way, one or the other
    /// direction, left foot and right foot at a stride, on the walk's line or by the edges of the strip it has become; each shows for a stretch and is trodden over beyond it.
    /// Where the real steps still lie (`real`: how many in a cell of RealM, PrintLayer's) those are the ones to see and none are drawn. The same way always gives the same ones.
    /// They lie in the loose dust, so they go as it settles. Colour r: how much of one a storm's dust leaves, g how crisp it is, b 0 (PrintLayer's own have 1).</summary>
    public float[] Prints(double x0, double y1, IReadOnlyList<int> which, WornSpot[] spots, double step, Dictionary<(int, int), int> real)
    {
        var all = new List<float>();
        foreach (int k in which)
        {
            ref readonly var s = ref spots[k];
            if (s.WideM > 0 || s.X < x0 || s.X >= x0 + _q.TileM || s.Y > y1 || s.Y <= y1 - _q.TileM) continue;   // each in the one tile it stands in
            float stage = StageOf(s) / 24f, shows = 1 - MathF.Exp(-s.Loose / (float)_q.Boots.PrintsGone), kept = 1 - MathF.Exp(-s.Loose / (float)_q.CutLoad);
            if (shows < 0.08f) continue;
            int lie = 0, ci = (int)Math.Floor(s.X / RealM), cj = (int)Math.Floor(s.Y / RealM);
            for (int j = cj - 1; j <= cj + 1; j++) for (int i = ci - 1; i <= ci + 1; i++) lie += real.GetValueOrDefault((i, j));
            var b = _q.Boots.Mid(stage);
            double walks = b.Walks - lie / RealSteps, edge = Math.Clamp(stage - 2, 0, 1);
            // a way's spots may point either way along it: the feet and the lines must not jump from one to the next
            double h = s.H, bend = s.Bend; if (Math.Cos(h) * 0.8 + Math.Sin(h) * 0.6 < 0) { h += Math.PI; bend = -bend; }
            double hx = Math.Cos(h), hy = Math.Sin(h);
            for (int w = 0; w < walks; w++)
            {
                float Of(int salt) => Hash(w * 7 + salt, 911);
                // the newest goes down the middle, both its feet to be seen. The older ones: about the middle on young ground, by turns along the two edges of a strip, one each way
                double line = b.AsideM * 1.6 * (2 * Of(1) - 1) * (w == 0 ? 0 : 1), by = w == 0 ? 0 : (w % 2 == 0 ? 1 : -1) * (b.HalfM - 0.04 + b.AsideM * (1.5 * Of(2) - 0.3));
                int way = w % 2 == 0 ? -1 : 1, first = Of(4) < 0.5f ? -1 : 1;
                for (int foot = -1; foot <= 1; foot += 2)
                {
                    double a = foot * step / 4 + (Of(5) - 0.5) * step / 4 + (w % 2) * step / 4, px = s.X + hx * a, py = s.Y + hy * a, along = px * 0.8 + py * 0.6;
                    // seen for a stretch; the newest from end to end
                    double seen = Math.Clamp((Smooth(along / _q.Boots.StretchM + 17.3 * (w / 2), w / 2) - 0.36) / 0.16, 0, 1) * Math.Min(1, walks - w);
                    if (w == 0) seen = Math.Max(seen, Math.Min(1, walks));
                    if (seen < 0.1) continue;
                    uint q = (uint)(int)MathF.Round((float)px * 8) * 374761393u + (uint)(int)MathF.Round((float)py * 8) * 668265263u + (uint)w;
                    float R() { q += 2654435769u; uint z = q; z = (z ^ z >> 15) * 2246822519u; z = (z ^ z >> 13) * 3266489917u; return ((z ^ z >> 16) & 0xFFFFFF) / 16777216f; }
                    float N() => (R() + R() + R() - 1.5f) * 1.6f;
                    int side = foot * first;   // left and right in the direction of the way
                    double off = line + (by - line) * edge + _q.Boots.WanderM * (2 * Smooth(along / 2.3 + 5.1 * w, w + 50) - 1) * (w == 0 ? 0.3 : stage < 1.5 ? 0.6 : 1.4) + side * (_q.Boots.StanceM * (w == 0 ? 1 : 0.85) + 0.012 * N());
                    a += 0.035 * N(); off += bend * a * a / 2;
                    double t = h + bend * a + (way < 0 ? Math.PI : 0) + 0.07 * N() - side * way * -0.10;
                    var m = PrintLayer.Lie(s.X + hx * a - hy * off, s.Y + hy * a + hx * off, Math.Cos(t), Math.Sin(t)); var g = m.Basis; var o = m.Origin;
                    float crisp = (w == 0 ? 0.95f : 0.1f + 0.5f * MathF.Pow(0.8f, w)) * shows;
                    all.AddRange([g.X.X, g.Y.X, g.Z.X, o.X, g.X.Y, g.Y.Y, g.Z.Y, o.Y, g.X.Z, g.Y.Z, g.Z.Z, o.Z, kept, crisp, 0, (float)(shows * seen)]);
                }
            }
        }
        return all.ToArray();
    }
    public const float RealM = 1.5f;
    const double RealSteps = 6;   // so many real steps about a spot stand for one drawn walk

    static float Hash(int i, int seed) { uint h = (uint)i * 374761393u + (uint)seed * 668265263u; h = (h ^ h >> 13) * 1274126177u; return ((h ^ h >> 16) & 0xFFFF) / 65535f; }
    static double Smooth(double x, int seed) { int i = (int)Math.Floor(x); double f = x - i; f = f * f * (3 - 2 * f); return Hash(i, seed) * (1 - f) + Hash(i + 1, seed) * f; }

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
