using MarsColony.Data;

namespace MarsColony.World;

/// <summary>How people's ways bend (data/world.json walks).</summary>
public sealed record WalkRules(double BendM, double ScaleM, double DoorM, double EaseM, double StrayM, double StepM, double StoneM, double BesideM)
{
    public static WalkRules From(DataSet d)
    {
        double N(string key) => d.Number("walks." + key, "m");
        return new(N("bend"), N("bend_scale"), N("door"), N("ease"), N("stray"), N("step"), N("stone"), N("beside"));
    }
}

/// <summary>
/// Nobody walks along a ruler (Ivo, 26 Dec 2026: "Real people really curve their paths"). A way worked out as straight legs is bent here: a slow,
/// smooth drift that belongs to the land pushes every spot of it the same way for everyone, whoever goes and whichever way round, so the feet still
/// wear one path and each path has a shape of its own. A loose stone too big to step over is gone round, by everyone on the side the way already
/// passes it (Ivo: "it would be great for colonists to avoid big rocks so the paths get natural wavy look as well"): a wish, never a wall.
/// On top of it each walk strays a little by itself. All of it is nothing at the two ends.
/// The bent way is more corners on the same line, so whoever reads the walk (time, wear, prints, the figure) reads the one line. Pure: the map's
/// seed, the ends and the walk's own numbers in, corners out; the caller says where the ground is clear, and there it bends only as far as that.
/// </summary>
public static class WalkLine
{
    const double Fine = 0.42, FineShare = 0.35;   // a second, quicker drift on the slow one: no two bends alike
    const double RoundM = 5;                      // a corner is walked round in an arc begun and ended this far from it
    const double EaseBack = 0.3;                  // a way with no room for its bend eases back to the straight one: at most this many metres aside a metre

    const double ByStone = 0.2;                   // and this much more beside a stone it goes round
    const double RoundStoneM = 3.2;               // a stone is given way to this far before and behind it
    const double SeesStonesM = 4;                 // a way in longer pieces than this (over 130 m) is too coarse to go round a stone
    [ThreadStatic] static List<StoneField.BigStone>? _stones;

    /// <summary>How far the land pushes a way at (x, y), in metres.</summary>
    public static (double X, double Y) Drift(WorldMap map, double x, double y)
    {
        var r = map.Walks;
        double s = r.ScaleM, f = s * Fine;
        ulong a = map.Seed ^ 0x57A1_4B3DUL, b = map.Seed ^ 0xC0A7_5E91UL;
        return (r.BendM * (Terrain.ValueNoise(a, x / s, y / s) + FineShare * Terrain.ValueNoise(a ^ 0x11, x / f, y / f)),
                r.BendM * (Terrain.ValueNoise(b, x / s, y / s) + FineShare * Terrain.ValueNoise(b ^ 0x11, x / f, y / f)));
    }

