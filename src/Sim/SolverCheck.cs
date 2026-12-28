using System.Globalization;
using System.Text;
using MarsColony.Solver;

namespace MarsColony.Sim;

/// <summary>
/// The solver's rules (ARCHITECTURE.md section 4) checked from outside, on random problems a colony may never pose: chains of converters
/// that hold each other back, empty and full stores, nothing to give, tiny and huge numbers side by side. No expected answers, only the
/// rules. Every case comes from its own seed, so a failure can be run again; the smallest case that still fails is printed with it.
/// Kept as a check before every merge (Ivo, 2026-12-25): the runner's --check-solver.
/// </summary>
public static class SolverCheck
{
    /// <summary>Rounding the rules allow, as a share of what a net holds and is asked for.</summary>
    const double Tol = 1e-9;
    /// <summary>Shares closer than this count as equal, and a leftover smaller than this share of an ask as nothing.</summary>
    const double ShareTol = 1e-6;

    /// <summary>A question the solver has not answered in this time (s) it never will; the longest take milliseconds.</summary>
    const int StuckS = 20;
    static long _since;
    static ulong _at;

    sealed record Net(double Free, double Level, double Cap, double Out, double In, double EffIn, double EffOut, double[] Floor, double[] Charge);
    sealed record Ask(int Net, int Band, int Conv, double Full, double Min);
    sealed record Case(int Bands, Net[] Nets, Ask[] Asks, double[] Want, int[] Age);

    /// <summary>Runs `count` cases from `seed` on; says what broke, if anything. True: every rule held in every case.</summary>
    public static bool Run(ulong seed, int count, Action<string> say)
    {
        var solver = new BandSolver();
        // a solver that goes round for ever would keep the gate waiting without a word: name the case and stop
        Volatile.Write(ref _since, Environment.TickCount64);
        using var watch = new Timer(_ =>
        {
            if (Environment.TickCount64 - Volatile.Read(ref _since) < StuckS * 1000) return;
            say($"  FAIL  seed {Volatile.Read(ref _at)}: no answer in {StuckS} s, it goes round for ever");
            Environment.Exit(1);
        }, null, 1000, 1000);
        int cut = 0, passes = 0, bad = 0;
        for (int i = 0; i < count; i++)
        {
            ulong at = seed + (ulong)i;
            var c = Make(new Dice(at));
            if (Broken(c, at, solver, out int cuts, out int shared) is not { } what) { if (cuts > 0) cut++; passes = Math.Max(passes, shared); continue; }
            bad++;
            say($"  FAIL  seed {at}: {what}");
            say(Show(Smallest(c, at, what, solver)));
            if (bad == 3) { say("  (stopped at three)"); break; }
        }
        say($"solver check: {count} problems from seed {seed}, {cut} of them short of something, at most {passes} share-outs in one; {(bad == 0 ? "every rule held" : $"{bad} broke a rule")}");
        return bad == 0;
    }

    // ---- the problems

    /// <summary>SplitMix64: the same case from the same seed on every machine.</summary>
    sealed class Dice(ulong state)
    {
        ulong _s = state;
        public double Next()
        {
            ulong z = _s += 0x9E3779B97F4A7C15;
            z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9; z = (z ^ z >> 27) * 0x94D049BB133111EB;
            return ((z ^ z >> 31) >> 11) * (1.0 / (1ul << 53));
        }
        public int Next(int below) => (int)(Next() * below);
        public bool One(int inSo) => Next(inSo) == 0;
        public double Of(params double[] some) => some[Next(some.Length)];
    }

    /// <summary>0 to n - 1 in some order.</summary>
    static int[] Order(int n, Dice r)
    {
        var o = Enumerable.Range(0, n).ToArray();
        for (int i = n - 1; i > 0; i--) { int j = r.Next(i + 1); (o[i], o[j]) = (o[j], o[i]); }
        return o;
    }

