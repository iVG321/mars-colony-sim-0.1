using MarsColony.Data;

namespace MarsColony.World;

/// <summary>How people's ways bend (data/world.json walks).</summary>
public sealed record WalkRules(double BendM, double ScaleM, double DoorM, double EaseM, double StrayM, double StepM)
{
    public static WalkRules From(DataSet d)
    {
        double N(string key) => d.Number("walks." + key, "m");
        return new(N("bend"), N("bend_scale"), N("door"), N("ease"), N("stray"), N("step"));
    }
}

/// <summary>
/// Nobody walks along a ruler (Ivo, 26 Dec 2026: "Real people really curve their paths"). A way worked out as straight legs is bent here: a slow,
/// smooth drift that belongs to the land pushes every spot of it the same way for everyone, whoever goes and whichever way round, so the feet still
/// wear one path and each path has a shape of its own. On top of it each walk strays a little by itself. Both are nothing at the two ends.
/// The bent way is more corners on the same line, so whoever reads the walk (time, wear, prints, the figure) reads the one line. Pure: the map's
/// seed, the ends and the walk's own numbers in, corners out; the caller says where the ground is clear, and there it bends only as far as that.
/// </summary>
public static class WalkLine
{
    const double Fine = 0.42, FineShare = 0.35;   // a second, quicker drift on the slow one: no two bends alike
    const double RoundM = 5;                      // a corner is walked round in an arc begun and ended this far from it
    const double EaseBack = 0.3;                  // a way with no room for its bend eases back to the straight one: at most this many metres aside a metre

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
    public static int Bend(WorldMap map, double x0, double y0, double x1, double y1, Span<double> via, int corners, double stray, double side, double sway,
        Func<double, double, bool> free, Func<double, double, double, double, bool> clear)
    {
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
        // where the land and this walk's own mind would have it
        double ease = Math.Min(r.EaseM, all / 2);
        tx[0] = x0; ty[0] = y0; tx[last] = x1; ty[last] = y1;
        for (int k = 1; k < last; k++)
        {
            double w = Smooth(Math.Min(at[k], all - at[k]) / ease);
            var (dx, dy) = Drift(map, px[k], py[k]);
            double hx = px[k + 1] - px[k - 1], hy = py[k + 1] - py[k - 1], h = Math.Sqrt(hx * hx + hy * hy);
            double own = h > 1e-9 ? stray * (0.6 * side + 0.4 * Math.Sin(2 * Math.PI * (sway + at[k] / (2.5 * r.ScaleM)))) / h : 0;
            tx[k] += w * (dx - hy * own); ty[k] += w * (dy + hx * own);
        }
        // smoother still: each point a little toward the middle of its neighbours, where that does not cut a wall's corner
        double wasX = tx[0], wasY = ty[0];
        for (int k = 1; k < last; k++)
        {
            double nx = (wasX + 2 * tx[k] + tx[k + 1]) / 4, ny = (wasY + 2 * ty[k] + ty[k + 1]) / 4;
            (wasX, wasY) = (tx[k], ty[k]);
            if (free(nx, ny)) (tx[k], ty[k]) = (nx, ny);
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
            for (int k = 1; k < last; k++) much[k] = Math.Min(much[k], Most(k, k - 1, px, py, tx, ty, much));
            for (int k = last - 1; k > 0; k--) much[k] = Math.Min(much[k], Most(k, k + 1, px, py, tx, ty, much));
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

    /// <summary>The share of its bend point k may have beside point by, so the way does not step aside quicker than EaseBack.</summary>
    static double Most(int k, int by, ReadOnlySpan<double> px, ReadOnlySpan<double> py, ReadOnlySpan<double> tx, ReadOnlySpan<double> ty, ReadOnlySpan<double> much)
    {
        double Off(ReadOnlySpan<double> x, ReadOnlySpan<double> y, ReadOnlySpan<double> u, ReadOnlySpan<double> v, int q) => Math.Sqrt((u[q] - x[q]) * (u[q] - x[q]) + (v[q] - y[q]) * (v[q] - y[q]));
        double dx = px[k] - px[by], dy = py[k] - py[by], off = Off(px, py, tx, ty, k);
        return off < 1e-6 ? 1 : (much[by] * Off(px, py, tx, ty, by) + EaseBack * Math.Sqrt(dx * dx + dy * dy)) / off;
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
