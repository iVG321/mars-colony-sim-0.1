using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>How many more of a kind there is something to build with: Left (never under 0), the word for it ("kit", "solar cell pack"), and whether the count
/// is a limit (a kit from Earth) or only what the stores pay for now (Mars materials: more are made here, so a site may wait for them).</summary>
public readonly record struct KitCount(int Left, string Word, bool Limit)
{
    public string Words => Limit ? $"{(Left == 0 ? "no" : Left)} {Word}{(Left == 1 ? "" : "s")} left" : $"materials for {Left} in store";
}

/// <summary>Many things at once: what is left to place, one key for all that are picked, the tools for the whole base (the pad with nothing picked), and one
/// label for a field of waiting sites.</summary>
public static partial class Deck
{
    /// <summary>What is on the pads and in the stores for another of this kind, less what the sites already laid out still have to get. Null: it takes nothing.</summary>
    public static KitCount? KitsLeft(ColonySnapshot s, BuildingDef def)
    {
        if (def.Marked) return null;
        if (def.KitResource is { } kit && def.Cost.KitKg > 0) return new KitCount(Whole(kit, def.Cost.KitKg), def.KitWord, true);
        return def.Cost.Local.Count == 0 ? null : new KitCount(def.Cost.Local.Min(l => l.Value > 0 ? Whole(l.Key, l.Value) : int.MaxValue), "", false);

        int Whole(string res, double each)
        {
            double free = 0, aboard = 0;
            foreach (var st in s.Stores) if (st.Resource == res) free += st.Level;
            // a kit on a trailer, and one that is being packed up: as good as here
            foreach (var v in s.Vehicles) if (v.CargoRes == res) aboard += v.CargoKg;
            foreach (var b in s.Buildings) if (b.Work is { Down: false } w) foreach (var m in w.Materials) if (m.Resource == res) aboard -= m.CarriedKg;
            free += Math.Max(0, aboard);
            if (def.KitResource == res) foreach (var b in s.Buildings) if (b.Work is { Down: true, Strip: false, Back: { } back }) free += back.Back.GetValueOrDefault(res);
            foreach (var b in s.Buildings)
                if (b.Work is { Down: false } w)
                    foreach (var m in w.Materials) if (m.Resource == res && !m.Piped) free -= Math.Max(0, m.NeedKg - m.HaveKg - m.CarriedKg);
            return Math.Max(0, (int)Math.Floor(free / each + 1e-6));
        }
    }

    /// <summary>"12 × Solar tile", "Ice melter", or "7 buildings" when they are not all of one kind.</summary>
    public static string ManyNames(IReadOnlyList<BuildingSnap> all) => all.Count == 1 ? all[0].Name : all.All(b => b.Kind == all[0].Kind) ? $"{all.Count} × {all[0].Name}" : $"{all.Count} buildings";

    /// <summary>What a mixed pick is made of: "8 × Solar tile, 2 × Battery bank".</summary>
    public static string ManyKinds(IReadOnlyList<BuildingSnap> all) => string.Join(", ", all.GroupBy(b => b.Name).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} × {g.Key}"));

    // ---- rooms closed up together ---------------------------------------------------------------------------------------------------

    /// <summary>Of these rooms, the ones that can close now with a bunk elsewhere for everyone who sleeps in them, all of them together; the rest stay open.</summary>
    public static List<BuildingSnap> CanClose(ColonySnapshot s, IReadOnlyList<BuildingSnap> rooms)
    {
        int bunks = s.Buildings.Where(b => b.Work == null && b.Beds > 0 && !b.ShutDown && b.Room is null or { Stage: RoomStage.InUse }).Sum(b => b.Beds - b.BedsTaken);
        var close = new List<BuildingSnap>();
        foreach (var b in rooms.OrderBy(b => b.BedsTaken))
        {
            if (b.Room?.Stage is not (RoomStage.InUse or RoomStage.Opening) || RoomLever(b) is not { Can: true }) continue;
            int left = b.Room.Stage == RoomStage.InUse ? bunks - b.Beds : bunks;   // its free bunks go, and its people take some of the others
            if (b.BedsTaken > 0 && left < 0) continue;
            bunks = left;
            close.Add(b);
        }
        return close;
    }

