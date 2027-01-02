using System.Collections;
using System.Globalization;
using System.Net;
using System.Text;
using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>
/// The text door (--door PORT): the game for a player who reads instead of looks. It prints the words of the game's own screens (Advice/Deck, the same the View draws) and
/// takes the same presses the View sends; nothing here knows more than the screen does. One command per request, the colony stays in memory in between.
/// While time passes it keeps a film strip of what a player at 1x would have watched. DoorChecks looks over its shoulder and writes to a file the player never sees.
/// </summary>
public sealed class Door
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    readonly ColonyHost _host;
    readonly GameData _data;
    readonly string? _dir;
    readonly Heard _heard = new();
    readonly DoorChecks _checks;
    readonly Pace _pace;
    /// <summary>The game looks ahead every hour of its time, on a thread of its own; a player who waits for each answer gets it every six.</summary>
    public double ForecastEveryS { get; init; } = 6 * 3600;
    /// <summary>How far ahead; unset: as far as the game looks at this size.</summary>
    public double HorizonSols { get; init; } = double.NaN;
    ForecastSnapshot? _f;
    double _fAt = double.NegativeInfinity;
    string? _picked;
    Voice? _voice;

    /// <summary>With no folder nothing is written down: the quick bot's hands.</summary>
    public Door(ColonyHost host, string? dir)
    {
        (_host, _data, _dir) = (host, host.Data, dir);
        _pace = new Pace(_data, host.SolS);
        if (dir != null) Directory.CreateDirectory(dir);
        _checks = new DoorChecks(host.Data, line => { if (dir != null) File.AppendAllText(Path.Combine(dir, "checks.txt"), line + "\n"); });
    }

    public static int Run(ColonyHost host, int port, string dir)
    {
        var door = new Door(host, dir);
        using var l = new HttpListener();
        l.Prefixes.Add($"http://127.0.0.1:{port}/");
        l.Start();
        Console.WriteLine($"door open on {port}");
        while (true)
        {
            var c = l.GetContext();
            string cmd = new StreamReader(c.Request.InputStream, Encoding.UTF8).ReadToEnd().Trim(), said;
            try { said = door.Do(cmd); }
            catch (Exception e) { said = "THE GAME CRASHED: " + e; }
            File.AppendAllText(Path.Combine(dir, "transcript.txt"), $"\n>>> {cmd}\n{said}\n");
            var bytes = Encoding.UTF8.GetBytes(said + "\n");
            c.Response.ContentType = "text/plain; charset=utf-8";
            try { c.Response.OutputStream.Write(bytes); c.Response.Close(); } catch (HttpListenerException) { }
            if (cmd == "quit") { door.Report(host.Snapshot()); return 0; }
        }
    }

    ForecastSnapshot Forecast()
    {
        if (_f == null || _host.TimeS - _fAt >= ForecastEveryS) { _f = _host.Forecast(double.IsNaN(HorizonSols) ? _data.Spine.ForecastSols(_host.Snapshot().Crew.Alive) : HorizonSols); _fAt = _host.TimeS; }
        return _f;
    }

    // ---- for the quick bot, which presses without reading
    public ForecastSnapshot? LastForecast { get => _f; set => _f = value; }
    public IReadOnlyList<Need> Rows() => Speak(_host.Snapshot()).Needs;
    public IEnumerable<string> Kinds() => Menu().Select(d => d.Id);
    public const string NoKey = "No key with that name here";

    // ---- what the player has not looked at yet, out of what stands in this colony: a list of places, never of bugs
    readonly HashSet<string> _looked = new(StringComparer.Ordinal);

    static bool Dark(ColonySnapshot s) => s.LocalHour is < 6 or > 19;
    static string Going(BuildingSnap b) => b.Work != null ? "being built" : b.Off || b.Run < 0.02 ? "standing still" : "running";

    List<string> Unseen(ColonySnapshot s)
    {
        var all = new List<string>(new[] { "colony", "crew", "jobs", "workers", "power", "goals", "earth", "log" }.Select(x => "tab " + x)) { "hover, every number on the top strip", "tech, box by box", "build, the menu" };
        var stand = s.Buildings.Where(b => b.Work == null).ToList();
        all.AddRange(s.Buildings.Select(b => $"card of a {b.Name}, {Going(b)}, by {(Dark(s) ? "night" : "day")}"));
        all.AddRange(s.Colonists.Where(c => c.Alive).Select(c => $"card of {c.Name}, by {(Dark(s) ? "night" : "day")}"));
        all.AddRange(s.Vehicles.Select(v => "card of the " + v.Name));
        all.AddRange(stand.Where(b => b.Indoor && _data.Buildings[b.Kind].Docks.Count > 0).Select(b => $"a room built onto each side of the {b.Name}"));
        all.AddRange(stand.Where(b => _data.Upgrades.Values.Any(u => u.Fits.Contains(b.Kind)) || _data.Buildings.Values.Any(d => d.Upgrades == b.Kind)).Select(b => "an improvement tried on a " + b.Name));
        all.AddRange(Menu().Where(d => State(s, d).Badge == "READY" && stand.All(b => b.Kind != d.Id)).Select(d => "build card of what is ready: " + d.Id));
        return all.Distinct().Where(x => !_looked.Contains(x)).ToList();
    }

    void Looked(ColonySnapshot s, string[] p)
    {
        if (p.Length == 0) return;
        string at = p.Length > 1 ? p[1] : "";
        switch (p[0])
        {
            case "tab": _looked.Add("tab " + (at.Length > 0 ? at : "colony")); break;
            case "hover": _looked.Add("hover, every number on the top strip"); break;
            case "tech": _looked.Add("tech, box by box"); break;
            case "build": _looked.Add(at.Length > 0 ? "build card of what is ready: " + at : "build, the menu"); break;
            case "card" when at.StartsWith("crew:", StringComparison.Ordinal): _looked.Add($"card of {s.Colonists[int.Parse(at[5..], Inv)].Name}, by {(Dark(s) ? "night" : "day")}"); break;
            case "card" when s.Vehicles.FirstOrDefault(v => "veh:" + v.Id == at) is { } v: _looked.Add("card of the " + v.Name); break;
            case "card" when s.Buildings.FirstOrDefault(b => b.Id == at) is { } b: _looked.Add($"card of a {b.Name}, {Going(b)}, by {(Dark(s) ? "night" : "day")}"); break;
            case "press" when at.Split(':') is { Length: > 1 } q && q[0] is "fit" or "upgrade" && s.Buildings.FirstOrDefault(b => b.Id == at.Split(':')[1]) is { } on: _looked.Add("an improvement tried on a " + on.Name); break;
            case "place" when p.Length > 3 && double.TryParse(p[2], NumberStyles.Float, Inv, out double x) && double.TryParse(p[3], NumberStyles.Float, Inv, out double y):
                if (s.Buildings.Where(b => b.Indoor && b.Work == null).MinBy(b => (b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y)) is { } by) _looked.Add($"a room built onto each side of the {by.Name}");
                break;
        }
    }

    public string Do(string cmd)
    {
        var p = cmd.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var s = _host.Snapshot();
        Looked(s, p);
        switch (p.Length == 0 ? "help" : p[0])
        {
            case "look": return Look(s, false);
            case "hover": return Look(s, true);
            case "todo": return "NOT LOOKED AT YET\n  " + string.Join("\n  ", Unseen(s));
            case "map": return Map(s);
            case "card": { _picked = p[1]; return Card(s, p[1]); }
            case "tab": return Tab(s, p.Length > 1 ? p[1] : "colony");
            case "build": return p.Length > 1 ? BuildCard(s, p[1]) : BuildMenu(s);
            case "tech": return Tech(s);
            case "place": return Place(s, p);
            case "press": return Press(s, string.Join(' ', p.Skip(1)));
            case "send": return Send(s, p);
            case "clear": return Clear(int.Parse(p[1], Inv));
            case "wait": return Wait(s, p);
            case "report": return Report(s);
            case "save": { string f = Path.Combine(_dir ?? ".", p.Length > 1 ? p[1] + ".mcsave" : "door.mcsave"); _host.Save(f); return "saved"; }
            case "quit": return "bye";
            default: return Help;
        }
    }

    const string Help = """
        look                      top strip, HALE-9's card, his list, the crew, the tags over the buildings
        hover                     the same, with the hover of every number on the top strip
        todo                      what stands here that you have not looked at yet
        map                       every building and site: id, name, where (x east, y north, metres), size
        card ID                   click something: a building or site id, crew:N, veh:ID, drop:N, ice:hint:N
        tab NAME                  colony, crew, jobs, workers, power, goals, earth, log
        build [KIND]              the build menu, or one building's card in it
        tech                      the tech map
        place KIND [X Y [ROT]]    build it there; with no spot: the first good one near the base
        press ID                  press a key: any [id] shown on a card. For the picked building also: up, down (priority), first, switch, remove (take down)
        send N[,N] ID|X Y         right click with colonists picked: do that now / go there
        clear N                   right click row N of HALE-9's list: gone till there is something new
        wait H SPEED WHY          let H hours pass (24 = a sol) at 1x, 2x, 5x or 10x, as you would in the real game, and in a few words why that speed: wait 6 5x smelter needs a few hours.
                                  At 1x a sol takes about 14 minutes of your evening, at 10x one and a half. Comes back early when an alarm goes off. You get a film strip of what you would have seen
        report                    how you spent your time so far: waits, speeds, orders
        """;

    // ---- the words

    static string T(Tone t) => t switch { Tone.Warning => " (!)", Tone.Critical => " (!!!)", Tone.Good => " (green)", Tone.Notice => " (yellow)", _ => "" };
    static string Key(RowKey? k) => k == null ? "" : $" [{k.Id}]{(k.Label.Length > 0 ? $"\"{k.Label}\"" : "")}{(k.Lit ? " LIT" : "")}{(k.Enabled ? "" : " greyed out")}{(k.Tip.Length > 0 ? $" hover: {k.Tip}" : "")}";

    static void Row(StringBuilder o, DeckRow r, string pad = "  ")
    {
        o.Append(pad).Append(r.Left).Append(r.Mid.Length > 0 ? " | " + r.Mid : "").Append(": ").Append(r.Right).Append(T(r.Tone));
        if (r.Bar is { } b) o.Append(Inv, $" <lights {b * 100:0}%>");
        if (r.Tip.Length > 0) o.Append("  {hover: ").Append(r.Tip.Replace('\n', ' ')).Append('}');
        if (r.Pick != null) o.Append($" [{r.Pick}]");
        foreach (var k in r.Keys ?? Array.Empty<RowKey>()) o.Append(Key(k));
        o.AppendLine();
    }

    static void Column(StringBuilder o, DeckColumn c)
    {
        o.AppendLine($" {c.Head}{(c.Mid.Length > 0 ? " · " + c.Mid : "")}");
        foreach (var r in c.Rows) Row(o, r);
        if (c.Seats is { } st)
        {
            o.AppendLine($"  places {st.Count}{Key(st.Auto)}");
            foreach (var (seat, shift) in st.Day.Select(x => (x, "")).Concat(st.Night.Select(x => (x, "night "))))
                o.AppendLine($"  {shift}place: {seat.State} {seat.Name}, {seat.Word}{(seat.Click.Length > 0 ? $" [{seat.Click}]" : "")}{(seat.Right.Length > 0 ? $" right click [{seat.Right}]" : "")}{(seat.Pick.Length > 0 ? $" small key [{seat.Pick}]" : "")} hover: {seat.Tip.Replace('\n', ' ')}");
            if (st.NightCount.Length > 0) o.AppendLine($"  night shift {st.NightCount}");
        }
        foreach (var t in c.Tiles ?? Array.Empty<ItemTile>())
            o.AppendLine($"  tile {t.Name}: {t.State}{T(t.Tone)}{(t.Dim ? " (dimmed)" : "")}, {t.Here}, lights {t.Share * 100:0}%; takes {string.Join(", ", t.In.Select(i => i.Name + (i.Missing ? " (missing)" : "")))}{Key(t.First)}{Key(t.Less)}{Key(t.Keep)}{Key(t.More)} {t.Foot} hover: {t.Tip.Replace('\n', ' ')}");
        if (c.Note.Length > 0) o.AppendLine("  " + c.Note);
    }

    static string CardText(DeckCard c)
    {
        var o = new StringBuilder();
        o.AppendLine($"== {c.Title} · {c.Sub} · {c.Status}{T(c.StatusTone)}");
        if (c.Why.Length > 0) o.AppendLine(c.Why);
        foreach (var x in c.Panels.SelectMany(p => p.Columns)) Column(o, x);
        foreach (var n in c.Notes) o.AppendLine(" note: " + n);
        return o.ToString();
    }

    static void NeedText(StringBuilder o, Need n, string pad)
    {
        o.AppendLine($"{pad}{n.Title}{T(n.Tone)}: {n.Detail}{(n.Press != null ? $" [{n.Press}]\"{n.Verb}\"" : "")}");
        foreach (var x in n.Steps.Concat(n.Under)) NeedText(o, x, pad + "   ");
    }

    Voice Speak(ColonySnapshot s) => _voice = Deck.Speak(s, Forecast(), _data, false, _heard);

    string Look(ColonySnapshot s, bool hovers)
    {
        var (o, f) = (new StringBuilder(), Forecast());
        var v = Speak(s);
        o.AppendLine($"SOL {Deck.CalendarSol(s.Sol, s.LocalHour)} {Clock(s)}");
        foreach (var c in Deck.Strip(s, f, _data, v.Card.GoalId))
        {
            o.AppendLine($"[{c.Label}] {c.Value} {c.Unit} {(c.Sky is { } sky ? sky.State + " " + sky.Small : "")}{(c.Note is { } nt ? $" ({nt.Left} {nt.Right}{T(nt.Tone)})" : "")}{string.Concat(c.Parts.Select(x => $" {x.Id} {x.Value}{x.Unit}"))}");
            if (hovers) foreach (var r in c.Tip) Row(o, r, "     hover ");
        }
        var k = v.Card;
        o.AppendLine($"HALE-9: {k.State} | {k.Title}{T(k.Tone)} | {k.Left} {k.Right} | {k.Why} {k.Aside} {k.After}{(k.Press != null ? $" [{k.Press}]\"{k.Verb}\"" : "")}{(k.More > 0 ? $" ({k.MoreWords})" : "")}");
        int i = 0;
        foreach (var n in v.Needs) NeedText(o, n, $"  {++i}. ");
        o.AppendLine(Deck.GoalsLine(s)); if (Deck.LabLine(s, _data) is { } lab) o.AppendLine(lab);
        o.AppendLine("CREW"); foreach (var c in s.Colonists) o.AppendLine($"  crew:{c.Index} {Deck.HoverTag(s, c)}{Where(s, c)}");
        o.AppendLine("TAGS ON THE MAP");
        var all = s.Buildings.Select(b => b.Id).ToList();
        foreach (var g in Deck.Tags(s, _data, all).Where(x => s.Buildings.Any(b => b.Id == x.Key)).GroupBy(x => s.Buildings.First(b => b.Id == x.Key).Name + ": " + x.Value.Text + T(x.Value.Tone))) o.AppendLine($"  {string.Join(" ", g.Take(3).Select(x => x.Key))}{(g.Count() > 3 ? $" and {g.Count() - 3} more" : "")} {g.Key}");
        return o.ToString();
    }

    static string Clock(ColonySnapshot s) => Cards.Clock(s.LocalHour);
    static string Where(ColonySnapshot s, CrewMemberSnap c) => c.Outside ? " (outside, in a suit)" : s.Buildings.FirstOrDefault(b => b.Id == c.AtId) is { } b ? $" (in {b.Name})" : "";

    string Map(ColonySnapshot s)
    {
        var o = new StringBuilder();
        foreach (var b in s.Buildings.OrderBy(b => b.Kind)) o.AppendLine(string.Format(Inv, "{0} {1}{2} at {3:0.#},{4:0.#} turned {5:0} size {6:0.#} x {7:0.#}: {8}", b.Id, b.Name, b.Work != null ? " (site)" : "", b.X, b.Y, b.RotDeg, b.HalfX * 2, b.HalfY * 2, Deck.HoverTag(s, b)));
        foreach (var v in s.Vehicles) o.AppendLine($"veh:{v.Id} {v.Name}");
        for (int i = 0; i < (s.Earth?.Drops.Count ?? 0); i++) o.AppendLine($"drop:{i} {s.Earth!.Drops[i].Label} capsule {(s.Earth.Drops[i].Down ? "landed" : "on its way")}");
        foreach (var x in s.Scout?.Found ?? Array.Empty<FoundDepositSnap>()) o.AppendLine(x.Sand ? string.Format(Inv, "{0} at {1:0},{2:0}", x.ByRadar ? "dark patch" : "black sand", x.X, x.Y) : string.Format(Inv, "ice found at {0:0},{1:0} ({2:0}% water)", x.X, x.Y, x.WaterFraction * 100));
        foreach (var (h, i) in _host.World.Scout.Hints.Select((h, i) => (h, i))) o.AppendLine(string.Format(Inv, "amber tag \"maybe ice\" {0} at {1:0},{2:0}, about {3:0} m across", i, h.X, h.Y, h.RadiusM * 2));
        return o.ToString();
    }

    string Card(ColonySnapshot s, string id)
    {
        var f = Forecast();
        if (id.StartsWith("crew:", StringComparison.Ordinal)) return CardText(Deck.Colonist(s, s.Colonists[int.Parse(id[5..], Inv)])) + "keys: [stop] [rest] [home]";
        if (id.StartsWith("veh:", StringComparison.Ordinal)) return CardText(Deck.Vehicle(s, s.Vehicles.First(v => v.Id == id[4..]), null, 0)) + "keys: [survey]\"Survey the next ice hint\" [keepsurvey]";
        if (id.StartsWith("drop:", StringComparison.Ordinal)) return int.Parse(id[5..], Inv) is var n && n < (s.Earth?.Drops.Count ?? 0) ? CardText(Deck.Capsule(s, _data, s.Earth!.Drops[n])) : "Nothing with that id";
        if (s.Buildings.FirstOrDefault(x => x.Id == id) is not { } b) return "Nothing with that id. `map` lists them.";
        var o = new StringBuilder(CardText(b.Work != null ? Deck.Site(s, b, _data, f) : Deck.Building(s, b, _data, f)));
        o.Append("keys: [up]\"Priority up\" [down]\"Priority down\"");
        if (b.Work != null) { var (on, can, tip) = Deck.FirstKey(new[] { b }); o.Append($" [first]\"Build first\"{(on ? " LIT" : "")}{(can ? "" : " greyed out")} hover: {tip}"); }
        if (Deck.RoomLever(b) is { } room) o.Append($" [switch]\"{room.Label}\"{(room.Can ? "" : " greyed out")} hover: {room.Tip}");
        else if (b.Switchable) o.Append($" [switch]\"{(b.Off ? "Switch on" : "Switch off")}\"");
        o.AppendLine(" [remove]");
        if (b.Work == null)
        {
            if (Deck.Upgrade(s, _data, b) is { } up) o.AppendLine($"next tier: {up.To.Name}, {up.Cost} [upgrade:{b.Id}]{(up.No != null ? " not now: " + up.No : "")}");
            foreach (var r in Deck.UpgradeRows(s, _data, b)) o.AppendLine($"upgrade: {r.Def.Label}{(r.Fitted ? " (fitted)" : "")}; gives {string.Join(", ", r.Gives)}; costs {string.Join(", ", r.Costs)}{(r.Press != null ? $" [{r.Press}]\"{r.Verb}\"" : "")}{(r.No != null ? " not now: " + r.No : "")}");
        }
        return o.ToString();
    }

    string Tab(ColonySnapshot s, string tab)
    {
        var (o, f) = (new StringBuilder(), Forecast());
        switch (tab)
        {
            case "crew": foreach (var c in s.Colonists) o.AppendLine($"crew:{c.Index} {c.Name}: {Deck.StatusIn(s, c)}; {Deck.MoodLine(s, c)}"); break;
            case "jobs": foreach (var c in s.Colonists) o.AppendLine($"crew:{c.Index} {c.Name}: {string.Join(", ", WorkKind.Names.Select((w, i) => $"{w} {Deck.Level(i < c.Priorities.Count ? c.Priorities[i] : 2)} [prio:{c.Index}:{i}:+1] [prio:{c.Index}:{i}:-1]"))}"); break;
            case "workers": o.AppendLine(Deck.HandsLine(s).Text); foreach (var r in Deck.WorkRows(s, _data)) o.AppendLine($"{r.Id} {r.Name}: {r.Here}, {r.State}{T(r.Tone)}{string.Concat(r.Keys.Select(Key))}"); break;
            case "power": { var c = Deck.PowerNow(s, f, _data); o.AppendLine(c.Line + T(c.Tone)); o.AppendLine($"switch {string.Join(" / ", c.Switch.Stops.Select((x, i) => i == c.Switch.At ? "[" + x.Name.ToUpperInvariant() + "]" : x.Name))}: {c.Switch.Line}. {c.Switch.More}{T(c.Switch.Tone)}{(c.Switch.Lit ? " (lit)" : "")}"); foreach (var x in c.Sides.Concat(c.Bands)) Column(o, x); foreach (var n in c.Helps) NeedText(o, n, "  "); break; }
            case "goals": foreach (var x in Deck.Goals(s, _data, Speak(s).Goals, _voice!.Card.GoalId)) Column(o, x); break;
            case "log": foreach (var x in Deck.Log(s)) Column(o, x with { Rows = x.Rows.Take(25).ToList() }); break;
            case "earth":
                foreach (var x in Deck.Manifest(s, f, _data)) Column(o, x);
                foreach (var d in s.Earth?.Depot ?? Array.Empty<DepotSnap>()) o.AppendLine($"depot: {d.Label}, {s.Earth!.Money(d.Price)}, {d.Left} left [depot:{d.Item}] {Deck.DepotTip(s.Earth, d).Replace('\n', ' ')}{Deck.PartFor(_data, d.Item)}");
                foreach (var c in s.Earth?.Catalogue ?? Array.Empty<CatalogueSnap>()) o.AppendLine($"next ship: {c.Label}, {s.Earth!.Money(c.Price)} [manifest:+{c.Item}]");
                break;
            default: foreach (var x in Deck.Colony(s, f, _data)) Column(o, x); break;
        }
        return o.ToString();
    }

    IEnumerable<BuildingDef> Menu() => _data.Buildings.Values.Where(d => d.Menu != null && d.Buildable && d.BendOf == null);

    (string Badge, string Why) State(ColonySnapshot s, BuildingDef d)
    {
        if (d.Marked) return s.Tech?.Locks.ContainsKey(d.Id) == true ? ("hidden", "") : ("free", "Mark it where you want it. No kit, no work: it is there at once.");
        if (s.Tech is { } t && t.Locks.TryGetValue(d.Id, out var lk)) return ("LOCKED: " + Deck.LockBadge(lk, _data), lk.ByTier ? Deck.TierWords(lk, _data) : Deck.LockWords(t, lk, _data));
        double Held(string r) => s.Stores.Where(x => x.Resource == r).Sum(x => x.Level);
        if (d.Cost.KitKg > 0 && (Deck.KitsLeft(s, d)?.Left ?? 0) == 0)
            return Deck.OnItsWay(s.Earth, "kit:" + d.Id) is { } way ? ("lands " + Deck.LandsAt(s, way), "One is bought.")
                : s.Earth?.Depot.FirstOrDefault(x => x.Item == "kit:" + d.Id && x.Left > 0) is { } dep ? ($"buy a {d.KitWord}, {s.Earth!.Money(dep.Price)}", $"The orbital depot sells one [depot:kit:{d.Id}].") : ($"no {d.KitWord} here", "Not at the depot now.");
        var lacks = d.Cost.Local.Where(c => Held(c.Key) < c.Value - 1e-6).Select(c => $"{Held(c.Key):0}/{c.Value:0} kg {_data.Resources[c.Key].Name.ToLowerInvariant()}").ToList();
        return lacks.Count > 0 ? ("short: " + string.Join(", ", lacks), "You can place it: the site waits for the rest. " + Deck.MadeBy(s, Forecast(), _data, d)) : ("READY", "");
    }

    string BuildMenu(ColonySnapshot s)
    {
        var o = new StringBuilder();
        foreach (var g in Menu().GroupBy(d => d.Menu))
        {
            o.AppendLine($"-- {g.Key}");
            foreach (var d in g) if (State(s, d) is var (badge, _) && badge != "hidden") o.AppendLine($"  {d.Id}: {d.Name} · {badge}");
        }
        return o.ToString();
    }

    string BuildCard(ColonySnapshot s, string kind)
    {
        if (!_data.Buildings.TryGetValue(kind, out var d) || !Menu().Contains(d)) return "Not in the build menu";
        var (badge, why) = State(s, d);
        return string.Format(Inv, "{0} · {1}\n{2}\n{3}\nCosts: {4}{5}\nWork {6:0.#} h, up to {7} crew. Ground {8:0.#} x {9:0.#} m\n{10}", d.Name, badge, why, d.Blurb, d.Cost.KitKg > 0 ? d.Cost.EarthPart ?? "a kit from Earth" : "no kit",
            string.Concat(d.Cost.Local.Select(c => $", {c.Value:0.#} kg {_data.Resources[c.Key].Name.ToLowerInvariant()}")), d.Cost.CrewHours, d.Cost.Crew, d.FootprintW, d.FootprintD, Deck.AirRow(s, _data, d) is { } a ? $"{a.Left}: {a.Right}" : "");
    }

    string Tech(ColonySnapshot s)
    {
        if (s.Tech is not { } t) return "no tech map";
        var o = new StringBuilder(Deck.LabLine(s, _data) + "\n");
        foreach (var b in Deck.Tree(t, _data))
            o.AppendLine($"{b.Def.Label}: {b.Look}, {Deck.TreeWord(b, t)}; {b.LabS / 3600:0.#} lab h, {b.Samples} rock samples{(b.Missing.Length > 0 ? ", missing " + string.Join(", ", b.Missing) : "")}; opens {string.Join(", ", b.Opens.Select(x => x.Name))}{(Deck.TreePress(s, _data, b) is { } pr ? $" [{pr}]" : "")}");
        foreach (var x in Deck.TechPicks(s, Forecast(), _data)) o.AppendLine($"HALE-9 marks {Deck.StepLabel(_data, x.Job)}: {x.Why}{(x.Press != null ? $" [{x.Press}]\"{x.Verb}\"" : "")}");
        return o.ToString();
    }

    // ---- the hands

    string Give(params Order[] orders) { _pace.Ordered(orders, _host.TimeS / _host.SolS); foreach (var o in orders) _host.Order(o); _host.ApplyOrders(); if (!double.IsPositiveInfinity(ForecastEveryS)) _f = null; return "ok"; }

    static bool Sands(ColonySnapshot s, int deposit) => s.Scout?.Found.Any(f => f.Index == deposit && f.Sand) == true;

    string Place(ColonySnapshot s, string[] p)
    {
        if (!_data.Buildings.TryGetValue(p[1], out var d) || !Menu().Contains(d)) return "Not in the build menu";
        var (badge, why) = State(s, d);
        if (badge.StartsWith("LOCKED", StringComparison.Ordinal) || d.Cost.KitKg > 0 && (Deck.KitsLeft(s, d)?.Left ?? 0) == 0) return $"{d.Name}: {badge}. {why}";
        (double X, double Y, double Rot) at;
        if (p.Length >= 4)
        {
            at = (double.Parse(p[2], Inv), double.Parse(p[3], Inv), p.Length > 4 ? double.Parse(p[4], Inv) : 0);
            if (ColonyHost.SnapToDock(_data, s, d.Id, at.X, at.Y, at.Rot, 6) is { } snap) at = (snap.X, snap.Y, at.Rot);
        }
        else if (Spots.Find(_data, s, d.Id, _host.World) is { } spot) at = spot;
        else return $"{d.Name}: no spot takes it";
        var c = _host.CheckPlace(d.Id, at.X, at.Y, at.Rot);
        if (!c.Ok) return $"{d.Name}: red, {Why.Placement(c, _data, Deck.HolesNow(s))}";
        string boxes = Why.BoxedIn(ColonyHost.BoxedIn(_data, s, d.Id, at.X, at.Y, at.Rot), d.Id, _data);
        Give(new PlaceOrder(d.Id, at.X, at.Y, at.Rot));
        var now = _host.Snapshot().Buildings.Where(b => s.Buildings.All(x => x.Id != b.Id)).Select(b => b.Id);
        return string.Format(Inv, "{0} laid out at {1:0.#},{2:0.#}: {3}. Its id: {4}", d.Name, at.X, at.Y, Why.Placement(c, _data) + (boxes.Length > 0 ? ". It " + boxes : ""), string.Join(",", now));
    }

    static string StaffAt(BuildingSnap b) => b.Work != null ? ColonyPlan.SiteMark + b.Id : b.Id;

    string GiveSeat(CrewMemberSnap c, BuildingSnap b, bool now)
    {
        Give(b.Work != null ? new SiteSeatOrder(c.Index, b.Id) : new SeatOrder(c.Index, b.Id));
        if (now || c.ByYou || c.OrderWaiting || c.OrderForId != null) Give(new CrewOrder(c.Index, b.Id));
        return b.Work != null ? $"{c.Name} builds {b.Name} until it stands" : $"{c.Name} works at {b.Name} from now on";
    }

    string Send(ColonySnapshot s, string[] p)
    {
        var who = p[1].Split(',').Select(x => s.Colonists[int.Parse(x.Replace("crew:", ""), Inv)]).ToList();
        if (p.Length > 3)
        {
            double x = double.Parse(p[2], Inv), y = double.Parse(p[3], Inv);
            var go = Deck.Intent(s, who, null);
            if (go.Ok) foreach (var c in who) Give(new GoOrder(c.Index, x, y));
            return go.Ok ? Deck.Ordered(who, go) : "Refused: " + go.Words;
        }
        if (s.Buildings.FirstOrDefault(x => x.Id == p[2]) is not { } b) return "Nothing with that id";
        var it = Deck.Intent(s, who, b);
        if (!it.Ok) return "Refused, in red: " + it.Words;
        if (it.Take > 0) who = who.Take(it.Take).ToList();
        foreach (var c in who)
            if (it.Verb == OrderVerb.Rest) Give(new RestOrder(c.Index));
            else if (it.Verb is OrderVerb.Work or OrderVerb.Site) GiveSeat(c, b, now: true);
            else Give(new CrewOrder(c.Index, b.Id));
        return Deck.Ordered(who, it);
    }

    string Clear(int n)
    {
        var rows = (_voice ?? Speak(_host.Snapshot())).Needs;
        if (n < 1 || n > rows.Count) return "No such row";
        _heard.Clear(rows[n - 1]);
        return "Cleared. HALE-9 brings it up again if there is something new";
    }

    /// <summary>The View's own presses (GameSession.Press), the ones that do something to the colony.</summary>
    public string Press(ColonySnapshot s, string id)
    {
        BuildingSnap? B(string x) => s.Buildings.FirstOrDefault(b => b.Id == x);
        var b = _picked != null ? B(_picked) : null;
        int crew = _picked?.StartsWith("crew:", StringComparison.Ordinal) == true ? int.Parse(_picked[5..], Inv) : -1;
        string? veh = _picked?.StartsWith("veh:", StringComparison.Ordinal) == true ? _picked[4..] : null;
        string rest = id[(id.IndexOf(':') + 1)..];
        var p = id.Split(':');
        switch (p[0])
        {
            case "up" when b != null: Give(new BumpOrder(b.Id, -1)); return Card(_host.Snapshot(), b.Id).Split('\n').FirstOrDefault(x => x.Contains("riority", StringComparison.Ordinal)) ?? "ok";
            case "down" when b != null: Give(new BumpOrder(b.Id, +1)); return Card(_host.Snapshot(), b.Id).Split('\n').FirstOrDefault(x => x.Contains("riority", StringComparison.Ordinal)) ?? "ok";
            case "lift": Give(new BumpOrder(rest, -1)); return $"{B(rest)?.Name}: one priority up";
            case "bump": return Give(new BumpOrder(rest, +1));
            case "first" when p.Length == 1 && b?.Work != null: { bool on = !Deck.FirstKey(new[] { b }).On; Give(new BuildFirstOrder(b.Id, on)); return Deck.FirstToast(new[] { b }, on); }
            case "first" when p.Length > 1: { if (Deck.FirstStep(s, rest) is not { } on) return "nothing happens"; Give(new MakeFirstOrder(rest, on)); return Deck.FirstToast(s, rest, on); }
            case "switch" or "room":
            {
                if ((p.Length > 1 ? B(rest) : b) is not { } x) return "nothing picked";
                if (Deck.RoomLever(x) is { } rl) { if (rl.Can) Give(new StoreRoomOrder(x.Id, x.Room!.Stage is RoomStage.InUse or RoomStage.Opening)); return Deck.RoomToast(x); }
                if (!x.Switchable) return "It has no switch";
                Give(new SwitchOrder(x.Id, x.Off)); return $"{x.Name} switched {(x.Off ? "on" : "off")}";
            }
            case "remove" when b != null:
                if (b.Work != null) { Give(new CancelOrder(b.Id)); return Deck.CancelToast(s, _data, b.Id); }
                return Deck.DismantleNo(s, b) ?? $"Take {b.Name} down? [keep:{b.Id}] keeps the kit, [strip:{b.Id}] cuts it up";
            case "dismantle": return $"[keep:{rest}] keeps the kit, [strip:{rest}] cuts it up";
            case "cancel": Give(new CancelOrder(rest)); return Deck.CancelToast(s, _data, rest);
            case "keep" when p.Length == 3: { if (Deck.StockStep(s, p[1], p[2]) is not { } kg) return "nothing happens"; Give(new KeepOrder(p[2], kg)); return Deck.StockToast(s, p[2], kg); }
            case "keep" or "strip": { if (B(rest) is not { } x) return "gone"; if (Deck.DismantleNo(s, x) is { } no) return no; Give(new DismantleOrder(x.Id, p[0] == "strip")); return Deck.DismantleToast(x, p[0] == "strip"); }
            case "move":   // the game puts a ghost in the hand; here it goes to the first spot that takes it, or the one given: move:ID[:KIND[:X:Y]]
            {
                if (B(p[1]) is not { } x) return "gone";
                if (Deck.DismantleNo(s, x) is { } no) return no;
                string kind = p.Length > 2 ? p[2] : Deck.MovesAs(_data, x.Kind);
                (double X, double Y, double Rot) at;
                if (p.Length > 4) at = (double.Parse(p[3], Inv), double.Parse(p[4], Inv), 0);
                else if (Spots.Find(_data, s, kind, _host.World) is { } spot) at = spot;
                else return "no spot takes it";
                if (_host.CheckPlace(kind, at.X, at.Y, at.Rot) is { Ok: false } bad) return "red, " + Why.Placement(bad, _data, Deck.HolesNow(s));
                Give(new MoveOrder(x.Id, kind, at.X, at.Y, at.Rot));
                return Deck.MoveToast(_data, x, kind);
            }
            case "stop" when crew >= 0: if (!s.Colonists[crew].CanStop) return "greyed out: nothing to stop"; Give(new StopOrder(crew)); return Deck.Stopped(new[] { s.Colonists[crew] });
            case "rest" when crew >= 0: return Give(new RestOrder(crew));
            case "home" when crew >= 0: return Card(s, s.Colonists[crew].HomeId);
            case "prio": { int ci = int.Parse(p[1], Inv), w = int.Parse(p[2], Inv), now = s.Colonists[ci].Priorities.Count > w ? s.Colonists[ci].Priorities[w] : 2, next = (now + int.Parse(p[3], Inv) + 4) % 4; Give(new PriorityOrder(ci, WorkKind.Names[w], next)); return Deck.PriorityToast(s.Colonists[ci], WorkKind.Names[w], next); }
            case "staff": { p = id.Split(':', 3); if (B(p[2]) is not { } x) return "gone"; int n = Deck.StaffStep(x, p[1]); Give(new StaffOrder(StaffAt(x), n)); return Deck.StaffToast(s, x, n); }
            case "seat": { if (B(rest) is not { } x) return "gone"; var (who, _) = Deck.SeatChoices(s, x, 12); return string.Join("\n", who.Select(w => $"[{w.Id}] {w.Name}, {w.Doing}{(w.Busy ? " (busy)" : "")} hover: {w.Tip}")); }
            case "seatany": return Press(s, "staff:open:" + rest);
            case "seatgive": { p = id.Split(':', 3); return B(p[2]) is { } x ? GiveSeat(s.Colonists[int.Parse(p[1], Inv)], x, false) : "gone"; }
            case "unseat": Give(new SeatOrder(int.Parse(p[1], Inv), "")); return $"{s.Colonists[int.Parse(p[1], Inv)].Name}: a free hand again";
            case "night": { if (B(rest) is not { } x) return "gone"; Give(new NightOrder(x.Id, x.NightStaff == 0)); return Deck.NightToast(s, x, x.NightStaff == 0); }
            case "std": { int level = Math.Clamp((p[1] == "water" ? s.WaterStandard : s.FoodStandard) + int.Parse(p[2], Inv), 0, 2); Give(new StandardOrder(p[1], level)); return Deck.StandardToast(p[1], level); }
            case "depot": { if (s.Earth?.Depot.FirstOrDefault(d => d.Item == rest) is not { } line) return "not sold"; if (Deck.DepotRefusal(s, _data, line) is { } no) return no; Give(new DepotOrder(rest)); return Deck.DepotBought(s, s.Earth, line); }
            case "back": { var (words, late) = Deck.TakenBack(s, _data, rest); if (!late) Give(new DepotBackOrder(rest)); return words; }
            case "manifest": if (rest.StartsWith("+depot:", StringComparison.Ordinal)) return Press(s, rest[1..]); if (Deck.CutOff(s) is { } deaf) return deaf; return Give(new ManifestOrder(rest[1..], rest[0] == '-' ? -1 : 1));
            case "upgrade": { if (B(rest) is not { } x || Deck.Upgrade(s, _data, x) is not { } up) return "nothing to upgrade"; if (up.No != null) return up.No; Give(new PlaceOrder(up.To.Id, x.X, x.Y, x.RotDeg)); return $"{up.To.Name} laid out over the {x.Name}: {up.Cost}"; }
            case "fit" or "unfit": { if (B(p[1]) is not { } x || Deck.UpgradeRows(s, _data, x).FirstOrDefault(r => r.Def.Id == p[2]) is not { } row) return "nothing to fit"; if (row.No == null) Give(new FitOrder(p[1], p[2], p[0] == "fit")); return row.No ?? $"{row.Def.Label} for the {x.Name}: the crew carry over {row.Takes}"; }
            case "refit": { if (B(p[1]) is not { } to || B(p[3]) is not { } from || Deck.UpgradeRows(s, _data, to).FirstOrDefault(r => r.Press == id) is not { } row) return "nothing to move"; if (row.No == null) Give(new FitOrder(p[3], p[2], false), new FitOrder(p[1], p[2], true)); return row.No ?? Deck.RefitToast(row.Def, to, from); }
            case "power": if (!_data.Spine.Modes.Any(m => m.Id == rest)) return "no such place on the switch"; Give(new PowerModeOrder(rest)); return Deck.SwitchToast(rest);
            case "hands":
                if (rest.Length == 0 || rest == "hands") return string.Join("\n", Deck.HandsOffer(s, _data).Choices.Select(w => $"[{w.Press}] {w.Head}: {w.Blurb} " + string.Join("; ", w.Rows.Select(r => $"{r.Left}: {r.Right}"))));
                if (rest == "storm") return string.Join("\n", Deck.StormReadyOffer(s, Forecast(), _data).Choices.Select(w => $"[{w.Press}] {w.Head}: {w.Blurb} " + string.Join("; ", w.Rows.Select(r => $"{r.Left}: {r.Right}"))));
                if (rest != "off") return Press(s, rest);
                foreach (var c in Deck.IdleHands(s)) Give(new DayOffOrder(c.Index, true));
                return "the day off for them";
            case "dayoff": { int who = p.Length > 1 ? int.Parse(rest, Inv) : crew; if (who < 0) return NoKey; Give(new DayOffOrder(who, double.IsNaN(s.Colonists[who].OffTillS))); return Deck.DayOffToast(s.Colonists[who]); }
            case "robots": return Deck.RobotOffer(s, _data) is { } off ? off.Title + "\n" + off.Lead + "\n" + Dump(off.Choices) : "No kit to give, or no machine that could take it now";
            case "crewto": { if (B(rest) is not { } x) return "gone"; var hands = Deck.Hands(s, x); foreach (var w in hands) Give(new CrewOrder(w.Index, x.Id)); return Deck.HandsToast(x, hands); }
            case "check": { var trip = Deck.CheckTrip(s, _data, id); foreach (var (w, at) in trip) Give(new CrewOrder(w.Index, at.Id)); return Deck.CheckToast(trip); }
            case "core": { bool stop = Sands(s, int.Parse(rest, Inv)) is var sand && (sand ? s.SandHunt : s.IceHunt) is { Keep: false } h && h.Deposit == int.Parse(rest, Inv); Give(new IceHuntOrder(int.Parse(rest, Inv), false, !stop) { Sand = Sands(s, int.Parse(rest, Inv)) }); return Deck.HuntToast(s, _data, !stop, false, int.Parse(rest, Inv)); }
            case "auto" when rest.StartsWith("core:", StringComparison.Ordinal): { bool stop = (Sands(s, int.Parse(rest[5..], Inv)) ? s.SandHunt : s.IceHunt) is { Keep: true } kept && kept.Deposit == int.Parse(rest[5..], Inv); Give(new IceHuntOrder(int.Parse(rest[5..], Inv), true, !stop) { Sand = Sands(s, int.Parse(rest[5..], Inv)) }); return Deck.HuntToast(s, _data, !stop, true, int.Parse(rest[5..], Inv)); }
            case "auto" when rest.StartsWith("survey:", StringComparison.Ordinal): { string rv = rest[7..]; bool stop = s.Vehicles.FirstOrDefault(v => v.Id == rv)?.KeepSurvey == true; return Give(KeepSurveyOrder.For(_data, rv, !stop, _host.SolS)); }
            case "callin": { var out_ = Deck.OutOnOrders(s); foreach (var w in out_) Give(new StopOrder(w.Index)); return out_.Count > 0 ? Deck.Stopped(out_) : "nobody is out there on your word"; }
            case "brush": { Give(new CrewOrder(int.Parse(p[1], Inv), p[2])); return "on the way to the reactor"; }
            case "clean": { var (trips, why) = Deck.CleanTrips(s); foreach (var (w, x) in trips) Give(new CrewOrder(w.Index, x.Id)); return trips.Count > 0 ? $"{trips.Count} go and wipe panels" : why; }
            case "lab": Give(LabOrder.Read(rest)); return Deck.LabToast(s, _data, rest) is { Length: > 0 } said ? said : "ok";
            case "survey" when p.Length > 1 || veh != null: { veh = p.Length > 1 ? rest : veh!; if (ColonyHost.Survey(_data, _host.World, s, veh) is not { } loop) return ColonyHost.NoSurveyWords(_data, _host.World, s, veh); Give(new VehicleRouteOrder(veh, VehicleRouteOrder.Encode(loop.Loop))); if (loop.Cost.Morning) Give(new VehicleMorningOrder(veh)); return "It goes round the next hint; a driver walks out first"; }
            case "keepsurvey" when veh != null: return Give(KeepSurveyOrder.For(_data, veh, true, _host.SolS));
            case "site": { if (s.Sites.FirstOrDefault(x => x.Id == rest) is not { } known) return "gone"; bool dawn = Deck.SiteVehicle(s, _data, known) == null; if (Deck.SiteVehicle(s, _data, known, morning: dawn) is not { } go) return Deck.SiteRefusal(s, _data, known) ?? "no vehicle"; Give(new VehicleGoOrder(go.Vehicle.Id, known.X, known.Y)); if (dawn) Give(new VehicleMorningOrder(go.Vehicle.Id)); return $"{go.Vehicle.Name}: to the {known.Label}"; }
            case "place": return Place(s, ("place:" + rest).Split(':'));
            case "pick" or "goto" or "select": return Card(s, _picked = rest);
            case "person": return Card(s, _picked = "crew:" + rest);
            case "tab": return rest == "needs" ? Look(s, false) : Tab(s, rest);
            case "tech": return Tech(s);
            default: return NoKey;
        }
    }

    static string Dump(object? x, int deep = 0)
    {
        if (x == null) return "";
        if (x is string or ValueType) return Convert.ToString(x, Inv) ?? "";
        if (x is IEnumerable list) return string.Join("\n", list.Cast<object>().Select(y => "- " + Dump(y, deep + 1)));
        return deep > 2 ? "" : string.Join(", ", x.GetType().GetProperties().Where(q => q.GetIndexParameters().Length == 0).Select(q => (q.Name, V: Dump(q.GetValue(x), deep + 1))).Where(q => q.V.Length > 0).Select(q => $"{q.Name}: {q.V}"));
    }

    // ---- time, and what somebody watching saw in it

    /// <summary>What the screens offer to start right now: a kit or the goods for a kind that does not stand yet, research, a robot to give, a row of HALE-9's with a key that
    /// can be pressed. Not: more of the same, free marks on the ground, spending for its own sake, sending people about.</summary>
    IReadOnlyList<string> ToDo(ColonySnapshot s)
    {
        var o = Menu().Where(d => !d.Marked && s.Buildings.All(b => b.Kind != d.Id) && State(s, d).Badge == "READY").Select(d => "place " + d.Name.ToLowerInvariant()).ToList();
        if (s.Tech is { Job: null } t) o.AddRange(Deck.Tree(t, _data).Select(b => (b, P: Deck.TreePress(s, _data, b))).Where(x => x.P?.StartsWith("lab:", StringComparison.Ordinal) == true).Take(2).Select(x => "research " + x.b.Def.Label));
        if (Deck.RobotOffer(s, _data) is { Choices.Count: > 0 }) o.Add("give a robotics kit to a machine");
        foreach (var b in s.Buildings.Where(b => b.Work == null)) if (Deck.Upgrade(s, _data, b) is { No: null } up) o.Add("build " + up.To.Name.ToLowerInvariant());
        foreach (var n in Deck.Flat(Deck.Speak(s, _f, _data, false, _heard).Needs))
            if (n.Press is { } pr && (pr.StartsWith("fit:", StringComparison.Ordinal) || pr.StartsWith("first:", StringComparison.Ordinal) || pr.StartsWith("switch:", StringComparison.Ordinal))) o.Add($"{n.Verb} (HALE-9)");
        return o.Distinct().ToList();
    }

    string Report(ColonySnapshot s)
    {
        string r = _pace.Report(s.Sol);
        if (_dir != null) { File.WriteAllText(Path.Combine(_dir, "pace.txt"), r); File.WriteAllText(Path.Combine(_dir, "pace.svg"), _pace.Strip(s.Sol)); }
        return r;
    }

    string Wait(ColonySnapshot s, string[] p)
    {
        if (p.Length < 4 || !double.TryParse(p[1], NumberStyles.Float, Inv, out double hours) || !double.TryParse(p[2].TrimEnd('x', 'X'), NumberStyles.Float, Inv, out double speed) || !_data.Clock.Speeds.Contains(speed))
            return $"wait H SPEED WHY: a speed is one of {string.Join(", ", _data.Clock.Speeds.Select(x => x + "x"))}, and say in a few words why that fast";
        hours = Math.Clamp(hours, 0.1, 72);
        const double stepS = 600;
        int per = Math.Max(1, (int)Math.Round(stepS / _host.TickS));
        _pace.Go(s.Sol, speed, string.Join(' ', p.Skip(3)));
        double end = _host.TimeS + hours * _host.SolS / 24;
        var film = s.Colonists.Select(_ => new List<string>()).ToList();
        var last = s.Colonists.Select(_ => "").ToArray();
        var tags = new Dictionary<string, string>();
        string Plain(string x) => System.Text.RegularExpressions.Regex.Replace(x, @"[\d.,]+", "#");
        foreach (var b in s.Buildings) if (Deck.Tag(b, s.Cuts.Where(c => c.BuildingId == b.Id).ToList(), s) is { } t0) tags[b.Id] = Plain(t0.Text);
        var (seen, strip) = (new List<string>(), new List<string>());
        int logWas = s.Log.Count; double lastLog = s.Log.Count > 0 ? s.Log.Max(x => x.Sol) : -1, stripAt = double.NegativeInfinity;
        var loud = Loud(s);
        string? alarm = null;
        while (_host.TimeS < end && alarm == null)
        {
            _host.Step(per);
            s = _host.Snapshot();
            _checks.Look(s, Forecast());
            _pace.Ran(s, per * _host.TickS, () => ToDo(s));
            for (int i = 0; i < Math.Min(film.Count, s.Colonists.Count); i++)
            {
                string now = Deck.StatusIn(s, s.Colonists[i]);
                now = System.Text.RegularExpressions.Regex.Replace(now, @"[\d.,]+ ?(%|kg|h|min|m)\b?", "#");
                if (now != last[i]) { film[i].Add($"{Clock(s)} {now}"); last[i] = now; }
            }
            foreach (var b in s.Buildings)
                if (Deck.Tag(b, s.Cuts.Where(c => c.BuildingId == b.Id).ToList(), s) is { } t)
                {
                    string words = Plain(t.Text);
                    if (!tags.TryGetValue(b.Id, out var was) || was != words) { if (seen.Count < 60) seen.Add($"{Clock(s)} {b.Name} ({b.Id}): {t.Text}{T(t.Tone)}"); tags[b.Id] = words; }
                }
                else if (tags.Remove(b.Id) && seen.Count < 60) seen.Add($"{Clock(s)} {b.Name} ({b.Id}): tag gone");
            if (_host.TimeS - stripAt >= Math.Max(3600, hours * 300))
            {
                stripAt = _host.TimeS;
                strip.Add($"{Clock(s)} " + string.Join(" · ", Deck.Strip(s, _f, _data).Where(c => c.Sky == null && c.Value.Length > 0).Select(c => $"{c.Label} {c.Value}{c.Unit}")));
            }
            var loudNow = Loud(s);
            alarm = loudNow.Except(loud).FirstOrDefault();
            loud = loudNow;
        }
        if (alarm != null) _pace.Alarm(s.Sol, alarm);
        var o = new StringBuilder($"SOL {Deck.CalendarSol(s.Sol, s.LocalHour)} {Clock(s)}{(alarm != null ? " · STOPPED BY AN ALARM, back to 1x: " + alarm : "")}\nTHE CREW, as you watched them\n");
        for (int i = 0; i < film.Count; i++) o.AppendLine($"  crew:{i} {s.Colonists[i].Name}: {string.Join(" -> ", film[i].TakeLast(40))}");
        o.AppendLine("TAGS THAT CAME AND WENT"); foreach (var x in seen) o.AppendLine("  " + x);
        o.AppendLine("THE TOP STRIP"); foreach (var x in strip) o.AppendLine("  " + x);
        var news = s.Log.Where(x => x.Sol > lastLog + 1e-9).ToList();
        if (news.Count > 0) foreach (var c in Deck.Log(s)) Column(o, c with { Rows = c.Rows.Take(Math.Min(12, news.Count)).ToList() });
        return o.ToString();
    }

    HashSet<string> Loud(ColonySnapshot s) => Deck.Speak(s, _f, _data, false, null).Needs.Where(n => n.Tone >= Tone.Critical).Select(n => System.Text.RegularExpressions.Regex.Replace(n.Title, @"[\d.,]+", "#")).ToHashSet();
}
