using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>Trouble in the console (12-22): solar flares and hull punctures, in plain words. What is coming, when, and what to do; red only when someone is in
/// danger. Every number is the snapshot's. (Dust storms: DeckStorm.cs.)</summary>
public static partial class Deck
{
    /// <summary>What is happening, near the top of what needs you.</summary>
    static IEnumerable<Need> TroubleNeeds(ColonySnapshot s, GameData data) => HoleNeeds(s, data).Concat(FlareNeeds(s, data));

    /// <summary>Getting ready for the next one: quiet notices with a button, under every other hint.</summary>
    static IEnumerable<Need> TroubleHints(ColonySnapshot s, GameData data)
    {
        if (KitHint(s, data) is { } kits) yield return kits;
    }

    // ---- hull punctures -------------------------------------------------------------------------------------------

    static IEnumerable<Need> HoleNeeds(ColonySnapshot s, GameData data)
    {
        foreach (var h in s.Holes)
        {
            string lost = string.Format(Inv, "{0:0.0} kg of air lost", h.LostKg);
            switch (h.Phase)
            {
                case HolePhase.Open:
                    yield return new Need($"Hull puncture: {h.Name}", string.Format(Inv, "a {0:0} mm hole, {1:0} kg of air an hour. {2}", h.Mm, h.KgH,
                        h.Inside > 0 ? $"{Plural(h.Inside, "colonist")} on the way out, then its hatches shut" : "Its hatches are shutting"), h.Inside > 0 ? Tone.Critical : Tone.Warning, "o2", h.BuildingId) { Now = true, Of = "hole" };
                    break;
                case HolePhase.Shut when h.PatcherIndex < 0 && h.Kits <= 0:
                    var offer = StockOffer(s, data, "patch_kit");
                    bool coming = s.Earth?.Drops.Any(d => !d.Down && d.Item == "patch_kits") == true;
                    yield return new Need($"{h.Name} holed, no patch kit", $"hatches shut, everyone out, {lost}. " + (coming ? "Patch kits are on the way down" : "The workshop makes a kit from half a kilo of polymer" + (offer.Words.Length > 0 ? "; " + offer.Words : "")),
                        Tone.Warning, "o2", h.BuildingId) { Verb = coming ? null : offer.Verb, Press = coming ? null : offer.Press, Now = true, Of = "hole" };
                    break;
                case HolePhase.Shut when h.FlareHeld:
                    yield return new Need($"{h.Name} holed, waiting out the flare", $"shut and empty, so nobody goes out to patch it till the all clear{(s.Flare is { } f ? $" {SolClock(s, f.EndSol)}" : "")}. You can still send someone. {lost}, the rest of the colony is safe",
                        Tone.Notice, "o2", h.BuildingId);
                    break;
                case HolePhase.Shut:
                    yield return new Need($"{h.Name} holed, hatches shut", (h.PatcherIndex < 0 ? "Nobody is free to patch it: send someone"
                        : h.AtWall ? string.Format(Inv, "{0} is patching it from outside, {1:0}% done", h.Patcher, h.PatchShare * 100)
                        : h.KitInHand ? $"{h.Patcher} brings the patch kit" : $"{h.Patcher} fetches a patch kit from the pad") + $". {lost}, the rest of the colony is safe", Tone.Warning, "o2", h.BuildingId) { Now = true, Of = "hole" };
                    break;
                case HolePhase.Curing:
                    yield return new Need($"{h.Name} patched", string.Format(Inv, "the patch cures for {0:0.0} h more, then the air goes back in. {1}", h.CureLeftS / 3600, RefillCost(h.Fill)), Tone.Notice, "o2", h.BuildingId);
                    break;
                default:
                    yield return new Need($"{h.Name} filling with air", string.Format(Inv, "{0:0} of {1:0} kPa{2}. {3}", h.RoomKpa, h.SiteKpa, FillLeft(h.Fill), RefillCost(h.Fill)), Tone.Notice, "o2", h.BuildingId);
                    break;
            }
        }
        if (s.Mended is { } m && s.Sol - m.Sol < NewsSols)
            yield return new Need($"{m.Name} is open again", string.Format(Inv, "holed, patched and refilled in {0:0.0} h: {1:0.0} kg of air lost, {2:0.0} of it buffer gas", m.Hours, m.LostKg, m.LostN2Kg), Tone.Notice, "o2", null);
    }

    /// <summary>How long the refill still takes at the rate it goes in now.</summary>
    static string FillLeft(RefillSnap r) => FillHours(r) is { } h ? string.Format(Inv, ", about {0:0.0} h left", h) : r.KgH > 0.01 ? ", slowly" : "";

