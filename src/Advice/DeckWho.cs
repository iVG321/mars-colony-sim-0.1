using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// People in trouble, by name: who, where they really are, why, and what comes of it if the player does nothing. One row for each kind of trouble,
/// the worst off first, and a click goes to them one after another (Need.Who). Red only when nothing gets them out of it by itself.
/// The words are data/hale.json people.
/// </summary>
public static partial class Deck
{
    static string FirstName(string name) => name.IndexOf(' ') is > 0 and var i ? name[..i] : name;

    /// <summary>What to call somebody: the first name, or the whole one while two here share it.</summary>
    static string Called(ColonySnapshot s, CrewMemberSnap c)
    {
        string first = FirstName(c.Name);
        foreach (var o in s.Colonists) if (o.Index != c.Index && o.Alive && FirstName(o.Name) == first) return c.Name;
        return first;
    }

    /// <summary>The room whose air somebody is in: where they stand, else their home (out in a suit, or on the road).</summary>
    static VolumeSnap? AirOfPerson(CrewMemberSnap c, Dictionary<string, VolumeSnap> rooms)
        => !c.Outside && rooms.TryGetValue(c.AtId, out var here) ? here : rooms.GetValueOrDefault(c.HomeId);

    static string Celsius(double k) => string.Format(Inv, "{0:0} °C", k - 273.15);
    static string HoursWords(double h) => h >= 48 ? Plural((int)Math.Round(h / 24.66), "sol") : h >= 1.5 ? $"{Math.Round(h).ToString("0", Inv)} hours" : h >= 0.9 ? "about an hour" : "less than an hour";

