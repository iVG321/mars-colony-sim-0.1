namespace MarsColony.Data;

/// <summary>
/// The ground round a building where somebody at work on it can stand: a line a step out from its walls, all the way round, open wherever no
/// other building is in the way. Pure geometry from footprints. The sim ends its walks on it (Walk.cs, Spot), the view gives everybody
/// a place of their own along it. A place on the line is how far round it is (m), from the box's lower left corner.
/// </summary>
public sealed class StandRing
{
    const double SampleM = 0.3;

    readonly TurnedBox _line;
    readonly bool[] _open;
    /// <summary>How long the line is, and how far apart it is looked at (m).</summary>
    public readonly double Long, Step;
    public readonly bool Any;
    public int Samples => _open.Length;

    /// <summary>outM: from the wall to the line. clearM: what everybody keeps from any other building. blocked: ground nobody can stand on (null: none).</summary>
    public StandRing(TurnedBox box, IReadOnlyList<TurnedBox> all, double outM, double clearM, Func<double, double, bool>? blocked = null)
    {
        double reach = box.Ex + box.Ey + outM + clearM;
        var near = new List<TurnedBox>();
        var mine = box;
        foreach (var o in all)
        {
            if (Math.Abs(o.X - box.X) > reach + o.Ex + o.Ey || Math.Abs(o.Y - box.Y) > reach + o.Ex + o.Ey) continue;
            // what lies over it is the building it is a part of (an upgrade going in): they stand round the bigger of the two
            if (o.GapTo(box).Overlap) { if (o.Hx * o.Hy > mine.Hx * mine.Hy) mine = o; }
            else near.Add(o);
        }
        _line = mine.Grow(outM);
        Long = 4 * (_line.Hx + _line.Hy);
        _open = new bool[Math.Max(8, (int)Math.Ceiling(Long / SampleM))];
        Step = Long / _open.Length;
        for (int k = 0; k < _open.Length; k++)
        {
            var (x, y, _, _) = At(k * Step);
            bool open = blocked == null || !blocked(x, y);
            for (int j = 0; j < near.Count && open; j++) open = !near[j].Holds(x, y, clearM);
            _open[k] = open; Any |= open;
        }
    }

    double Wrap(double s) => (s % Long + Long) % Long;
    public int Sample(double s) => (int)Math.Round(Wrap(s) / Step) % _open.Length;
    public bool Open(double s) => _open[Sample(s)];
    public bool OpenAt(int sample) => _open[(sample % _open.Length + _open.Length) % _open.Length];

    /// <summary>The place s along the line on the map, and the way out from the building there.</summary>
    public (double X, double Y, double Nx, double Ny) At(double s)
    {
        s = Wrap(s);
        double w = 2 * _line.Hx, h = 2 * _line.Hy, lx, ly, nx = 0, ny = 0;
        if (s < w) { lx = s - _line.Hx; ly = -_line.Hy; ny = -1; }
        else if ((s -= w) < h) { lx = _line.Hx; ly = s - _line.Hy; nx = 1; }
        else if ((s -= h) < w) { lx = _line.Hx - s; ly = _line.Hy; ny = 1; }
        else { s -= w; lx = -_line.Hx; ly = _line.Hy - s; nx = -1; }
        var (x, y) = _line.World(lx, ly);
        (nx, ny) = _line.Out(nx, ny);
        return (x, y, nx, ny);
    }

    /// <summary>The place on the line nearest a point of the map.</summary>
    public double Of(double x, double y)
    {
        var (lx, ly) = _line.Local(x, y);
        double hx = _line.Hx, hy = _line.Hy, cx = Math.Clamp(lx, -hx, hx), cy = Math.Clamp(ly, -hy, hy);
        double down = hy + cy, up = hy - cy, left = hx + cx, right = hx - cx, least = Math.Min(Math.Min(down, up), Math.Min(left, right));
        return least == down ? cx + hx : least == right ? 2 * hx + cy + hy : least == up ? 2 * hx + 2 * hy + hx - cx : 4 * hx + 2 * hy + hy - cy;
    }

    /// <summary>How far a point is from the line (m).</summary>
    public double Off(double x, double y) { var (ax, ay, _, _) = At(Of(x, y)); return Math.Sqrt((ax - x) * (ax - x) + (ay - y) * (ay - y)); }

    /// <summary>The open place nearest s along the line; NaN when there is none.</summary>
    public double OpenNear(double s)
    {
        int at = Sample(s);
        for (int k = 0; k <= _open.Length / 2; k++)
        {
            if (OpenAt(at + k)) return Wrap((at + k) * Step);
            if (OpenAt(at - k)) return Wrap((at - k) * Step);
        }
        return double.NaN;
    }

    /// <summary>The way along the line from one place to another with nothing in it: metres, over 0 the way the line runs; NaN when both ways are shut.</summary>
    public double Way(double from, double to)
    {
        double on = Wrap(to - from), back = on - Long;
        var (first, then) = on <= -back ? (on, back) : (back, on);
        return Walks(from, first) ? first : Walks(from, then) ? then : double.NaN;
    }

    bool Walks(double from, double by)
    {
        int a = Sample(from), n = (int)Math.Round(Math.Abs(by) / Step), way = Math.Sign(by);
        for (int k = 1; k <= n; k++) if (!OpenAt(a + way * k)) return false;
        return true;
    }

    /// <summary>The corners passed on the way from s by so many metres, as x, y pairs, onto a walk's own.</summary>
    public void Corners(double s, double by, List<double> into)
    {
        double w = 2 * _line.Hx, h = 2 * _line.Hy;
        Span<double> at = stackalloc double[] { 0, w, w + h, 2 * w + h };
        double gone = 0;
        while (true)
        {
            double next = double.PositiveInfinity; double corner = 0;
            foreach (double c in at)
            {
                double d = by > 0 ? Wrap(c - s) : Wrap(s - c);
                if (d > gone + 1e-6 && d < next) { next = d; corner = c; }
            }
            if (next >= Math.Abs(by)) return;
            var (x, y, _, _) = At(corner);
            into.Add(x); into.Add(y);
            gone = next;
        }
    }
}