    static Case Make(Dice r)
    {
        int bands = r.One(100) ? 40 : 1 + r.Next(6);
        int kind = r.Next(6); // 0-2 mixed, 3 a chain, 4 numbers from tiny to huge side by side, 5 many small sites on one shared net
        int nets = kind == 5 ? 4 + r.Next(30) : 1 + r.Next(kind == 3 ? 12 : 6);
        int convs = r.One(25) ? 0 : kind == 3 ? nets : 1 + r.Next(r.One(500) ? 400 : r.One(10) ? 60 : 12);
        bool mins = !r.One(3), round = r.One(3);
        double scale = Math.Pow(10, r.Next(13) - 6);
        double Amount() => kind == 4 ? Math.Pow(10, r.Next() * 18 - 8) : round ? scale * (1 + r.Next(4)) : scale * (0.01 + r.Next());

        var asks = new List<Ask>(); var want = new double[convs];
        int chainBand = r.Next(bands);
        for (int c = 0; c < convs; c++)
        {
            int band = kind == 3 && !r.One(6) ? chainBand : r.Next(bands);
            double min = mins && r.One(2) ? r.Of(0.05, 0.2, 0.4, 0.4, 0.6, 1, r.Next()) : 0;
            want[c] = r.One(8) ? 0 : r.One(3) ? Math.Max(min, r.Next()) : 1;
            if (kind == 3) { asks.Add(new(c, band, c, Amount(), min)); if (nets > 1) asks.Add(new((c + 1) % nets, band, c, Amount(), min)); }
            else if (kind == 5) { asks.Add(new(0, band, c, Amount(), min)); asks.Add(new(1 + r.Next(nets - 1), band, c, Amount(), min)); }
            else
                for (int n = 0, left = 1 + r.Next(3); n < nets && left > 0; n++)
                    if (r.Next(nets - n) < left) { asks.Add(new(n, band, c, r.One(30) ? 0 : Amount(), min)); left--; }
        }
        if (r.One(4))   // twins: machines alike in everything
            for (int c = 1; c < convs; c++)
                if (r.One(2)) { want[c] = want[c - 1]; asks.RemoveAll(a => a.Conv == c); asks.AddRange(asks.Where(a => a.Conv == c - 1).Select(a => a with { Conv = c }).ToList()); }
        if (convs > 0 && asks.Count > 0 && r.One(10)) asks.Add(asks[r.Next(asks.Count)]);   // two inputs from one net
        for (int k = r.Next(8); k > 0; k--) asks.Add(new(r.Next(nets), r.Next(bands), -1, r.One(10) ? 0 : Amount(), 0));

        var made = new Net[nets];
        for (int n = 0; n < nets; n++)
        {
            double asked = asks.Where(a => a.Net == n).Sum(a => a.Full);
            if (asked <= 0) asked = scale;
            double free = r.One(4) ? 0 : asked * (r.One(4) ? 1 : r.Next() * 1.5);
            if (r.One(5)) free = asks.Where(a => a.Net == n && r.One(2)).Sum(a => a.Full * (r.One(3) && a.Conv >= 0 ? a.Min : 1));   // to the last drop for some of them
            var floor = new double[bands]; var charge = new double[bands];
            if (r.One(2)) { made[n] = new(free, 0, 0, r.One(2) ? 0 : double.PositiveInfinity, 0, 1, 1, floor, charge); continue; }
            bool battery = r.One(2);
            double cap = asked * r.Of(0.5, 2, 10, 1000), eff = battery ? r.Of(0.9, 0.95, 1) : 1;
            if (r.One(2)) for (int b = 1; b < bands; b++) floor[b] = Math.Min(1, floor[b - 1] + r.Of(0, 0.1, 0.2, 0.3));
            if (battery && r.One(2)) { double some = r.One(4) ? free : asked * r.Next(); for (int b = r.Next(bands); b < bands; b++) charge[b] = some; }   // the store charges before these
            double level = cap * (r.One(5) ? 0 : r.One(5) ? 1 : r.One(4) ? floor[r.Next(bands)] : r.Next());
            made[n] = new(free, level, r.One(8) ? 0 : cap, battery ? asked * r.Of(0, 0.3, 1, 5) : double.PositiveInfinity, battery ? asked * r.Next() : 0, eff, eff, floor, charge);
        }
        if (r.One(20))   // every band asks a grain more, on a net that has nothing left for it
            for (int n = 0; n < nets; n++)
                for (int b = 0; b < bands; b++) asks.Add(new(n, b, -1, (made[n].Free + Math.Min(made[n].Out, made[n].Level * made[n].EffOut)) * r.Of(0.9e-13, 3.3e-13, 1e-15), 0));
        var made1 = new Case(bands, made, asks.ToArray(), want, Order(convs, r));
        return r.One(20) ? Spoiled(made1, r) : made1;
    }

