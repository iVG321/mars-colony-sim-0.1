using System.Globalization;
using MarsColony.Advice;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>
/// Breakage checks for building (--check-build): a site too close is refused with words that name the blocker; placed sites get built
/// from the pad's kits; a cancelled site gives its kit back; a building taken down gives its kit back; the mass ledger balances through
/// all of it (a broken one throws in the tick). Exits non-zero on a failure.
/// </summary>
static class BuildChecks
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static int Run(string dataDir, string scenario)
    {
        int failed = 0;
        void Check(bool ok, string what) { Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what); if (!ok) failed++; }
        var h = ColonyHost.Load(dataDir, scenario, techOpen: true);   // the build mechanics, not the tech map's gates
        int TicksFor(double sols) => (int)Math.Ceiling(sols * h.SolS / h.TickS);
        double Pad(string kind) => h.Snapshot().Stores.FirstOrDefault(s => s.Resource == "kit_" + kind)?.Level ?? 0;
        BuildingSnap? Find(string id) => h.Snapshot().Buildings.FirstOrDefault(b => b.Id == id);
        Console.WriteLine($"{h.Scenario.Name}: pad holds grow module {Pad("grow_module"):0} kg, solar tiles {Pad("solar_tile"):0} kg, wind turbine {Pad("wind_turbine"):0} kg");

        // refusals: the same words the ghost shows
        var near = h.CheckPlace("wind_turbine", 20, 20, 0);
        string words = Why.Placement(near, h.Data);
        Check(!near.Ok && words.Contains("too close to", StringComparison.Ordinal), $"a wind turbine 20 m from the base is refused: \"{words}\"");
        var on = h.CheckPlace("grow_module", 0, 0, 0);
        Check(!on.Ok, $"a grow module on the base is refused: \"{Why.Placement(on, h.Data)}\"");
        int before = h.Snapshot().Buildings.Count;
        h.Order(new PlaceOrder("wind_turbine", 20, 20, 0));
        h.Step();
        Check(h.Snapshot().Buildings.Count == before, "the sim refuses the same order (no site appears)");
        var far = h.CheckPlace("wind_turbine", 75, 0, 0);
        Check(far.Ok, $"a wind turbine 75 m out fits: \"{Why.Placement(far, h.Data)}\"");

        // build: a grow module and two panels, from the crates
        double growPad = Pad("grow_module");
        h.Order(new PlaceOrder("grow_module", 16, 9, 0));
        h.Order(new PlaceOrder("solar_tile", -7.5, -46, 0));
        h.Order(new PlaceOrder("solar_tile", -7.5, -54, 0));
        h.Step();
        var sites = h.Snapshot().Buildings.Where(b => b.Work != null).ToList();
        Check(sites.Count == 3, $"three sites placed: {string.Join(", ", sites.Select(s => s.Id))}");
        string growId = sites.First(s => s.Kind == "grow_module").Id;
        h.Step(TicksFor(1));
        var grow = Find(growId);
        Check(grow != null && grow.Work == null && h.Snapshot().Buildings.Count(b => b.Work != null) == 0, "a sol later all three stand");
        Check(Pad("grow_module") < 1e-6 && Math.Abs(growPad - 2500) < 1e-6, $"the grow module's kit left the pad ({growPad:0} -> {Pad("grow_module"):0} kg)");
        h.Step(TicksFor(0.5));
        var flows = Find(growId)!.Flows;
        Check(flows.Any(f => f.Resource == "food" && f.PerS > 0) || Find(growId)!.Parts.Any(p => p.Run > 0), "the grow module runs");

        // cancel: a turbine site with crates on their way goes back to the pad
        double windPad = Pad("wind_turbine");
        h.Order(new PlaceOrder("wind_turbine", 75, 0, 0));
        string? windId = null;
        for (int t = 0; t < TicksFor(1) && windId == null; t++)
        {
            h.Step();
            windId = h.Snapshot().Buildings.FirstOrDefault(b => b.Kind == "wind_turbine" && b.Work is { KitKg: > 0 })?.Id;
        }
        Check(windId != null, $"the turbine site gets kit ({Find(windId ?? "")?.Work?.KitKg ?? 0:0} kg)");
        if (windId != null)
        {
            h.Order(new CancelOrder(windId));
            h.Step();
            Check(Find(windId) == null && Math.Abs(Pad("wind_turbine") - windPad) < 1e-6, $"cancelled: the site is gone and the pad has its {windPad:0} kg back ({Pad("wind_turbine"):0} kg)");
        }

        // deconstruct: the grow module comes down and its kit goes back
        h.Order(new DismantleOrder(growId, false));
        h.Step();
        Check(Find(growId)?.Work is { Down: true }, "the grow module is coming down");
        h.Step(TicksFor(1.5));
        Check(Find(growId) == null && Math.Abs(Pad("grow_module") - 2500) < 1e-6, $"taken down: gone, and the pad has its kit back ({Pad("grow_module"):0} kg)");
        int count = h.Snapshot().Buildings.Count;
        h.Order(new DismantleOrder("base", false));
        h.Step();
        Check(Find("base")?.Work == null && h.Snapshot().Buildings.Count == count, "the base (a pressurised home) cannot be taken down");

        var s = h.Snapshot();
        Console.WriteLine(string.Format(Inv, "        mass error {0:0.0e0} kg, energy error {1:0.0e0} J, crew {2}/{3}", s.Ledger.MassErrorKg, s.Ledger.EnergyErrorJ, s.Crew.Alive, s.Crew.Alive + s.Crew.Dead));
        Check(s.Crew.Dead == 0, "nobody died");
        Console.WriteLine(failed == 0 ? "DONE: placement refused with words, sites built from the pad, cancel and take-down give the kit back, ledgers balance" : $"FAILED: {failed} build checks");
        return failed == 0 ? 0 : 1;
    }
}
