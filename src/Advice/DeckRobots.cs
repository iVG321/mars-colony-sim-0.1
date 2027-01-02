using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// The robotics kits in words (upgrades.json "rounds"): the card that asks which machine gets one ("robots:"), the step before it, moving a kit
/// ("refit:TO:UPGRADE:FROM"), and what a machine that runs alone says about itself.
/// </summary>
public static partial class Deck
{
    /// <summary>The kit Earth sends, or null where the data has none.</summary>
    static UpgradeDef? EarthKit(GameData data) => data.Upgrades.Values.FirstOrDefault(u => u.FromEarth && u.Rounds != null);

    /// <summary>How many of an upgrade the stores have the goods for, less what the sites already laid out still wait for.</summary>
    static int SetsFree(ColonySnapshot s, GameData data, UpgradeDef u)
    {
        double sets = double.PositiveInfinity;
        foreach (var (res, kg) in u.Cost.Local)
        {
            double have = s.Stores.Where(x => x.Resource == res).Sum(x => x.Level) - SitesLeaveKg(data, res)
                - s.Buildings.Where(b => b.Work is { Down: false }).Sum(b => b.Work!.Materials.Where(m => m.Resource == res).Sum(m => Math.Max(0, m.NeedKg - m.HaveKg - m.CarriedKg)));
            sets = Math.Min(sets, Math.Floor(have / kg + 1e-6));
        }
        return double.IsInfinity(sets) ? 0 : (int)Math.Max(0, sets);
    }

    /// <summary>The machines somebody has to stand at that could have this kit now, the one that wants most people first, then the hungriest.</summary>
    static List<BuildingSnap> RobotJobs(ColonySnapshot s, GameData data, UpgradeDef u) => s.Buildings
        .Where(b => b.Work == null && b.Rounds == null && u.Fits.Contains(b.Kind) && !WorkOn(s, b) && FitNo(s, data, b, u) == null)
        .OrderByDescending(b => b.OperateSeats).ThenByDescending(Draw).ThenBy(b => b.Id, StringComparer.Ordinal).ToList();

    /// <summary>The crew are building, fitting or taking something out on its spot.</summary>
    static bool WorkOn(ColonySnapshot s, BuildingSnap b) => s.Buildings.Any(o => o.Work != null && o.Id != b.Id && Spot(o) == Spot(b));

    /// <summary>What he says of the step: "2 robots and 3 jobs nobody wants. Choose."</summary>
    static string RobotWhy(ColonySnapshot s, GameData data, StepDef d)
    {
        int kits = EarthKit(data) is { } u ? SetsFree(s, data, u) : 0, jobs = EarthKit(data) is { } k ? RobotJobs(s, data, k).Count : 0;
        return Said(d.Why, ("robots", Plural(kits, "robot")), ("jobs", Plural(jobs, "job")));
    }

    /// <summary>The card "robots:" opens: each machine that could have the kit, side by side, with its own button. Null with no kit or no machine for it.</summary>
    public static DismantleOffer? RobotOffer(ColonySnapshot s, GameData data)
    {
        if (EarthKit(data) is not { Rounds: { } r } u || SetsFree(s, data, u) is not (var kits and > 0) || RobotJobs(s, data, u) is not { Count: > 0 } jobs) return null;
        DismantleChoice Way(BuildingSnap b)
        {
            var rows = new List<DeckRow> { new("People", string.Format(Inv, "{0} → a visit every {1:0} h", b.OperateSeats, r.EveryH), Tone.Good, string.Format(Inv, "It wants {0} standing at it all day now. With the kit somebody drops by for {1:0} minutes", b.OperateSeats, r.VisitMin)) };
            var p = b.Parts.FirstOrDefault(x => x.Operated && x.Out.Any(o => !o.Resource.StartsWith("vent_", StringComparison.Ordinal)));
            if (p != null)
            {
                var o = p.Out.First(x => !x.Resource.StartsWith("vent_", StringComparison.Ordinal));
                rows.Add(new DeckRow(Cap(Why.Res(s.Labels, o.Resource)), string.Format(Inv, "up to {0} kg a sol", (o.PerS * s.SolS * r.Speed).ToString(o.PerS * s.SolS >= 100 ? "#,0" : "0.0", Inv)), Tone.Calm,
                    string.Format(Inv, "Day and night at {0:0}% of full speed, while it has power and something to work with", r.Speed * 100)));
                var st = s.Stores.Where(x => x.Resource == o.Resource && !double.IsInfinity(x.Capacity)).ToList();
                double have = st.Sum(x => x.Level), room = st.Sum(x => x.Capacity);
                if (room > 0) rows.Add(new DeckRow("In store", string.Format(Inv, "{0:#,0} of {1:#,0} kg", have, room), have > 0.9 * room ? Tone.Notice : Tone.Calm, have > 0.9 * room ? "Nearly full: there is little left for it to do" : "What it makes goes there"));
            }
            rows.Add(new DeckRow("Power", string.Format(Inv, "{0:0.0} kW, nights too", Draw(b) / 1000 * (p?.Operated == true && b.Parts.Count(x => x.Operated) == 1 ? r.Speed : 1)), Tone.Notice, "The battery carries it after dark"));
            return new DismantleChoice(b.Name, "", rows, "Put it here", $"fit:{b.Id}:{u.Id}");
        }
        var w = data.Steps.Words;
        var crated = data.Hints.PowerKinds.Select(k => data.Buildings[k]).Where(d => d.KitResource != null).Select(d => (d.Name, Left: KitsLeft(s, d)?.Left ?? 0)).Where(x => x.Left > 0).Select(x => Plural(x.Left, Low(x.Name))).ToList();
        string lead = Said(w["robot_lead"], ("kits", Plural(kits, "robotics kit")), ("speed", string.Format(Inv, "{0:0}%", r.Speed * 100)), ("every", r.EveryH.ToString("0", Inv)), ("stop", r.StopH.ToString("0", Inv)));
        return new DismantleOffer(w["robot_title"], lead, jobs.Take(3).Select(Way).ToList(), w["robot_after"] + (crated.Count > 0 ? " " + Said(w["robot_power"], ("n", And(crated))) : ""), Tone.Calm);
    }