    static double? FillHours(RefillSnap r) => r.KgH > 0.01 && r.Kg / r.KgH < 48 ? r.Kg / r.KgH : null;

    /// <summary>What refilling a room costs everyone else, plainly: where its air comes from and how thin theirs gets.</summary>
    static string RefillCost(RefillSnap r)
    {
        double rest = r.Kg - r.TankKg;
        if (r.Kg < 0.05) return "";
        if (r.New) return r.Queued ? "It waits its turn: an older room takes its air first"
            : r.BufferKg - r.BufferTankKg is var lacks and >= 0.05 ? string.Format(Inv, "It waits for {0:0} kg more buffer gas than the tanks can spare: from a maker here, the depot, or a room you close up", lacks)
            : r.O2Kg - r.O2TankKg >= 0.05 ? string.Format(Inv, "The tanks have the buffer gas. {0:0} kg of its O2 comes as fast as the O2 makers work; the other rooms never go under {1:0.0} kPa for it", r.O2Kg - r.O2TankKg, r.FloorO2Kpa)
            : string.Format(Inv, "The {0:0} kg it takes comes from the tanks", r.Kg);
        if (rest < 0.05) return string.Format(Inv, "The {0:0} kg it takes comes from the tanks: nobody else's air gets thinner", r.Kg);
        string from = r.TankKg < 0.05 ? string.Format(Inv, "The tanks are empty: the {0:0} kg it takes comes out of the other rooms", r.Kg)
            : string.Format(Inv, "{0:0} kg comes from the tanks, {1:0} kg out of the other rooms", r.TankKg, rest);
        return from + (r.SiteO2Kpa <= r.FloorO2Kpa + 0.05
            ? string.Format(Inv, ". Their O2 is down to {0:0.0} kPa, as low as this may take it: it waits for the O2 makers", r.SiteO2Kpa)
            : string.Format(Inv, ". Their O2 is {0:0.0} kPa and may fall to {1:0.0}: thin, but safe", r.SiteO2Kpa, r.FloorO2Kpa));
    }

    /// <summary>The card of a room taking air again: how full, how long, and each gas it still needs with where that comes from.</summary>
    static DeckColumn? FillColumn(ColonySnapshot s, BuildingSnap b)
    {
        if ((b.Hole == HolePhase.Filling ? HoleIn(s, b.Id)?.Fill : b.Room?.Fill) is not { } r) return null;
        string cost = RefillCost(r);
        var rows = new List<DeckRow>
        {
            new("Filled", string.Format(Inv, "{0:0}%", FillShare(r) * 100), Tone.Calm, string.Format(Inv, "{0:0} of {1:0} kPa. Its hatches open once it matches the rooms next door", r.RoomKpa, r.SiteKpa)) { Bar = FillShare(r) },
        };
        if (r.Kg < 0.05) return new DeckColumn("AIR GOING IN", rows);
        if (r.AirDone < 1) rows.Add(new("Opens at", string.Format(Inv, "{0:0}%, {1}", r.OpenShare * 100, r.OpenInH is { } h ? InHours(h) : "waiting"), r.KgH > 0.01 ? Tone.Calm : Tone.Warning, cost));
        void Gas(string res, double kg, double tank)
        {
            if (kg < 0.05) return;
            rows.Add(new DeckRow(Cap(Why.Res(s.Labels, res)), "+" + Kg1(kg), Tone.Calm, "Still to go in. " + (tank >= kg - 0.05 ? "All of it is in the tanks" : r.New && res == "n2_bottled" ? $"The tanks can spare {Kg1(tank)}: it waits for the rest" : tank < 0.05 ? "None in the tanks: it comes out of the other rooms' air" : $"{Kg1(tank)} from the tanks, the rest out of the other rooms' air")));
        }
        Gas("o2_bottled", r.O2Kg, r.O2TankKg);
        Gas("n2_bottled", r.BufferKg, r.BufferTankKg);
        if (r.Kg - r.TankKg >= 0.05) rows.Add(new DeckRow("Tanks short by", Kg1(r.Kg - r.TankKg), Tone.Notice, cost));
        return new DeckColumn("AIR GOING IN", rows);
    }

    static double FillShare(RefillSnap r) => r.SiteKpa > 0 ? Math.Clamp(r.RoomKpa / r.SiteKpa, 0, 1) : 0;

