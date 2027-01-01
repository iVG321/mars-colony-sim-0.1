using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>Many at once: buildings picked together (a double click, Shift, a box) and one key for all of them, sites cancelled with a dragged box, a row dragged
/// out, the way back (Ctrl+Z), and the tools of the pad with nothing picked. Ordinary orders, one for each building; nothing here is saved.</summary>
public partial class GameSession
{
    // ---- the buildings picked with _selected, whose card is open. A new pick lets them go.
    HashSet<string>? _alike; string? _alikeOf;
    List<BuildingSnap>? _alikeBands; int _alikeLayout; HashSet<string>? _alikeShown;
    HashSet<string>? Alike => _alike != null && _alikeOf == _selected ? _alike : null;

    /// <summary>The building picked, first, and those picked with it.</summary>
    List<BuildingSnap> PickedBuildings(ColonySnapshot s)
    {
        var ids = Alike;
        return s.Buildings.Where(x => x.Id == _selected || ids != null && ids.Contains(x.Id)).OrderByDescending(x => x.Id == _selected).ToList();
    }

    BuildingSnap? PickedBuilding(ColonySnapshot s) => _selected == null || _selected.Contains(':') ? null : s.Buildings.FirstOrDefault(x => x.Id == _selected);

    static bool Waits(BuildingSnap b) => b.Work is { Down: false };

    /// <summary>All of its kind on the screen, sites apart from what stands. The key again lets the others go; more: added to what is picked.</summary>
    void PickAlike(ColonySnapshot s, BuildingSnap of, bool toggle, bool more = false)
    {
        if (toggle && Alike != null) { _alike = null; return; }
        var view = GetViewport().GetVisibleRect().Size;
        var seen = new Rect2(0, _hud.StripBottomY, view.X, _hud.DeckTopY - _hud.StripBottomY);
        var ids = s.Buildings.Where(x => x.Kind == of.Kind && x.Work == null == (of.Work == null) && Waits(x) == Waits(of) && (x.Id == of.Id || OnScreen(x, seen))).Select(x => x.Id).ToHashSet();
        if (more && Alike is { } had) ids.UnionWith(had);
        if (more && PickedBuilding(s) is { } one && Waits(one) == Waits(of)) ids.Add(one.Id);
        if (ids.Count < 2) { Said?.Invoke($"No other {of.Name} on the screen"); return; }
        PickMany(s, ids, ids.Contains(_selected ?? "") ? _selected! : of.Id);
    }

    bool OnScreen(BuildingSnap x, Rect2 seen)
    {
        var p = new Vector3((float)x.X, (float)x.Z, (float)-x.Y);
        return !_rig.Camera.IsPositionBehind(p) && seen.HasPoint(_rig.Camera.UnprojectPosition(p));
    }

    void PickMany(ColonySnapshot s, HashSet<string> ids, string first)
    {
        Select(first);
        if (ids.Count > 1) (_alike, _alikeOf) = (ids, first);
        _moreOpen = false;
        if (ids.Count > 1) Said?.Invoke($"{Deck.ManyNames(PickedBuildings(s))} picked");
    }

    /// <summary>Shift and a click: this one in or out of what is picked.</summary>
    void PickAlso(ColonySnapshot s, BuildingSnap b)
    {
        var all = PickedBuildings(s);
        if (all.Count == 0) { Select(b.Id); return; }
        var ids = all.Select(x => x.Id).ToHashSet();
        if (!ids.Remove(b.Id))
        {
            if (Waits(all[0]) != Waits(b)) { Said?.Invoke("Waiting sites and standing buildings are picked apart"); return; }
            ids.Add(b.Id);
        }
        if (ids.Count == 0) { _selected = null; _alike = null; _hudDirty = true; return; }
        string first = ids.Contains(all[0].Id) ? all[0].Id : all.First(x => ids.Contains(x.Id)).Id;
        Select(first);
        if (ids.Count > 1) (_alike, _alikeOf) = (ids, first);
        _moreOpen = false;
    }

    /// <summary>The one whose card was open is gone (cancelled, taken down): the next of them stands in for it.</summary>
    void KeepPicked(ColonySnapshot s)
    {
        if (Alike is not { } ids || s.Buildings.Any(b => b.Id == _selected)) return;
        if (s.Buildings.FirstOrDefault(b => ids.Contains(b.Id)) is { } next) _selected = _alikeOf = next.Id; else _alike = null;
        _hudDirty = true;
    }

