using System.Globalization;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>A why card: a title, the plain why line, and the lines under it.</summary>
public sealed record Card(string Title, string Why, IReadOnlyList<string> Lines);

/// <summary>Why cards for a clicked building or colonist, read from the snapshot only.</summary>
public static class Cards
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static Card Building(ColonySnapshot s, BuildingSnap b)
    {
        var cuts = s.Cuts.Where(c => c.BuildingId == b.Id).ToList();
        var lines = new List<string>();
        string band = Why.Band(b.Band);
        if (b.BumpedBand is { } bb)
            lines.Add(b.Band == "life_support"
                ? $"Band: life support (locked on top); its other parts sit in {Why.Band(bb)}{BumpText(b.Bump)}"
                : $"Band: {Why.Band(bb)}{BumpText(b.Bump)}");
        else lines.Add($"Band: {band} (locked on top: no bump)");
        foreach (var c in cuts)
            lines.Add(string.Format(Inv, "Cut: {0} {1} got {2} of {3}", c.Part, Why.Res(c.Resource), Rate(c.Resource, c.GotPerS), Rate(c.Resource, c.AskedPerS)));
        foreach (var f in b.Flows.Where(f => f.PerS > 0).OrderByDescending(f => f.Resource == "power"))
            lines.Add($"+ {Rate(f.Resource, f.PerS)} {Res(f)}  ({f.Part})");
        foreach (var f in b.Flows.Where(f => f.PerS < 0).OrderByDescending(f => f.Resource == "power"))
            lines.Add($"- {Rate(f.Resource, -f.PerS)} {Res(f)}  ({f.Part})");
        foreach (var st in b.Stores)
            lines.Add(st.Resource == "power"
                ? string.Format(Inv, "Holds {0:0.0} of {1:0} kWh ({2:0}%)", st.Level / 3.6e6, st.Capacity / 3.6e6, st.Capacity > 0 ? st.Level / st.Capacity * 100 : 0)
                : string.Format(Inv, "Holds {0:0.0} of {1:0} kg {2}", st.Level, st.Capacity, Why.Res(st.Resource)));
        if (b.Flows.Count == 0 && b.Stores.Count == 0 && !b.Off) lines.Add("Nothing flowing this tick");
        lines.Add(string.Format(Inv, "Condition {0:0}%", b.Condition * 100));
        return new Card($"{b.Name}  ({b.Id})", Why.Line(b, cuts), lines);
    }

    public static Card Colonist(ColonySnapshot s, CrewMemberSnap c)
    {
        var byId = s.Buildings.ToDictionary(b => b.Id);
        string Name(string id) => byId.TryGetValue(id, out var b) ? b.Name : id;
        string doing = c.Doing switch
        {
            CrewDoing.Dead => $"Dead, by {Name(c.AtId)}",
            CrewDoing.Sleeping => $"Asleep in {Name(c.AtId)}",
            CrewDoing.Indoors => $"In {Name(c.AtId)}",
            CrewDoing.Chore => $"Checking {Name(c.AtId)} (suited, outside)",
            CrewDoing.Walking => $"Walking to {Name(c.AtId)}" + (c.Outside ? " (suited)" : ""),
            CrewDoing.WaitingLock => $"In the airlock, waiting for a cycle ({(c.Outside ? "coming in" : "going out")})",
            CrewDoing.Hauling => c.CarryKg > 0
                ? string.Format(Inv, "Carrying {0:0} kg of kit to {1} (suited)", c.CarryKg, Name(c.JobFor ?? c.GoalId))
                : $"Fetching kit from the cargo pad for {Name(c.JobFor ?? c.GoalId)} (suited)",
            CrewDoing.Building => byId.TryGetValue(c.AtId, out var site) && site.Work is { Down: true } ? $"Taking down {Name(c.AtId)} (suited)" : $"Building {Name(c.AtId)} (suited)",
            CrewDoing.Tending => $"Tending {Name(c.AtId)} (suited)",
            _ => "",
        };
        var lines = new List<string> { doing };
        if (c.GoalId != c.AtId && c.Doing != CrewDoing.Dead) lines.Add($"Heading for {Name(c.GoalId)}");
        lines.Add(string.Format(Inv, "O2 {0:0}%   water {1:0}%   food {2:0}%   rest {3:0}%", c.O2 * 100, c.Water * 100, c.Food * 100, c.Sleep * 100));
        string why = c.Alive ? "Fine" : "Dead";
        if (c.Alive)
        {
            var home = byId.TryGetValue(c.HomeId, out var h) ? h : null;
            var worst = new[] { ("O2", c.O2), ("water", c.Water), ("food", c.Food), ("rest", c.Sleep) }.MinBy(x => x.Item2);
            if (c.Doing == CrewDoing.WaitingLock && c.AirlockId != null && byId.TryGetValue(c.AirlockId, out var lk))
            {
                var lockCut = s.Cuts.FirstOrDefault(x => x.BuildingId == lk.Id && x.Part == "Lock pump");
                why = lk.Off ? "Stuck: the airlock is switched off"
                    : lockCut != null ? "Waiting: " + Why.Line(lk, new[] { lockCut })
                    : "Waiting: the lock is cycling";
            }
            else if (worst.Item2 < 0.5 && home != null)
            {
                var cut = s.Cuts.FirstOrDefault(x => x.BuildingId == home.Id && (worst.Item1 == "rest" ? x.Part == "Beds" : x.Part is "Breathing" or "Drinking" or "Eating"));
                why = cut != null ? $"Low {worst.Item1}: " + Why.Line(home, new[] { cut }) : $"Low {worst.Item1}";
            }
            else if (worst.Item2 < 0.5) why = $"Low {worst.Item1}";
            if (home != null) lines.Add($"Home: {home.Name}");
        }
        return new Card(c.Name, why, lines);
    }

    static string BumpText(int bump) => bump == 0 ? "" : bump < 0 ? $" (bumped up {-bump})" : $" (bumped down {bump})";

    static string Res(FlowSnap f) => f.Vent ? $"{f.Resource.Replace('_', ' ')} vented" : Why.Res(f.Resource);

    /// <summary>Power in kW; mass in kg per Earth day.</summary>
    public static string Rate(string resource, double perS) => resource == "power"
        ? string.Format(Inv, "{0:0.00} kW", perS / 1000)
        : string.Format(Inv, "{0:0.##} kg/d", perS * 86400);
}