    /// <summary>Bends the way (x0, y0), the corners in via, (x1, y1) and writes the new corners over the old ones; returns how many. via's length is
    /// the most there may be. stray (m), side (-1 to 1) and sway (0 to 1): this walk's own straying. free: may somebody walk at a point; clear: along a
    /// straight line. Every piece that would not be stays on the straight way, which the caller has found walkable.</summary>
    public static int Bend(Land land, double x0, double y0, double x1, double y1, Span<double> via, int corners, double stray, double side, double sway,
        Func<double, double, bool> free, Func<double, double, double, double, bool> clear)
    {
        var map = land.Map;
        var r = map.Walks;
        int most = via.Length / 2;
        if (r.BendM <= 0 && stray <= 0 || corners >= most) return corners;
        // the straight way
        Span<double> old = stackalloc double[2 * corners + 4];
        old[0] = x0; old[1] = y0; via[..(2 * corners)].CopyTo(old[2..]); old[^2] = x1; old[^1] = y1;
        double all = 0;
        for (int k = 0; k <= corners; k++) all += Len(old, k);
        if (all <= 2 * r.DoorM + r.StepM) return corners;
        // cut into pieces about a step long: a long way has longer ones, so all of it fits. px: the point, s: how far along, on: a corner of the old way
        double step = Math.Max(r.StepM, all / (most - corners));
        Span<double> px = stackalloc double[most + 2], py = stackalloc double[most + 2], at = stackalloc double[most + 2], tx = stackalloc double[most + 2], ty = stackalloc double[most + 2], much = stackalloc double[most + 2];
        int n = 0;
        px[0] = x0; py[0] = y0; at[0] = 0; n = 1;
        double gone = 0;
        for (int k = 0; k <= corners; k++)
        {
            double len = Len(old, k); int cut = Math.Max(1, (int)Math.Ceiling(len / step - 1e-9));
            double before = k > 0 ? Arc(old, k - 1) : 0, after = k < corners ? Arc(old, k) : 0, round = Math.Min(RoundM, len / 2);
            double sideX = len > 1e-9 ? -(old[2 * k + 3] - old[2 * k + 1]) / len : 0, sideY = len > 1e-9 ? (old[2 * k + 2] - old[2 * k]) / len : 0;
            for (int q = 1; q <= cut; q++)
            {
                double f = q / (double)cut, s = gone + len * f;
                bool corner = q == cut;
                if (!corner && (s < r.DoorM || s > all - r.DoorM)) continue;   // straight in and out of a door
                if (n > most && !(corner && k == corners)) continue;
                px[n] = old[2 * k] + (old[2 * k + 2] - old[2 * k]) * f; py[n] = old[2 * k + 1] + (old[2 * k + 3] - old[2 * k + 1]) * f; at[n] = s;
                double wide = Bulge(before, len * f, round) + Bulge(after, len * (1 - f), round);
                tx[n] = px[n] + sideX * wide; ty[n] = py[n] + sideY * wide; n++;
            }
            gone += len;
        }
        int last = n - 1;
        // where the land would have it
        double ease = Math.Min(r.EaseM, all / 2);
        tx[0] = x0; ty[0] = y0; tx[last] = x1; ty[last] = y1;
        for (int k = 1; k < last; k++)
        {
            double w = Smooth(Math.Min(at[k], all - at[k]) / ease);
            var (dx, dy) = Drift(map, px[k], py[k]);
            tx[k] += w * dx; ty[k] += w * dy;
        }
        // smoother still: each point a little toward the middle of its neighbours, where that does not cut a wall's corner
        double wasX = tx[0], wasY = ty[0];
        for (int k = 1; k < last; k++)
        {
            double nx = (wasX + 2 * tx[k] + tx[k + 1]) / 4, ny = (wasY + 2 * ty[k] + ty[k + 1]) / 4;
            (wasX, wasY) = (tx[k], ty[k]);
            if (free(nx, ny)) (tx[k], ty[k]) = (nx, ny);
        }
        Span<double> calm = stackalloc double[last + 1];
        calm.Clear();
        if (r.StoneM > 0 && step <= SeesStonesM) RoundStones(land, tx[..n], ty[..n], at[..n], calm, free);
        // and this walk's own mind, less of it beside a stone
        for (int k = 1; k < last; k++)
        {
            double hx = px[k + 1] - px[k - 1], hy = py[k + 1] - py[k - 1], h = Math.Sqrt(hx * hx + hy * hy);
            if (h < 1e-9) continue;
            double own = Smooth(Math.Min(at[k], all - at[k]) / ease) * (1 - calm[k]) * stray * (0.6 * side + 0.4 * Math.Sin(2 * Math.PI * (sway + at[k] / (2.5 * r.ScaleM)))) / h;
            tx[k] -= hy * own; ty[k] += hx * own;
        }
        // how much of it there is room for, point by point
        much[0] = much[last] = 0;
        for (int k = 1; k < last; k++)
        {
            much[k] = 0;
            for (double f = 1; f > 0.1; f -= 0.125) if (free(px[k] + (tx[k] - px[k]) * f, py[k] + (ty[k] - py[k]) * f)) { much[k] = f; break; }
        }
        // then piece by piece from the start. From wherever they are the next point of the straight way is in plain sight, so there is always a way on.
        // Where a piece has to give way, the ones about it are eased back to it and all of it is tried again: no hook in front of a wall
        for (int go = 0; go < Goes; go++)
        {
            for (int k = 1; k < last; k++) much[k] = Math.Min(much[k], Most(k, k - 1, px, py, tx, ty, much, calm));
            for (int k = last - 1; k > 0; k--) much[k] = Math.Min(much[k], Most(k, k + 1, px, py, tx, ty, much, calm));
            double ax = x0, ay = y0;
            bool gave = false;
            for (int k = 1; k < last; k++)
            {
                double f = much[k], bx = px[k], by = py[k];
                for (; f > 0.02; f -= 0.15)
                {
                    double cx = px[k] + (tx[k] - px[k]) * f, cy = py[k] + (ty[k] - py[k]) * f;
                    if (!free(cx, cy) || !clear(ax, ay, cx, cy) || !clear(cx, cy, px[k + 1], py[k + 1])) continue;
                    (bx, by) = (cx, cy);
                    break;
                }
                if (f < much[k]) { much[k] = Math.Max(0, f); gave = true; }
                via[2 * k - 2] = ax = bx; via[2 * k - 1] = ay = by;
            }
            if (!gave) break;
        }
        return last - 1;
    }