    // ---- taken down together --------------------------------------------------------------------------------------------------------

    /// <summary>Of these, the ones that can come down together. A room is emptied first and may be the way to another: rooms go one at a time.</summary>
    public static List<BuildingSnap> CanDismantle(ColonySnapshot s, IReadOnlyList<BuildingSnap> all) => all.Where(b => !b.Indoor && DismantleNo(s, b) == null).ToList();

    /// <summary>The card before many are taken apart: what comes back from all of them together, kept or stripped, and the colony without them.</summary>
    public static DismantleOffer DismantleAll(ColonySnapshot s, GameData data, IReadOnlyList<BuildingSnap> all, int left, ForecastSnapshot? now, ForecastSnapshot? without)
    {
        bool kits = all.Any(b => SalvageDef.HasKit(data, b.Kind));
        var gone = all.Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        DismantleChoice Way(bool strip)
        {
            var back = new Dictionary<string, double>(StringComparer.Ordinal);
            double junk = 0, hours = 0;
            foreach (var b in all)
            {
                var cost = data.Buildings[b.Kind].Cost;
                bool cut = strip && SalvageDef.HasKit(data, b.Kind);
                var y = BackFrom(data, b, cut);
                foreach (var (res, kg) in y.Back) back[res] = back.GetValueOrDefault(res) + kg;
                if (cut) junk += y.JunkKg;
                hours += (cost.CrewHours + (cost.DigM3 > 0 ? cost.DigM3 / data.Crew.Need("dig_m3_per_crew_h") : 0)) * (cut ? data.Salvage.WorkShare : data.Spine.TeardownShare);
            }
            var rows = new List<DeckRow>();
            foreach (var (res, kg) in back.OrderByDescending(x => data.Resources[x.Key].IsKit).ThenByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal))
            {
                if (data.Resources[res].IsKit)
                {
                    var def = data.Buildings[res["kit_".Length..]];
                    rows.Add(new DeckRow($"{def.Name}: {def.KitWord}s, whole", string.Format(Inv, "{0:0}", kg / def.Cost.KitKg), Tone.Good, "In their crates on the cargo pad, ready to be built again"));
                    continue;
                }
                string name = data.Resources[res].Name, store = Why.StoreName(s.Labels, res);
                double free = RoomWithout(res);
                rows.Add(data.Salvage.Dirt.Contains(res) || kg <= free + 0.5 ? new DeckRow(name, Tidy(kg), data.Salvage.Dirt.Contains(res) ? Tone.Calm : Tone.Good, $"To the {store}")
                    : new DeckRow(name, $"{Tidy(kg)}, room for {Tidy(free)}", Tone.Warning, $"There is no room for the rest in the {store}: it is lost"));
            }
            if (junk > 0.5) rows.Add(new DeckRow("Junk", Tidy(junk), Tone.Calm, "Wiring, foam, membranes, cells: nothing here can use them again"));
            rows.Add(new DeckRow("Work", string.Format(Inv, "{0:0} crew-hours", hours), Tone.Calm, "Suited crew, all of them together"));
            return !kits ? new("Take them apart", "Made on Mars: all of it goes back to the stores.", rows, "Take them apart", "keepall:")
                : strip ? new("Strip them", "Cut up for material and spares. The kits are gone for good.", rows, "Strip them", "stripall:")
                : new("Keep the kits", "Back in their crates, to build again somewhere else.", rows, "Pack them up", "keepall:");
        }

        // room in the stores that stay, less what those that go hold of it
        double RoomWithout(string res)
        {
            double room = s.Stores.Where(x => x.Resource == res).Sum(x => x.Capacity - x.Level);
            foreach (var b in all) foreach (var x in b.Stores) if (x.Resource == res) room -= x.Capacity;
            return Math.Max(0, room);
        }

