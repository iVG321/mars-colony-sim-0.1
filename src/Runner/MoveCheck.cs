using System.Globalization;
using MarsColony.Advice;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>--move SAVE X,Y [old]: a digger moved to that spot and the move called off at every stage of it (nobody there yet, half packed, its crate on the rover, its crate at the new
/// spot), and then where the digger is for the next two sols. No crate may be lost. old: the two orders a move was before the halves knew each other.</summary>
static class MoveCheck
{
    public static int Run(string dataDir, string save, double x, double y, bool old)
    {
        var inv = CultureInfo.InvariantCulture; int bad = 0;
        foreach (string stage in new[] { "nobody", "packing", "rover", "there", "elsewhere", "elsewhere on the rover", "again from the trailer" })
        {
            bool other = stage.StartsWith("elsewhere"), again = stage.StartsWith("again");
            var h = ColonyHost.LoadSave(dataDir, save); var s = h.Snapshot();
            var was = s.Buildings.First(b => h.Data.Buildings[b.Kind].Moves && b.Work == null);
            int diggers = Count(h, s);
            if (old) { h.Order(new PlaceOrder(was.Kind, x, y, 0)); h.Order(new DismantleOrder(was.Id, false)); }
            else h.Order(new MoveOrder(was.Id, was.Kind, x, y, 0));
            h.Step(1); s = h.Snapshot();
            var site = s.Buildings.FirstOrDefault(b => b.Kind == was.Kind && b.Work is { Down: false });
            if (site == null) { Console.WriteLine($"{stage}: the site was refused"); return 1; }
            double from = h.TimeS, end = from + 3 * h.SolS;
            bool At() => stage switch
            {
                "nobody" or "elsewhere" => h.TimeS > from + 60,
                "packing" => s.Buildings.FirstOrDefault(b => b.Id == was.Id)?.Work is { Done: > 0.4 },
                "rover" or "elsewhere on the rover" or "again from the trailer" => s.Vehicles.Any(v => v.Moving && Aboard(h, v, was.Kind) > 1),
                _ => s.Buildings.FirstOrDefault(b => b.Id == site.Id)?.Work is { KitKg: > 50 },
            };
            while (!At() && h.TimeS < end) { h.Step(20); s = h.Snapshot(); }
            if (!At()) { Console.WriteLine($"{stage}: never came to it"); bad++; continue; }
            Console.WriteLine(string.Format(inv, "{0}: {1:0.0} h after the order. {2}", stage, (h.TimeS - from) / 3600, Where(h, s, was.Kind)));
            if (other) h.Order(new MoveOrder(site.Id, was.Kind, x + 9, y - 6, 0)); else h.Order(new CancelOrder(site.Id));
            if (again) { h.Step(1); h.Order(new PlaceOrder(was.Kind, x - 8, y + 4, 0)); }
            string last = ""; from = h.TimeS;
            while (h.TimeS < from + 2 * h.SolS)
            {
                h.Step(60); s = h.Snapshot(); string now = Where(h, s, was.Kind);
                if (now != last) Console.WriteLine(string.Format(inv, "   +{0:0.0} h  {1}", (h.TimeS - from) / 3600, now).Replace(" · ", " | "));
                last = now;
            }
            if (other || again)
            {
                var up = s.Buildings.FirstOrDefault(b => b.Kind == was.Kind && b.Work == null);
                Console.WriteLine(up == null ? "   NOT UP" : string.Format(inv, "   stands at {0:0.0},{1:0.0}", up.X, up.Y)); if (up == null || Math.Abs(up.X - was.X) < 1) bad++;
            }
            if (Count(h, s) != diggers) { bad++; Console.WriteLine($"   LOST: {Count(h, s)} of {diggers}"); }
        }
        Console.WriteLine(bad == 0 ? "every digger is there again" : $"{bad} WRONG");
        return bad;
    }

    static double Aboard(ColonyHost h, VehicleSnap v, string kind) => v.CargoRes == h.Data.Buildings[kind].KitResource ? v.CargoKg : 0;
    static double Stored(ColonyHost h, ColonySnapshot s, string kind) => s.Stores.Where(r => r.Resource == h.Data.Buildings[kind].KitResource).Sum(r => r.Level);

    /// <summary>Whole diggers, wherever they are.</summary>
    static int Count(ColonyHost h, ColonySnapshot s)
    {
        var d = h.Data.Buildings.Values.First(k => k.Moves && k.KitOf == null);
        double kg = s.Vehicles.Sum(v => Aboard(h, v, d.Id)) + Stored(h, s, d.Id);
        int up = 0;
        foreach (var b in s.Buildings.Where(b => h.Data.Buildings[b.Kind].KitResource == d.KitResource)) if (b.Work is { Down: false } w) kg += w.KitKg; else up++;
        return up + (int)Math.Round(kg / d.Cost.KitKg);
    }

    static string Where(ColonyHost h, ColonySnapshot s, string kind)
    {
        var d = h.Data.Buildings[kind]; var said = new List<string>();
        foreach (var b in s.Buildings.Where(b => h.Data.Buildings[b.Kind].KitResource == d.KitResource))
            said.Add(b.Work is not { } w ? "stands" : w.Down ? (w.Done >= 0.5 ? "coming down, over half" : "coming down") : w.KitKg > 1 ? "site, kit there" : "site");
        int stored = (int)Math.Round(Stored(h, s, kind) / d.Cost.KitKg);
        if (stored > 0) said.Add($"{stored} in store");
        foreach (var v in s.Vehicles) if (Aboard(h, v, kind) > 1) said.Add($"crate on {v.Id}{(v.Moving ? ", driving" : v.Docked ? ", on its pad" : "")}");
        if (Deck.SandCardMove(s, h.Data) is { } next) said.Add($"[{next.Verb}{(next.Press == null ? ", dead" : "")}: {next.Why}]");
        return string.Join(" · ", said);
    }
}
