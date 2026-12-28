using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>How one place at a building is taken: nobody, shut by the player, or somebody and what they are at.</summary>
public enum SeatIs : byte { Free, Closed, Working, Coming, Break, Asleep }

/// <summary>
/// One place: who has it (Who, -1 nobody), the words under it, its hover, and what a left and a right click send ("" nothing).
/// Picture: what sits there when it is no person (a robotics kit). Pick: what the small key in its corner sends, and the words under it: an open place with somebody in it for now, who can be
/// given it for good. Moon: a night shift's. Shift: the word over the face where there are two.
/// </summary>
public sealed record Seat(SeatIs State, string Name, string Word, string Tip, string Click, string Right, int Who = -1, string Pick = "", bool Moon = false, string Picture = "", string Shift = "");

/// <summary>Every place of a building: the day's, and the night shift's beside them. Auto: its key, null where there is none.</summary>
public sealed record SeatPlan(string BuildingId, string Count, IReadOnlyList<Seat> Day, IReadOnlyList<Seat> Night, string NightCount, RowKey? Auto)
{
    /// <summary>Over so many places they stand in two rows, small, with the names in the hover.</summary>
    public const int Big = 4;
    public bool Small => Day.Count > Big || Day.Count + Night.Count > Big + 2;
}

/// <summary>Somebody who could take a place: their face, their name and what they are at. Id: what a click sends. Who -1: whoever the colony picks.</summary>
public sealed record SeatChoice(string Id, int Who, string Name, string Doing, bool Busy, string Tip);

/// <summary>The Workers panel of the card (the view's SeatBoard). Ids: "seat:BUILDING" (who shall it be?), "seatgive:COLONIST:BUILDING", "seatany:BUILDING",
/// "unseat:COLONIST:BUILDING", "staff:close:BUILDING", "staff:+1:BUILDING", "night:BUILDING", "goto:crew:COLONIST".</summary>
public static partial class Deck
{
    /// <summary>A place on its site can be given: the crew walk to it (a site far out is a driver's).</summary>
    static bool SiteSeats(BuildingSnap b) => b.Work is { Ride: false, Seats: > 0 };