    // ---- a box over buildings
    readonly List<BuildingSnap> _inBox = new();

    /// <summary>The buildings whose middle is inside a screen box. Sites: only those waiting or being built; else whichever there are more of, sites or what stands.</summary>
    List<BuildingSnap> BuildingsInBox(ColonySnapshot s, Vector2 a, Vector2 b, bool sites)
    {
        var rect = new Rect2(a, Vector2.Zero).Expand(b);
        _inBox.Clear();
        int waiting = 0;
        foreach (var x in s.Buildings)
        {
            if (sites && !Waits(x) || !OnScreen(x, rect)) continue;
            _inBox.Add(x);
            if (Waits(x)) waiting++;
        }
        if (!sites && waiting > 0 && waiting < _inBox.Count) { bool keep = waiting * 2 > _inBox.Count; _inBox.RemoveAll(x => Waits(x) != keep); }
        return _inBox;
    }

    /// <summary>What letting the box go would do, by the pointer; nothing while there are people in it.</summary>
    OrderIntent? BoxIntent(ColonySnapshot s)
    {
        if (!_cancelling && _boxLit.Count > 0) return null;
        var all = BuildingsInBox(s, _pressAt, _boxEnd, _cancelling);
        return _cancelling ? new OrderIntent(OrderVerb.TakeDown, all.Count == 0 ? "No sites in it" : $"Cancel {SiteNames(all)}", true) { Warns = true }
            : all.Count == 0 ? null : new OrderIntent(OrderVerb.TakeDown, Deck.ManyNames(all) + (Waits(all[0]) ? all.Count == 1 ? ", a site" : ", sites" : ""), true);
    }

    /// <summary>A box with nobody in it takes the buildings. Shift: with those picked already.</summary>
    bool BoxBuildings(ColonySnapshot s, Vector2 a, Vector2 b)
    {
        var all = BuildingsInBox(s, a, b, false);
        if (all.Count == 0) return false;
        var had = Input.IsKeyPressed(Key.Shift) ? PickedBuildings(s) : new List<BuildingSnap>();
        if (had.Count > 0 && Waits(had[0]) != Waits(all[0])) { Said?.Invoke("Waiting sites and standing buildings are picked apart"); return true; }
        _group = null;
        PickMany(s, had.Concat(all).Select(x => x.Id).ToHashSet(), had.Count > 0 ? had[0].Id : all[0].Id);
        return true;
    }

    // ---- sites called off
    bool _cancelling;   // the pad's Cancel sites is on: a drag, or a click, takes sites away

    static string SiteNames(IReadOnlyList<BuildingSnap> sites) => sites.Count == 1 ? $"the {sites[0].Name} site" : sites.All(b => b.Kind == sites[0].Kind) ? $"{sites.Count} × {sites[0].Name}" : $"{sites.Count} sites";

    void Cancelling(bool on)
    {
        if (on) StopPlacing();
        _cancelling = on; _goHere = false;
        _hudDirty = true;
    }

    void CancelInBox(ColonySnapshot s, Vector2 a, Vector2 b)
    {
        var sites = BuildingsInBox(s, a, b, true).ToList();
        if (sites.Count == 0) { Said?.Invoke("No sites in that box"); return; }
        CancelSites(sites);
        if (!Input.IsKeyPressed(Key.Shift)) Cancelling(false);
    }

    void CancelSites(IReadOnlyList<BuildingSnap> sites)
    {
        if (sites.Count == 0) return;
        foreach (var b in sites) _live.Order(new CancelOrder(b.Id));
        Did(false, SiteNames(sites), sites.Select(b => new Spot(b.Kind, b.X, b.Y, b.RotDeg) { From = b.Work?.MoveFrom }));
        SoundDesk.Current?.Ui("click");
        if (sites.Count == 1 && sites[0].Work?.MoveFrom != null) { Said?.Invoke(Deck.MoveOffToast(_live.Latest, sites[0]) + ". Ctrl+Z: it goes on"); _hudDirty = true; return; }
        Said?.Invoke($"{char.ToUpperInvariant(SiteNames(sites)[0])}{SiteNames(sites)[1..]} called off; what was brought goes back to the stores. Ctrl+Z lays {(sites.Count == 1 ? "it" : "them")} out again");
        _hudDirty = true;
    }

