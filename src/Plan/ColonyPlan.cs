using System.Reflection;
using MarsColony.Data;

namespace MarsColony.Plan;

public abstract record Order;
/// <summary>Move a building's bumpable parts by Delta bands in the band order: -1 is one band up (higher priority),
/// +1 one band down. Life support never moves.</summary>
public sealed record BumpOrder(string BuildingId, int Delta) : Order;
/// <summary>Switch a building off (On = false) or back on. Off: it asks for nothing and makes nothing. Not a cut: the player's intent.</summary>
public sealed record SwitchOrder(string BuildingId, bool On) : Order;
/// <summary>"Build first": this site goes to the front of the building queue, before any other marked so earlier. On = false puts it back in its place.
/// Orders among the sites only: what it gets (power, a short material) is still the solver's by band.</summary>
public sealed record BuildFirstOrder(string BuildingId, bool On) : Order;
/// <summary>A suited trip out and back through an airlock: two lock cycles.</summary>
public sealed record EvaOrder(string AirlockId) : Order;
/// <summary>Stake out a site for a building of Kind, centred at (X, Y) metres, turned Rot degrees clockwise. The crew carry its kit from the
/// cargo pad and build it. Refused (dropped) where the clearance rule says no.</summary>
public sealed record PlaceOrder(string Kind, double X, double Y, double Rot) : Order;
/// <summary>Pack up the machine BuildingId and set it up again at (X, Y): a site there, and the old one coming down for its crate. The two know each other (Sim/Move.cs): the site called off
/// while the old one still stands, and it stays where it was. BuildingId may also be the site of such a move that nobody has begun: the move goes to another spot.</summary>
public sealed record MoveOrder(string BuildingId, string Kind, double X, double Y, double Rot) : Order;
/// <summary>Take a site away before it stands: its kit goes back to the pad.</summary>
public sealed record CancelOrder(string BuildingId) : Order;
/// <summary>Take a standing building apart (data/salvage.json): Strip cuts the kit up for material and spares, else it goes back in its crate. A room is emptied and closed up first: the order
/// then waits in the plan (Waiting) until it is, and opening the room up again calls it off.</summary>
public sealed record DismantleOrder(string BuildingId, bool Strip, bool Waiting = false) : Order;
/// <summary>Fit an upgrade (data/upgrades.json) to a standing building, or (On false) take it out again: the crew carry its parts over and work at it. One for a
/// whole kind is fitted at any building of the kind, once, and stays.</summary>
public sealed record FitOrder(string BuildingId, string Upgrade, bool On) : Order;
/// <summary>Add Delta of a catalogue item to the next launch window's manifest (negative takes it off): Mission Support pays its price,
/// or gets it back. Only what the account holds is taken.</summary>
public sealed record ManifestOrder(string Item, int Delta) : Order;
/// <summary>Buy one drop capsule of a depot line (data/earth.json depot): Mission Support pays its price now, the depot's stock falls by
/// one, the capsule lands on the cargo pad drop_sols later. Refused (nothing happens) if the account or the depot cannot.</summary>
public sealed record DepotOrder(string Item) : Order;
/// <summary>Take back the newest drop of a line that can still be taken back (earth.json take_back_h): its price and the depot's stock as before.</summary>
public sealed record DepotBackOrder(string Item) : Order;
/// <summary>Colonist's priority for one kind of work (Data.WorkKind.Names: build, haul, operate, repair, dig): 1 first, 2 normal, 3 last,
/// 0 never. A standing choice, like a bump: they take the work of their best level first, by band within it.</summary>
public sealed record PriorityOrder(int Colonist, string Work, int Level) : Order;
/// <summary>"Do this now": Colonist goes to BuildingId and does the one job there (builds a site, carries a load for it from the pad,
/// runs a plant, repairs, tends), or just goes there if it has none; then back to their own day. The solver still decides what they get.</summary>
public sealed record CrewOrder(int Colonist, string BuildingId, double AtS = double.NaN) : Order;
/// <summary>Go inside and rest: Colonist puts down their job and rests at home for a while (crew.json rest_order_h).</summary>
public sealed record RestOrder(int Colonist, double AtS = double.NaN) : Order;
/// <summary>"Go here": Colonist walks (suited, through the airlock) to the ground spot (X, Y) metres, stays a while, then back to their day.</summary>
public sealed record GoOrder(int Colonist, double X, double Y, double AtS = double.NaN) : Order;
/// <summary>Stop what Colonist is doing, an order or work they picked themselves: they put it down, go back to their own day and leave that job till they have slept.</summary>
public sealed record StopOrder(int Colonist, double AtS = double.NaN) : Order;
/// <summary>Skeleton: go on outside past their hours today (a colonist's index, -1 for everybody). They pay for it tomorrow.</summary>
public sealed record PushOrder(int Colonist) : Order;
/// <summary>Skeleton: Colonist has the rest of the day off (till they get up next), or comes back to work. Any other order to them ends it.</summary>
public sealed record DayOffOrder(int Colonist, bool On) : Order;
/// <summary>Skeleton 18b: people go and drill holes in the ice of Deposit as soon as they can: once, or (Keep) again and again till it is proved. On = false calls it off.</summary>
/// Sand: the other hunt, for black sand in a dark patch; the two stand side by side.
public sealed record IceHuntOrder(int Deposit, bool Keep, bool On) : Order { public bool Sand { get; init; } }
/// <summary>Skeleton 18b: the next holes in the ice of Deposit go round this spot.</summary>
public sealed record IceAimOrder(int Deposit, double X, double Y) : Order { public bool Sand { get; init; } }
/// <summary>The power switch of the whole base (data/spine.json battery.modes): saving, auto or push.</summary>
public sealed record PowerModeOrder(string Mode) : Order;
/// <summary>Call the panel cleaning off: whoever is at it stops, and nobody takes it up by themselves till they have slept.</summary>
public sealed record StopCleaningOrder : Order;
// AtS on the four crew orders above: the sim time on the colonist's walk the player saw them at when they gave it (the view's clock for them).
// The order is taken at that moment, their walk cut where they were drawn. NaN: taken at their next think.
/// <summary>The player gives a colonist a plant's seat to keep (they work it every day, breaking for meals and bed); "" takes it away.
/// It stands in the plan until changed; a Stop order ends it too.</summary>
public sealed record SeatOrder(int Colonist, string BuildingId) : Order;
/// <summary>The player gives a colonist a place on a building site (or on one coming down): until the work is done they carry for it and build
/// on it by turns, breaking for meals and bed. The same standing place as a plant's seat, so nobody holds two; "" takes it away.</summary>
public sealed record SiteSeatOrder(int Colonist, string BuildingId) : Order;
/// <summary>How many work at a building: Count, or -1 for auto (crew come by themselves). The colony picks who; anyone the player named for it
/// (SeatOrder) counts, and under their number the last named are let go.</summary>
public sealed record StaffOrder(string BuildingId, int Count) : Order;
/// <summary>A night shift at a plant: as many again as its worker number (on auto: a full crew) work it while the others sleep.</summary>
public sealed record NightOrder(string BuildingId, bool On) : Order;
/// <summary>Close a room up (everyone out, air back in the tanks, cold) or open it again.</summary>
public sealed record StoreRoomOrder(string BuildingId, bool Close) : Order;
/// <summary>The player has read a result of the lab's (TechSnap.News Key): it need not be told again.</summary>
public sealed record HeardOrder(string Key) : Order;
/// <summary>How generously the colony lives: What is "water" or "food", Level 0 sparing, 1 normal, 2 generous.</summary>
public sealed record StandardOrder(string What, int Level) : Order;
/// <summary>How much of an item the colony keeps in stock (spine.json store_targets keep), everywhere it is made: Kg, or under 0 for the level data gives a crew this size.</summary>
public sealed record KeepOrder(string Resource, double Kg) : Order;
/// <summary>Make this item before the others: its plant's other work waits while it is short, and it is the first somebody is sent to make. The last one marked goes first.</summary>
public sealed record MakeFirstOrder(string Resource, bool On) : Order;
/// <summary>A drawn survey route for a vehicle: it drives the points in order (a colonist who does "drive" work takes its seat first), its
/// radar mapping a strip either side, then comes home to a pad. Route = the points as "x,y;x,y;..." metres (orders hold plain values only).</summary>
public sealed record VehicleRouteOrder(string VehicleId, string Route) : Order
{
    public static string Encode(IEnumerable<(double X, double Y)> points)
        => string.Join(";", points.Select(p => p.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," + p.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
    public static List<(double X, double Y)> Points(string route)
    {
        var list = new List<(double, double)>();
        foreach (var part in route.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var xy = part.Split(',');
            if (xy.Length == 2 && double.TryParse(xy[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double x)
                && double.TryParse(xy[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double y)) list.Add((x, y));
        }
        return list;
    }
}
/// <summary>The trip VehicleId was just given waits for first light (given with some daylight left, but not enough for it). One given in the dark waits by itself.</summary>
public sealed record VehicleMorningOrder(string VehicleId) : Order;
/// <summary>Right click with a vehicle selected: it drives to the spot (X, Y) metres and waits there with its driver; home at their bedtime.</summary>
public sealed record VehicleGoOrder(string VehicleId, double X, double Y) : Order;
/// <summary>Keep surveying, on or off: while it is on, a vehicle with a ground radar standing at home with nothing to do goes round the next orbital
/// hint by itself. It stands in the plan as a standing order looked at every EverySols; off takes it away.</summary>
public sealed record KeepSurveyOrder(string VehicleId, bool On, double EverySols) : Order
{
    public static KeepSurveyOrder For(MarsColony.Data.GameData data, string vehicleId, bool on, double solS) => new(vehicleId, on, data.VehicleRules!.Need("survey_look_h") * 3600 / solS);
}
/// <summary>The standing order's call (never given by hand, never waiting in the plan): vehicle VehicleId goes on its next survey if it is free.</summary>
public sealed record SurveyDueOrder(string VehicleId) : Order;
/// <summary>The vehicle comes home now (its own pad, else a free one, else it parks beside them).</summary>
public sealed record VehicleHomeOrder(string VehicleId) : Order;
/// <summary>The science lab's job (one at a time for the colony): "node:&lt;id&gt;" researches a tech map node, "exp:&lt;id&gt;" runs an experiment,
/// "" cancels the running job. Refused (the lab's note says why) when it cannot start.</summary>
public sealed record LabOrder(string Job) : Order
{
    /// <summary>Who goes out for what the experiment wants from outside (a colonist's index), -1: whoever is free.</summary>
    public int Who { get; init; } = -1;
    /// <summary>A button's word for it: "exp:E-1", or "exp:E-1@3" with who goes.</summary>
    public static LabOrder Read(string press) => press.IndexOf('@') is var at and > 0 && int.TryParse(press.AsSpan(at + 1), out int who) ? new LabOrder(press[..at]) { Who = who } : new LabOrder(press);
}
/// <summary>Earth's word: what a forecast on a copy of the colony says (the host runs it), taken at the sim time AtS and in the plan until then.</summary>
public abstract record VerdictOrder(double AtS) : Order;
/// <summary>Earth's word on booking Seats crew seats: the copy had them here. Why is its line.</summary>
public sealed record SeatVerdictOrder(int Seats, bool Ok, string Why, double AtS) : VerdictOrder(AtS);
/// <summary>Earth's word on landing a crew ship: the copy had its crew landed. The ship lands or parks on it.</summary>
public sealed record LandVerdictOrder(int Ship, bool Ok, string Why, double AtS) : VerdictOrder(AtS);
/// <summary>Whether the colony could keep one more child: the copy had them, and every baby on the way, in it.</summary>
public sealed record BirthVerdictOrder(bool Ok, string Why, double AtS) : VerdictOrder(AtS);

/// <summary>A tool of the runner and the dev start, not a move of the player's: the next event of Kind ("storm", "flare", "puncture") comes
/// InSols from now, with its own numbers and its own warning (cut short if InSols is under it).</summary>
public sealed record TroubleOrder(string Kind, double InSols) : Order;

/// <summary>
/// The player's intent: standing bumps and switches, orders not yet taken by the sim, and standing orders on a timer
/// (the scenario's script: an EVA every few sols). Nothing else lives here.
/// </summary>
public sealed class ColonyPlan
{
    readonly Dictionary<string, int> _bump = new(StringComparer.Ordinal);
    readonly HashSet<string> _off = new(StringComparer.Ordinal);
    readonly Dictionary<(int Colonist, string Work), int> _prio = new();
    readonly SortedDictionary<int, string> _seat = new();
    readonly SortedDictionary<string, int> _staff = new(StringComparer.Ordinal);
    readonly SortedSet<string> _night = new(StringComparer.Ordinal), _stored = new(StringComparer.Ordinal);
    readonly SortedDictionary<string, int> _standard = new(StringComparer.Ordinal);
    readonly SortedDictionary<string, double> _keep = new(StringComparer.Ordinal);
    readonly List<string> _makeFirst = new();   // the last one marked on top
    readonly List<Order> _pending = new();
    readonly List<Standing> _standing = new();
    readonly int _maxBump;

    /// <summary>An order given every EverySols, next at NextSol.</summary>
    sealed class Standing(string order, string target, double everySols, double nextSol)
    {
        public readonly string Order = order, Target = target;
        public readonly double EverySols = everySols;
        public double NextSol = nextSol;
    }

    public ColonyPlan(Spine spine) { _maxBump = spine.BumpBands; }
    ColonyPlan(int maxBump) { _maxBump = maxBump; }

    /// <summary>Goes up each time the sites to build first change: the crew at other sites look again. Not saved.</summary>
    public int FirstStamp { get; private set; }

    /// <summary>Changes each time a bump or a switch changes, so the sim knows to rebuild its bands and switches.</summary>
    public int Version { get; private set; }

    public void Give(Order order)
    {
        if (order is BumpOrder b)
        {
            int now = BumpOf(b.BuildingId);
            int next = Math.Clamp(now + b.Delta, -_maxBump, _maxBump);
            if (next != now) { _bump[b.BuildingId] = next; Version++; }
            return;
        }
        if (order is SwitchOrder sw)
        {
            if (sw.On ? _off.Remove(sw.BuildingId) : _off.Add(sw.BuildingId)) Version++;
            return;
        }
        if (order is PowerModeOrder pm) { if (pm.Mode == PowerMode) return; _standing.RemoveAll(s => s.Order is PowerWord or StormWord); _standing.Add(new Standing(PowerWord, pm.Mode, 0, double.PositiveInfinity)); Version++; return; }
        if (order is IceHuntOrder ih)
        {
            string word = ih.Sand ? SandWord : HuntWord;
            _standing.RemoveAll(s => s.Order == word);
            if (ih.On) _standing.Add(new Standing(word, ih.Deposit.ToString(System.Globalization.CultureInfo.InvariantCulture), ih.Keep ? 1 : 0, double.PositiveInfinity));
            return;
        }
        if (order is IceAimOrder ia)
        {
            string word = ia.Sand ? SandAimWord : AimWord;
            _standing.RemoveAll(s => s.Order == word);
            _standing.Add(new Standing(word, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0};{1:0.0};{2:0.0}", ia.Deposit, ia.X, ia.Y), 0, double.PositiveInfinity));
            return;
        }
        if (order is BuildFirstOrder bf)
        {
            int had = _standing.RemoveAll(s => s.Order == FirstWord && s.Target == bf.BuildingId);
            if (bf.On) _standing.Add(new Standing(FirstWord, bf.BuildingId, 0, double.PositiveInfinity));   // never due: it only stands
            if (bf.On || had > 0) { Version++; FirstStamp++; }
            return;
        }
        if (order is PriorityOrder po)
        {
            int level = Math.Clamp(po.Level, 0, WorkKind.Last);
            if (PriorityOf(po.Colonist, po.Work) == level) return;
            if (level == WorkKind.Normal) _prio.Remove((po.Colonist, po.Work)); else _prio[(po.Colonist, po.Work)] = level;
            Version++;
            return;
        }
        if (order is SeatOrder so)
        {
            if (so.BuildingId.Length == 0) { if (_seat.Remove(so.Colonist)) Version++; }
            else if (!(_seat.TryGetValue(so.Colonist, out var was) && was == so.BuildingId)) 
            {
                _seat[so.Colonist] = so.BuildingId; Version++;
                // named past the building's worker number: the number goes up with them
                if (_staff.TryGetValue(so.BuildingId, out var count) && _seat.Values.Count(b => b == so.BuildingId) is var named && named > count) _staff[so.BuildingId] = named;
            }
            return;
        }
        if (order is SiteSeatOrder ss)
        {
            string at = SiteMark + ss.BuildingId;
            if (ss.BuildingId.Length == 0) { if (_seat.Remove(ss.Colonist)) Version++; }
            else if (!(_seat.TryGetValue(ss.Colonist, out var was) && was == at))
            {
                _seat[ss.Colonist] = at; Version++;
                // whoever is named for a site is all it takes, till the player opens another place
                int named = _seat.Values.Count(b => b == at);
                if (!_staff.TryGetValue(at, out var count) || count < named) _staff[at] = named;
            }
            return;
        }
        if (order is StaffOrder sf)
        {
            if (sf.Count < 0) { if (_staff.Remove(sf.BuildingId)) Version++; return; }
            if (!_staff.TryGetValue(sf.BuildingId, out var had) || had != sf.Count) { _staff[sf.BuildingId] = sf.Count; Version++; }
            foreach (int c in _seat.Where(k => k.Value == sf.BuildingId).Select(k => k.Key).Skip(sf.Count).ToList()) { _seat.Remove(c); Version++; }
            return;
        }
        if (order is NightOrder ni) { if (ni.On ? _night.Add(ni.BuildingId) : _night.Remove(ni.BuildingId)) Version++; return; }
        if (order is StoreRoomOrder ro) { if (ro.Close ? _stored.Add(ro.BuildingId) : _stored.Remove(ro.BuildingId)) Version++; return; }
        if (order is StandardOrder sd)
        {
            int level = Math.Clamp(sd.Level, 0, 2);
            if (StandardOf(sd.What) == level) return;
            if (level == 1) _standard.Remove(sd.What); else _standard[sd.What] = level;
            Version++;
            return;
        }
        if (order is KeepOrder ko) { if (ko.Kg < 0) _keep.Remove(ko.Resource); else _keep[ko.Resource] = ko.Kg; return; }
        if (order is MakeFirstOrder mf) { _makeFirst.Remove(mf.Resource); if (mf.On) _makeFirst.Insert(0, mf.Resource); return; }
        if (order is KeepSurveyOrder ks)
        {
            _standing.RemoveAll(s => s.Order == SurveyWord && s.Target == ks.VehicleId);
            if (ks.On) _standing.Add(new Standing(SurveyWord, ks.VehicleId, ks.EverySols, 0));
            return;
        }
        if (order is StopOrder st && _seat.Remove(st.Colonist)) Version++;
        _pending.Add(order);
    }

    /// <summary>What stands before the building's id where the place is on its site, not at the finished building's work.</summary>
    public const string SiteMark = "site:";

    /// <summary>The site is built, taken down or cancelled: whoever had a place there is free again.</summary>
    public void SiteDone(IReadOnlyCollection<int> crew)
    {
        foreach (int c in crew) if (_seat.TryGetValue(c, out var at) && at.StartsWith(SiteMark, StringComparison.Ordinal)) { _seat.Remove(c); Version++; }
    }

    /// <summary>The numbers set for building sites that are no more (on: is the building with this id still a site?).</summary>
    public void SitesDone(Func<string, bool> on)
    {
        foreach (string at in _staff.Keys.Where(k => k.StartsWith(SiteMark, StringComparison.Ordinal) && !on(k[SiteMark.Length..])).ToList()) { _staff.Remove(at); Version++; }
    }

    /// <summary>The seats the player assigned: colonist index to the plant's building id (SiteMark before it: a place on that building's site).</summary>
    public IReadOnlyDictionary<int, string> Seats => _seat;

    /// <summary>The worker number the player set for a building (SiteMark before its id: for its site), -1 for auto.</summary>
    public int StaffOf(string buildingId) => _staff.TryGetValue(buildingId, out var n) ? n : -1;

    public bool NightAt(string buildingId) => _night.Contains(buildingId);
    /// <summary>The order that waits for this room to be emptied, or null.</summary>
    public DismantleOrder? DismantleWaiting(string buildingId) => _pending.OfType<DismantleOrder>().FirstOrDefault(d => d.Waiting && d.BuildingId == buildingId);
    /// <summary>Does such an order wait here.</summary>
    public bool Waits(Predicate<Order> which) => _pending.Exists(which);
    /// <summary>For a forecast's copy: it does not know what Earth is about to say.</summary>
    public void DropVerdicts() => _pending.RemoveAll(o => o is VerdictOrder);
    public bool IsStored(string buildingId) => _stored.Contains(buildingId);
    public IReadOnlyCollection<string> StoredRooms => _stored;
    /// <summary>The colony's standard for "water" or "food": 0 sparing, 1 normal, 2 generous.</summary>
    public int StandardOf(string what) => _standard.TryGetValue(what, out var v) ? v : 1;

    /// <summary>The items the player wants made before others, the first of all on top.</summary>
    public IReadOnlyList<string> MakeFirst => _makeFirst;

    /// <summary>The level the player set for an item (kg), NaN where they left it to the colony.</summary>
    public double KeepOf(string resource) => _keep.TryGetValue(resource, out var kg) ? kg : double.NaN;

    /// <summary>A standing order: "eva" through Target every EverySols, the first at sol EverySols.</summary>
    public void Schedule(ScriptLine line)
    {
        if (line.EverySols > 0) _standing.Add(new Standing(line.Order, line.Target, line.EverySols, line.EverySols));
    }

    const string SurveyWord = "survey";
    /// <summary>Does the vehicle go on surveying by itself (KeepSurveyOrder)?</summary>
    public bool KeepsSurveying(string vehicleId) => _standing.Exists(s => s.Order == SurveyWord && s.Target == vehicleId);

    // the sites to build first are standing orders that are never due, the last given on top: no part of the save's own, so older saves load and older games read these
    // StormWord: what the storm's battery paid for, in saves from before the power switch. Nothing reads it any more
    const string PowerWord = "power_mode", StormWord = "storm_keep", HuntWord = "ice_hunt", AimWord = "ice_aim", SandWord = "sand_hunt", SandAimWord = "sand_aim";
    /// <summary>The standing word to drill holes in the ice, null: none.</summary>
    public (int Deposit, bool Keep)? IceHunt => Hunt(HuntWord);
    public (int Deposit, bool Keep)? SandHunt => Hunt(SandWord);
    (int Deposit, bool Keep)? Hunt(string word) => _standing.FirstOrDefault(s => s.Order == word) is { } h ? (int.Parse(h.Target, System.Globalization.CultureInfo.InvariantCulture), h.EverySols > 0) : null;
    public (int Deposit, double X, double Y)? IceAim => Aim(AimWord);
    public (int Deposit, double X, double Y)? SandAim => Aim(SandAimWord);
    (int Deposit, double X, double Y)? Aim(string word) => _standing.FirstOrDefault(s => s.Order == word)?.Target.Split(';') is { Length: 3 } a
        ? (int.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture), double.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture)) : null;
    /// <summary>Where the power switch stands; "" until somebody turns it (an older save too): the first place (spine battery.modes.first).</summary>
    public string PowerMode => _standing.FirstOrDefault(s => s.Order == PowerWord)?.Target ?? "";
    const string FirstWord = "first";
    /// <summary>The sites the player wants built first, the one that goes first of all on top.</summary>
    public IEnumerable<string> BuildFirst => _standing.Where(s => s.Order == FirstWord).Select(s => s.Target).Reverse();
    /// <summary>Forgets the marks of sites that stand now or are gone.</summary>
    public void KeepFirst(Predicate<string> stillASite) => _standing.RemoveAll(s => s.Order == FirstWord && !stillASite(s.Target));

    public int BumpOf(string buildingId) => _bump.TryGetValue(buildingId, out var v) ? v : 0;

    public bool IsOff(string buildingId) => _off.Contains(buildingId);

    /// <summary>A colonist's level for one kind of work: 1 first, 2 normal (the default), 3 last, 0 never.</summary>
    public int PriorityOf(int colonist, string work) => _prio.TryGetValue((colonist, work), out var v) ? v : WorkKind.Normal;

    /// <summary>Has anyone a level other than normal (so the sim can skip the lookups when nobody has).</summary>
    public bool AnyPriority => _prio.Count > 0;

    /// <summary>The sim's inputs phase takes the waiting orders, oldest first, then the standing orders that are due at this sol.</summary>
    public int TakePending(List<Order> into, double sol)
    {
        into.AddRange(_pending);
        int n = _pending.Count;
        _pending.Clear();
        foreach (var s in _standing)
        {
            if (sol < s.NextSol) continue;
            s.NextSol = Math.Max(s.NextSol + s.EverySols, sol);   // one given late does not catch up on the sols before it
            if (s.Order == "eva") { into.Add(new EvaOrder(s.Target)); n++; }
            else if (s.Order == SurveyWord) { into.Add(new SurveyDueOrder(s.Target)); n++; }
        }
        return n;
    }

    public ColonyPlan Clone()
    {
        var c = new ColonyPlan(_maxBump) { Version = Version, FirstStamp = FirstStamp };
        foreach (var kv in _bump) c._bump[kv.Key] = kv.Value;
        c._off.UnionWith(_off);
        foreach (var kv in _prio) c._prio[kv.Key] = kv.Value;
        foreach (var kv in _seat) c._seat[kv.Key] = kv.Value;
        foreach (var kv in _staff) c._staff[kv.Key] = kv.Value;
        c._night.UnionWith(_night); c._stored.UnionWith(_stored);
        foreach (var kv in _standard) c._standard[kv.Key] = kv.Value;
        foreach (var kv in _keep) c._keep[kv.Key] = kv.Value;
        c._makeFirst.AddRange(_makeFirst);
        c._pending.AddRange(_pending);
        foreach (var s in _standing) c._standing.Add(new Standing(s.Order, s.Target, s.EverySols, s.NextSol));
        return c;
    }

    // ---- saves: the plan writes itself whole; orders by their record type and constructor values, so a new order type needs no save code

    public void Write(BinaryWriter w)
    {
        w.Write(Version);
        w.Write(_bump.Count);
        foreach (var kv in _bump.OrderBy(k => k.Key, StringComparer.Ordinal)) { w.Write(kv.Key); w.Write(kv.Value); }
        w.Write(_off.Count);
        foreach (var id in _off.Order(StringComparer.Ordinal)) w.Write(id);
        w.Write(_prio.Count);
        foreach (var kv in _prio.OrderBy(k => k.Key.Colonist).ThenBy(k => k.Key.Work, StringComparer.Ordinal)) { w.Write(kv.Key.Colonist); w.Write(kv.Key.Work); w.Write(kv.Value); }
        w.Write(_pending.Count);
        foreach (var o in _pending) WriteOrder(w, o);
        w.Write(_standing.Count);
        foreach (var s in _standing) { w.Write(s.Order); w.Write(s.Target); w.Write(s.EverySols); w.Write(s.NextSol); }
        w.Write(_seat.Count);
        foreach (var kv in _seat) { w.Write(kv.Key); w.Write(kv.Value); }
        w.Write(_staff.Count);
        foreach (var kv in _staff) { w.Write(kv.Key); w.Write(kv.Value); }
        foreach (var set in new[] { _night, _stored }) { w.Write(set.Count); foreach (var id in set) w.Write(id); }
        w.Write(_standard.Count);
        foreach (var kv in _standard) { w.Write(kv.Key); w.Write(kv.Value); }
        w.Write(_keep.Count);
        foreach (var kv in _keep) { w.Write(kv.Key); w.Write(kv.Value); }
        w.Write(_makeFirst.Count);
        foreach (var id in _makeFirst) w.Write(id);
    }

    /// <summary>format: the save's (Colony.SaveFormat); one from before 38 has no stock levels and nothing to make first.</summary>
    public static ColonyPlan Read(BinaryReader r, Spine spine, int format)
    {
        var p = new ColonyPlan(spine) { Version = r.ReadInt32() };
        for (int i = r.ReadInt32(); i > 0; i--) p._bump[r.ReadString()] = r.ReadInt32();
        for (int i = r.ReadInt32(); i > 0; i--) p._off.Add(r.ReadString());
        for (int i = r.ReadInt32(); i > 0; i--) { int c = r.ReadInt32(); string wk = r.ReadString(); p._prio[(c, wk)] = r.ReadInt32(); }
        for (int i = r.ReadInt32(); i > 0; i--) p._pending.Add(ReadOrder(r));
        for (int i = r.ReadInt32(); i > 0; i--) p._standing.Add(new Standing(r.ReadString(), r.ReadString(), r.ReadDouble(), r.ReadDouble()));
        for (int i = r.ReadInt32(); i > 0; i--) { int c = r.ReadInt32(); p._seat[c] = r.ReadString(); }
        for (int i = r.ReadInt32(); i > 0; i--) p._staff[r.ReadString()] = r.ReadInt32();
        foreach (var set in new[] { p._night, p._stored }) for (int i = r.ReadInt32(); i > 0; i--) set.Add(r.ReadString());
        for (int i = r.ReadInt32(); i > 0; i--) p._standard[r.ReadString()] = r.ReadInt32();
        if (format >= 38) for (int i = r.ReadInt32(); i > 0; i--) p._keep[r.ReadString()] = r.ReadDouble();
        if (format >= 38) for (int i = r.ReadInt32(); i > 0; i--) p._makeFirst.Add(r.ReadString());
        return p;
    }

    /// <summary>An item has another id since this plan was saved: its stock level and its place among those made first go with it.</summary>
    public void Rename(string was, string id)
    {
        if (_keep.Remove(was, out double kg)) _keep[id] = kg;
        if (_makeFirst.IndexOf(was) is var i and >= 0) _makeFirst[i] = id;
        for (int k = 0; k < _pending.Count; k++)
            _pending[k] = _pending[k] switch { KeepOrder o when o.Resource == was => o with { Resource = id }, MakeFirstOrder o when o.Resource == was => o with { Resource = id }, var o => o };
    }

    static void WriteOrder(BinaryWriter w, Order o)
    {
        var t = o.GetType();
        w.Write(t.Name);
        var ps = t.GetConstructors()[0].GetParameters();
        w.Write(ps.Length);
        foreach (var p in ps)
        {
            object? v = t.GetProperty(p.Name!)!.GetValue(o);
            switch (v)
            {
                case string s: w.Write((byte)0); w.Write(s); break;
                case int i: w.Write((byte)1); w.Write(i); break;
                case bool b: w.Write((byte)2); w.Write(b); break;
                case double d: w.Write((byte)3); w.Write(d); break;
                default: throw new InvalidOperationException($"{t.Name}.{p.Name} is a {p.ParameterType.Name}: an order may hold strings, ints, bools and doubles only");
            }
        }
    }

    static Order ReadOrder(BinaryReader r)
    {
        string name = r.ReadString();
        var t = typeof(Order).Assembly.GetTypes().FirstOrDefault(x => x.Name == name && typeof(Order).IsAssignableFrom(x))
            ?? throw new InvalidDataException($"the save holds an order this game does not know ({name})");
        var args = new object[r.ReadInt32()];
        for (int i = 0; i < args.Length; i++)
            args[i] = r.ReadByte() switch
            {
                0 => r.ReadString(),
                1 => r.ReadInt32(),
                2 => r.ReadBoolean(),
                3 => r.ReadDouble(),
                var k => throw new InvalidDataException($"bad value kind {k} in a saved {name}"),
            };
        return (Order)Activator.CreateInstance(t, BindingFlags.Public | BindingFlags.Instance, null, args, null)!;
    }
}