    /// <summary>Patch kits running low, from a little before the first hole can come.</summary>
    static Need? KitHint(ColonySnapshot s, GameData data)
    {
        if (data.Events.Strikes is not { } d || s.PatchKits < 0 || s.PatchKits >= d.WantKits || s.Sol * s.SolS < d.FirstS - KitLeadSols * s.SolS) return null;
        if (s.Earth?.Drops.Any(x => !x.Down && x.Item == "patch_kits") == true) return null;
        if (s.PatchKits > 0 && s.Buildings.Any(b => b.Kind == "workshop" && b.Work == null) && s.Stores.Any(x => x.Resource == "polymer" && x.Level > d.KitKg)) return null; // the shop makes more by itself
        var offer = StockOffer(s, data, "patch_kit");
        if (offer.Press == null) return null;
        return offer.On(new Need(s.PatchKits == 0 ? "No patch kits" : $"{Plural(s.PatchKits, "patch kit")} left", "a micrometeoroid can hole a room; one kit mends one hole, the workshop makes them from polymer", s.PatchKits == 0 ? Tone.Warning : Tone.Notice, "o2", null));
    }

    const double KitLeadSols = 10; // how long before the first possible hole she speaks of kits (display only)

    static HoleSnap? HoleIn(ColonySnapshot s, string id) => s.Holes.FirstOrDefault(h => h.BuildingId == id);

    // ---- solar flares ---------------------------------------------------------------------------------------------

    static string Msv(double v) => v >= 9.95 ? v.ToString("0", Inv) : v >= 0.995 ? v.ToString("0.0", Inv) : v >= 0.01 ? v.ToString("0.00", Inv) : "under 0.01";

    static string Names(IReadOnlyList<CrewMemberSnap> who) => who.Count <= 3 ? string.Join(", ", who.Select(c => c.Name)) : $"{who[0].Name}, {who[1].Name} and {who.Count - 2} more";

    static IEnumerable<Need> FlareNeeds(ColonySnapshot s, GameData data)
    {
        if (data.Events.Flares is not { } d || s.Flare is not { } fl) yield break;
        var sick = s.Colonists.Where(c => c.Alive && c.Sick).ToList();
        if (sick.Count > 0)
            yield return new Need($"{Plural(sick.Count, "colonist")} sick from the flare", $"{Names(sick)}: over {d.SickMsv:0} mSv in one flare, in bed till it passes", Tone.Critical, "crew", null);
        if (fl.Active)
        {
            double minutes = (fl.StartSol - s.Sol) * s.SolS / 60, left = fl.OpenMsv * Math.Clamp((fl.EndSol - s.Sol) / (fl.EndSol - fl.StartSol), 0, 1);
            var outside = s.Colonists.Where(c => c.Alive && (c.Outside || c.Doing == CrewDoing.Driving)).ToList();
            var riders = outside.Where(c => c.Doing == CrewDoing.Driving).ToList();
            var ordered = outside.Where(c => c.HasOrder && c.Doing != CrewDoing.Driving).ToList();
            int coming = outside.Count - riders.Count - ordered.Count;
            bool danger = outside.Any(c => c.FlareMsv + left >= d.SickMsv);
            string kind = fl.Big ? "Big solar flare" : "Weak solar flare", bad = fl.Big ? "" : FlareDays(s, fl, data) + ". ";
            // a weak one alarms nobody, unless somebody is out there long enough to fall sick
            Tone Loud(bool really) => danger ? Tone.Critical : fl.Big && really ? Tone.Warning : Tone.Notice;
            if (fl.Phase == FlarePhase.Early)
            {
                yield return new Need(string.Format(Inv, "{0} in {1:0.0} h", kind, minutes / 60), bad + string.Format(Inv, "Earth's solar watch saw it leave the Sun. Rovers turn for home and none set out; other work outside goes on till {0:0} min before it. {1}", d.WarnS / 60, FlareCover(s, fl)),
                    Loud(riders.Count > 0), "crew", null) { Event = true };
                yield break;
            }
            string title = fl.Phase switch
            {
                FlarePhase.Warned => string.Format(Inv, "{0} in {1:0} min", kind, Math.Max(1, minutes)),
                FlarePhase.Fading => $"{kind} fading, clear {SolClock(s, fl.EndSol)}",
                _ => string.Format(Inv, "{0}: {1} mSv an hour outside", kind, Msv(fl.NowMsvH)),
            };
            string who = coming > 0 ? $"{Plural(coming, "colonist")} on the way in" : outside.Count == 0 ? "everyone is in" : "";
            string what = bad + $"{SolClock(s, fl.StartSol)} to {SolClock(s, fl.EndSol)}, {HeldWords(s)}{(who.Length > 0 ? ", " + who : "")}. {FlareCover(s, fl)}";
            yield return new Need(title, what, Loud(fl.Phase == FlarePhase.Warned || outside.Count > 0), "crew", null) { Event = true };
            if (ordered.Count > 0)
                yield return new Need($"{Plural(ordered.Count, "colonist")} out in the flare on your order", $"{Names(ordered)}: up to {Msv(ordered.Max(c => c.FlareMsv) + left)} mSv if they stay out to the end",
                    Loud(true), "crew", null) { Verb = "Call them in", Press = "callin:" };
            foreach (var v in s.Vehicles)
                if (riders.FirstOrDefault(c => VehicleOf(s, c)?.Id == v.Id) is { } drv)
                    yield return new Need($"{v.Name} out in the flare", $"{drv.Name} at the wheel, {v.Status}: a rover's cabin stops little of it, up to {Msv(drv.FlareMsv + left)} mSv", Loud(true), "crew", null);
        }
        else if (s.Sol - fl.EndSol < NewsSols && s.Colonists.Any(c => c.Alive))
        {
            var dose = s.Colonists.Where(c => c.Alive).Select(c => c.FlareMsv).ToList();
            yield return new Need("Solar flare over", string.Format(Inv, "the crew took {0} to {1} mSv; the open ground {2}. A career's limit is {3:0}", Msv(dose.Min()), Msv(dose.Max()), Msv(fl.OpenMsv), data.Law("career_dose_limit_msv")),
                Tone.Notice, "crew", null) { Event = true, Key = OverKey };
        }
    }