    /// <summary>The case with some numbers that are no amounts: none, under nothing, without end.</summary>
    static Case Spoiled(Case c, Dice r)
    {
        double Odd(double v) => r.One(12) ? r.Of(double.NaN, -1, -1e-30, -1e300, double.PositiveInfinity, double.NegativeInfinity) : v;
        var min = c.Want.Select((_, k) => Odd(c.Asks.FirstOrDefault(a => a.Conv == k)?.Min ?? 0)).ToArray();   // a converter has one min_load
        return c with
        {
            Nets = c.Nets.Select(t => new Net(Odd(t.Free), Odd(t.Level), Odd(t.Cap), Odd(t.Out), Odd(t.In), Odd(t.EffIn), Odd(t.EffOut), t.Floor.Select(Odd).ToArray(), t.Charge.Select(Odd).ToArray())).ToArray(),
            Asks = c.Asks.Select(a => a with { Full = Odd(a.Full), Min = a.Conv < 0 ? 0 : min[a.Conv] }).ToArray(), Want = c.Want.Select(Odd).ToArray(),
        };
    }

    /// <summary>The case as its answer is judged: what is no amount is nothing.</summary>
    static Case Amounts(Case c)
    {
        static double Of(double v) => v >= 0 && double.IsFinite(v) ? v : 0;
        static double Rate(double v) => v >= 0 ? v : 0;
        return c with
        {
            Nets = c.Nets.Select(t => new Net(Of(t.Free), Of(t.Level), Of(t.Cap), Rate(t.Out), Rate(t.In), Of(t.EffIn), Of(t.EffOut), t.Floor.Select(Of).ToArray(), t.Charge.Select(Rate).ToArray())).ToArray(),
            Asks = c.Asks.Select(a => a with { Full = Of(a.Full), Min = Of(a.Min) }).ToArray(), Want = c.Want.Select(w => Math.Min(1, Of(w))).ToArray(),
        };
    }

    // ---- the rules

