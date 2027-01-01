using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>One way to take a building apart: its name, what comes back and what it costs (rows), the button and the press it sends
/// ("strip:BUILDING", "keep:BUILDING").</summary>
public sealed record DismantleChoice(string Head, string Blurb, IReadOnlyList<DeckRow> Rows, string Verb, string Press);

/// <summary>The card before a building is taken apart: a lead line, the ways to do it, and what the colony does without it.</summary>
public sealed record DismantleOffer(string Title, string Lead, IReadOnlyList<DismantleChoice> Choices, string After, Tone Tone);

/// <summary>Taking old buildings apart in words (data/salvage.json; the sums are Data/Salvage.cs, the sim's own), and HALE-9's word when one is outgrown.</summary>
public static partial class Deck
{
    static string Tidy(double kg) => kg.ToString(kg < 10 ? "0.#" : "#,0", Inv) + " kg";

    /// <summary>What the crew would get for b now.</summary>
    static Dismantled BackFrom(GameData data, BuildingSnap b, bool strip)
        => SalvageDef.Of(data, b.Kind, b.Fits, b.PipeKm, strip, b.Wear.Select(w => (w.SparesKg, w.Condition)));

    /// <summary>Room in the stores of a material that stay when b is gone (kg), and what b itself holds of it, which has to go there too.</summary>
    static (double Room, double Held) RoomFor(ColonySnapshot s, string res, BuildingSnap b)
    {
        double held = b.Stores.Where(x => x.Resource == res).Sum(x => x.Level);
        double room = s.Stores.Where(x => x.Resource == res).Sum(x => x.Capacity - x.Level) - b.Stores.Where(x => x.Resource == res).Sum(x => x.Capacity - x.Level);
        return (Math.Max(0, room), held);
    }

    /// <summary>Why building b cannot be taken apart now, or null: go ahead.</summary>
    public static string? DismantleNo(ColonySnapshot s, BuildingSnap b) => b.Work != null ? "The crew are at it already"
        : b.Room is { Then: not ComingApart.No } ? "On its way: it is emptied first"
        : b.Dismantle switch
        {
            DismantleWhy.NotBuilt => "It came down with the first ship and stays where it is",
            DismantleWhy.Airlock => "An airlock stays: it is somebody's way back in",
            DismantleWhy.LastRoom => "The Main Hab stays: it is the last safe room, whatever else happens",
            DismantleWhy.WayThrough => "It is the only way to another room. Take that one apart first, or join it up some other way",
            _ => b.Hole != null ? "There is a hole in it: mend it first"
                : b.HomeBunksLacking > 0 ? $"{Plural(b.HomeBunksLacking, "colonist")} who sleep{(b.HomeBunksLacking == 1 ? "s" : "")} here would find no free bunk elsewhere"
                : s.Buildings.Any(o => o.Work != null && o.Id != b.Id && Math.Abs(o.X - b.X) < 0.01 && Math.Abs(o.Y - b.Y) < 0.01) ? "The crew are fitting something to it: call that off first" : null,
        };

    /// <summary>The key on a building's card: its hover, and whether it can be pressed.</summary>
    public static (string Tip, bool Can) DismantleLever(ColonySnapshot s, BuildingSnap b, GameData? data = null)
        => DismantleNo(s, b) is { } no ? (no, false) : data != null && data.Buildings[b.Kind].Marked ? ("Clear the spot. What lies on it goes wherever else there is room for it", true) : ((data != null && data.Buildings[b.Kind].Moves ? "Move it to another spot, keep its kit" : "Keep its kit") + " to build it again elsewhere, or strip it for material and spares. You see what comes back before you say yes", true);

    static DeckRow BackRow(ColonySnapshot s, GameData data, BuildingSnap b, string res, double kg)
    {
        if (data.Resources[res].IsKit) return new DeckRow($"Its {data.Buildings[res["kit_".Length..]].KitWord}, whole", Tidy(kg), Tone.Good, "In its crate on the cargo pad, ready to be built again");
        var (room, held) = RoomFor(s, res, b);
        double free = Math.Max(0, room - held);
        string name = data.Resources[res].Name;
        if (data.Salvage.Dirt.Contains(res)) return new DeckRow(name, Tidy(kg), Tone.Calm, "Dug up here, and there is plenty more. What does not fit in the store is tipped beside it");
        return kg > free + 0.5
            ? new DeckRow(name, $"{Tidy(kg)}, room for {Tidy(free)}", Tone.Warning, $"There is no room for the rest in the {Why.StoreName(s.Labels, res)}: it is lost")
            : new DeckRow(name, Tidy(kg), Tone.Good, $"To the {Why.StoreName(s.Labels, res)}");
    }