    /// <summary>How bad it is for those inside, against what a day here gives them anyway: "About one extra day of Mars".</summary>
    static string FlareDays(ColonySnapshot s, FlareSnap fl, GameData data)
    {
        var homes = s.Buildings.Where(b => b.BedsTaken > 0 && b.DoseMsvYr > 0).ToList();
        double year = homes.Count > 0 ? homes.Average(b => b.DoseMsvYr) : s.Buildings.Max(b => b.OpenDoseMsvYr), day = year * s.SolS / data.Law("earth_year");
        double days = day > 0 ? CoverOf(s, fl, 0).Worst * fl.OpenMsv / day : 0;
        return days < 0.75 ? "Less than one extra day of Mars" : days < 1.5 ? "About one extra day of Mars" : string.Format(Inv, "About {0:0} extra days of Mars", days);
    }

    /// <summary>What work holds for the flare, and which rooms work on.</summary>
    static string HeldWords(ColonySnapshot s)
    {
        var rooms = s.Buildings.Where(b => b.Work == null && b.Indoor && b.OperateSeats > 0 && !b.Off).ToList();
        var on = rooms.Where(b => b.WorkInFlare == true).Select(b => Low(b.Name)).Distinct().ToList();
        string holds = rooms.Any(b => b.WorkInFlare == false) ? "work outside and behind thin walls holds" : "outside work holds";
        return on.Count == 0 ? holds : on.Count > 2 ? $"{holds}, {on.Count} covered rooms work on" : $"{holds}, the {string.Join(" and the ", on)} {(on.Count > 1 ? "work" : "works")} on";
    }

    const double NewsSols = 0.4; // how long the row that sums up an event stays (display only)

    /// <summary>What the crew's rooms let in, in a few words: "Bermed vault lets in 0.1%: about 0.00 mSv inside, 4.9 outside".</summary>
    static string FlareCover(ColonySnapshot s, FlareSnap fl)
    {
        if (fl.Rooms.Count == 0) return "";
        var best = fl.Rooms.OrderBy(r => r.Share).First();
        double worst = CoverOf(s, fl, 0).Worst;
        return string.Format(Inv, "Best cover: {0}, {1:0.#}% gets in. About {2} mSv for those inside, {3} outside", best.Name, best.Share * 100,
            worst * fl.OpenMsv - best.Share * fl.OpenMsv < 0.05 ? Msv(best.Share * fl.OpenMsv) : $"{Msv(best.Share * fl.OpenMsv)} to {Msv(worst * fl.OpenMsv)}", Msv(fl.OpenMsv));
    }

    /// <summary>The crew in the colony's rooms, best covered first: how many find a place that lets in no more than `good`, and the share the
    /// last of them gets.</summary>
    static (int Well, double Worst) CoverOf(ColonySnapshot s, FlareSnap fl, double good)
    {
        int left = s.Crew.Alive, well = 0; double worst = 1;
        foreach (var r in fl.Rooms.OrderBy(r => r.Share))
        {
            int n = Math.Min(left, r.Seats);
            if (n <= 0) continue;
            left -= n; worst = r.Share;
            if (r.Share <= good) well += n;
        }
        return (well, worst);
    }