    // ---- Ctrl+Z: the last placing or cancelling, then the one before it
    /// <summary>From: the machine packed up for it. Back: where the site of a move was before it went to another spot.</summary>
    readonly record struct Spot(string Kind, double X, double Y, double Rot) { public string? From { get; init; } public (double X, double Y, double Rot)? Back { get; init; } }
    sealed record Step(bool Placed, string Name, IReadOnlyList<Spot> At, long Orders);
    readonly List<Step> _steps = new();
    const int MostSteps = 30;
    bool _undoAsked;

    void Did(bool placed, string name, IEnumerable<Spot> at)
    {
        _steps.Add(new Step(placed, name, at.ToList(), _live.OrdersGiven));
        if (_steps.Count > MostSteps) _steps.RemoveAt(0);
        _hudDirty = true;
    }

    /// <summary>Every frame: an undo waits the moment it takes until the snapshot shows what is taken back.</summary>
    void Undo(ColonySnapshot s, long ordersIn)
    {
        if (!_undoAsked) return;
        if (_steps.Count == 0) { _undoAsked = false; Said?.Invoke("Nothing to take back"); return; }
        var step = _steps[^1];
        if (ordersIn < step.Orders) return;
        _undoAsked = false;
        _steps.RemoveAt(_steps.Count - 1);
        _hudDirty = true;
        int done = 0, stands = 0;
        foreach (var p in step.At)
        {
            if (!step.Placed)
            {
                if (!ColonyHost.CheckPlace(_data, s, p.Kind, p.X, p.Y, p.Rot, _host.World).Ok) continue;
                _live.Order(s.Buildings.Any(b => b.Id == p.From && b.Work == null) ? new MoveOrder(p.From!, p.Kind, p.X, p.Y, p.Rot) : new PlaceOrder(p.Kind, p.X, p.Y, p.Rot)); done++;
                continue;
            }
            if (s.Buildings.FirstOrDefault(b => b.Kind == p.Kind && Math.Abs(b.X - p.X) < 0.01 && Math.Abs(b.Y - p.Y) < 0.01) is not { } b) continue;
            if (p.Back is { } back) { if (b.Work is { CanResite: true }) { _live.Order(new MoveOrder(b.Id, p.Kind, back.X, back.Y, back.Rot)); done++; } else stands++; }
            else if (Waits(b)) { _live.Order(new CancelOrder(b.Id)); done++; }
            else if (b.Work == null && _data.Buildings[b.Kind].Marked) { _live.Order(new DismantleOrder(b.Id, false)); done++; }
            else stands++;
        }
        SoundDesk.Current?.Ui(done > 0 ? "click" : "refuse");
        string lost = step.At.Count > 1 && done > 0 && done < step.At.Count ? $", {done} of them" : "";
        Said?.Invoke(step.Placed
            ? done > 0 ? $"Taken back: {step.Name}{lost}" + (stands > 0 ? $"; {stands} built already" : "") : stands > 0 ? $"{step.Name}: built already. Take down is on its card" : $"{step.Name}: gone already"
            : done > 0 ? $"Laid out again: {step.Name}{lost}. The work on it starts over" : $"{step.Name}: something else stands there now");
    }

    // ---- how many are left, and a row dragged out on purpose
    (int Version, string Kind, long Orders) _kitKey; KitCount? _kits; double _kitsAt;
    (Spot From, StreetPlan? Plan, (double X, double Y) To)? _row;

    /// <summary>What is left to build another of the kind in the hand with, orders on their way counted.</summary>
    KitCount? KitsNow(ColonySnapshot s, BuildingDef def)
    {
        def = def.BendOf != null && _placing != null ? _data.Buildings[_placing] : def;
        var key = (s.LayoutVersion, def.Id, _live.OrdersInLatest);
        double wall = Time.GetTicksMsec() / 1000.0;
        if (key != _kitKey || wall - _kitsAt >= HudEveryS) (_kitKey, _kitsAt, _kits) = (key, wall, Deck.KitsLeft(s, def));
        if (_kits is not { } k) return null;
        int coming = _steps.Where(x => x.Placed && x.Orders > _live.OrdersInLatest).Sum(x => x.At.Count(p => (_data.Buildings[p.Kind].BendOf ?? p.Kind) == def.Id));
        return k with { Left = Math.Max(0, k.Left - coming) };
    }