    /// <summary>What rule the solver's answer to this case breaks, or null.</summary>
    static string? Broken(Case c, ulong seed, BandSolver solver, out int cuts, out int shared)
    {
        var p = Pose(c, null, null, null); var r = new Result();
        cuts = shared = 0;
        Volatile.Write(ref _at, seed); Volatile.Write(ref _since, Environment.TickCount64);
        try { solver.Solve(p, r, c.Age); } catch (Exception e) { return "it threw: " + e.Message; }
        cuts = r.CutCount; shared = r.Passes;
        var given = c; c = Amounts(c);
        int D = c.Asks.Length, N = c.Nets.Length, C = c.Want.Length;

        for (int d = 0; d < D; d++) if (!(r.Grant[d] >= 0 && double.IsFinite(r.Grant[d]))) return $"ask {d} got {r.Grant[d]}";
        for (int k = 0; k < C; k++) if (!(r.ConvRun[k] >= 0 && r.ConvRun[k] <= c.Want[k] + Tol)) return $"converter {k} runs at {r.ConvRun[k]}, wanted {c.Want[k]}";

        // a converter takes run x full on every input, and runs at its min_load at least or not at all
        for (int d = 0; d < D; d++)
        {
            var a = c.Asks[d];
            if (a.Conv < 0) { if (r.Grant[d] > a.Full * (1 + Tol)) return $"ask {d} got more than it asked"; continue; }
            double run = r.ConvRun[a.Conv];
            if (Math.Abs(r.Grant[d] - run * a.Full) > Tol * a.Full) return $"ask {d} got {r.Grant[d]}, its converter's run is {run}";
            if (run > 0 && run < a.Min - Tol && run < c.Want[a.Conv] - Tol) return $"converter {a.Conv} runs at {run}, under its min_load {a.Min}";
        }

        // band by band: nothing given that is not there for the band, nothing left that someone cut in it could still use, equal shares
        var used = new double[N]; var left = new double[N]; var pool = new double[N]; var size = new double[N];
        for (int n = 0; n < N; n++) { var t = c.Nets[n]; size[n] = t.Free + Math.Min(t.Out, t.Level * t.EffOut) + c.Asks.Where(a => a.Net == n).Sum(a => a.Full); }
        double Asked(int d) => c.Asks[d].Full * (c.Asks[d].Conv is var k and >= 0 ? c.Want[k] : 1);
        double ShareOf(int d) => r.Grant[d] / Asked(d);
        var cutAt = new int[D]; Array.Fill(cutAt, -1);
        for (int k = 0; k < r.CutCount; k++) { if (cutAt[r.Cuts[k].Demand] >= 0) return $"ask {r.Cuts[k].Demand} is cut twice"; cutAt[r.Cuts[k].Demand] = k; }
        for (int b = 0; b < c.Bands; b++)
        {
            for (int n = 0; n < N; n++)
            {
                var t = c.Nets[n];
                double drawn = Math.Max(0, used[n] - t.Free), over = Math.Max(0, (t.Level - t.Floor[b] * t.Cap) * t.EffOut - drawn), rate = Math.Max(0, t.Out - drawn);
                pool[n] = Math.Max(0, t.Free - used[n] - t.Charge[b]) + Math.Min(over, rate);
                double took = 0;
                for (int d = 0; d < D; d++) if (c.Asks[d].Net == n && c.Asks[d].Band == b) took += r.Grant[d];
                if (took > pool[n] + Tol * size[n]) return $"band {b} took {took} from net {n}, which had {pool[n]} for it";
                left[n] = Math.Max(0, pool[n] - took); used[n] += took;
            }
            for (int d = 0; d < D; d++)
            {
                var a = c.Asks[d];
                if (a.Band != b) continue;
                bool isCut = Asked(d) > 0 && ShareOf(d) < 1 - Tol;
                if (!isCut) { if (cutAt[d] >= 0 && ShareOf(d) >= 1) return $"ask {d} got all it asked and is recorded as cut"; continue; }
                if (cutAt[d] < 0) return $"ask {d} was cut and it is not recorded";
                var cut = r.Cuts[cutAt[d]];
                if (cut.Net != a.Net || cut.Band != b || cut.Got != r.Grant[d] || Math.Abs(cut.Asked - Asked(d)) > Tol * Asked(d)) return $"ask {d}'s cut does not match what it got";

                // the net the cut blames
                int by = cut.Reason == CutReason.InputShort ? cut.LimitNet : a.Net;
                bool off = r.Grant[d] == 0 && a.Min > 0;
                if (by < 0 || cut.Reason == CutReason.None) return $"ask {d}'s cut has no reason";
                if (cut.Reason == CutReason.InputShort && !c.Asks.Any(x => x.Conv == a.Conv && a.Conv >= 0 && x.Net == by)) return $"ask {d}'s cut blames net {by}, which its converter does not use";
                if (cut.Reason == CutReason.MinLoad && !off) return $"ask {d}'s cut says min_load, but it runs";
                var mine = Enumerable.Range(0, D).Where(x => x == d || a.Conv >= 0 && c.Asks[x].Conv == a.Conv).Where(x => Asked(x) > 0).ToArray();
                bool Usable(int x, double share) { int n = c.Asks[x].Net; return left[n] > mine.Where(y => c.Asks[y].Net == n).Sum(Asked) * share + Tol * size[n]; }   // every input it has there
                if (!off)
                {
                    if (mine.All(x => Usable(x, ShareTol))) return $"ask {d} was cut with enough left on all its nets";
                    if (left[by] > ShareTol * Asked(mine.First(x => c.Asks[x].Net == by)) + Tol * size[by]) return $"ask {d}'s cut blames net {by}, which had {left[by]} left";
                    for (int x = 0; x < D; x++)
                        if (c.Asks[x].Net == by && c.Asks[x].Band == b && Asked(x) > 0 && (c.Asks[x].Conv < 0 || r.ConvRun[c.Asks[x].Conv] > c.Asks[x].Min + ShareTol) // one down at its min_load goes no lower
                            && r.Grant[x] - ShareOf(d) * Asked(x) > ShareTol * Asked(x) + Tol * size[by])
                            return $"asks {d} and {x} share net {by} and got {ShareOf(d)} and {ShareOf(x)} of what they asked";
                }
                else
                {
                    // off for min_load: then what is left would not run it
                    double least = Math.Min(1, a.Min / c.Want[a.Conv]);
                    if (mine.All(x => Usable(x, least))) return $"converter {a.Conv} is off for min_load, and what is left would run it";
                }
            }
        }

        // twins, machines alike in everything but their age: the older one runs, and as well as the younger one at least
        string Alike(int k) => string.Join(" ", c.Asks.Where(x => x.Conv == k).Select(x => $"{x.Net}/{x.Band}/{x.Full:R}/{x.Min:R}").Order(StringComparer.Ordinal).Prepend(c.Want[k].ToString("R", CultureInfo.InvariantCulture)));
        if (cuts > 0)
            foreach (var twins in Enumerable.Range(0, C).GroupBy(Alike))
                foreach (var (older, younger) in twins.OrderBy(k => c.Age[k]).Zip(twins.OrderBy(k => c.Age[k]).Skip(1)))
                    if (r.ConvRun[older] < r.ConvRun[younger] - ShareTol) return $"converter {older} runs at {r.ConvRun[older]}, and its younger twin {younger} at {r.ConvRun[younger]}";

        // the books of each net
        for (int n = 0; n < N; n++)
        {
            var t = c.Nets[n]; double tol = Tol * size[n];
            foreach (double v in new[] { r.FromFree[n], r.FromStore[n], r.ToStore[n], r.Curtailed[n] }) if (!(v >= 0 && double.IsFinite(v))) return $"net {n}'s books hold {v}";
            if (Math.Abs(r.FromFree[n] + r.FromStore[n] - used[n]) > tol) return $"net {n} gave {r.FromFree[n]} + {r.FromStore[n]}, its asks got {used[n]}";
            if (Math.Abs(r.FromFree[n] + r.ToStore[n] + r.Curtailed[n] - t.Free) > tol) return $"net {n}'s free supply does not add up";
            if (r.FromStore[n] > Math.Min(t.Out, t.Level * t.EffOut)) return $"net {n}'s store gave {r.FromStore[n]}, more than it holds or may";
            if (r.ToStore[n] > t.In || r.ToStore[n] * t.EffIn > Math.Max(0, t.Cap - t.Level) + tol) return $"net {n}'s store took {r.ToStore[n]}, more than it may or has room for";
        }

        // the same question in another order: asks, nets and converters
        var dice = new Dice(seed ^ 0xD1CE);
        int[] asks = Order(D, dice), nets = Order(N, dice), convs = Order(C, dice); var r2 = new Result();
        try { solver.Solve(Pose(given, asks, nets, convs), r2, convs.Select(k => c.Age[k]).ToArray()); } catch (Exception e) { return "in another order it threw: " + e.Message; }
        // a machine that needs a little of a very large net feels the last digits of that net's sums on all its inputs
        double Rounding(int d) => Enumerable.Range(0, D).Where(x => x == d || c.Asks[d].Conv >= 0 && c.Asks[x].Conv == c.Asks[d].Conv).Where(x => Asked(x) > 0).Select(x => 1e-14 * size[c.Asks[x].Net] / Asked(x)).DefaultIfEmpty(0).Max();
        for (int i = 0; i < D; i++)
            if (Math.Abs(r2.Grant[i] - r.Grant[asks[i]]) > ShareTol * Asked(asks[i]) + Tol * size[c.Asks[asks[i]].Net] && Math.Abs(r2.Grant[i] - r.Grant[asks[i]]) > Rounding(asks[i]) * Asked(asks[i])) return $"ask {asks[i]} got {r.Grant[asks[i]]}, and {r2.Grant[i]} with the asks in another order";
        return null;
    }