    const int Goes = 4;

    /// <summary>Pushes a way aside where it would go over a big stone, to the side with the least to give. Stones with less than two bodies' room between them are one lump,
    /// passed on one side. calm: how near a stone each point is, 0 to 1.</summary>
    static void RoundStones(Land land, Span<double> x, Span<double> y, ReadOnlySpan<double> at, Span<double> calm, Func<double, double, bool> free)
    {
        var r = land.Map.Walks;
        int last = x.Length - 1;
        double all = at[last];
        // boxes round every few pieces: most stones are thrown out by them
        Span<double> box = stackalloc double[4 * (last / Run + 1)];
        int boxes = 0;
        double ax = double.MaxValue, bx = double.MinValue, ay = ax, by = bx;
        for (int from = 0; from < last; from += Run, boxes += 4)
        {
            double x0 = double.MaxValue, x1 = double.MinValue, y0 = x0, y1 = x1;
            for (int k = from; k <= Math.Min(from + Run, last); k++) { x0 = Math.Min(x0, x[k]); x1 = Math.Max(x1, x[k]); y0 = Math.Min(y0, y[k]); y1 = Math.Max(y1, y[k]); }
            (box[boxes], box[boxes + 1], box[boxes + 2], box[boxes + 3]) = (x0, x1, y0, y1);
            ax = Math.Min(ax, x0); bx = Math.Max(bx, x1); ay = Math.Min(ay, y0); by = Math.Max(by, y1);
        }
        var stones = _stones ??= new();
        stones.Clear();
        land.Map.Stones.Big(ax - AboutM, ay - AboutM, bx + AboutM, by + AboutM, stones);
        // the ones about the way, and not where the ground was levelled: those are gone
        int n = 0;
        bool any = false;
        for (int q = 0; q < stones.Count && n < MostStones; q++)
        {
            var one = stones[q];
            double far = AboutM + one.R;
            bool about = false;
            for (int b = 0; b < boxes && !about; b += 4) about = one.X > box[b] - far && one.X < box[b + 1] + far && one.Y > box[b + 2] - far && one.Y < box[b + 3] + far;
            if (!about) continue;
            double off = Math.Abs(Beside(one, x, y, at).Off) - one.R;
            if (off > AboutM || land.LevelledShare(one.X, one.Y) > 0.5) continue;
            any |= off < r.BesideM; stones[n++] = one;
        }
        if (!any) return;
        // lumps: each stone under the number of the first one of its own
        Span<int> lump = stackalloc int[n]; Span<double> side = stackalloc double[n];
        for (int q = 0; q < n; q++) lump[q] = q;
        for (int q = 1; q < n; q++)
            for (int o = 0; o < q; o++)
            {
                double dx = stones[q].X - stones[o].X, dy = stones[q].Y - stones[o].Y, gap = stones[q].R + stones[o].R + 4 * r.BesideM;
                int a = lump[q], b = lump[o];
                if (a == b || dx * dx + dy * dy >= gap * gap) continue;
                for (int u = 0; u <= q; u++) if (lump[u] == Math.Max(a, b)) lump[u] = Math.Min(a, b);
            }
        for (int l = 0; l < n; l++)
        {
            if (lump[l] != l) continue;
            double left = 0, right = 0, north = 0;
            for (int q = l; q < n; q++)
            {
                if (lump[q] != l) continue;
                var one = stones[q];
                var (off, _, _, nx, ny) = Beside(one, x, y, at);
                double room = one.R + r.BesideM;
                left = Math.Max(left, room - off + (free(one.X + nx * room, one.Y + ny * room) ? 0 : 5));
                right = Math.Max(right, room + off + (free(one.X - nx * room, one.Y - ny * room) ? 0 : 5));
                north += nx + 0.37 * ny;
            }
            // as good as over the middle: the same side whoever comes from where
            side[l] = Math.Abs(left - right) < 0.1 ? north >= 0 ? 1 : -1 : left < right ? 1 : -1;
        }
        bool moved = true;
        for (int go = 0; go < 3 && moved; go++)
        {
            moved = false;
            for (int q = 0; q < n; q++)
            {
                var one = stones[q];
                var (off, k, s, nx, ny) = Beside(one, x, y, at);
                double to = side[lump[q]], on = one.R + r.BesideM - to * off;
                if (on < 0.02) continue;
                moved = true;
                on = Math.Min(on, AboutM) * Smooth(Math.Min(s, all - s) / (1.5 * r.DoorM));
                double wide = Math.Max(Math.Max(RoundStoneM, 3 * on), 1.6 * (at[k + 1] - at[k]));
                for (int p = 1; p < last; p++)
                {
                    double w = Smooth(1.15 * (1 - Math.Abs(at[p] - s) / wide));
                    if (w <= 0) continue;
                    x[p] += to * nx * on * w; y[p] += to * ny * on * w; calm[p] = Math.Max(calm[p], w);
                }
            }
        }
    }
    const double AboutM = 2.5;     // stones this near a way are looked at, and it gives way no further
    const int MostStones = 64;
    const int Run = 4;