    /// <summary>Who works at a building or on its site, place by place; null where there is nothing to work at and nobody.</summary>
    public static DeckColumn? WorkersAt(ColonySnapshot s, BuildingSnap b)
    {
        if (b.Work == null && RoundsRow(s, b) is { } alone)   // a robotics kit runs it: no places, only who drops by
        {
            var by = new List<DeckRow> { alone, RoundsNight(b) };
            foreach (var c in s.Colonists.Where(c => c.Alive && c.PostId == b.Id && c.JobFor != b.Id).Take(2)) by.Add(new DeckRow(c.Name, "nights", Tone.Calm, $"On the night shift: {c.Name} does the visits while the others sleep", "crew:" + c.Index));
            foreach (var c in s.Colonists.Where(c => c.Alive && c.JobFor == b.Id && c.Job is not (CrewJob.None or CrewJob.Eat or CrewJob.Rest)).Take(4))
                by.Add(new DeckRow(c.Name, c.AtId == b.Id && c.Doing != CrewDoing.Walking ? "here" : "on the way", Tone.Calm, Cards.Colonist(s, c).Why, "crew:" + c.Index));
            return new DeckColumn("VISITS", by);
        }
        bool site = SiteSeats(b), plant = b.Work == null && b.OperateSeats > 0;
        List<CrewMemberSnap> kept = new(), late = new(), lent = new();
        foreach (var c in s.Colonists)
        {
            if (!c.Alive) continue;
            bool mine = b.Work != null ? c.SiteSeatId == b.Id || c.PostId == b.Id : c.SeatId == b.Id || c.PostId == b.Id;
            if (mine) { (c.PostId != null && c.ShiftH > 0 ? late : kept).Add(c); continue; }
            if (c.JobFor != b.Id || (plant ? c.Job != CrewJob.Operate : c.Job is CrewJob.None or CrewJob.Eat or CrewJob.Rest)) continue;
            lent.Add(c);
        }
        if (!site && !plant && lent.Count == 0) return null;

        int seats = site ? b.Work!.Places : plant ? b.OperateSeats : Math.Min(lent.Count, 12);
        var day = kept.OrderBy(c => Own(c, b) ? 0 : 1).Select(c => Taken(s, b, c, false, false)).ToList();   // theirs first, then the open places with whoever is in them now
        int number = site ? WorkersNow(b) : plant && b.Staff >= 0 ? Math.Min(b.Staff, seats) : seats, helping = 0;
        foreach (var c in lent) if (day.Count < number) day.Add(Taken(s, b, c, site || plant, false)); else helping++;
        int taken = day.Count;
        if (site || plant)
        {
            var (why, kin) = day.Count < number ? WhyEmpty(s, b) : ("", "");
            while (day.Count < number)
                day.Add(new Seat(SeatIs.Free, "Anyone", why, (b.Staff < 0 ? "On auto: somebody comes when it is the most useful thing to do" : "Open to anyone: whoever is spare steps in, and the next one while they eat or sleep") + kin
                    + $"\nClick: give it to somebody for good. Right click: close the place" + (site && b.Staff < 0 ? ". What you set holds till it stands" : ""), "seat:" + b.Id, "staff:close:" + b.Id));
            while (site && day.Count < seats)
            {
                string than = string.Format(Inv, "With {0}: {1}", day.Count + 1, SitePace(b.Work!, day.Count + 1));
                day.Add(new Seat(SeatIs.Closed, "Closed", "", $"Nobody more is sent here. Click: open it to anyone who is spare\n{than}", "staff:+1:" + b.Id, "staff:+1:" + b.Id));
            }
            while (day.Count < seats) day.Add(new Seat(SeatIs.Closed, "Closed", "by you", "Closed: nobody works here. Click: open it to anyone who is spare", "staff:+1:" + b.Id, "staff:+1:" + b.Id));
        }

        var night = new List<Seat>();
        string nightCount = "";
        if (plant && b.Care == null)
        {
            const string what = "As many again work here at night, up at 18:00 and to bed at 10:00, so it never stands still. The colony picks who";
            if (b.NightStaff == 0) night.Add(new Seat(SeatIs.Free, "Night shift", "off", $"No night shift. Click: put one on\n{what}", "night:" + b.Id, "", Moon: true));
            else
            {
                foreach (var c in late) night.Add(Taken(s, b, c, false, true));
                while (night.Count < b.NightStaff) night.Add(new Seat(SeatIs.Free, "Night", "nobody free", $"Wanted for the night shift, but nobody is free{WhereAll(s, b)}\nClick: no night shift any more", "night:" + b.Id, "night:" + b.Id, Moon: true));
                nightCount = string.Format(Inv, "{0} of {1}", late.Count, b.NightStaff);
            }
        }
        string count = site || plant ? string.Format(Inv, "{0} of {1}", taken, site ? number : seats) + (helping > 0 ? string.Format(Inv, " +{0}", helping) : "") : string.Format(Inv, "{0}", lent.Count);
        bool auto = b.Staff < 0;
        var key = site ? new RowKey("staff:auto:" + b.Id, "AUTO", auto ? "On auto: whoever is free builds here, and others carry for it. Click to keep the places as they are" : "Back to auto: whoever is free builds here, and others carry for it", true, auto)
            : !plant ? null : new RowKey("staff:auto:" + b.Id, "AUTO", auto ? "On auto: crew come and go by themselves, the most urgent work first. Click to keep it filled instead" : "Back to auto: crew come and go by themselves, the most urgent work first", true, auto);
        if (night.Count > 0 && b.NightStaff > 0) { for (int i = 0; i < day.Count; i++) day[i] = day[i] with { Shift = "DAY" }; for (int i = 0; i < night.Count; i++) night[i] = night[i] with { Shift = "NIGHT" }; }
        return new DeckColumn(b.Work is { Down: false } ? "BUILDERS" : "WORKERS", Array.Empty<DeckRow>()) { Seats = new SeatPlan(b.Id, count, day, night, nightCount, key) };
    }