    string _kitWords = ""; bool _kitsNone, _noKit;   // the same, by the pointer; and a click here would place nothing for want of a kit

    bool NoKitFor(ColonySnapshot s, BuildingDef def) => _moving == null && KitsNow(s, def) is { Limit: true, Left: 0 };

    void RowTo(ColonySnapshot s, BuildingDef def, double x, double y)
    {
        var (from, plan, to) = _row!.Value;
        if (plan == null || Math.Abs(to.X - x) + Math.Abs(to.Y - y) >= 0.5)
        {
            plan = Row.Plan(_data, s, _host.World, def.Id, from.X, from.Y, from.Rot, x, y);
            _row = (from, plan, (x, y));
        }
        int n = plan.Pieces.Count;
        string words = n == 0 ? "nothing fits along here" : $"{n} in a row" + RowKits(s, def, n) + (plan.Stop.Length > 0 ? ", " + plan.Stop : "");
        if (words != _placeWords) { _placeWords = words; _hudDirty = true; }
        var end = n > 0 ? (plan.Pieces[^1].X, plan.Pieces[^1].Y) : (x, y);
        _ghost.ShowStreet(def, _data, plan.Pieces, n > 0, words, end.Item1, end.Item2, _buildings.HeightOfKind(def.Id));
    }

    /// <summary>"; 4 kits left, 8 wait for more" when a drag goes past what is here.</summary>
    string RowKits(ColonySnapshot s, BuildingDef def, int n) => KitsNow(s, def) is not { } k ? "" : k.Left >= n ? $"; {k.Words}" : k.Left == 0 ? k.Limit ? $"; no {k.Word} here, all wait for one" : "; they wait for materials" : $"; {k.Words}, {n - k.Left} wait for more";

    /// <summary>The button came up after a drag: the whole row, kits or not.</summary>
    void LayRow()
    {
        var plan = _row?.Plan;
        _row = null;
        if (_placing == null || plan == null) return;
        if (plan.Pieces.Count == 0) { Said?.Invoke("Nothing fits along there"); SoundDesk.Current?.Ui("refuse"); return; }
        Lay(plan.Pieces);
        if (!Input.IsKeyPressed(Key.Shift)) StopPlacing();
    }

    /// <summary>These pieces ordered, said and kept for Ctrl+Z.</summary>
    void Lay(IReadOnlyList<StreetPiece> pieces)
    {
        var def = _data.Buildings[_placing!];
        string name = pieces.Count == 1 ? def.Name : $"{pieces.Count} × {def.Name}", kits = KitsNow(_live.Latest, def) is not { } k || k.Left >= pieces.Count ? "" : k.Left == 0 ? $"; {(pieces.Count == 1 ? "it waits" : "they wait")} for {(k.Limit ? k.Word + (pieces.Count == 1 ? "" : "s") : "materials")}"
            : $"; {k.Left} {(k.Limit ? "have a " + k.Word : "have materials")}, {pieces.Count - k.Left} wait";
        SoundDesk.Current?.Ui("place");
        foreach (var p in pieces) _live.Order(new PlaceOrder(p.Kind, p.X, p.Y, p.Rot));
        Did(true, name, pieces.Select(p => new Spot(p.Kind, p.X, p.Y, p.Rot)));
        Said?.Invoke($"{name} laid out{kits}. Ctrl+Z takes {(pieces.Count == 1 ? "it" : "them")} back");
    }