    /// <summary>After the first flare: a shelter, while some of the crew have only thin walls to sit one out behind (a quiet notice).</summary>
    static (Need Row, Want? Save)? ShelterHint(ColonySnapshot s, GameData data, Dictionary<string, StoreSnap> st)
    {
        if (data.Events.Flares is not { } d || s.Flare is not { } fl) return null;
        var (well, worst) = CoverOf(s, fl, d.GoodShare);
        if (well >= s.Crew.Alive || s.Buildings.Any(b => b.Work is { Down: false } && UnderSoil(data, b.Kind))) return null;
        if (KindOffer(s, data, st, d.ShelterKinds) is not { } offer) return null;
        var row = offer.On(new Need("Thin walls against the next flare", string.Format(Inv, "{0} of {1} have only a room that lets in {2:0}% of one", s.Crew.Alive - well, s.Crew.Alive, worst * 100), Tone.Notice, "crew", null));
        if (offer.Press?.StartsWith("place:", StringComparison.Ordinal) == true) return (row, null);
        // to buy: a line of its own on what the money is for
        return d.ShelterKinds.Select(k => s.Earth?.Depot.FirstOrDefault(x => x.Item == "kit:" + k && x.Left > 0)).FirstOrDefault(x => x != null) is { } line
            && !s.Earth!.Drops.Any(x => !x.Down && x.Item == line.Item) ? (row, new Want("shelter", line, s.Sol)) : null;
    }

    /// <summary>With a flare on its way, or after the first: bags of regolith over the walls (upgrades.json covers), once a digger stands to fill them. The rooms the crew work in come first,
    /// the smallest before the bigger, for there the work then goes on; the homes while somebody has no good cover anywhere. One at a time, and never a building that is to grow a deck.</summary>
    static Want? BagsNeed(Look at)
    {
        var (s, data) = (at.S, at.Data);
        if (data.Events.Flares is not { } d || s.Flare is not { } fl || data.Upgrades.Values.FirstOrDefault(x => x.Covers != null) is not { } u) return null;
        if (s.Buildings.Any(b => data.Buildings[b.Kind].Fit?.Covers != null) || !s.Buildings.Any(b => b.Work == null && !b.Off && MadeKgS(b, u.Covers!.Resource) > 0)) return null;
        bool grows(string kind) => data.Buildings.Values.Any(x => x.Upgrades == kind && x.Fit == null);
        var taken = s.Buildings.Where(o => o.Work != null).Select(Spot).ToHashSet();
        var bare = s.Buildings.Where(b => b.Work == null && b.Hole == null && b.Room == null && Upgrading.Check(data, b.Kind, b.Fits, s.Upgrades, u) == FitWhy.Ok && !grows(b.Kind) && !taken.Contains(Spot(b)))
            .OrderBy(b => u.CostOn(b.Kind).TotalKg).ThenBy(b => b.Id, StringComparer.Ordinal).ToList();
        var host = bare.FirstOrDefault(b => b.WorkInFlare == false);
        if (host == null && CoverOf(s, fl, d.GoodShare).Well < s.Crew.Alive) host = bare.FirstOrDefault(b => b.Beds > 0);
        if (host == null) return null;
        string name = Low(host.Name), words = host.WorkInFlare != null ? u.Hale : u.HaleHome;
        return new Want("shelter", null, s.Sol)
        {
            Say = _ => One(new Need($"{u.Label} for the {name}", CoverWords(s, u, host.Kind, words.Replace("{building}", name)), Tone.Notice, "crew", null)
                { Verb = $"Fit it · {Mats(s, u.CostOn(host.Kind))}", Press = $"fit:{host.Id}:{u.Id}" }),
        };
    }

    /// <summary>A kind of room under soil: the cover that stops a flare.</summary>
    static bool UnderSoil(GameData data, string kind) => data.Buildings.TryGetValue(kind, out var k) && k.Parts.Any(p => p.Type == PartType.Shield && p.Get("cover_m", 0) > 0);

    /// <summary>The colonists out there on the player's order, for the "Call them in" button.</summary>
    public static IReadOnlyList<CrewMemberSnap> OutOnOrders(ColonySnapshot s) => s.Colonists.Where(c => c.Alive && c.Outside && c.HasOrder && c.Doing != CrewDoing.Driving).ToList();
}