    /// <summary>The Workers panel of a machine that runs alone: the robot in its seat and the night shift beside it, as every machine has them. The visits keep the rest of its rows.</summary>
    static (DeckColumn Visits, DeckColumn Workers) VisitsApart(ColonySnapshot s, BuildingSnap b, GameData data, DeckColumn visits)
    {
        var row = RoundsNight(b);
        var night = s.Colonists.Where(c => c.Alive && c.PostId == b.Id && b.NightStaff > 0).Take(1).Select(c => Taken(s, b, c, false, true)).ToList();
        if (night.Count == 0) night.Add(new Seat(SeatIs.Free, b.NightStaff > 0 ? "Night" : "Night shift", b.NightStaff > 0 ? "nobody free" : "off", row.Keys![0].Tip, "night:" + b.Id, "", Moon: true));
        return (visits with { Rows = visits.Rows.Where(r => r.Left != row.Left).ToList() },
            new DeckColumn("WORKERS", Array.Empty<DeckRow>()) { Seats = new SeatPlan(b.Id, "", new[] { RobotSeat(b, data) }, night, "", null) });
    }

    /// <summary>The robot at its machine: its picture where a face would be. Nobody can be put in its place.</summary>
    static Seat RobotSeat(BuildingSnap b, GameData data)
    {
        var r = b.Rounds!;
        string kit = EarthKit(data)?.Cost.Local.Keys.FirstOrDefault(k => data.Resources.TryGetValue(k, out var d) && d.Picture.Length > 0) ?? "";
        var (state, word) = b.Off ? (SeatIs.Break, "switched off") : r.Run <= 0 ? (SeatIs.Break, "stopped") : !r.Busy && !b.Parts.Any(p => p.Run > 0) ? (SeatIs.Break, "nothing to do")
            : (r.SinceH > r.SlowH ? SeatIs.Coming : SeatIs.Working, string.Format(Inv, "at {0:0}%", r.Run * 100));
        return new Seat(state, "Robot", word, string.Format(Inv, "A robotics kit works here, so nobody has to stand at it. It runs day and night at {0:0}% of full speed and wants a visit every {1:0} hours. After {2:0} without one it slows down, after {3:0} it stops",
            r.Best * 100, r.EveryH, r.SlowH, r.StopH), "", "", Picture: kit.Length > 0 ? data.Resources[kit].Picture : "robot");
    }

    /// <summary>How long a site still takes so many people, in sols of their work. What no store has yet comes on top: nobody knows how long that takes.</summary>
    static string SitePace(WorkSnap w, int people)
    {
        double h = w.HoursWith(people), sols = h / w.SolWorkH;
        return double.IsInfinity(h) ? "nobody builds" : (sols < 0.95 ? string.Format(Inv, "about {0:0} h", Math.Max(1, h)) : string.Format(Inv, sols < 10 ? "about {0:0.0} sols" : "about {0:0} sols", sols)) + (Short(w).Any() ? " + the wait" : "");
    }

    /// <summary>What a site needs that is neither there nor in any store yet (kg).</summary>
    static IEnumerable<(string Word, double Kg)> Short(WorkSnap w) => w.Down ? Array.Empty<(string, double)>()
        : w.Materials.Where(m => !m.Piped).Select(m => (m.Word, m.NeedKg - m.HaveKg - m.CarriedKg - m.SourceKg)).Where(x => x.Item2 > 1);

    /// <summary>The site card's row on time: with the people it has, and in the hover with fewer and more.</summary>
    static DeckRow PaceRow(BuildingSnap b)
    {
        var w = b.Work!;
        int n = WorkersNow(b);
        bool lacks = Short(w).Any();
        return new DeckRow(n == 0 ? "With nobody" : $"With {n}", n == 0 ? "it waits" : SitePace(w, n), n == 0 ? Tone.Warning : Tone.Calm,
            string.Join("\n", Enumerable.Range(1, w.Places).Select(k => $"{k}: {SitePace(w, k)}")) + (w.Places > w.Seats ? $"\nPast {w.Seats} they get in each other's way" : "") + (lacks ? $"\nThe wait: {string.Join(" and ", Short(w).Select(x => x.Word))} still has to be made or dug. With everybody on the site nobody does that, and more people here can take longer" : ""));
    }