    /// <summary>The case as the solver takes it; with orders, place i holds the case's ask, net or converter order[i].</summary>
    static Problem Pose(Case c, int[]? asks, int[]? nets, int[]? convs)
    {
        var p = new Problem();
        p.Size(c.Nets.Length, c.Asks.Length, c.Want.Length, c.Bands);
        for (int i = 0; i < c.Nets.Length; i++)
        {
            var t = c.Nets[nets?[i] ?? i];
            p.Free[i] = t.Free; p.StoreLevel[i] = t.Level; p.StoreCap[i] = t.Cap; p.StoreOut[i] = t.Out; p.StoreIn[i] = t.In; p.EffIn[i] = t.EffIn; p.EffOut[i] = t.EffOut;
            for (int b = 0; b < c.Bands; b++) { p.Floor[i * c.Bands + b] = t.Floor[b]; p.Charge[i * c.Bands + b] = t.Charge[b]; }
        }
        for (int i = 0; i < c.Want.Length; i++) p.ConvWant[i] = c.Want[convs?[i] ?? i];
        for (int i = 0; i < c.Asks.Length; i++)
        {
            var a = c.Asks[asks?[i] ?? i];
            p.DNet[i] = nets == null ? a.Net : Array.IndexOf(nets, a.Net); p.DConv[i] = a.Conv < 0 || convs == null ? a.Conv : Array.IndexOf(convs, a.Conv);
            p.DBand[i] = a.Band; p.DOwner[i] = i; p.DFull[i] = a.Full; p.DMin[i] = a.Min;
        }
        return p;
    }

