using System.Globalization;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>One plain line per building, read from the solver's cut record: "Lab off: battery under research floor".</summary>
public static class Why
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Why lines for every building, in building order.</summary>
    public static IReadOnlyList<(BuildingSnap Building, string Line)> Lines(ColonySnapshot s)
    {
        var byBuilding = new Dictionary<string, List<CutSnap>>(StringComparer.Ordinal);
        foreach (var c in s.Cuts)
        {
            if (!byBuilding.TryGetValue(c.BuildingId, out var list)) byBuilding[c.BuildingId] = list = new List<CutSnap>();
            list.Add(c);
        }
        var lines = new List<(BuildingSnap, string)>(s.Buildings.Count);
        foreach (var b in s.Buildings)
            lines.Add((b, Line(b, byBuilding.TryGetValue(b.Id, out var cuts) ? cuts : null)));
        return lines;
    }

    public static string Line(BuildingSnap b, IReadOnlyList<CutSnap>? cuts)
    {
        if (b.Work != null) return $"{b.Name} {(b.Work.Down ? "coming down" : "site")}: {SiteState(b, cuts, null)}";
        if (b.WornOut) return $"{b.Name} off: worn out";
        if (b.Off) return $"{b.Name} off: switched off by you";
        if (cuts == null || cuts.Count == 0)
        {
            if (b.Parts.Count == 0) return $"{b.Name} running";
            var idle = b.Parts.Where(p => p.Run <= 0).Select(p => p.Name).ToList();
            var eased = b.Parts.Where(p => p.Run > 0 && p.Run < 1).Select(p => string.Format(Inv, "{0} {1}%", p.Name, (p.Run * 100).ToString(p.Run < 0.01 ? "0.##" : "0", Inv))).ToList();
            if (idle.Count == b.Parts.Count) return $"{b.Name} idle: its stores are at target";
            if (idle.Count == 0 && eased.Count == 0) return $"{b.Name} running";
            var bits = new List<string>();
            if (eased.Count > 0) bits.Add("eased to its targets: " + string.Join(", ", eased));
            if (idle.Count > 0) bits.Add("idle at target: " + string.Join(", ", idle));
            return $"{b.Name} running ({string.Join("; ", bits)})";
        }
        // The cause, not the knock-on: a cut on the building's own net beats "held back by another input".
        CutSnap main = cuts[0];
        foreach (var c in cuts)
            if (main.Reason == CutWhy.InputShort && c.Reason != CutWhy.InputShort) main = c;
        double share = main.AskedPerS > 0 ? main.GotPerS / main.AskedPerS : 0;
        string state = share <= 1e-9 ? "off" : string.Format(Inv, "at {0:0}%", share * 100);
        string who = cuts.Count > 1 || main.Part == b.Name ? b.Name : $"{b.Name} ({main.Part})";
        return $"{who} {state}: {Reason(main.Reason, main.Cause, main.Band, main.Resource, main.LimitResource)}";
    }

    /// <summary>What a site (or a building coming down) waits on, or how far it is: "waiting: crew busy", "waiting: power, industry band".</summary>
    public static string Site(BuildingSnap b, ColonySnapshot s)
        => SiteState(b, s.Cuts.Where(c => c.BuildingId == b.Id).ToList(), s);

    static string SiteState(BuildingSnap b, IReadOnlyList<CutSnap>? cuts, ColonySnapshot? s)
    {
        var w = b.Work!;
        string pct = string.Format(Inv, "{0:0}%", Math.Floor(w.Done * 100));
        var tools = cuts?.FirstOrDefault(c => c.Part == "Tools" && c.GotPerS < c.AskedPerS * 0.999);
        var kit = cuts?.FirstOrDefault(c => c.Part == "Kit" && c.GotPerS < c.AskedPerS * 0.999);
        bool asleep = s != null && s.Crew.Alive > 0 && s.Colonists.Count(c => c.Alive && c.Doing == CrewDoing.Sleeping) * 2 > s.Crew.Alive;
        if (w.Crew > 0)
        {
            if (tools != null) return $"waiting: power, {Band(tools.Band)} band ({pct} built)";
            return w.Down ? $"being taken down, {pct}" : $"being built, {pct}";
        }
        double kitFrac = w.KitNeedKg > 0 ? w.KitKg / w.KitNeedKg : 1;
        bool kitWall = !w.Down && w.Done >= kitFrac - 1e-6; // the work has caught up with the kit delivered
        if (kitWall)
        {
            if (kit != null) return $"waiting: kit, {Band(kit.Band)} band ({w.KitKg:0} of {w.KitNeedKg:0} kg here)";
            if (w.Haulers + w.Waiting > 0) return string.Format(Inv, "crew carrying the kit ({0:0} of {1:0} kg here)", w.KitKg, w.KitNeedKg);
            if (w.PadKitKg < 1e-6) return string.Format(Inv, "waiting: kit (none on the pad; {0:0} of {1:0} kg here)", w.KitKg, w.KitNeedKg);
        }
        else if (w.Builders > 0) return $"crew on the way ({pct} built)";
        if (asleep) return $"waiting: crew asleep ({pct} built)";
        return $"waiting: crew busy ({pct} built)";
    }

    /// <summary>The placement rule's answer as words: "too close to Wind turbine, needs 12 m".</summary>
    public static string Placement(PlaceCheck c, GameData data)
    {
        string name = c.BlockerKind != null && data.Buildings.TryGetValue(c.BlockerKind, out var d) ? d.Name : c.BlockerKind ?? "something";
        return c.Problem switch
        {
            PlaceProblem.None => "fits here",
            PlaceProblem.Overlap => $"on top of {name}",
            PlaceProblem.Clearance => string.Format(Inv, "too close to {0}, needs {1:0.#} m (has {2:0.#} m)", name, c.NeedM, Math.Max(0, c.GapM)),
            PlaceProblem.MustDock => "must dock to a port of the base (a pressurised room joins at a port)",
            _ => "not a building this game has",
        };
    }

    static string Reason(CutWhy reason, CutWhy cause, string band, string resource, string? limit) => reason switch
    {
        CutWhy.BatteryFloor => $"battery under {Band(band)} floor",
        CutWhy.Short => $"not enough {Res(resource)} for the {Band(band)} band",
        CutWhy.StoreRate => "battery can't discharge any faster",
        CutWhy.MinLoad => $"{Reason(cause, CutWhy.None, band, resource, null)} (its share was under its minimum load)",
        CutWhy.InputShort => $"short of {Res(limit ?? resource)}" + (cause is CutWhy.None or CutWhy.InputShort ? "" : $" ({Reason(cause, CutWhy.None, band, limit ?? resource, null)})"),
        _ => "cut",
    };

    internal static string Band(string band) => band.Replace('_', ' ');

    internal static string Res(string resource) => resource switch
    {
        "power" => "power",
        "water_clean" => "clean water",
        "water_dirty" => "dirty water",
        "n2_bottled" => "buffer gas",
        "o2" => "cabin O2",
        "co2" => "cabin CO2",
        "n2" => "cabin diluent",
        "food" => "food",
        "waste" => "solid waste",
        _ => resource.Replace('_', ' '),
    };
}