    static Seat Taken(ColonySnapshot s, BuildingSnap b, CrewMemberSnap c, bool lent, bool night)
    {
        bool forIt = c.JobFor == b.Id && c.Job is not (CrewJob.None or CrewJob.Eat or CrewJob.Rest);
        bool at = forIt && c.AtId == b.Id && c.Doing != CrewDoing.Walking;
        bool fetching = forIt && c.Job == CrewJob.Haul;
        bool helps = (b.Work != null || Own(c, b)) && !forIt && c.JobFor != null && c.Job is CrewJob.Operate or CrewJob.Haul or CrewJob.Build or CrewJob.Repair or CrewJob.Spares or CrewJob.Tend or CrewJob.Drive;   // their place has nothing for them now
        var (state, word) = c.Doing == CrewDoing.Sleeping ? (SeatIs.Asleep, "asleep")
            : fetching ? (SeatIs.Working, "carrying") : at ? (SeatIs.Working, b.Work != null && c.Job == CrewJob.Go ? "waiting" : "working") : forIt ? (SeatIs.Coming, "on the way")
            : helps ? (SeatIs.Break, "helps out")
            : c.Doing == CrewDoing.Walking && c.Job is not (CrewJob.Eat or CrewJob.Rest or CrewJob.Use) ? (SeatIs.Coming, "coming")
            : (SeatIs.Break, c.Job == CrewJob.Eat ? "at a meal" : Low1(Status(c, s.TimeS)));
        string who = "goto:crew:" + c.Index, tip = $"{c.Name}: {word}. ";
        string now = $"{FirstName(c.Name)}, {(state == SeatIs.Working && word is "working" ? "for now" : word)}";
        if (lent) return new Seat(state, "Anyone", now, tip + "Here for now, by their own choice\nClick the face: go to them. Click the words or the plus: give the place to somebody for good. Right click: close it", who, "staff:close:" + b.Id, c.Index, "seat:" + b.Id);
        if (Own(c, b))
            return new Seat(state, c.Name, word, tip + (b.Work != null ? "You gave them this place until it stands. While it waits for material they help elsewhere" : "You gave them this place: they come back to it after meals and sleep. While it has nothing to do they help elsewhere, and it stays theirs") + "\nClick: go to them. Right click: open the place to anyone again", who, $"unseat:{c.Index}:{b.Id}", c.Index);
        if (c.PostId == b.Id)
            return night ? new Seat(state, "Anyone", now, tip + "On the night shift, picked by the colony. The two shifts take over from each other here, and whoever is done helps elsewhere till bed\nClick: go to them. Right click: no night shift any more", who, "night:" + b.Id, c.Index, Moon: true)
                : new Seat(state, "Anyone", now, tip + "Here for now: when they go to eat or sleep the next spare one steps in\nClick the face: go to them. Click the words or the plus: give the place to somebody for good. Right click: close it", who, "staff:close:" + b.Id, c.Index, "seat:" + b.Id);
        return new Seat(state, c.Name, word, tip + "Click: go to them", who, "", c.Index);
    }

    /// <summary>The player gave c a place at b.</summary>
    static bool Own(CrewMemberSnap c, BuildingSnap b) => b.Work != null ? c.SiteSeatId == b.Id : c.SeatId == b.Id;