    // ---- a failure, made small

    /// <summary>Leaves out what the failure does not need: asks, converters, stores, bands of floors, long numbers. The first words of the complaint must stay the same.</summary>
    static Case Smallest(Case c, ulong seed, string what, BandSolver solver)
    {
        static string Kind(string w) => new(w.Where(char.IsLetter).ToArray());
        bool Still(Case x) => Broken(x, seed, solver, out _, out _) is { } w && Kind(w) == Kind(what);
        static double Short(double v) => double.IsFinite(v) && v != 0 ? double.Parse(v.ToString("G2", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) : v;
        bool Try(Case x) { if (!Still(x)) return false; c = x; return true; }
        for (bool again = true; again;)
        {
            again = false;
            for (int k = c.Want.Length - 1; k >= 0; k--)
                again |= Try(c with { Asks = c.Asks.Where(a => a.Conv != k).Select(a => a.Conv > k ? a with { Conv = a.Conv - 1 } : a).ToArray(), Want = c.Want.Where((_, i) => i != k).ToArray(), Age = c.Age.Where((_, i) => i != k).ToArray() });
            for (int d = c.Asks.Length - 1; d >= 0; d--) again |= Try(c with { Asks = c.Asks.Where((_, i) => i != d).ToArray() });
            for (int n = c.Nets.Length - 1; n >= 0; n--)
                if (c.Asks.All(a => a.Net != n)) again |= Try(c with { Nets = c.Nets.Where((_, i) => i != n).ToArray(), Asks = c.Asks.Select(a => a.Net > n ? a with { Net = a.Net - 1 } : a).ToArray() });
                else if (c.Nets[n].Level > 0) again |= Try(With(n, new Net(c.Nets[n].Free, 0, 0, 0, 0, 1, 1, new double[c.Bands], new double[c.Bands])));
        }
        for (int n = 0; n < c.Nets.Length; n++) { var t = c.Nets[n]; Try(With(n, t with { Free = Short(t.Free), Level = Short(t.Level), Cap = Short(t.Cap), Out = Short(t.Out), In = Short(t.In) })); }
        for (int d = 0; d < c.Asks.Length; d++) { int at = d; Try(c with { Asks = c.Asks.Select((a, i) => i == at ? a with { Full = Short(a.Full), Min = Short(a.Min) } : a).ToArray() }); }
        for (int k = 0; k < c.Want.Length; k++) { int at = k; Try(c with { Want = c.Want.Select((w, i) => i == at ? Short(w) : w).ToArray() }); }
        return c;

        Case With(int n, Net t) => c with { Nets = c.Nets.Select((x, i) => i == n ? t : x).ToArray() };
    }

    static string Show(Case c)
    {
        var s = new StringBuilder("        the smallest case that still does it:\n"); var inv = CultureInfo.InvariantCulture;
        for (int n = 0; n < c.Nets.Length; n++)
        {
            var t = c.Nets[n];
            s.Append(inv, $"          net {n}: free {t.Free:R}");
            if (t.Level > 0 || t.Cap > 0) s.Append(inv, $", store {t.Level:R} of {t.Cap:R}, out {t.Out:R}, in {t.In:R}, efficiency {t.EffOut:R}, floors {string.Join(" ", t.Floor.Select(f => f.ToString("R", inv)))}, charges first {string.Join(" ", t.Charge.Select(f => f.ToString("R", inv)))}");
            s.Append('\n');
        }
        for (int d = 0; d < c.Asks.Length; d++)
        {
            var a = c.Asks[d];
            s.Append(inv, $"          ask {d}: {a.Full:R} of net {a.Net}, band {a.Band}{(a.Conv >= 0 ? string.Create(inv, $", converter {a.Conv} (wants {c.Want[a.Conv]:R}, min_load {a.Min:R}, age {c.Age[a.Conv]})") : "")}\n");
        }
        return s.ToString().TrimEnd('\n');
    }
}
