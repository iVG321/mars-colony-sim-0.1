using System.Globalization;
using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>
/// Looks over the shoulder of whoever plays, the quick bot (every half hour of the colony's time) or a player at the door (every ten minutes): it holds what the screen says against what is so, and people against
/// what they are at. Each check is a thing no player should ever see, in any colony, not one bug. A line is written once it has lasted, and once a sol after that.
/// </summary>
public sealed class DoorChecks(GameData data, Action<string> write)
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    readonly Dictionary<string, (double Since, double Seen, double Said)> _on = new(StringComparer.Ordinal);
    readonly Dictionary<int, double> _out = new();
    readonly Dictionary<string, (string Tag, List<double> Turns)> _tags = new(StringComparer.Ordinal);
    readonly Dictionary<int, (bool Out, List<double> Trips)> _trips = new();
    double _battery = double.NaN, _flatFrom = double.NaN, _flatAt = double.NaN;

    /// <summary>It is so now; it is written once it has been so for forH hours.</summary>
    void Is(ColonySnapshot s, string key, double forH, string words)
    {
        var e = _on.TryGetValue(key, out var had) && (s.Sol - had.Seen) * 24 < 0.6 ? had : (Since: s.Sol, Seen: s.Sol, Said: double.NegativeInfinity);
        if ((s.Sol - e.Since) * 24 >= forH - 1e-6 && s.Sol - e.Said >= 1)
        {
            write(string.Format(Inv, "sol {0} {1} {2}", Deck.CalendarSol(s.Sol, s.LocalHour), Cards.Clock(s.LocalHour), words));
            e.Said = s.Sol;
        }
        _on[key] = (e.Since, s.Sol, e.Said);
    }

    public void Look(ColonySnapshot s, ForecastSnapshot? f)
    {
        var by = s.Buildings.ToDictionary(b => b.Id);
        var cuts = s.Cuts.ToLookup(c => c.BuildingId);
        bool day = s.LocalHour is > 8 and < 17;
        foreach (var c in s.Colonists)
        {
            if (!c.Alive) { Is(s, "dead" + c.Index, 0, $"DEAD: {c.Name}"); continue; }
            if (c.Doing == CrewDoing.Operating && by.GetValueOrDefault(c.JobFor ?? c.AtId) is { Work: null, OperateSeats: > 0 } m && m.Parts.All(x => x.Run < 0.02))
                Is(s, $"stand{c.Index}{m.Id}", 1, $"STANDS AT A DEAD MACHINE: {c.Name} works at {m.Name}, which has not run for an hour. It says: {Why.Line(m, cuts[m.Id].ToList())}");
            if (!c.Outside && by.GetValueOrDefault(c.AtId) is { Room.Stage: not RoomStage.InUse } shut)
                Is(s, $"shut{c.Index}{shut.Id}", 0, string.Format(Inv, "IN A SHUT ROOM: {0} is in {1} ({2}, {3:0} °C): {4}", c.Name, shut.Name, shut.Room!.Stage, (shut.Heat?.TempK ?? 273.15) - 273.15, Deck.Status(c, s.TimeS)));
            if (c.Warm < 0.8 || c.Food < 0.2 || c.Water < 0.2 || c.O2 < 0.8) Is(s, "harm" + c.Index, 0, string.Format(Inv, "HARM: {0} warmth {1:0.00} food {2:0.00} water {3:0.00} air {4:0.00}: {5}", c.Name, c.Warm, c.Food, c.Water, c.O2, Deck.Status(c, s.TimeS)));
            if (c.Outside && c.Doing != CrewDoing.Driving) { _out.TryAdd(c.Index, s.Sol); if ((s.Sol - _out[c.Index]) * 24 > 8) Is(s, "suit" + c.Index, 0, string.Format(Inv, "ENDLESS SUIT: {0} has been outside for {1:0.0} h without a break", c.Name, (s.Sol - _out[c.Index]) * 24)); }
            else _out.Remove(c.Index);
            var t = _trips.GetValueOrDefault(c.Index, (c.Outside, new()));
            if (t.Item1 != c.Outside) t.Item2.Add(s.Sol);
            t.Item2.RemoveAll(x => s.Sol - x > 1);
            _trips[c.Index] = (c.Outside, t.Item2);
            if (t.Item2.Count > 12) Is(s, "pingpong" + c.Index, 0, $"IN AND OUT: {c.Name} went through the lock {t.Item2.Count} times in a sol");
            if (day && Deck.Idle(c) && s.Buildings.Any(b => b.Work is { Down: false } w && w.Done < 1)) Is(s, "idle" + c.Index, 3, $"IDLE WHILE A SITE WAITS: {c.Name}, {Deck.Status(c, s.TimeS)}");
        }
        foreach (var b in s.Buildings)
        {
            var mine = cuts[b.Id].ToList();
            var tag = Deck.Tag(b, mine, s);
            string word = tag?.Text ?? "", plain = System.Text.RegularExpressions.Regex.Replace(word, @"[\d.,]+", "#");
            var had = _tags.GetValueOrDefault(b.Id, (plain, new()));
            if (had.Item1 != plain) had.Item2.Add(s.Sol);
            had.Item2.RemoveAll(x => (s.Sol - x) * 24 > 6);
            _tags[b.Id] = (plain, had.Item2);
            if (had.Item2.Count > 8) Is(s, "flick" + b.Id, 0, $"FLICKERS: the tag of {b.Name} changed {had.Item2.Count} times in 6 h, now \"{word}\"");
            if (b.Work == null && word.StartsWith("Resting", StringComparison.Ordinal) && b.Run > 0.1 && b.OperateSeats > 0) Is(s, "rest" + b.Id, 1, string.Format(Inv, "SAYS RESTING, RUNS: {0} at {1:0}%, tag \"{2}\"", b.Name, b.Run * 100, word));
            if (b.Work is { Crew: > 0, Down: false } && word.Contains("waiting", StringComparison.OrdinalIgnoreCase)) Is(s, "wait" + b.Id, 0.3, $"SAYS WAITING, IS WORKED ON: {b.Name}, tag \"{word}\", {b.Work.Crew} at it");
            if (b.OperateSeats > 0 && b.Operating > b.OperateSeats) Is(s, "crowd" + b.Id, 0.5, $"TOO MANY AT IT: {b.Operating} work at {b.Name}, which has {b.OperateSeats} place(s)");
            foreach (var c in mine.Where(c => c.Reason == CutWhy.InputShort || c.Cause == CutWhy.InputShort))
                if ((c.LimitResource ?? c.Resource) is { } r && r != "power" && s.Stores.Where(x => x.Resource == r).Sum(x => x.Level) is > 20 and var lies)
                    Is(s, $"input{b.Id}{r}", 3, string.Format(Inv, "STARVES BESIDE A FULL STORE: {0} stands for want of {1}, {2:0} kg in store. It says: {3}", b.Name, r, lies, Why.Line(b, mine)));
            if (b.Work is { Down: false } w && day)
                foreach (var m in w.Materials.Where(m => !m.IsKit && !m.Piped && m.HaveKg + m.CarriedKg + m.SourceKg < m.NeedKg - 1))
                    if (s.Buildings.Where(x => x.Work == null && !x.Off && x.OperateSeats > 0 && x.Rounds == null && data.Buildings[x.Kind].Parts.Any(q => q.Type == PartType.Converter && q.Out.Any(o => o.Resource == m.Resource))).ToList() is { Count: > 0 } makers
                        && makers.All(x => x.Operating + x.OperateComing == 0) && makers.Any(x => !cuts[x.Id].Any()))
                        Is(s, "maker" + b.Id + m.Resource, 2, $"NOBODY MAKES WHAT THE SITE WAITS FOR: {b.Name} lacks {m.Name}, {makers[0].Name} stands empty. Crew: {string.Join("; ", s.Colonists.Where(c => c.Alive).Select(c => $"{c.Name} {Deck.Status(c, s.TimeS)}"))}");
        }
        // the number for power on the strip against what the battery does
        var cell = Deck.Strip(s, f, data).FirstOrDefault(c => c.Id == "power");
        if (cell != null && double.TryParse(cell.Value.Replace('−', '-'), NumberStyles.Float, Inv, out double kw) && !double.IsNaN(_battery))
        {
            double d = s.BatteryFrac - _battery;
            if (kw < -0.5 && d > -1e-5 || kw > 0.5 && d < -1e-5) Is(s, "sign", 1, string.Format(Inv, "THE POWER NUMBER LIES: the strip says {0} kW and the battery goes {1} (at {2:0}%)", cell.Value, d > 1e-5 ? "up" : d < -1e-5 ? "down" : "nowhere", s.BatteryFrac * 100));
        }
        _battery = s.BatteryFrac;
        if (double.IsNaN(_flatAt) || Math.Abs(s.BatteryFrac - _flatAt) > 0.015) (_flatAt, _flatFrom) = (s.BatteryFrac, s.Sol);
        else if (s.BatteryFrac < 0.6 && (s.Sol - _flatFrom) * 24 > 8) Is(s, "flat", 0, string.Format(Inv, "BATTERY STUCK: at {0:0}% for {1:0} h", s.BatteryFrac * 100, (s.Sol - _flatFrom) * 24));
        // what a tile says there is against what there is
        foreach (var b in s.Buildings.Where(b => b.Work == null && b.OperateSeats > 0))
            foreach (var tile in Deck.Building(s, b, data, f).Panels.SelectMany(p => p.Columns).SelectMany(c => c.Tiles ?? Array.Empty<ItemTile>()))
                if (tile.Here.StartsWith("0 ", StringComparison.Ordinal) && s.Stores.Where(x => x.Resource == tile.Key).Sum(x => x.Level) is > 0.05 and var kg) Is(s, "zero" + tile.Key, 3, string.Format(Inv, "SAYS 0, IS MORE: {0} reads \"{1}\" with {2:0.00} kg there", tile.Name, tile.Here, kg));
    }
}