    /// <summary>The card: keep the kit or strip it, side by side. Without: the colony without it, run ahead (null: still running).</summary>
    public static DismantleOffer Dismantle(ColonySnapshot s, GameData data, BuildingSnap b, ForecastSnapshot? now, ForecastSnapshot? without)
    {
        var def = data.Buildings[b.Kind];
        double hours = def.Cost.CrewHours + (def.Cost.DigM3 > 0 ? def.Cost.DigM3 / data.Crew.Need("dig_m3_per_crew_h") : 0);
        bool kit = SalvageDef.HasKit(data, b.Kind);
        DismantleChoice Way(bool strip)
        {
            var y = BackFrom(data, b, strip);
            var rows = y.Back.OrderByDescending(x => data.Resources[x.Key].IsKit).ThenBy(x => data.Salvage.Dirt.Contains(x.Key)).ThenByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => BackRow(s, data, b, x.Key, x.Value)).ToList();
            if (b.Soil is { Kg: >= 0.5 } soil) rows.Add(BackRow(s, data, b, "compost", soil.Kg) with { Tip = "The good of its soil, back on the compost heap for the next greenhouse. With no room there it is lost" });
            if (strip)
            {
                double full = SalvageDef.Of(data, b.Kind, b.Fits, b.PipeKm, true, b.Wear.Select(w => (w.SparesKg, 1.0))).Back.GetValueOrDefault("spares") - y.Back.GetValueOrDefault("spares");
                if (full >= 1) rows.Add(new DeckRow("Worn out", Tidy(full) + " fewer spares", Tone.Notice, "Its working parts have run part of their life. A newer one gives more"));
                rows.Add(new DeckRow("Junk", Tidy(y.JunkKg), Tone.Calm, "Wiring, foam, membranes, cells: nothing here can use them again"));
            }
            rows.Add(new DeckRow("Work", string.Format(Inv, "{0:0} crew-hours", hours * (strip ? data.Salvage.WorkShare : data.Spine.TeardownShare)), Tone.Calm, "Suited crew, up to as many as build it"));
            return !kit ? new("Take it apart", "Made on Mars: all of it goes back to the stores.", rows, "Take it apart", "keep:" + b.Id)
                : strip ? new("Strip it", "Cut up for material and spares. The kit is gone for good.", rows, "Strip it", "strip:" + b.Id)
                : new("Keep the kit", "Back in its crate, to build again somewhere else.", rows, "Pack it up", "keep:" + b.Id);
        }
        DismantleChoice Move() => new("Move it", "Packed up here, set up again where you say.", new[] { new DeckRow("Work", string.Format(Inv, "{0:0} + {1:0} crew-hours", hours * data.Spine.TeardownShare, hours), Tone.Calm, "Taking it down, and putting it up again"),
            new DeckRow("Stands still", "about a sol", Tone.Calm, "From the first bolt till it digs again. Far spots get their crates by rover") }, "Pick the new spot", "move:" + b.Id);
        var lead = new List<string>();
        if (b.Indoor) lead.Add(b.Room?.Stage == RoomStage.Closed ? "It is empty and closed up, so the crew can start at once." : "First everyone moves out and its air goes back to the tanks. That takes some hours. Open it up again to call it off.");
        else if (def.Special?.Brings is { } kind && s.Vehicles.FirstOrDefault(x => x.HomePad == b.Id && x.Kind == kind) is { } v)
            lead.Add($"{v.Name} came with it and goes with it: back in the crate, or cut up too.");
        var (tone, after) = (Tone.Calm, "");
        if (!b.Off && b.Room is not { Stage: RoomStage.Closed })
        {
            var (_, body, t) = PowerLoss(s, b, takeDown: true, now, without);
            (tone, after) = (t, body);
        }
        // what it holds that no other store has room for
        foreach (var x in b.Stores.Where(x => x.Level > 0.5 && data.Resources[x.Resource].Kind == ResourceKind.Mass))
            if (x.Level - RoomFor(s, x.Resource, b).Room is var lost and > 0.5)
            { after = $"It holds {Tidy(x.Level)} of {Why.Res(s.Labels, x.Resource)}, and {Tidy(lost)} of that has nowhere to go.\n" + after; if (tone < Tone.Warning) tone = Tone.Warning; }
        return new DismantleOffer($"Dismantle {b.Name}?", string.Join(" ", lead), kit ? def.Moves ? new[] { Move(), Way(false), Way(true) } : new[] { Way(false), Way(true) } : new[] { Way(false) }, after, tone);
    }

    /// <summary>The kind in the hand when this machine is moved: a drill goes back to being a digger wherever there is no ice.</summary>
    public static string MovesAs(GameData data, string kind) => data.Buildings[kind].KitOf ?? kind;
    /// <summary>"digger", "ice drill".</summary>
    public static string Short(BuildingSnap b) => Low(b.Name).Replace("regolith ", "");
    /// <summary>What was said when the player moved one.</summary>
    public static string MoveToast(GameData data, BuildingSnap from, string to) => $"They pack the {Short(from)} up and set it up again" + (to == "ice_drill" && from.Kind != to ? ", with the drill on" : "") + ": about a sol";

    /// <summary>What was said when a move went to another spot, or was called off.</summary>
    public static string ResiteToast(BuildingSnap site) => $"The {Short(site)} goes there instead";
    public static string MoveOffToast(ColonySnapshot s, BuildingSnap site) => s.Buildings.FirstOrDefault(b => b.Id == site.Work?.MoveFrom) is { Work.Down: true } old
        ? $"Move called off: the {Short(old)} stays where it is" : $"Move called off. The {Short(site)} is in its crates, free for another spot";

    /// <summary>The key on a building coming down.</summary>
    public static string KeepTip(GameData data, BuildingSnap b) => b.Work?.MoveTo != null ? "Call the move off: it stays here, and the site at the new spot goes" : data.Buildings[b.Kind].Pressurised
        ? "Call the work off: it stays, and fills with air again before anyone goes in" : "Call the work off: it stays, with what is in it";

    /// <summary>What was said when a site, or the work on a building coming down, was called off.</summary>
    public static string CancelToast(ColonySnapshot s, GameData data, string id)
        => s.Buildings.FirstOrDefault(x => x.Id == id) is { Work.Down: true } b ? (data.Buildings[b.Kind].Fit != null ? "Called off; it stays fitted" : $"Called off; the {Low(b.Name)} stays") : "Called off; its parts go back to the stores";

    /// <summary>What was said when the player pressed one of its buttons.</summary>
    public static string DismantleToast(BuildingSnap b, bool strip) => $"{b.Name}: " + (b.Indoor && b.Room?.Stage != RoomStage.Closed ? "everyone out and the air back to the tanks, then the crew " : "the crew ")
        + (strip ? "strip it" : "take it apart");

    /// <summary>The site's rows for what a building coming down will give.</summary>
    static IEnumerable<DeckRow> BackRows(ColonySnapshot s, WorkSnap w)
        => w.Back == null ? Array.Empty<DeckRow>() : w.Back.Back.OrderByDescending(x => x.Value).Select(x => new DeckRow(x.Key.StartsWith("kit_", StringComparison.Ordinal) ? "Its kit" : Cap(Why.Res(s.Labels, x.Key)), Tidy(x.Value), Tone.Good, "Comes back when the crew are done"));

    // ---- outgrown -----------------------------------------------------------------------------------------------------------------

    /// <summary>How much of a resource a building deals with flat out (kg/s): CO2 scrubbed, dirty water cleaned, anything else made.</summary>
    /// <param name="from">Only what is made out of this counts (scrap melted back into steel is no new steel); null: all of it.</param>
    static double DoesKgS(BuildingSnap b, string res, string? from = null) => res is "o2" or "co2" or Dirty ? AirOf(b, res)
        : from == null ? MadeKgS(b, res) : b.Parts.Sum(p => p.In.Any(x => x.Item1 == from) ? p.Out.Sum(o => o.Item1 == res ? o.Item2 : 0) : 0);

    /// <summary>An old building that something much bigger has made pointless (salvage.json outgrown), worth its steel and not missed by anyone: one at a time,
    /// and none while the crew are taking something down.</summary>
    static Need? Outgrown(Look at)
    {
        var (s, data) = (at.S, at.Data);
        var rules = data.Salvage;
        // by kind: at 1000 colonists dozens of the same small machine stand, and one answer does for all of them
        var kinds = new Dictionary<string, List<BuildingSnap>>(StringComparer.Ordinal);
        foreach (var b in s.Buildings)
        {
            if (b.Work is { Down: true } || b.Room is { Then: not ComingApart.No }) return null;
            if (b.Work != null) continue;
            if (!kinds.TryGetValue(b.Kind, out var of)) kinds[b.Kind] = of = new List<BuildingSnap>();
            of.Add(b);
        }
        foreach (var row in rules.Outgrown)
        {
            List<(BuildingSnap One, int Count)>? makers = null;   // the kinds that do this work: one that runs, and how many do
            foreach (var kind in row.Old)
            {
                if (!kinds.TryGetValue(kind, out var olds)) continue;
                makers ??= kinds.Values.Where(of => row.Makes.All(r => DoesKgS(of[0], r, row.From) > 0)).Select(of => of.Where(b => !b.Off && !b.Wear.Any(w => w.Broken)).ToList()).Where(of => of.Count > 0).Select(of => (of[0], of.Count)).ToList();
                var one = olds[0];
                var big = makers.Where(x => row.Makes.All(r => DoesKgS(x.One, r, row.From) >= rules.OutgrownTimes * DoesKgS(one, r, row.From)) && x.One.Kind != kind).Select(x => x.One).MaxBy(b => DoesKgS(b, row.Makes[0], row.From));
                int others = makers.Sum(x => x.Count) - 1 - (makers.Any(x => x.One.Kind == kind) ? 1 : 0);   // besides the big one and the one that goes
                if (big == null || others < row.Keep || row.Makes.Any(r => !Carries(at, r, one))) continue;
                // the most worn first
                var old = olds.OrderBy(b => b.Wear.Count > 0 ? b.Wear.Min(w => w.Condition) : 1).ThenBy(b => b.Id, StringComparer.Ordinal).FirstOrDefault(b => DismantleNo(s, b) == null);
                if (old != null && Worth(s, data, old) is { } get) return Row(old, big, row.Hale, get);
            }
        }
        // homes nobody sleeps in, beside a much bigger one, with bunks enough for the next ships
        if (s.Earth is { } e)
        {
            var biggest = s.Buildings.Where(o => o.Work == null && !o.Off && o.Beds > 0).MaxBy(o => o.Beds);
            int next = e.Ships.Where(x => x.State == ShipState.Parked || x.State == ShipState.Flying && x.LandSol - s.Sol <= data.Hints.HomeSavingSols).Sum(x => x.Seats);
            foreach (var b in s.Buildings)
                if (b.Work == null && b.BedsTaken == 0 && data.Buildings[b.Kind].IsHome && (b.Room is { Stage: RoomStage.Closed } || b.ShutDown) && e.BunksFree >= next
                    && biggest is { } big && big.Beds >= rules.OutgrownTimes * BedsOf(data, b.Kind) && DismantleNo(s, b) == null && Worth(s, data, b) is { } get)
                    return Row(b, big, rules.HomesHale, get);
        }
        return null;

        Need Row(BuildingSnap b, BuildingSnap big, string hale, string get) => new($"{b.Name} is outgrown",
            hale.Replace("{building}", Low(b.Name)).Replace("{big}", Low(big.Name)) + $" Stripped, it gives {get}.", Tone.Notice, "industry", null) { Verb = "Dismantle it", Press = "dismantle:" + b.Id };
    }

    static double BedsOf(GameData data, string kind) => data.Buildings[kind].Parts.Where(p => p.Serves == "sleep").Sum(p => p.Get("seats", 0));

    /// <summary>Do the others carry everyone here and on the way without it? Only the air and the water can kill.</summary>
    static bool Carries(Look at, string res, BuildingSnap without)
    {
        if (res is not ("o2" or "co2" or Dirty)) return true;
        var (s, data) = (at.S, at.Data);
        int more = s.Earth?.Ships.Where(x => x.State != ShipState.Down && x.LandSol - s.Sol <= data.Hints.AirLeadSols).Sum(x => x.Seats) ?? 0;
        double heads = (s.Crew.Alive + more) * (1 + data.Hints.AirSpareShare);
        return AirMadeKgS(s, res, without) >= AirNeedKgS(data, res, heads) + (res == Dirty ? heads * WashKgS(s, data) : 0);
    }

    /// <summary>What stripping it gives in words, if it is worth the trouble and there is room for it; else null.</summary>
    static string? Worth(ColonySnapshot s, GameData data, BuildingSnap b)
    {
        var back = BackFrom(data, b, strip: true).Back.Where(x => data.Salvage.OutgrownWorth.Contains(x.Key)).ToList();
        var fits = back.Select(x => (x.Key, Kg: Math.Min(x.Value, RoomFor(s, x.Key, b) is var (room, held) ? Math.Max(0, room - held) : 0))).Where(x => x.Kg >= 1).OrderByDescending(x => x.Kg).ToList();
        return fits.Sum(x => x.Kg) < data.Salvage.OutgrownFromKg ? null : string.Join(" and ", fits.Select(x => $"{Tidy(x.Kg)} of {Why.Res(s.Labels, x.Key)}"));
    }
}
