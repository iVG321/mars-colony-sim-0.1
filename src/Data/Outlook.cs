namespace MarsColony.Data;

/// <summary>
/// The view from a home's windows (old game's outlook, 2026-12-09): rays from its walls out over the plain, each shut by the first building in
/// its way in proportion to how close that stands. 1: open all round; 0: walls on every side. Packed blocks feel shut in, a branch or a
/// string of rooms does not. It only feeds the comfort need (people.json shut_in), and never stops anything.
/// Low things (header low: panels, pads, heaps) hide nothing; a home under soil has no windows and is left out.
/// </summary>
public static class Outlook
{
    /// <summary>Has it windows to look out of: people live in it, and no soil lies over it.</summary>
    public static bool HasView(BuildingDef d) => d.IsHome && d.Cost.DigM3 <= 0 && !d.Parts.Any(p => p.Type == PartType.Shield && p.Get("cover_m", 0) > 0);

    /// <summary>The share of the view open from footprint k of all.</summary>
    public static double Open(GameData data, IReadOnlyList<Footprint> all, int k)
    {
        var me = all[k];
        if (!data.Buildings.TryGetValue(me.Kind, out var d)) return 1;
        var (hx, hy) = Placement.Half(d, me.Rot);
        double range = data.People.Num("view_range_m"); int rays = Math.Max(4, (int)data.People.Num("view_rays"));
        Span<double> shut = stackalloc double[rays];
        shut.Clear();
        for (int o = 0; o < all.Count; o++)
        {
            var b = all[o];
            if (o == k || !data.Buildings.TryGetValue(b.Kind, out var od) || od.Low || Math.Abs(b.X - me.X) + Math.Abs(b.Y - me.Y) < 0.01) continue;
            var (ox, oy) = Placement.Half(od, b.Rot);
            if (Math.Abs(b.X - me.X) > hx + ox + range || Math.Abs(b.Y - me.Y) > hy + oy + range) continue;
            for (int r = 0; r < rays; r++)
            {
                double a = (r + 0.5) * 2 * Math.PI / rays, ux = Math.Cos(a), uy = Math.Sin(a);
                double wall = Math.Min(Math.Abs(ux) > 1e-9 ? hx / Math.Abs(ux) : double.MaxValue, Math.Abs(uy) > 1e-9 ? hy / Math.Abs(uy) : double.MaxValue);
                // the ray against the other's box, from this one's middle
                double t0 = 0, t1 = double.MaxValue;
                if (!Slab(b.X - me.X, ox, ux, ref t0, ref t1) || !Slab(b.Y - me.Y, oy, uy, ref t0, ref t1)) continue;
                double gap = Math.Max(0, t0 - wall);
                if (gap < range) shut[r] = Math.Max(shut[r], 1 - gap / range);
            }
        }
        double sum = 0;
        for (int r = 0; r < rays; r++) sum += shut[r];
        return 1 - sum / rays;
    }

    static bool Slab(double c, double h, double u, ref double t0, ref double t1)
    {
        if (Math.Abs(u) < 1e-9) return Math.Abs(c) < h;
        double a = (c - h) / u, b = (c + h) / u;
        if (a > b) (a, b) = (b, a);
        t0 = Math.Max(t0, a); t1 = Math.Min(t1, b);
        return t0 < t1;
    }

    /// <summary>How shut in it feels, 0 to 1: nothing while the open share is over view_open_full, all of it with no view at all.</summary>
    public static double ShutIn(GameData data, double open)
    {
        double full = data.People.Num("view_open_full");
        return full > 0 ? Math.Clamp((full - open) / full, 0, 1) : 0;
    }
}