    static IEnumerable<Need> PeopleNeeds(ColonySnapshot s, ForecastSnapshot? f, GameData data)
    {
        var w = data.Hale.People;
        var crew = data.Crew;
        var cold = new List<(CrewMemberSnap C, VolumeSnap V, bool Out)>(); var hot = new List<(CrewMemberSnap C, VolumeSnap V, bool Out)>();
        var breath = new List<CrewMemberSnap>(); var thirst = new List<CrewMemberSnap>(); var hunger = new List<CrewMemberSnap>(); var tired = new List<CrewMemberSnap>();
        double coldHarm = crew.Need("cold_harm_k"), hotHarm = crew.Need("hot_harm_k"), leave = crew.Need("cold_leave_level");
        Dictionary<string, VolumeSnap>? rooms = null;
        foreach (var c in s.Colonists)
        {
            if (!c.Alive) continue;
            if (c.O2 < 0.5) breath.Add(c);
            if (c.Water < 0.5) thirst.Add(c);
            if (c.Food < 0.5) hunger.Add(c);
            if (c.WorkSpeed < 1 - 1e-9) tired.Add(c);
            if (c.Warm >= data.Hale.UnwellLevel) continue;
            rooms ??= s.Volumes.GroupBy(v => v.BuildingId).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            if (AirOfPerson(c, rooms) is not { } v) continue;
            // out of it and warming up: they need nobody. Somebody close to real harm is said till they are well over the line
            if (v.TempK >= coldHarm && v.TempK <= hotHarm) continue;
            bool canLeave = !c.HasOrder && !double.IsNaN(c.HomeK) && c.HomeId != v.BuildingId && c.HomeK >= coldHarm && c.HomeK <= hotHarm;
            (v.TempK < coldHarm ? cold : hot).Add((c, v, canLeave));
        }

        // {who}: the worst off, two by name, and from three on a count
        (string Title, List<string> Ids) Head(string key, IEnumerable<CrewMemberSnap> worst, string where)
        {
            var l = worst.ToList();
            string who = l.Count == 2 ? $"{Called(s, l[0])} and {Called(s, l[1])}" : Called(s, l[0]);
            return (Said(w[key + (l.Count == 1 ? "_one" : l.Count == 2 ? "_two" : "_many")], ("who", who), ("n", l.Count.ToString(Inv)), ("where", where)), l.Select(c => "crew:" + c.Index.ToString(Inv)).ToList());
        }
        Need Row(string key, IReadOnlyList<CrewMemberSnap> l, string where, string detail, Tone tone, string cell)
        {
            var (title, ids) = Head(key, l, where);
            return new Need(title, detail, tone, cell, null) { Who = ids, Verb = Said(w["show"], ("who", Called(s, l[0]))) };
        }
        string Place(VolumeSnap v) => Low(v.Name);
        string Where(IEnumerable<VolumeSnap> vs) => vs.Select(v => v.BuildingId).Distinct().Count() == 1 ? Said(w["in"], ("place", Place(vs.First()))) : "";

        foreach (var (key, l) in new[] { ("cold", cold), ("hot", hot) })
        {
            if (l.Count == 0) continue;
            l.Sort((a, b) => a.C.Warm != b.C.Warm ? a.C.Warm.CompareTo(b.C.Warm) : a.C.Index.CompareTo(b.C.Index));
            var (c, v, _) = l[0];
            bool red = l.Any(x => !x.Out || x.C.Warm < data.Hale.ChillRedLevel);
            var stuck = l.FirstOrDefault(x => !x.Out);
            string temp = Said(w["room_" + key], ("temp", Celsius(v.TempK)), ("place", Place(v))) + (key == "cold" ? Heater(s, v, w) : "");
            // somebody the player told to be there, or with nowhere better to go
            string then;
            if (stuck.C is { } q)
            {
                double past = stuck.V.TempK < coldHarm ? coldHarm - stuck.V.TempK : stuck.V.TempK - hotHarm;
                double h = q.Warm * crew.Need("temp_empty_s") * crew.Need("temp_band_k") / Math.Max(0.1, past) / 3600;
                bool better = rooms!.Values.Any(r => r.TempK >= coldHarm && r.TempK <= hotHarm);   // a good room stands, and it is not where they sleep
                then = (q.HasOrder && q.HomeId != stuck.V.BuildingId ? w["on_order"] : better ? w["own_bed"] : w[key == "cold" ? "nowhere" : "nowhere_hot"]) + ". " + Said(w["hours_left"], ("hours", HoursWords(h)));
            }
            else then = w["goes_home"];
            bool dark = key == "cold" && Unheated(v);
            yield return Row(key, l.Select(x => x.C).ToList(), Where(l.Select(x => x.V)), $"{temp}. {then}", red ? Tone.Critical : Tone.Warning, "temp") with
                { Of = dark ? "power" : l.All(x => x.V.BuildingId == v.BuildingId) ? "room:" + v.BuildingId : null, As = "chilled", N = l.Count, Now = red };
        }

        if (breath.Count > 0)
        {
            breath.Sort((a, b) => a.O2.CompareTo(b.O2));
            double thin = crew.Need("hypoxia_kpa"), co2Max = crew.Need("co2_danger_kpa");
            var b0 = s.Buildings.FirstOrDefault(b => b.Id == breath[0].AtId);
            var air = s.Air.Where(a => a.VolumeM3 > 0).OrderBy(a => a.O2Kpa).FirstOrDefault();
            string place = b0 is { Indoor: true } ? Low(b0.Name) : "base";
            bool low = air != null && air.O2Kpa < thin, foul = air != null && air.Co2Kpa > co2Max;
            string why = low ? Said(w["air_thin"], ("place", place), ("o2", air!.O2Kpa.ToString("0.0", Inv)), ("line", thin.ToString("0", Inv)))
                : foul ? Said(w["air_co2"], ("place", place), ("co2", air!.Co2Kpa.ToString("0.0", Inv)), ("line", co2Max.ToString("0", Inv))) : w["air_better"];
            string where = b0 is { Indoor: true } && breath.All(c => c.AtId == breath[0].AtId) ? Said(w["in"], ("place", place)) : "";
            yield return Row("breath", breath, where, why, low || foul ? Tone.Critical : Tone.Warning, "o2") with { Now = low || foul };
        }
        foreach (var (key, l, res, cell, empty) in new[] { ("thirst", thirst, "water_clean", "water", "water_empty_s"), ("hunger", hunger, "food", "food", "food_empty_s") })
        {
            if (l.Count == 0) continue;
            double Level(CrewMemberSnap c) => key == "thirst" ? c.Water : c.Food;
            l.Sort((a, b) => Level(a).CompareTo(Level(b)));
            double kg = s.Stores.Where(x => x.Resource == res).Sum(x => x.Level);
            bool dry = kg < l.Count * 0.1;
            string what = Why.Res(s.Labels, res), left = HoursWords(Level(l[0]) * crew.Need(empty) / 3600);
            yield return Row(key, l, "", dry ? Said(w["tank_dry"], ("what", what)) + ". " + Said(w["days_left"], ("days", left)) : Said(w["tank_left"], ("what", string.Format(Inv, "{0:0} kg of {1}", kg, what))),
                dry && Level(l[0]) < 0.25 ? Tone.Critical : Tone.Warning, cell);
        }
        // skeleton: too long outside yesterday. The player chose it, so it is a quiet row and never the trouble on the card
        var pays = tired.Where(c => c.OutsidePay > 0.5).ToList();
        if (pays.Count > 0 && pays.Min(c => c.WorkSpeed) < 0.95 && !pays.Any(c => HoursUp(c) || c.Rested < WarnRested))   // then HALE-9 has said it already, with names (DeckCarry.cs)
            yield return Row("pays", pays, "", string.Format(Inv, "Too long in a suit. They work at {0:0}% speed. Sleep, a shower, a real bed.", pays.Min(c => c.WorkSpeed) * 100), Tone.Notice, "crew") with { As = "tired", N = pays.Count };
        tired.RemoveAll(c => c.OutsidePay > 0.5);
        if (tired.Count > 0 && tired.Min(c => c.WorkSpeed) < 0.95)   // "worn out" at 99% speed is no news
        {
            tired.Sort((a, b) => a.WorkSpeed.CompareTo(b.WorkSpeed));
            int floor = tired.Count(c => !c.HasBed);
            bool bunk = floor * 2 > tired.Count, dark = !bunk && f is { NearShortNights: > 0 };
            yield return Row("tired", tired, "", Said(w[bunk || dark ? "slow_stays" : "slow"], ("pct", (tired[0].WorkSpeed * 100).ToString("0", Inv)), ("why", w[bunk ? "no_bunk" : dark ? "dark_bunk" : "catching_up"])),
                tired[0].WorkSpeed < 0.8 ? Tone.Warning : Tone.Notice, "crew") with { Of = dark ? "power" : null, As = "tired", N = tired.Count };
        }
    }

    /// <summary>Its heater gets less than it asks: that is the power's trouble, not the room's.</summary>
    static bool Unheated(VolumeSnap v) => v.HeaterLsW + v.HeaterComfortW < (v.HeaterLsAskW + v.HeaterComfortAskW) * 0.999 - 1;

    /// <summary>Why a room is cold, as the end of the sentence that says how cold.</summary>
    static string Heater(ColonySnapshot s, VolumeSnap v, IReadOnlyDictionary<string, string> w)
    {
        var b = s.Buildings.FirstOrDefault(x => x.Id == v.BuildingId);
        if (b is { Off: true } or { ShutDown: true }) return w["heater_off"];
        if (b != null && b.Wear.Any(x => x.Broken && x.Part.Contains("eater", StringComparison.Ordinal))) return w["heater_broken"];
        if (Unheated(v)) return w["heater_dark"];
        return v.WarmInH is > 0 and var h ? Said(w["heater_soon"], ("hours", HoursWords(h))) : v.HeaterLsW + v.HeaterComfortW + v.PipeW + v.MachinesW + v.CrewW <= v.WallsW + v.RadiatorW ? w["heater_small"] : "";
    }
}
