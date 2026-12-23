namespace MarsColony.Data;

/// <summary>
/// A building's shape on the ground: a box about its centre, turned by any angle (the old game's OrientedRect, with its 10-degree steps freed).
/// Hx, Hy are the half sizes along the box's own sides; (C, S) is what is left of its clockwise turn after the quarter turns are taken out
/// (they only swap the sides), so a square-on building has C 1, S 0 exactly and costs and measures what it always did.
/// </summary>
public readonly record struct TurnedBox(double X, double Y, double Hx, double Hy, double C, double S)
{
    const double Eps = 1e-6, TurnedEps = 1e-3;   // at an angle a place written down is rounded: a millimetre over is still touching

    public static TurnedBox Of(double x, double y, double halfW, double halfD, double rot)
    {
        double k = Math.Round(rot / 90.0), rest = (rot - 90 * k) * Math.PI / 180;
        if (((int)k & 1) != 0) (halfW, halfD) = (halfD, halfW);
        return Math.Abs(rest) < 1e-9 ? new(x, y, halfW, halfD, 1, 0) : new(x, y, halfW, halfD, Math.Cos(rest), Math.Sin(rest));
    }

    public static TurnedBox Of(BuildingDef d, double x, double y, double rot) => Of(x, y, d.FootprintW / 2, d.FootprintD / 2, rot);

    /// <summary>Do its sides run along the map's axes?</summary>
    public bool Square => S == 0;

    /// <summary>Half sizes of the upright box round it, along the map's axes.</summary>
    public double Ex => Square ? Hx : C * Hx + Math.Abs(S) * Hy;
    public double Ey => Square ? Hy : Math.Abs(S) * Hx + C * Hy;

    public TurnedBox Grow(double m) => this with { Hx = Hx + m, Hy = Hy + m };

    /// <summary>A direction or an offset from the centre, map to box and back.</summary>
    public (double X, double Y) In(double dx, double dy) => Square ? (dx, dy) : (dx * C - dy * S, dx * S + dy * C);
    public (double X, double Y) Out(double lx, double ly) => Square ? (lx, ly) : (lx * C + ly * S, -lx * S + ly * C);

    /// <summary>A map point in the box's own frame, from its centre.</summary>
    public (double X, double Y) Local(double x, double y) => In(x - X, y - Y);
    /// <summary>A point of the box's own frame on the map.</summary>
    public (double X, double Y) World(double lx, double ly) { var (x, y) = Out(lx, ly); return (X + x, Y + y); }

    /// <summary>Is the point inside it, or within slack (m) of its sides?</summary>
    public bool Holds(double x, double y, double slack = 0)
    {
        var (lx, ly) = Local(x, y);
        return Math.Abs(lx) <= Hx + slack && Math.Abs(ly) <= Hy + slack;
    }

    /// <summary>How far a point is from its edge (m), 0 inside.</summary>
    public double Away(double x, double y)
    {
        var (lx, ly) = Local(x, y);
        double gx = Math.Max(0, Math.Abs(lx) - Hx), gy = Math.Max(0, Math.Abs(ly) - Hy);
        return gx == 0 ? gy : gy == 0 ? gx : Math.Sqrt(gx * gx + gy * gy);
    }

    /// <summary>The distance from the centre to the wall, along a unit direction on the map.</summary>
    public double Wall(double ux, double uy)
    {
        var (lx, ly) = In(ux, uy);
        return Math.Min(Math.Abs(lx) > 1e-9 ? Hx / Math.Abs(lx) : double.MaxValue, Math.Abs(ly) > 1e-9 ? Hy / Math.Abs(ly) : double.MaxValue);
    }

    public (double X, double Y) Corner(int k) => World(k is 0 or 3 ? -Hx : Hx, k < 2 ? -Hy : Hy);

    /// <summary>The gap between two boxes, edge to edge (m); 0 when they touch, and whether they lie over each other.</summary>
    public (double Gap, bool Overlap) GapTo(in TurnedBox o)
    {
        if (Square && o.Square)
        {
            double dx = Math.Abs(X - o.X) - (Hx + o.Hx), dy = Math.Abs(Y - o.Y) - (Hy + o.Hy);
            if (dx < -Eps && dy < -Eps) return (0, true);
            double gx = Math.Max(0, dx), gy = Math.Max(0, dy);
            return (Math.Sqrt(gx * gx + gy * gy), false);
        }
        // apart along a side of either: no overlap; the gap is then from a corner of one to the other
        if (!Apart(this, o) && !Apart(o, this)) return (0, true);
        double best = double.MaxValue;
        for (int k = 0; k < 4; k++)
        {
            var (ax, ay) = Corner(k); var (bx, by) = o.Corner(k);
            best = Math.Min(best, Math.Min(o.Away(ax, ay), Away(bx, by)));
        }
        return (best, false);
    }

    /// <summary>Do the sides of a part the two? (Its own two directions are the ones a gap can show along.)</summary>
    static bool Apart(in TurnedBox a, in TurnedBox b)
    {
        var (cx, cy) = a.Local(b.X, b.Y);
        var (rx, ry) = a.Reach(b);
        return Math.Abs(cx) - a.Hx - rx >= -TurnedEps || Math.Abs(cy) - a.Hy - ry >= -TurnedEps;
    }

    /// <summary>The other box's half reach along this one's sides, by the angle between the two.</summary>
    public (double X, double Y) Reach(in TurnedBox o)
    {
        double c = Math.Abs(C * o.C + S * o.S), s = Math.Abs(S * o.C - C * o.S);
        return (c * o.Hx + s * o.Hy, s * o.Hx + c * o.Hy);
    }

    /// <summary>Does the straight line between two map points pass through it?</summary>
    public bool Crosses(double x0, double y0, double x1, double y1)
    {
        var (ax, ay) = Local(x0, y0); var (bx, by) = Local(x1, y1);
        double t0 = 0, t1 = 1;
        return Slab(ax, bx - ax, Hx, ref t0, ref t1) && Slab(ay, by - ay, Hy, ref t0, ref t1) && t1 > t0;
    }

    static bool Slab(double p, double d, double h, ref double t0, ref double t1)
    {
        if (Math.Abs(d) < 1e-12) return Math.Abs(p) < h;
        double a = (-h - p) / d, b = (h - p) / d;
        if (a > b) (a, b) = (b, a);
        t0 = Math.Max(t0, a); t1 = Math.Min(t1, b);
        return t1 > t0;
    }
}