    /// <summary>Why nobody is in an open place: a word for under it, and for the hover who is where.</summary>
    static (string Word, string Tip) WhyEmpty(ColonySnapshot s, BuildingSnap b)
    {
        if (b.Off) return ("switched off", "");
        if (b.NightStaff > 0 && s.Colonists.Any(c => c.Alive && c.PostId == b.Id && c.ShiftH > 0 && c.JobFor == b.Id && c.Job == CrewJob.Operate)) return ("nights now", "\nThe night shift is at it: the day's people take over again after breakfast");
        if (!b.PlaceCalls) return b.Work != null ? ("it waits", "\nNothing to carry or build there now: they help elsewhere till there is") : b.NoPower ? ("no power now", "\nThere is no power for it now: they help elsewhere till it can run again") : ("nothing to do", "\nIt has nothing to do now: they help elsewhere till it has");
        if (s.Colonists.All(c => !c.Alive || c.Child || c.Doing == CrewDoing.Sleeping)) return ("all asleep", "");
        return b.Staff < 0 ? ("nobody now", "") : ("nobody free", "\nNobody is free" + WhereAll(s, b));
    }

    /// <summary>Who is kept where, for the hover of a place nobody is free for: "Ada: works at Science lab, Bram: asleep". The first few.</summary>
    static string WhereAll(ColonySnapshot s, BuildingSnap b)
    {
        const int most = 6;
        string At(string id) => s.Buildings.FirstOrDefault(x => x.Id == id)?.Name ?? id;
        var all = s.Colonists.Where(c => c.Alive && !c.Child).ToList();
        var says = all.Take(most).Select(c => $"{Called(s, c)}: " + (c.SeatId != null ? $"yours at {At(c.SeatId)}" : c.SiteSeatId != null && c.JobFor == c.SiteSeatId ? $"yours at {At(c.SiteSeatId)}"
            : c.HasOrder && c.SiteSeatId == null ? "on your order" : c.PostId != null ? (c.ShiftH > 0 ? $"nights at {At(c.PostId)}" : $"in an open place at {At(c.PostId)}") : c.Doing == CrewDoing.Sleeping ? "asleep"
            : c.JobFor != null && c.Job is CrewJob.Operate or CrewJob.Build or CrewJob.Haul or CrewJob.Repair or CrewJob.Spares ? $"{Low1(Status(c, s.TimeS))}, {At(c.JobFor!)}" : Low1(Status(c, s.TimeS))));
        return ". " + string.Join(". ", says) + (all.Count > most ? string.Format(Inv, ". And {0} more", all.Count - most) : "");
    }

    /// <summary>Who could take a place at b: who is there already, then the free hands who live nearest, then those with a place elsewhere. The first few (most); More: how many are left out.</summary>
    public static (IReadOnlyList<SeatChoice> List, int More) SeatChoices(ColonySnapshot s, BuildingSnap b, int most)
    {
        var at = s.Buildings.ToDictionary(x => x.Id, x => x, StringComparer.Ordinal);
        double Far(CrewMemberSnap c) => at.TryGetValue(c.HomeId, out var h) ? (h.X - b.X) * (h.X - b.X) + (h.Y - b.Y) * (h.Y - b.Y) : double.MaxValue;
        string? Place(CrewMemberSnap c) => c.SiteSeatId ?? c.SeatId ?? c.PostId;
        var all = s.Colonists.Where(c => c.Alive && !c.Child && Place(c) != b.Id && (!at.TryGetValue(c.HomeId, out var h) || h.Site == b.Site))
            .OrderBy(c => c.JobFor == b.Id ? 0 : Place(c) == null ? 1 : 2).ThenBy(Far).ThenBy(c => c.Index).ToList();
        var list = new List<SeatChoice>();
        if (b.Work != null || b.OperateSeats > 0) list.Add(new SeatChoice("seatany:" + b.Id, -1, "Anyone", "whoever is spare", false, "Kept filled by whoever is spare: when they eat or sleep the next one steps in"));
        foreach (var c in all.Take(most - list.Count))
        {
            string? has = Place(c);
            list.Add(new SeatChoice($"seatgive:{c.Index}:{b.Id}", c.Index, c.Name, has != null ? "at " + (at.TryGetValue(has, out var h) ? h.Name : has) : c.JobFor == b.Id ? "here now" : Low1(Status(c, s.TimeS)), has != null,
                has != null ? $"{c.Name} has a place there: it would be free again" : $"{c.Name} has no fixed place"));
        }
        return (list, all.Count - list.Count(x => x.Who >= 0));
    }
}