    /// <summary>How far the way is from a stone's middle (above 0: it passes on its own left of it), on which piece, how far along, and which way left is.</summary>
    static (double Off, int Piece, double Along, double Nx, double Ny) Beside(StoneField.BigStone one, ReadOnlySpan<double> x, ReadOnlySpan<double> y, ReadOnlySpan<double> at)
    {
        double least = double.MaxValue, bestT = 0; int piece = 0;
        for (int k = 0; k + 1 < x.Length; k++)
        {
            double dx = x[k + 1] - x[k], dy = y[k + 1] - y[k], l2 = dx * dx + dy * dy, ox = one.X - x[k], oy = one.Y - y[k];
            double t = l2 > 1e-12 ? Math.Clamp((ox * dx + oy * dy) / l2, 0, 1) : 0, ex = dx * t - ox, ey = dy * t - oy, d = ex * ex + ey * ey;
            if (d < least) (least, bestT, piece) = (d, t, k);
        }
        double hx = x[piece + 1] - x[piece], hy = y[piece + 1] - y[piece], h = Math.Max(1e-9, Math.Sqrt(hx * hx + hy * hy)), off = Math.Sqrt(least);
        double cross = (one.X - x[piece]) * hy - (one.Y - y[piece]) * hx;
        return (cross >= 0 ? off : -off, piece, at[piece] + bestT * (at[piece + 1] - at[piece]), -hy / h, hx / h);
    }

    /// <summary>The share of its bend point k may have beside point by, so the way does not step aside quicker than EaseBack.</summary>
    static double Most(int k, int by, ReadOnlySpan<double> px, ReadOnlySpan<double> py, ReadOnlySpan<double> tx, ReadOnlySpan<double> ty, ReadOnlySpan<double> much, ReadOnlySpan<double> calm)
    {
        double Off(ReadOnlySpan<double> x, ReadOnlySpan<double> y, ReadOnlySpan<double> u, ReadOnlySpan<double> v, int q) => Math.Sqrt((u[q] - x[q]) * (u[q] - x[q]) + (v[q] - y[q]) * (v[q] - y[q]));
        double dx = px[k] - px[by], dy = py[k] - py[by], off = Off(px, py, tx, ty, k);
        return off < 1e-6 ? 1 : (much[by] * Off(px, py, tx, ty, by) + (EaseBack + ByStone * Math.Max(calm[k], calm[by])) * Math.Sqrt(dx * dx + dy * dy)) / off;
    }

    static double Len(ReadOnlySpan<double> p, int k)
    {
        double dx = p[2 * k + 2] - p[2 * k], dy = p[2 * k + 3] - p[2 * k + 1];
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>How sharp the turn between leg k and the next is, for the arc round it: the tangent of half of it, below 0 for a turn to the left.
    /// The arc swings out to the far side of the corner, away from what stands in it.</summary>
    static double Arc(ReadOnlySpan<double> p, int k)
    {
        double a = Len(p, k), b = Len(p, k + 1);
        if (a < 1e-6 || b < 1e-6) return 0;
        double ux = (p[2 * k + 2] - p[2 * k]) / a, uy = (p[2 * k + 3] - p[2 * k + 1]) / a, vx = (p[2 * k + 4] - p[2 * k + 2]) / b, vy = (p[2 * k + 5] - p[2 * k + 3]) / b;
        return -Math.Clamp((ux * vy - uy * vx) / Math.Max(1e-6, 1 + ux * vx + uy * vy), -1, 1);
    }

    /// <summary>How far aside the arc is at s from its corner: it leaves the corner at half the turn and has run into the straight way at round.</summary>
    static double Bulge(double arc, double s, double round) => s >= round || s <= 0 ? 0 : arc * s * (1 - s / round) * (1 - s / round);

    static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
}