        var lead = all.Any(b => b.Kind != all[0].Kind) ? ManyKinds(all) + "." : "";
        if (left > 0) lead = (lead + $" {(left == 1 ? "One other stays" : $"{left} others stay")}: rooms and what cannot come down go one at a time.").Trim();
        var running = all.Where(b => !b.Off).ToList();
        var (tone, after) = (Tone.Calm, "");
        if (running.Count > 0) (_, after, tone) = PowerLoss(s, running, takeDown: true, now, without);
        foreach (var res in all.SelectMany(b => b.Stores).Where(x => x.Level > 0.5 && data.Resources[x.Resource].Kind == ResourceKind.Mass).Select(x => x.Resource).Distinct())
        {
            double held = all.SelectMany(b => b.Stores).Where(x => x.Resource == res).Sum(x => x.Level);
            double stay = s.Stores.Where(x => x.Resource == res).Sum(x => x.Capacity - x.Level) - all.SelectMany(b => b.Stores).Where(x => x.Resource == res).Sum(x => x.Capacity - x.Level);
            if (held - Math.Max(0, stay) is var lost and > 0.5)
            { after = $"They hold {Tidy(held)} of {Why.Res(s.Labels, res)}, and {Tidy(lost)} of that has nowhere to go.\n" + after; if (tone < Tone.Warning) tone = Tone.Warning; }
        }
        return new DismantleOffer($"Dismantle {ManyNames(all)}?", lead, kits ? new[] { Way(false), Way(true) } : new[] { Way(false) }, after, tone);
    }

    // ---- the whole base -------------------------------------------------------------------------------------------------------------

    /// <summary>Up, well and on nothing: nobody gave them a job and they have none of their own. A meal, a wash or a workout is not nothing.</summary>
    static bool HandsFree(CrewMemberSnap c) => c.Alive && !c.Child && !c.Sick && !c.HasOrder && c.Job == CrewJob.None && c.Doing is CrewDoing.Indoors or CrewDoing.Chore or CrewDoing.Walking or CrewDoing.WaitingLock;

    /// <summary>The same in their work hours: the colony has nothing for them, and that is worth a look. In the evening or on a bad day it is their own time.</summary>
    public static bool Idle(CrewMemberSnap c) => HandsFree(c) && !c.OwnTime && double.IsNaN(c.BadDayEndS);

    public static int IdleCount(ColonySnapshot s) { int n = 0; foreach (var c in s.Colonists) if (Idle(c)) n++; return n; }

    /// <summary>Why the colony has nothing for them now: what they may not do, what keeps them in, what the sites wait for, or that everything has its people.</summary>
    internal static string IdleWhy(ColonySnapshot s, CrewMemberSnap c)
    {
        if (c.Priorities.Count > 0 && c.Priorities.All(p => p == WorkKind.Never)) return "every kind of work is off for them on the Crew tab";
        if (s.Flare is { Active: true }) return "nobody works outside in a flare";
        if (StormNow(s) is { OutsideHold: true }) return "the storm holds up the work outside";
        if (HoursUp(c)) return "worn out: they stay in until they have slept it off" + (c.HasShower && c.OwnBed ? "" : c.HasShower ? ". A real bed gives more rest" : c.OwnBed ? ". A shower gives more rest" : ". A shower and a real bed give more rest");
        string? home = s.Buildings.FirstOrDefault(b => b.Id == c.HomeId)?.Site;
        var sites = s.Buildings.Where(b => b.Work is { Down: false } && (home == null || b.Site == home)).ToList();
        foreach (var b in sites)
            if (Why.Site(b, s) is var why && why.StartsWith("waiting: ", StringComparison.Ordinal))
                return $"the {Low(b.Name)} waits for {WaitsFor(why)}" + (sites.Count > 1 ? $", and there {(sites.Count == 2 ? "is another site" : $"are {sites.Count - 1} more sites")}" : "");
        if (sites.Count > 0) return "the sites have all the people they can use";
        var rests = Resting(s);
        if (s.Buildings.FirstOrDefault(b => b.OperateSeats > 0 && (b.NoPower || rests.Contains(b.Id))) is { } dark) return $"no site to build, and the {Low(dark.Name)} rests to save the battery";
        return "no site to build, and every machine has the people it can use";
    }

    /// <summary>Who goes to clean which dusty panel now: the dustiest first, each the nearest of those with nothing to do, then of those carrying or building.
    /// Empty, and why, when there is nothing to send them to or nobody to send.</summary>
    public static (IReadOnlyList<(CrewMemberSnap Who, BuildingSnap Panel)> Trips, string Why) CleanTrips(ColonySnapshot s)
    {
        var none = Array.Empty<(CrewMemberSnap, BuildingSnap)>();
        var dusty = s.Buildings.Where(b => b.Cleaning != null).OrderBy(b => b.Dust).ToList();
        if (dusty.Count == 0) return (none, "No panel is dusty enough to be worth the walk");
        if (s.Flare is { Active: true }) return (none, "Not in a solar flare: nobody goes out for dust");
        if (dusty.All(b => b.Cleaning!.StormHeld)) return (none, "The storm would only dust them again: when it is over");
        var free = dusty.Where(b => b.Cleaning is { StormHeld: false, Crew: 0 }).ToList();
        if (free.Count == 0) return (none, "The crew are on their way to all of them already");
        var hands = s.Colonists.Where(c => HandsFree(c) || c.Alive && !c.Child && !c.Sick && !c.HasOrder && c.PostId == null && c.CarryKg <= 0 && c.Job is CrewJob.Haul or CrewJob.Build && c.Doing != CrewDoing.Sleeping).ToList();
        var trips = new List<(CrewMemberSnap, BuildingSnap)>();
        foreach (var b in free)
        {
            if (hands.Count == 0) break;
            var who = hands.Where(c => c.HomeId.Length == 0 || SameSite(c, b)).OrderBy(c => HandsFree(c) ? 0 : 1).ThenBy(c => { var (x, y) = c.At(s.TimeS); return (x - b.X) * (x - b.X) + (y - b.Y) * (y - b.Y); }).FirstOrDefault();
            if (who == null) continue;
            hands.Remove(who);
            trips.Add((who, b));
        }
        // everybody is in bed: the order stands, and whoever sleeps goes out once they are up
        if (trips.Count == 0 && s.Colonists.Any(c => c.Alive && c.Doing == CrewDoing.Sleeping))
        {
            var abed = s.Colonists.Where(c => c.Alive && !c.Child && !c.Sick && !c.HasOrder && c.PostId == null && c.Doing == CrewDoing.Sleeping).ToList();
            foreach (var b in free)
                if (abed.FirstOrDefault(c => c.HomeId.Length == 0 || SameSite(c, b)) is { } later) { abed.Remove(later); trips.Add((later, b)); }
        }
        return (trips, trips.Count == 0 ? "Nobody is free to clean now" : "");

        bool SameSite(CrewMemberSnap c, BuildingSnap b) => _siteOf(c) is not { } at || at == b.Site;
        string? _siteOf(CrewMemberSnap c) => s.Buildings.FirstOrDefault(x => x.Id == c.HomeId)?.Site;
    }

    /// <summary>What needs the player and is somewhere to look at (a building, a site, somebody), the loudest first. Notices only when nothing at all is louder, with a place or without.</summary>
    public static List<Need> Troubles(IReadOnlyList<Need> needs)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var at = Flat(needs).Where(n => n.BuildingId != null && n.Tone >= Tone.Notice && seen.Add(n.BuildingId)).OrderByDescending(n => n.Tone).ToList();
        return needs.Any(n => n.Tone >= Tone.Warning) || at.Any(n => n.Tone >= Tone.Warning) ? at.Where(n => n.Tone >= Tone.Warning).ToList() : at;
    }

    // ---- one label for a field of sites ---------------------------------------------------------------------------------------------

    /// <summary>The fields of waiting sites: of one kind, nobody at work on them, each within hints.json field_gap_m of the next. Each field's sites, two or more.</summary>
    public static List<List<BuildingSnap>> Fields(ColonySnapshot s, GameData data)
    {
        var fields = new List<List<BuildingSnap>>();
        Dictionary<string, List<BuildingSnap>>? kinds = null;
        foreach (var b in s.Buildings)
        {
            if (b.Work is not { Down: false, Crew: 0 }) continue;
            kinds ??= new(StringComparer.Ordinal);
            if (!kinds.TryGetValue(b.Kind, out var of)) kinds[b.Kind] = of = new List<BuildingSnap>();
            of.Add(b);
        }
        if (kinds == null) return fields;
        foreach (var of in kinds.Values)
        {
            while (of.Count > 1)
            {
                // everything that hangs together with the last one
                var field = new List<BuildingSnap> { of[^1] };
                of.RemoveAt(of.Count - 1);
                for (int i = 0; i < field.Count; i++)
                    for (int k = of.Count - 1; k >= 0; k--)
                        if (field[i].Box.GapTo(of[k].Box).Gap <= data.Hints.FieldGapM) { field.Add(of[k]); of.RemoveAt(k); }
                if (field.Count > 1) fields.Add(field);
            }
        }
        return fields;
    }

    /// <summary>One tag on the middle site of each field, in place of the sites' own; one in focus keeps its own.</summary>
    static void TagFields(Dictionary<string, MapTag> tags, ColonySnapshot s, GameData data, IReadOnlyCollection<string> focus)
    {
        foreach (var field in Fields(s, data))
        {
            double x = field.Average(b => b.X), y = field.Average(b => b.Y);
            var at = field.Where(b => !focus.Contains(b.Id)).MinBy(b => (b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y));
            foreach (var b in field) if (!focus.Contains(b.Id)) tags.Remove(b.Id);
            if (at == null || Why.AirIn(at) != null) { if (at != null && Tag(at, null, s) is { } own) tags[at.Id] = new MapTag(own.Text, own.Tone); continue; }
            // what is not here for some of them before what the middle one waits for
            var lack = field.Select(Lacks).OfType<string>().ToList();
            string? waits = lack.Count == field.Count ? lack[0] : lack.Count == 0 ? WaitsFor(Why.Site(at, s)) : null;
            tags[at.Id] = new MapTag(PlaceMark(field.Min(b => b.Work!.Place), field.Max(b => b.Work!.Place), at.Work!.Queue) + $"{field.Count} × {at.Name}" + (waits != null ? $", waiting for {waits}" : lack.Count > 0 ? $", {lack.Count} without {lack[0]}" : ", to be built"), waits != null || lack.Count > 0 ? Tone.Notice : Tone.Calm);
        }
    }

    /// <summary>What a site needs that is not here for it: no more of it in the stores, or what lies there goes to a site before it in the queue. Null: all of it is.</summary>
    static string? Lacks(BuildingSnap b)
    {
        foreach (var m in b.Work!.Materials)
            if (!m.Piped && m.HaveKg + m.CarriedKg < m.NeedKg - 1e-6 && (m.KitClaimed || m.SourceKg <= 1e-6)) return m.Word;
        return null;
    }

    /// <summary>What a site's words say it waits for, in a word or two ("crew", "solar cell pack"); null: it does not wait.</summary>
    static string? WaitsFor(string site)
    {
        if (!site.StartsWith("waiting: ", StringComparison.Ordinal)) return null;
        string what = site[9..];
        int paren = what.IndexOf(" (", StringComparison.Ordinal);
        if (paren > 0) what = what[..paren];
        int comma = what.IndexOf(',');
        if (comma > 0) what = what[..comma];
        return what.StartsWith("crew", StringComparison.Ordinal) ? "crew" : what;
    }

    /// <summary>The tags of a big colony: only its fields of waiting sites.</summary>
    public static Dictionary<string, MapTag> FieldTags(ColonySnapshot s, GameData data, IReadOnlyCollection<string> focus)
    {
        var tags = new Dictionary<string, MapTag>(StringComparer.Ordinal);
        TagFields(tags, s, data, focus);
        return tags;
    }
}