    /// <summary>One placed by a click. Shift: the next is in the hand at once, for as long as there are kits.</summary>
    void Placed(ColonySnapshot s, BuildingDef def)
    {
        if (_moving is { } was)   // packed up over there, and the site here waits for its crate
        {
            _live.Order(new MoveOrder(was, _ghostKind, _placeAt.X, _placeAt.Y, _ghostRot));
            if (s.Buildings.FirstOrDefault(b => b.Id == was) is { } from)
            {
                bool again = from.Work is { Down: false };
                Said?.Invoke(again ? Deck.ResiteToast(from) : Deck.MoveToast(_data, from, _ghostKind));
                Did(true, again ? "the new spot" : $"Moving the {Deck.Short(from)}", new[] { new Spot(_ghostKind, _placeAt.X, _placeAt.Y, _ghostRot) { Back = again ? (from.X, from.Y, from.RotDeg) : null } });
            }
            StopPlacing(); return;
        }
        Did(true, def.Name, new[] { new Spot(_ghostKind, _placeAt.X, _placeAt.Y, _ghostRot) });
        if (!Input.IsKeyPressed(Key.Shift)) { StopPlacing(); return; }
        if (KitsNow(s, def) is not { Left: 0 } k) return;
        Said?.Invoke(k.Limit ? $"That was the last {k.Word} for a {def.Name}" : $"{def.Name}: the materials in store are spoken for");
        StopPlacing();
    }

    // ---- the pad with nothing picked
    int _troubleAt = -1; string? _troubleWas;

    /// <summary>What the tools for the whole base could do now, for the pad.</summary>
    BaseTools Tools(ColonySnapshot s)
    {
        int sites = 0;
        foreach (var b in s.Buildings) if (Waits(b)) sites++;
        return new BaseTools(_steps.Count > 0 ? _steps[^1] is { Placed: true } p ? $"{p.Name} laid out" : $"{_steps[^1].Name} called off" : null, sites, Deck.IdleCount(s), _cancelling, _goHere);
    }

    /// <summary>The key on the pad: sends the cleaners out, or calls them all off while any are at it.</summary>
    void CleanKey(ColonySnapshot s)
    {
        if (Deck.Cleaners(s).Count == 0) { CleanPanels(s); return; }
        _live.Order(new StopCleaningOrder());
        Said?.Invoke("Cleaning called off: the panels stay dusty till you send somebody, or till the crew have slept");
    }

    void CleanPanels(ColonySnapshot s)
    {
        var (trips, why) = Deck.CleanTrips(s);
        double at = _live.TimeNowS;
        foreach (var (who, panel) in trips) _live.Order(new CrewOrder(who.Index, panel.Id, CrewLayer.WalkTime(who, at)));
        bool abed = trips.Count > 0 && trips[0].Who.Doing == CrewDoing.Sleeping;   // all of them, then
        Said?.Invoke(abed ? $"Everyone is asleep: {(trips.Count == 1 ? trips[0].Who.Name + " cleans" : trips.Count + " colonists clean")} the panels in the morning" : trips.Count == 0 ? why : trips.Count == 1 ? $"{trips[0].Who.Name} is off to clean the {trips[0].Panel.Name}" : $"{trips.Count} colonists are off to clean panels" + (s.CleaningsOpen > trips.Count ? $", {s.CleaningsOpen} are dusty" : ""));
    }

    void NextTrouble()
    {
        var all = Deck.Troubles(_hud.Needs);
        if (all.Count == 0)
        {
            if (_hud.Needs.Any(n => n.Tone >= Tone.Warning)) { if (!_hud.Hale.ListOpen) _hud.Hale.ToggleList(); }   // trouble, but nowhere to go and see it: his list
            else Said?.Invoke("No trouble anywhere");
            return;
        }
        // on from the one shown last, wherever the list has moved it since
        int was = all.FindIndex(n => n.BuildingId == _troubleWas);
        _troubleAt = was >= 0 ? (was + 1) % all.Count : _troubleAt + 1 < all.Count && _troubleAt >= 0 ? _troubleAt : 0;
        var next = all[_troubleAt];
        _troubleWas = next.BuildingId;
        string id = next.BuildingId!;
        if (id.StartsWith("who:", StringComparison.Ordinal)) id = "crew:" + id[4..].Split(',')[0];
        Select(id);
        LookAt(id.Contains(':') ? id : "building:" + id);
        Said?.Invoke(all.Count > 1 ? $"{next.Title} ({_troubleAt + 1} of {all.Count})" : next.Title);
    }