    /// <summary>What the console says once a kit is on its way to a machine.</summary>
    public static string RefitToast(UpgradeDef u, BuildingSnap to, BuildingSnap from) => $"{u.Label}: from the {Low(from.Name)} to the {Low(to.Name)}. The {Low(from.Name)} wants people again";

    /// <summary>The robotics rows of a machine that runs alone: when somebody was there last, and what comes of it if nobody goes.</summary>
    static DeckRow? RoundsRow(ColonySnapshot s, BuildingSnap b)
    {
        if (b.Rounds is not { } r) return null;
        string tip = string.Format(Inv, "A robotics kit runs it at {0:0}% of full speed, day and night. Whoever is free drops by every {1:0} hours. After {2:0} without a visit it slows down, after {3:0} it stops. A dust storm keeps them away.\nLast visit: {4:0} h ago", r.Best * 100, r.EveryH, r.SlowH, r.StopH, Math.Floor(r.SinceH));
        string now = b.Operating > 0 ? "somebody is there" : b.OperateComing > 0 ? "on the way" : !r.Busy && !b.Parts.Any(p => p.Run > 0) ? "nothing to do" 
            : r.SinceH < r.SlowH ? "fine alone until " + Until(r.SlowH) : r.SinceH < r.StopH - 0.1 ? "slowing, stops at " + Until(r.StopH) : "stopped, wants a visit";
        string Until(double h) => Cards.Clock(((s.LocalHour + h - r.SinceH) % 24 + 24) % 24);   // never a day off: stop_h is under one
        // while it is fine the lamps stand between two short words
        if (r.SinceH < r.SlowH && now.StartsWith("fine", StringComparison.Ordinal))
            return new DeckRow("Fine till", Until(r.SlowH), Tone.Calm, tip) { Bar = Math.Clamp(1 - r.SinceH / r.StopH, 0, 1), Meter = Meter.Level };
        return new DeckRow("Robot", now, r.SinceH >= r.StopH - 0.1 ? Tone.Warning : r.SinceH > r.SlowH ? Tone.Notice : Tone.Calm, tip);
    }

    /// <summary>The night shift of a machine that runs alone: somebody up at night, who does the visits.</summary>
    static DeckRow RoundsNight(BuildingSnap b)
    {
        bool on = b.NightStaff > 0;
        string tip = "Somebody is up at night, from 18:00 to 10:00, and does the visits. In between they do what else there is. The colony picks who" + (on && b.NightStaffed == 0 ? ". Nobody is free for it now" : "");
        return new DeckRow("Night shift", "", on && b.NightStaffed == 0 ? Tone.Notice : Tone.Calm, tip) { Keys = new[] { new RowKey("night:" + b.Id, on ? "ON" : "OFF", tip + (on ? "\nClick: no night shift any more" : "\nClick: put one on"), true, on) { Switch = true } } };
    }

    /// <summary>How a machine that runs alone is doing, short: "Runs alone. Next visit in 3 h".</summary>
    static string RoundsWords(RoundsSnap r) => r.SinceH > r.SlowH ? string.Format(Inv, "Nobody came by for {0:0} h: at {1:0}%", Math.Floor(r.SinceH), r.Run * 100)
        : r.SinceH >= r.EveryH ? "Runs alone. A visit is due" : string.Format(Inv, "Runs alone. Next visit in {0:0} h", Math.Ceiling(r.EveryH - r.SinceH));
}