    /// <summary>Everyone with nothing to do, picked together: a right click gives all of them the same job. The camera goes to them if none is in the picture.</summary>
    void IdleCrew(ColonySnapshot s)
    {
        var idle = s.Colonists.Where(Deck.Idle).Select(c => c.Index).ToList();
        if (idle.Count == 0) { Said?.Invoke("Nobody is free now"); return; }
        if (idle.Count == 1) Select($"crew:{idle[0]}"); else { Select($"crew:{idle[0]}"); _selected = null; _group = idle; }
        _moreOpen = false;
        if (!idle.Any(i => ScreenOf($"crew:{i}") != null)) LookAt($"crew:{idle[0]}");
        Said?.Invoke(idle.Count == 1 ? $"{s.Colonists[idle[0]].Name} has nothing to do" : $"{idle.Count} colonists have nothing to do. Right click gives them all a job");
    }

    // ---- many taken down or switched off together: one card, one forecast without all of them
    List<string>? _askMany;

    List<BuildingSnap> Asked(ColonySnapshot s) => s.Buildings.Where(b => _askMany!.Contains(b.Id)).ToList();

    void AskDismantle(ColonySnapshot s, List<BuildingSnap> all)
    {
        var can = Deck.CanDismantle(s, all);
        if (can.Count == 0) { Said?.Invoke(all.Any(b => b.Indoor) ? "Rooms come down one at a time: pick one alone" : $"None of them can come down: {Deck.DismantleNo(s, all[0])}"); return; }
        if (can.All(b => _data.Buildings[b.Kind].Marked)) { foreach (var b in can) _live.Order(new DismantleOrder(b.Id, false)); Said?.Invoke($"{Deck.ManyNames(can)}: cleared"); return; }
        CloseAsk();
        _askLeft = all.Count - can.Count;
        _hud.Dismantle.Show(Deck.DismantleAll(s, _data, can, _askLeft, _live.Forecast, null));
        AskWithout(can);
    }
    int _askLeft;

    void DismantleMany(ColonySnapshot s, bool strip)
    {
        if (_askMany == null) return;
        var all = Deck.CanDismantle(s, Asked(s));
        foreach (var b in all) _live.Order(new DismantleOrder(b.Id, strip && SalvageDef.HasKit(_data, b.Kind)));
        Said?.Invoke(all.Count == 0 ? "None of them can come down now" : $"{Deck.ManyNames(all)}: the crew {(strip ? "strip them" : "take them apart")}");
        CloseAsk();
    }

    /// <summary>X with many picked: all off, or all on if every one of them is off. Power sources and homes ask first, with the forecast without them; rooms that can be
    /// closed up close as far as there are bunks, when nothing else is picked with them.</summary>
    void SwitchMany(ColonySnapshot s, List<BuildingSnap> all)
    {
        var rooms = all.Where(b => Deck.RoomLever(b) != null).ToList();
        if (rooms.Count == all.Count)
        {
            bool open = all[0].Room!.Stage is not (RoomStage.InUse or RoomStage.Opening);
            var go = open ? rooms.Where(b => b.Room!.Stage is not (RoomStage.InUse or RoomStage.Opening)).ToList() : Deck.CanClose(s, rooms);
            foreach (var b in go) _live.Order(new StoreRoomOrder(b.Id, !open));
            int stay = open ? 0 : rooms.Count(b => b.Room!.Stage is RoomStage.InUse or RoomStage.Opening) - go.Count;
            Said?.Invoke(go.Count == 0 ? "None can close: there are no free bunks for who sleeps there" : $"{Deck.ManyNames(go)}: {(open ? "opening" : "closing up")}" + (stay > 0 ? $"; {stay} stay open, no free bunks for who sleeps there" : ""));
            return;
        }
        var can = all.Where(b => b.Switchable && Deck.RoomLever(b) == null).ToList();
        if (can.Count == 0) return;
        bool on = can.All(b => b.Off);
        can.RemoveAll(b => b.Off != on);
        if (!on && can.Any(b => b.Beds > 0 || IsPowerSource(b)))
        {
            var (title, body, tone) = Deck.PowerLoss(s, can, false, _live.Forecast, null);
            _hud.Confirm.Show(title, body, tone, "Switch off");
            AskWithout(can);
            return;
        }
        foreach (var b in can) _live.Order(new SwitchOrder(b.Id, on));
        Said?.Invoke($"{Deck.ManyNames(can)}: switched {(on ? "on" : "off")}" + (rooms.Count > 0 ? $"; {rooms.Count} to close up by themselves" : ""));
    }

    // ---- "Go here" from the pad: the next left click is the right click
    bool _goHere;
}
