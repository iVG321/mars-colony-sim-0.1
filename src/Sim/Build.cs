using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Building (ARCHITECTURE.md section 2): a placed building is a site, a temporary store with a target (its kit) plus a work seat.
/// There is no build allocator. The kit crosses from the cargo pad to the site crate by crate in the crew's hands: a colonist waiting at
/// the pad asks for a crate through the solver, in the construction band like any other demand, so a short pad or a bumped site
/// decides who gets the last crate by band. The seat's tools draw power in the same band, and the work goes as fast as the crew at it
/// and the power they got. A finished site stands; a finished teardown is gone, its kit back on the pad or cut up (Dismantle.cs). Either way the layout
/// changes, so the model is compiled again and the state carried across by key (Relayout).
/// </summary>
public sealed partial class Colony
{
    const double KitEps = 1e-9;

    // ---- orders ------------------------------------------------------------------------------------------------------------------

    /// <summary>The ground's word on a building's box (World layer): what levelling it costs, or why it cannot stand here (rocks, slope, too far
    /// from the base). A dig site (header digs) stands out in the field instead: over a deposit of its family that the crew have found
    /// (found(k): surveyed or radar found). Every other building stands within world.base_reach of one that is there.</summary>
    public static PlaceCheck TerrainCheck(GameData data, MarsColony.World.Land land, string kind, double x, double y, double rot, IReadOnlyList<Footprint> others, Func<int, bool>? found = null)
    {
        if (!data.Buildings.TryGetValue(kind, out var d)) return PlaceCheck.Fine;
        static PlaceCheck No(string why) => new(PlaceProblem.Terrain, null, why, 0, 0);
        if (d.Upgrades != null)   // on ground levelled long ago
            return PlaceCheck.Fine with { Level = new LevelWork(others.FirstOrDefault(o => o.Kind == d.Upgrades && Math.Abs(o.X - x) < 0.01 && Math.Abs(o.Y - y) < 0.01).Z, 0, 0, 0) };
        var rules = land.Map.Slopes;
        var box = TurnedBox.Of(d, x, y, rot);
        string? field = null;
        if (d.Digs != null)
        {
            string family = d.DigsFamily!;
            int k = land.Map.Scout.DepositAt(x, y, family);
            if (k < 0 || found == null || !found(k))
                return No(k < 0 ? $"not over {family}: {(char.ToLowerInvariant(d.Name[0]) is 'a' or 'e' or 'i' or 'o' or 'u' ? "an" : "a")} {d.Name.ToLowerInvariant()} stands on a found deposit" : $"this {family} is not found yet: survey it or drive the radar over it");
        }
        else if (d.PipesHome && land.Map.OnFlat(x, y)) return No("no use here: it stands by an ice well and brings its water home");
        else if (!d.OwnGrid && !land.Map.OnFlat(x, y))
        {
            double nearest = double.MaxValue, hostGap = double.MaxValue;
            foreach (var o in others)
            {
                if (!data.Buildings.TryGetValue(o.Kind, out var od) || o.Field != null || od.OwnGrid && !(od.PowerReachM > 0 && d.FitsFieldGrid)) continue;
                double gap = box.GapTo(TurnedBox.Of(od, o.X, o.Y, o.Rot)).Gap;
                if (od.OwnGrid) { if (gap <= od.PowerReachM && gap < hostGap) (field, hostGap) = (o.Id, gap); continue; }
                nearest = Math.Min(nearest, gap);
                if (nearest <= rules.BaseReachM) break;
            }
            // out of the base's reach a power kind feeds the field building it stands by (an ice well's own grid)
            if (nearest <= rules.BaseReachM) field = null;
            if (field == null && d.PipesHome) return No("it stands by an ice well, within reach of its cables, and brings its water home");
            if (field == null && nearest > rules.BaseReachM && nearest < double.MaxValue)
                return No(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"too far out: {nearest:0} m from the nearest building, cables and pipes reach {rules.BaseReachM:0} m"));
        }
        // rooms that dock share one floor
        double? join = null;
        foreach (var o in Placement.DockedTo(data, kind, x, y, rot, others))
        {
            if (join is { } z && Math.Abs(z - o.Z) > rules.HatchStepM)
                return No(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"its hatches do not line up: the rooms it joins stand {Math.Abs(z - o.Z):0.0} m apart in height"));
            join ??= o.Z;
        }
        var (work, why) = land.PadFor(box, join, d.Digs != null ? rules.DigMaxDeg : rules.BuildMaxDeg);
        return why != null ? No(why) : PlaceCheck.Fine with { Level = work, Field = field };
    }

    /// <summary>Deposit k is on the player's map: surveyed on foot or found by a rover's radar.</summary>
    bool DepositKnown(int k) => k >= 0 && (k < _depFound.Length && _depFound[k] || k < _depRadar.Length && _depRadar[k]);

    void BuildOrder(Order o, List<LayoutEntry> layout, ref List<string>? rooms)
    {
        var m = M;
        var data = m.Data;
        switch (o)
        {
            case PlaceOrder p:
            {
                p = p with { Kind = Placement.ToolFor(data, p.Kind, p.X, p.Y, Placement.Turn360(p.Rot), KnownGround()) };
                if (!data.Buildings.TryGetValue(p.Kind, out var def) || def.Menu == null || !def.Buildable) return;
                double rot = Placement.Turn360(p.Rot);
                var stand = layout.Select(e => new Footprint(e.Id, e.Kind, e.X, e.Y, e.Rot) { Z = e.Z, Field = e.Field.Length > 0 ? e.Field : null }).ToList();
                var check = Placement.Check(data, p.Kind, p.X, p.Y, rot, stand, KnownGround());
                if (!check.Ok) return;
                // the ground as it is with every order of this tick taken so far (two tiles placed at once make one terrace)
                var ground = TerrainCheck(data, LandOf(layout), p.Kind, p.X, p.Y, rot, stand, DepositKnown);
                if (!ground.Ok) return;
                if (KindLock(p.Kind) != null) return;   // the tech map: its node not open, or a Mars-made kind not researched (Tech.cs)
                string id = NewId(p.Kind, layout);
                // a marked spot is only marked: nothing to carry, level or build
                layout.Add(new LayoutEntry(p.Kind, id, _sites.Nearest(p.X, p.Y), p.X, p.Y, rot, def.Marked ? LayoutEntry.Standing : LayoutEntry.UnderWay, null) { Z = ground.Level.Z, LevelS = def.Marked ? 0 : ground.Level.WorkS, Field = ground.Field ?? "" });
                return;
            }
            case CancelOrder c:
            {
                int at = layout.FindIndex(e => e.Id == c.BuildingId && e.State != LayoutEntry.Standing);
                if (at < 0) return;
                int b = Array.IndexOf(m.BId, c.BuildingId);
                if (b >= 0 && m.BWork[b] >= 0) ReturnKit(b); // a site placed this same tick has no kit yet
                if (layout[at].State == LayoutEntry.UnderWay || data.Buildings[layout[at].Kind].Fit != null) { layout.RemoveAt(at); return; }
                // it was coming down: it stands again as it was, and a room fills from the tanks behind shut hatches, as a new one does
                bool room = data.Buildings[layout[at].Kind].Pressurised && b >= 0 && m.NetVolume[m.SiteNet[m.BSite[b], m.ResO2]] > 0;
                layout[at] = layout[at] with { State = LayoutEntry.Standing, Shut = room };
                if (room) (rooms ??= new()).Add(c.BuildingId);
                return;
            }
            case DismantleOrder d:   // a room is empty and shut by now (ReadyToDismantle)
            {
                int at = layout.FindIndex(e => e.Id == d.BuildingId && e.State == LayoutEntry.Standing);
                if (at < 0) return;
                if (layout.Any(e => e.State == LayoutEntry.UnderWay && data.Buildings[e.Kind].Upgrades == layout[at].Kind && Math.Abs(e.X - layout[at].X) < 0.01 && Math.Abs(e.Y - layout[at].Y) < 0.01)) return;   // being upgraded: cancel that first
                if (JobAt(layout, layout[at])) return;   // an upgrade is being fitted or taken out
                int b = Array.IndexOf(m.BId, d.BuildingId);
                if (b < 0) return;
                if (m.BIndoor[b]) LeaveStored(b);
                bool spot = data.Buildings[layout[at].Kind].Marked;   // cleared at once
                if (spot || !m.StoresTillDown(b)) EmptyStores(b, x => layout.Any(e => e.Id == m.BId[x]));   // else it holds what it holds till it is down (Finish)
                if (spot) { layout.RemoveAt(at); return; }
                layout[at] = layout[at] with { State = d.Strip && SalvageDef.HasKit(data, layout[at].Kind) ? LayoutEntry.Stripping : LayoutEntry.ComingDown, Shut = false };
                return;
            }
        }
    }

    /// <summary>An id no building ever had: a count that only goes up, past the names the start gave its own. So ids tell age (Model.CAge).</summary>
    string NewId(string what, List<LayoutEntry> layout)
    {
        string id;
        do id = $"{what}-{++_placed}"; while (layout.Any(e => e.Id == id) || Array.IndexOf(_sites.StartIds, id) >= 0);
        return id;
    }

    MarsColony.World.Land LandOf(IReadOnlyList<LayoutEntry> layout) => Model.LandOf(M.Data, M.World, layout, _oldPads);

    /// <summary>A cancelled site: its kit and materials, delivered and in the crew's hands, go back into their nets.</summary>
    void ReturnKit(int b)
    {
        var m = M;
        int w = m.BWork[b];
        for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++) { PutInNet(m.SiteNet[m.WSite[w], m.MRes[k]], _mHave[k]); _mHave[k] = 0; }   // piped air goes back into bottles, not the cabin
        _bDone[b] = 0;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (_cFor[i] != b) continue;
            if (_cCarry[i] > 0 && _cJob[i] == JobHaul && _cMat[i] >= 0) { PutInNet(m.MNet[_cMat[i]], _cCarry[i]); _cCarry[i] = 0; }
            _cJob[i] = JobNone; _cFor[i] = -1; _cMat[i] = -1;
        }
    }

    /// <summary>A spot that is only marked now (a storage yard, a slag heap) and was a building site in an older save: what was carried there goes back to its stores, and the spot is there.</summary>
    void MarkHalfBuilt()
    {
        var m = M;
        List<LayoutEntry>? layout = null;
        for (int i = 0; i < _lId.Length; i++)
        {
            if (_lState[i] != LayoutEntry.UnderWay || !m.Data.Buildings[_lKind[i]].Marked) continue;
            if (Array.IndexOf(m.BId, _lId[i]) is var b and >= 0 && m.BWork[b] >= 0) ReturnKit(b);
            layout ??= Entries();
            layout[i] = layout[i] with { State = LayoutEntry.Standing, LevelS = 0 };
        }
        if (layout == null) return;
        Relayout(layout);
        Preview();
    }

    /// <summary>A building coming down gives up what it holds to the other stores on its nets that stay: mass goes outside if they are full, charge is lost.</summary>
    void EmptyStores(int b, Func<int, bool> stays)
    {
        var m = M;
        for (int i = 0; i < m.StoreCount; i++)
        {
            if (m.SBuilding[i] != b || _level[i] == 0) continue;
            double amount = _level[i];
            _level[i] = 0;
            if (m.ResKind[m.SRes[i]] == ResourceKind.Data) continue; // airtime is not saved up
            int n = m.SNet[i];
            double room = 0;
            for (int k = m.NetStoreStart[n]; k < m.NetStoreStart[n + 1]; k++) { int j = m.NetStoreList[k]; if (Takes(j)) room += Math.Max(0, m.SCap[j] - _level[j]); }
            double put = Math.Min(amount, room);
            if (room > 0)
                for (int k = m.NetStoreStart[n]; k < m.NetStoreStart[n + 1]; k++)
                {
                    int j = m.NetStoreList[k];
                    if (Takes(j)) _level[j] += put * Math.Max(0, m.SCap[j] - _level[j]) / room;
                }
            if (amount <= put) continue;
            if (m.ResKind[m.SRes[i]] == ResourceKind.Energy) _eLoss += amount - put; else _vented[_spillVent] += amount - put;
        }
        bool Takes(int j) => m.SBuilding[j] != b && !m.SAir[j] && stays(m.SBuilding[j]);
    }

    // ---- the queue ---------------------------------------------------------------------------------------------------------------

    [NotSaved] int[] _workQueue = Array.Empty<int>(), _workPlace = Array.Empty<int>();   // the works in building order (site by site, as Model.SiteWorkList), and each one's place in its site's line (from 1; 0: too far to walk, a driver's)
    [NotSaved] bool[] _workFirst = Array.Empty<bool>();                                  // marked "Build first"
    [NotSaved] bool[] _workLate = Array.Empty<bool>();                                   // work that asks in a band under construction's (upgrades.json work_as): after every other site
    [NotSaved] int _queueVersion = -1, _queueRides, _firstSeen;
    [NotSaved] Model? _queueModel;

    /// <summary>The order the crew take the sites in: those the player wants first, then by the player's priority up or down, then the oldest;
    /// what can wait by its own data (upgrades.json work_as: regolith bags) goes after the rest.
    /// Never by what a building is: the bands rank what it draws, not when it is built (Ivo, 2026-12-26). Made again when the plan or the layout changes.</summary>
    int[] WorkQueue()
    {
        var m = M;
        int rides = 0;   // who can only be ridden to now: those stand in no queue
        foreach (int r in m.RideList) rides = rides * 31 + (RideNow(r) ? r + 1 : 0);
        if (_queueVersion == Plan.Version && ReferenceEquals(_queueModel, m) && _queueRides == rides) return _workQueue;
        _queueVersion = Plan.Version; _queueModel = m; _queueRides = rides;
        var rank = new int[m.WorkCount]; var bump = new int[m.WorkCount];
        _workFirst = new bool[m.WorkCount]; _workLate = new bool[m.WorkCount]; _workPlace = new int[m.WorkCount];
        Array.Fill(rank, int.MaxValue);
        int nth = 0;
        foreach (var id in Plan.BuildFirst)
            if (Array.IndexOf(m.BId, id) is var b and >= 0 && m.BWork[b] is var w and >= 0) { rank[w] = nth++; _workFirst[w] = true; }
        int construction = m.Spine.BandIndex(m.Spine.BandOf["construction"]);
        for (int w = 0; w < m.WorkCount; w++)
        {
            bump[w] = Plan.BumpOf(m.BId[m.WBuilding[w]]);
            _workLate[w] = !m.WDown[w] && m.BDef[m.WBuilding[w]].Fit?.WorkAs != null && m.BBand[m.WBuilding[w]] > construction;
        }
        _workQueue = (int[])m.SiteWorkList.Clone();
        for (int s = 0; s < m.SiteId.Length; s++)
        {
            int s0 = m.SiteWorkStart[s], n = m.SiteWorkStart[s + 1] - s0;
            if (n == 0) continue;
            _workQueue.AsSpan(s0, n).ToArray().OrderBy(w => rank[w]).ThenBy(w => bump[w]).ThenBy(w => _workLate[w]).ToArray().CopyTo(_workQueue, s0);   // stable: layout order is age
            int place = 0;
            for (int k = s0; k < s0 + n; k++) if (!RideNow(m.WBuilding[_workQueue[k]])) _workPlace[_workQueue[k]] = ++place;
        }
        return _workQueue;
    }

    /// <summary>The sites to build first changed: whoever works or fetches for a site by their own pick looks again (a load in hand is put down first).</summary>
    void FirstFromPlan()
    {
        if (Plan.FirstStamp == _firstSeen) return;
        _firstSeen = Plan.FirstStamp;
        for (int i = 0; i < _alive.Length; i++) if (_cJob[i] is JobBuild or JobHaul) Repick(i);
    }

    /// <summary>The first site in the queue with something for this colonist to do: a seat if the kit there lets the work go on, else a load it has room for.</summary>
    (byte Job, int W, int Mat) PickSite(int i, bool doBuild, bool doHaul)
    {
        var m = M;
        int site = _home[i];
        if (!doBuild && !doHaul) return (JobNone, -1, -1);
        var queue = WorkQueue();
        for (int k = m.SiteWorkStart[site]; k < m.SiteWorkStart[site + 1]; k++)
        {
            int w = queue[k], b = m.WBuilding[w];
            if (SiteHeld(b) || m.BIndoor[b] && Holed(b) || RideNow(b) || _wStaff[w] >= 0 || StoppedOff(i, JobBuild, b)) continue;   // one with a number is its own people's (Staff.cs); a shut room takes no work
            if (doBuild && (_cAt[i] == b && _cPhase[i] == AtPlace ? CanProgress(w) : WorthBuilding(w)) && _wBuilders[w] < m.WSeats[w]) return (JobBuild, w, -1);
            if (m.WDown[w] || !doHaul) continue;
            // a load of the material furthest behind that its source has and its store has room for (a full cart, or the last of it)
            int pick = HaulPick(w, -1, true);
            if (pick >= 0 && !SiteHeld(Src(pick))) return (JobHaul, w, pick);
        }
        return (JobNone, -1, -1);
    }

    /// <summary>The band site work ranks at against a repair: construction's, moved by the player's bump.</summary>
    int SiteBand(int w) => Math.Clamp(M.BBand[M.WBuilding[w]] + Plan.BumpOf(M.BId[M.WBuilding[w]]), 1, M.Bands - 1);

    // ---- the work, each tick -----------------------------------------------------------------------------------------------------

    /// <summary>Who a load was asked for this tick, standing where it lies. Asked again after the solve, the answer could be another: with beams on the pad and in a tray, four loads off the pad left less there
    /// than in the tray, so the source (Src) was the tray, nobody got theirs, it all went back, and the same next tick: four people stood at the pad for 60 sols and their suits boiled off the base's water (1 Jan).</summary>
    [NotSaved] bool[] _atLoad = Array.Empty<bool>();

    /// <summary>Who is at each work this tick, from the colonists' own state: at the seat, on their way to it, waiting at a material's
    /// source for a load of it, walking to the source for it, and what is already in hands for it.</summary>
    void CountWork()
    {
        var m = M;
        Array.Clear(_wWorkers); Array.Clear(_wSpeed); Array.Clear(_wBuilders); Array.Clear(_mHaulers); Array.Clear(_mWaiting); Array.Clear(_mInflight);
        if (_atLoad.Length != _alive.Length) _atLoad = new bool[_alive.Length]; else Array.Clear(_atLoad);
        for (int i = 0; i < _alive.Length; i++)
        {
            int f = _cFor[i];
            if (f < 0 || !_alive[i]) continue;
            int w = m.BWork[f];
            if (w < 0) continue;
            if (_cJob[i] == JobBuild)
            {
                _wBuilders[w]++;
                if (_cPhase[i] == AtPlace && _cAt[i] == f && _cOut[i]) { _wSpeed[w] += SpiritSpeed(i) * PaceAt(f) * (_wWorkers[w] < m.WSeats[w] ? 1 : _crowdShare); _wWorkers[w]++; }
            }
            else if (_cJob[i] == JobHaul)
            {
                int k = _cMat[i];
                if (k < 0 || m.MWork[k] != w) continue;
                if (_cCarry[i] > 0) _mInflight[k] += _cCarry[i];
                else if (AtSource(i, k) && HandsDone(i)) { _mWaiting[k]++; _atLoad[i] = true; }
                else _mHaulers[k]++;
            }
        }
        CountFieldWork();   // drivers at far sites, kits on trailers (FieldWork.cs)
        // a kit is one thing: it goes whole to one site, the first in the queue. A site hauls its kit only while the pad holds all it still
        // needs past what sites of the same kit before it claimed (two sites placed on one kit once split it 3,100 + 100 kg and both stalled)
        Array.Clear(_kitClaim);
        foreach (int w in WorkQueue())
        for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++)
        {
            if (!m.MIsKit[k]) continue;
            double rest = m.MCap[k] - _mHave[k] - _mInflight[k];
            if (rest <= KitEps) { _mKitOk[k] = true; continue; }
            int n = m.MNet[k];
            _mKitOk[k] = NetLevelNow(n) - _kitClaim[n] >= rest - KitEps;
            if (_mKitOk[k]) _kitClaim[n] += rest;
        }
    }

    /// <summary>Colonist i stands at material k's source, on the right side of the lock, ready for a load.</summary>
    bool AtSource(int i, int k)
    {
        int src = Src(k);
        return src >= 0 && _cPhase[i] == AtPlace && _cAt[i] == src && _cOut[i] == StandsOut(i, src);
    }

    bool CanProgress(int w)
    {
        int b = M.WBuilding[w];
        double need = M.WNeedS[w];
        if (M.WDown[w]) return _bDone[b] < need;
        return _bDone[b] < WorkCap(w) - 1e-9;
    }

    /// <summary>There is enough to do for somebody to walk over: site_chunk_h of work (or site_chunk_share of all of it, if that is less) that the materials there allow, its
    /// levelling, or the last of it. Whoever is there already builds on whatever little there is; the rest help elsewhere till it is worth it (Ivo, 2026-12-27).</summary>
    bool WorthBuilding(int w)
    {
        if (!CanProgress(w)) return false;
        int b = M.WBuilding[w];
        return M.WDown[w] || _bDone[b] < Math.Min(M.WNeedS[w], M.BLevelS[b]) || MatFrac(w) >= 1 || WorkCap(w) - _bDone[b] >= Math.Min(_chunkS, _chunkShare * M.WNeedS[w]);
    }

    /// <summary>The player wants this building's site first.</summary>
    bool FirstSite(int b) => M.BWork[b] is var w and >= 0 && WorkQueue() != null && _workFirst[w];

    /// <summary>How far the work may go now (s): the levelling, which needs no materials, then as much of the rest as they let it.</summary>
    double WorkCap(int w)
    {
        double level = Math.Min(M.WNeedS[w], M.BLevelS[M.WBuilding[w]]);
        return level + (M.WNeedS[w] - level) * MatFrac(w);
    }

    /// <summary>How far a site's materials let the work go: the least delivered share of any of them. An upgrade's extra air does not hold the
    /// work up, only the opening (MatsIn).</summary>
    double MatFrac(int w)
    {
        var m = M;
        double f = 1;
        for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++) if (m.MAir[k] < 0) f = Math.Min(f, m.MCap[k] > 0 ? _mHave[k] / m.MCap[k] : 1);
        return f > 1 - KitEps ? 1 : f;   // all of it is there, whatever the last digit says: at 399.99999999999994 of 400 kg an ice drill stood at 97% for ten sols (1 Jan)
    }

    bool MatsIn(int w)
    {
        for (int k = M.WMatStart[w]; k < M.WMatEnd[w]; k++) if (_mHave[k] < M.MCap[k] - KitEps) return false;
        return true;
    }

    /// <summary>What one trip of material k should bring: a full cart, or what the site still lacks if less.</summary>
    double Load(int k) => Math.Min(_solidOf.Length > 0 && !M.MIsKit[k] && _solidOf[M.MRes[k]] is { } sd ? Math.Min(M.MCrate[k], sd.LoadKg) : M.MCrate[k], Math.Max(0, M.MCap[k] - _mHave[k]));

    [NotSaved] readonly Dictionary<int, int> _doneBy = new();   // who finished each work of this tick, till Finish

    /// <summary>Room left in a material's store at its site after what is already on its way.</summary>
    double MatRoom(int k) => Math.Max(0, M.MCap[k] - _mHave[k] - _mInflight[k]);

    /// <summary>What lies in store of a material that its site may take: not what is kept for repairs (spine sites_leave_kg), and never a held up site under a stock level set lower than that.</summary>
    double ForSiteKg(int k) => Math.Min(SrcKg(k), NetLevelNow(M.MNet[k]) - (M.ResSitesLeaveKg[M.MRes[k]] is var keep and > 0 && !M.MIsKit[k] && M.MNet[k] >= 0 ? Mark(M.MNet[k], keep) : 0));

    /// <summary>The apply phase's work step: crates into the hands of those waiting at the pad (what the solver granted), work done at the
    /// seats (as fast as the crew at them and the share of tool power they got). Returns the works that finished.</summary>
    [NotSaved] readonly Dictionary<int, double> _mTook = new();   // per material: kg that got into hands this tick
    List<int>? Work(double dt)
    {
        _doneBy.Clear();
        var m = M;
        for (int k = 0; k < m.MatCount; k++) if (m.MAir[k] >= 0) PipeAir(k, _r.Grant[m.MPickup[k]]);
        // a kit for a far site goes into the trailer at the pad (nobody walks there: the whole grant is the vehicle's)
        for (int k = 0; k < m.MatCount; k++)
        {
            int fb = m.WBuilding[m.MWork[k]];
            if (m.BRide[fb] && _mWaiting[k] == 0 && _r.Grant[m.MPickup[k]] is var g and > 0)
            { int fv = m.MSource[k] >= 0 ? PackerFor(fb, m.MSource[k]) : -1; if (fv >= 0) { PackIn(fv, m.MRes[k], g); if (!m.MIsKit[k]) TakeAt(Src(k), m.MNet[k], g, FromTrays(k)); } else PutInNet(m.MNet[k], g); }
        }
        bool anyPickup = false;
        for (int k = 0; k < m.MatCount && !anyPickup; k++) if (m.MAir[k] < 0 && _r.Grant[m.MPickup[k]] > 0) anyPickup = true;
        if (anyPickup)
            for (int i = 0; i < _alive.Length; i++)
            {
                if (!_alive[i] || _cJob[i] != JobHaul || _cCarry[i] > 0) continue;
                int k = _cMat[i];
                if (k < 0 || _mWaiting[k] == 0 || !_atLoad[i] || _cPhase[i] != AtPlace) continue;   // whoever the load was asked for, not whoever stands at the source now: see _atLoad
                _cCarry[i] = _r.Grant[m.MPickup[k]] / _mWaiting[k];
                if (_cCarry[i] > 0 && !m.MIsKit[k]) TakeAt(_cAt[i], m.MNet[k], _cCarry[i], FromTrays(k));
                if (_cCarry[i] > 0) { _cNext[i] = _time; _hdAt[i] = 0; _mTook[k] = _mTook.GetValueOrDefault(k) + _cCarry[i]; } // in their hands at last: off to the site
            }
        // skeleton 18: where a load is fetched can change between the asking and the taking (Src): what nobody took goes back to the store (all of it, or the share of one of two: the first load can move the source to the other digger)
        if (anyPickup)
            for (int k = 0; k < m.MatCount; k++)
                if (m.MAir[k] < 0 && !m.MIsKit[k] && m.MNet[k] >= 0 && _mWaiting[k] > 0 && _r.Grant[m.MPickup[k]] is var got and > 0 && got - _mTook.GetValueOrDefault(k) is var back && back > 1e-9 * got) PutInNet(m.MNet[k], back);
        _mTook.Clear();
        List<int>? done = null;
        for (int w = 0; w < m.WorkCount; w++)
        {
            int b = m.WBuilding[w];
            if (_wWorkers[w] > 0 && CanProgress(w))
            {
                StopUnder(b, _time + dt);
                double share = m.WToolsW[w] > 0 ? Share(m.WToolDemand[w]) : 1;
                double cap = m.WDown[w] ? m.WNeedS[w] : WorkCap(w);
                double was = _bDone[b];
                _bDone[b] = Math.Min(cap, _bDone[b] + _wSpeed[w] * dt * share);
                if (m.WSpoilKg[w] > 0 && _bDone[b] > was) Spoil(w, m.WSpoilKg[w] * (_bDone[b] - was) / m.WNeedS[w]);
            }
            if (_bDone[b] >= m.WNeedS[w] - 1e-6 && (m.WDown[w] ? !(BroughtBy(b) is var bv and >= 0 && !HomeToPack(bv)) : MatsIn(w))) { (done ??= new List<int>()).Add(b); _doneBy[b] = AtJob(JobBuild, b); }   // who, now: they walk off before the tick is over
        }
        return done;
    }

    /// <summary>Ground dug at an underground site (habitats, 12-21): the spoil comes in from Mars (the excavation intake, a negative vent) and
    /// goes to the site's store for it (the regolith heap) as far as it has room; the rest is tipped on the spoil heap beside the site.</summary>
    void Spoil(int w, double kg)
    {
        var m = M;
        int n = m.WSpoilNet[w];
        _vented[Array.IndexOf(m.VentLabels, "intake_excavation")] -= kg;
        double room = 0;
        if (n >= 0)
            for (int k = m.NetStoreStart[n]; k < m.NetStoreStart[n + 1]; k++) { int i = m.NetStoreList[k]; room += Math.Max(0, m.SCap[i] - _level[i]); }
        double put = Math.Min(kg, room);
        if (put > 0) PutInNetByRoom(n, put);
        if (kg > put) _vented[Array.IndexOf(m.VentLabels, "spoil")] += kg - put;
    }

    /// <summary>A colonist at a site with a load puts it in the site's store for it (what does not fit goes back to its net).</summary>
    void Drop(int i)
    {
        var m = M;
        int k = _cMat[i];
        double carry = _cCarry[i];
        _cCarry[i] = 0;
        if (k < 0) return;
        double put = Math.Min(carry, Math.Max(0, m.MCap[k] - _mHave[k]));
        _mHave[k] += put;
        if (carry > put) PutInNet(m.MNet[k], carry - put);
    }

    /// <summary>Sites that finished stand; teardowns that finished are gone, their kit back on the pad or stripped.</summary>
    void Finish(List<int> finished)
    {
        var m = M;
        var layout = Entries();
        List<(string Id, string Kind)>? brings = null;   // pads that come with a vehicle
        List<string>? rooms = null; List<(int Site, int Res, double Kg)>? air = null;
        List<(string Site, UpgradeDef Up, string Old)>? again = null;   // coverings that came off a building as it grew
        foreach (int b in finished)
        {
            int at = layout.FindIndex(e => e.Id == m.BId[b]);
            if (at < 0) continue;
            var def = m.Data.Buildings[m.BKind[b]];
            if (m.BState[b] == LayoutEntry.UnderWay)
            {
                int w = m.BWork[b];
                for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++)
                {
                    if (m.MAir[k] >= 0) (air ??= new()).Add((m.BSite[b], m.MAir[k], _mHave[k])); else _builtKg += _mHave[k];   // cylinders emptied into the bigger room
                    _mHave[k] = 0;
                }
                _bDone[b] = 0;
                TechBuilt(def.Id);
                NoteBy(LogKind.Built, def.Name, _doneBy.GetValueOrDefault(b, -1));
                if (def.Fit != null) { FitDone(layout, at, def, true); continue; }
                layout[at] = layout[at] with { State = LayoutEntry.Standing };
                // a new room stands empty behind shut hatches, and opens once the tanks have filled it (Mothball.cs)
                if (def.Pressurised && def.Upgrades == null && m.NetVolume[m.SiteNet[m.BSite[b], m.ResO2]] > 0) { layout[at] = layout[at] with { Shut = true }; (rooms ??= new()).Add(m.BId[b]); }
                if (def.Upgrades != null)
                {
                    // the step up takes the old one's place: its id, so everything kept by id carries over (stores, people, bunks, switches, workers)
                    int was = layout.FindIndex(e => e.Kind == def.Upgrades && Math.Abs(e.X - layout[at].X) < 0.01 && Math.Abs(e.Y - layout[at].Y) < 0.01);
                    if (was >= 0)
                    {
                        var off = new List<(string Upgrade, string Old)>();   // what lay over the smaller building's walls
                        var grown = layout[at] = layout[at] with { Id = layout[was].Id, Shut = layout[was].Shut, LevelS = layout[was].LevelS, Fits = FitsCarried(layout[was], def.Id, m.BSite[b], off) };
                        layout.RemoveAt(was);
                        foreach (var (up, old) in off)
                        {
                            string id = NewId(up, layout);
                            layout.Add(new LayoutEntry(m.Data.Upgrades[up].JobKind(grown.Kind), id, grown.Site, grown.X, grown.Y, grown.Rot, LayoutEntry.UnderWay, null) { Z = grown.Z, Field = grown.Field });
                            (again ??= new()).Add((id, m.Data.Upgrades[up], old));
                        }
                    }
                }
                if (def.Special?.Brings is { } vk) (brings ??= new()).Add((m.BId[b], vk));
            }
            else
            {
                if (BroughtBy(b) is var gone and >= 0) RemoveVehicle(gone);
                // down: the kit back on the pad, or cut up, the Mars materials and upgrades back to their stores (Dismantle.cs)
                _bDone[b] = 0;
                int s = m.BSite[b];
                if (def.Fit != null) { GiveBack(def.Fit, def.Upgrades!, s); FitDone(layout, at, def, false); continue; }
                PayOut(b, layout[at].FitList);
                if (layout[at].LevelS > 0) { var p = layout[at].Pad(m.Data); _oldPads = [.. _oldPads, p.X0, p.Y0, p.X1, p.Y1, p.Z]; }   // its ground stays levelled
                layout.RemoveAt(at);
            }
        }
        // last, so nothing paid out above is left in a tank that goes: what they stored moves to the ones that stay
        foreach (int b in finished) if (m.BState[b] != LayoutEntry.UnderWay && m.BDef[b].Fit == null) EmptyStores(b, x => !finished.Contains(x));
        Relayout(layout, rooms);
        if (air != null) foreach (var (site, res, kg) in air) PutInNet(M.SiteNet[site, res], kg);
        if (again != null) foreach (var (site, up, old) in again) LieReady(site, up, old);
        if (brings != null) foreach (var (id, vk) in brings) AddVehicle(vk, Array.IndexOf(M.BId, id));
    }

    // ---- relayout ----------------------------------------------------------------------------------------------------------------

    /// <summary>Compiles the model for a new layout and carries every piece of state across by key: stores and generators by their
    /// building's id and place among its parts, buildings and airlocks by id, vents by label, the colonists' places by building id.
    /// A store that disappears must be empty by now (the order that removed it moved its contents), else the ledger would break.</summary>
    void Relayout(List<LayoutEntry> layout, List<string>? newRooms = null, double newPacks = double.NaN)
    {
        bool older = !double.IsNaN(newPacks);   // the layout of an older save, read as it was, becomes today's
        var old = M;
        var m = new Model(old.Data, _sites, layout, old.VentLabels, _oldPads, _upAll);
        m.NavFrom(old);

        var sOld = Index(old.SKey);
        var level = new double[m.StoreCount]; var before = new double[m.StoreCount];
        var kept = new bool[old.StoreCount];
        for (int i = 0; i < m.StoreCount; i++)
            if (sOld.TryGetValue(m.SKey[i], out int j)) { level[i] = _level[j]; before[i] = _levelBefore[j]; kept[j] = true; }
        for (int j = 0; j < old.StoreCount; j++)
            if (!kept[j] && _level[j] != 0) throw new LedgerException($"relayout lost {old.SKey[j]} holding {_level[j]}");
        // an upgrade that made room came out: what no longer fits goes back to its net (charge: lost)
        var over = new List<(int Site, int Res, double Kg)>();
        for (int i = 0; i < m.StoreCount; i++)
        {
            if (m.SAir[i] || !sOld.TryGetValue(m.SKey[i], out int j) || m.SCap[i] >= old.SCap[j] - 1e-9 || level[i] <= m.SCap[i]) continue;
            if (m.ResKind[m.SRes[i]] == ResourceKind.Energy) _eLoss += level[i] - m.SCap[i]; else over.Add((m.BSite[m.SBuilding[i]], m.SRes[i], level[i] - m.SCap[i]));
            level[i] = m.SCap[i];
        }
        // a battery built during play stands up holding the charge it shipped with: energy that came with the kit, so the energy
        // ledger's starting store grows by it (an empty bank joined to the net dropped the battery's share under the industry floor).
        // newPacks: the share the packs of an older save come with instead (Save.cs)
        for (int i = 0; i < m.StoreCount; i++)
        {
            if (m.ResKind[m.SRes[i]] != ResourceKind.Energy) continue;
            if (sOld.TryGetValue(m.SKey[i], out int held))
            {
                // an upgrade put more cells into it: those come charged like a new battery's
                if (m.SCap[i] <= old.SCap[held] + 1e-9 || m.BKind[m.SBuilding[i]] == old.BKind[old.SBuilding[held]]) continue;
                double more = (m.SCap[i] - old.SCap[held]) * m.SArrives[i];
                level[i] += more; _stored0 += more;
                continue;
            }
            // called off while it came down in an older save: its charge was given up then
            if (Array.IndexOf(old.BId, m.BId[m.SBuilding[i]]) is var was and >= 0 && old.BState[was] is LayoutEntry.ComingDown or LayoutEntry.Stripping) continue;
            double charge = (double.IsNaN(newPacks) ? m.SArrives[i] : newPacks) * m.SCap[i];
            level[i] = charge; _stored0 += charge;
        }

        var bOld = Index(old.BId);
        var done = new double[m.BuildingCount];
        var bMap = new int[old.BuildingCount];
        Array.Fill(bMap, -1);
        for (int b = 0; b < m.BuildingCount; b++)
            if (bOld.TryGetValue(m.BId[b], out int j)) { done[b] = _bDone[j]; bMap[j] = b; }
        // a site's materials by their key; a material gone must be empty by now (cancel and finish moved it)
        var mOld = Index(old.MKey);
        var have = new double[m.MatCount]; var mMap = new int[old.MatCount];
        Array.Fill(mMap, -1);
        for (int k = 0; k < m.MatCount; k++)
            if (mOld.TryGetValue(m.MKey[k], out int j))
            {
                have[k] = _mHave[j]; mMap[j] = k;
                if (have[k] <= m.MCap[k] + KitEps) continue;
                over.Add((m.WSite[m.MWork[k]], m.MRes[k], have[k] - m.MCap[k])); have[k] = m.MCap[k];   // an older save's site, and the building takes less of it now
            }
        for (int j = 0; j < old.MatCount; j++)
            if (mMap[j] < 0 && _mHave[j] != 0 && older) over.Add((old.WSite[old.MWork[j]], old.MRes[j], _mHave[j]));   // or none at all: back to its store
            else if (mMap[j] < 0 && _mHave[j] != 0) throw new LedgerException($"relayout lost {old.MKey[j]} ({_mHave[j]} kg)");

        // heat: a volume keeps its temperature by its building; a new room starts at what its walls see, the outside air or the ground (the heat ledger takes it in)
        var volT = new double[m.VolumeCount];
        var vPic = new double[13][];
        for (int k = 0; k < vPic.Length; k++) vPic[k] = new double[m.VolumeCount];
        var vOldPic = new[] { _volMachW, _volCrewW, _volLsW, _volCfW, _volLossW, _volRadW, _volLsAsk, _volCfAsk, _volRadWant, _volRadCap, _volPipeW, _volPipeLs, _volPipeCf };
        var keptVol = new bool[old.VolumeCount];
        for (int v = 0; v < m.VolumeCount; v++)
        {
            int ov = bOld.TryGetValue(m.BId[m.VBuilding[v]], out int ob) ? old.BVolume[ob] : -1;
            if (ov >= 0) { volT[v] = _volT[ov]; _heat0 += (m.VCap[v] - old.VCap[ov]) * volT[v]; keptVol[ov] = true; for (int k = 0; k < vPic.Length; k++) vPic[k][v] = vOldPic[k][ov]; }
            else { volT[v] = Rates.WallsSeeK(_outsideK, m.GroundMeanK, m.VDamp[v]); _heat0 += m.VCap[v] * volT[v]; }   // under soil, the ground's (habitats)
        }
        for (int ov = 0; ov < old.VolumeCount; ov++) if (!keptVol[ov]) _heat0 -= old.VCap[ov] * _volT[ov];
        // wear by its key, jobs by theirs; spares at a job that is gone go back to its site's pad
        var wOld = Index(old.WpKey);
        var wear = new double[m.WearCount]; var wearRun = new double[m.WearCount];
        for (int k = 0; k < m.WearCount; k++)
            if (wOld.TryGetValue(m.WpKey[k], out int j)) { wear[k] = _wear[j]; wearRun[k] = _wearRun[j]; } else wear[k] = 1;
        var jOld = Index(old.JKey);
        var jSp = new double[m.JobCount]; var jDone = new double[m.JobCount]; var jMap = new int[old.JobCount];
        Array.Fill(jMap, -1);
        for (int k = 0; k < m.JobCount; k++)
            if (jOld.TryGetValue(m.JKey[k], out int j)) { jSp[k] = _jSpares[j]; jDone[k] = _jDone[j]; jMap[j] = k; }
        var lostSpares = new List<(int Site, double Kg)>();
        var lostLoads = new List<(int Site, int Res, double Kg)>();
        for (int j = 0; j < old.JobCount; j++) if (jMap[j] < 0 && _jSpares[j] > 0) lostSpares.Add((old.JSite[j], _jSpares[j]));

        RelayoutPools(old, m);
        RelayoutSoil(old, m, over);
        var gOld = Index(old.GKey);
        var dust = new double[m.GBuilding.Length]; var age = new double[m.GBuilding.Length]; var genW = new double[m.GBuilding.Length];
        var cold = new double[m.GBuilding.Length]; var waste = new double[m.GBuilding.Length]; var capped = new bool[m.GBuilding.Length];
        for (int g = 0; g < m.GBuilding.Length; g++)
        {
            if (gOld.TryGetValue(m.GKey[g], out int j)) { dust[g] = _dust[j]; age[g] = _genAge[j]; genW[g] = _genWBy[j]; waste[g] = _genWasteW[j]; capped[g] = _genCapped[j]; if (j < _genCold.Length) cold[g] = _genCold[j]; }
            else dust[g] = 1;
        }

        int A = m.ABuilding.Length;
        var lq = new int[A]; var lp = new double[m.APortStart[A]]; var ld = new long[A]; var lw = new double[A];
        for (int a = 0; a < A; a++)
            for (int j = 0; j < old.ABuilding.Length; j++)
                if (old.BId[old.ABuilding[j]] == m.BId[m.ABuilding[a]])
                {
                    lq[a] = _lockQueue[j]; ld[a] = _lockDone[j]; lw[a] = _lockWaitS[j];
                    for (int k = 0; k < Math.Min(m.APorts[a], old.APorts[j]); k++) lp[m.APortStart[a] + k] = _lockProgress[old.APortStart[j] + k];
                }

        var vented = new double[m.VentLabels.Length];
        for (int v = 0; v < old.VentLabels.Length; v++) vented[Array.IndexOf(m.VentLabels, old.VentLabels[v])] = _vented[v]; // kept first, in order

        // the colonists: where they are and where they head, by building id; a building gone sends them home (or to the lock, outside)
        for (int i = 0; i < _bed.Length; i++) if (_bed[i] >= 0) _bed[i] = bMap[_bed[i]];   // beds follow their home by id
        RelayoutComms(old, m, bMap);
        RelayoutFlare(bMap);   // and so do flare shelters, holes and closed-up rooms
        RelayoutHull(bMap);
        StopsRelayout(bMap);
        for (int i = 0; i < _alive.Length; i++)
        {
            int site = _home[i];
            int home = _bed[i] >= 0 ? _bed[i] : m.SiteHome[site];
            int fallback = _cOut[i] && m.SiteAirlock[site] >= 0 ? m.ABuilding[m.SiteAirlock[site]] : home;
            _cAt[i] = bMap[_cAt[i]] >= 0 ? bMap[_cAt[i]] : fallback;
            int goal = bMap[_cGoal[i]];
            if (goal < 0) { _cGoal[i] = home; _cNext[i] = Math.Min(_cNext[i], _time); }
            else _cGoal[i] = goal;
            if (_cMat[i] >= 0)
            {
                // a load in hand for a material that is gone goes back to its resource's store at the site
                int k = mMap[_cMat[i]];
                if (k < 0 && _cCarry[i] > 0 && _cJob[i] == JobHaul) { lostLoads.Add((site, old.MRes[_cMat[i]], _cCarry[i])); _cCarry[i] = 0; }
                _cMat[i] = k;
            }
            if (_cFor[i] >= 0)
            {
                int f = bMap[_cFor[i]];
                if (f < 0) { _cJob[i] = JobNone; _cFor[i] = -1; } else _cFor[i] = f;
            }
            if (_cByYou[i] >= 0) _cByYou[i] = bMap[_cByYou[i]];           // gone: their own day again
            if (_cOrder[i] >= 0 && (_cOrder[i] = bMap[_cOrder[i]]) < 0) _cOrderKind[i] = OrderNone;
            if (_cOrderFor[i] >= 0 && bMap[_cOrderFor[i]] < 0)
            {
                // the building of a standing order is gone (cancelled, taken down): said on the card
                _cEndWhy[i] = (byte)OrderEndWhy.Gone; _cEndJob[i] = _cEndJobNow(i); _cEndFor[i] = -1; _cEndName[i] = old.BName[_cOrderFor[i]]; _cEndT[i] = _time;
                _cOrderFor[i] = -1;
            }
            else if (_cOrderFor[i] >= 0) _cOrderFor[i] = bMap[_cOrderFor[i]];
            if (_cEndFor[i] >= 0) _cEndFor[i] = bMap[_cEndFor[i]];
            if (_cTask[i] >= 0)
            {
                int k = jMap[_cTask[i]];
                if (k < 0)
                {
                    if (_cCarry[i] > 0) { lostSpares.Add((old.JSite[_cTask[i]], _cCarry[i])); _cCarry[i] = 0; }
                    _cTask[i] = -1; _cJob[i] = JobNone; _cFor[i] = -1;
                }
                else _cTask[i] = k;
            }
        }

        var (post, care) = StaffRelayout(old, m, bMap);
        DarkRelayout(old, m, bMap);
        M = m; _posed = false;   // the last answer speaks of the old layout; the preview below asks again
        _cPost = post; _oCare = care;
        // a battery's level less the one before is what the cards show as charging: what came with it, or went with cells taken out, did not flow
        for (int i = 0; i < m.StoreCount; i++)
            if (m.ResKind[m.SRes[i]] == ResourceKind.Energy) before[i] = level[i] - (sOld.TryGetValue(m.SKey[i], out int j) ? _level[j] - _levelBefore[j] : 0);
        _level = level; _levelBefore = before;
        _mHave = have; _bDone = done;
        _dust = dust; _genAge = age; _genCold = cold; _genWBy = genW; _genWasteW = waste; _genCapped = capped;
        _volT = volT;
        (_volMachW, _volCrewW, _volLsW, _volCfW, _volLossW, _volRadW, _volLsAsk, _volCfAsk, _volRadWant, _volRadCap, _volPipeW, _volPipeLs, _volPipeCf)
            = (vPic[0], vPic[1], vPic[2], vPic[3], vPic[4], vPic[5], vPic[6], vPic[7], vPic[8], vPic[9], vPic[10], vPic[11], vPic[12]);
        _wear = wear; _wearRun = wearRun; _jSpares = jSp; _jDone = jDone;
        _lockQueue = lq; _lockProgress = lp; _lockDone = ld; _lockWaitS = lw;
        _vented = vented;
        foreach (var (site, kg) in lostSpares) PutInNet(m.SiteNet[site, m.ResSpares], kg);
        foreach (var (site, res, kg) in lostLoads) PutInNet(m.SiteNet[site, res], kg); // resource indices are the same in both models (data, not layout)
        foreach (var (site, res, kg) in over) PutInNet(m.SiteNet[site, res], kg);
        if (m.ResId.Length != old.ResId.Length)   // an older save meets a new resource: it stands after those the save knows
        {
            Array.Resize(ref _made, m.ResId.Length);
            var aboard = new double[VehicleCount * m.ResId.Length];
            for (int v = 0; v < VehicleCount; v++) Array.Copy(_vCargo, v * old.ResId.Length, aboard, v * m.ResId.Length, old.ResId.Length);
            _vCargo = aboard;
        }
        Scratch(m);
        if (newRooms != null) foreach (var id in newRooms) FillNew(Array.IndexOf(m.BId, id));
        AssignBeds(); // a new home's bunks go to anyone who had none
        _p.Size(m.NetCount, m.DemandCount, m.ConvCount, m.Bands);
        SetLayout(layout);
        _ventLabels = m.VentLabels;
        _layoutVersion++;
        Plan.KeepFirst(id => Array.IndexOf(m.BId, id) is var b and >= 0 && m.BWork[b] >= 0);
        VehiclesRelayout();
    }

    static Dictionary<string, int> Index(string[] keys)
    {
        var d = new Dictionary<string, int>(keys.Length, StringComparer.Ordinal);
        for (int i = 0; i < keys.Length; i++) d[keys[i]] = i;
        return d;
    }

    /// <summary>Takes the orders waiting in the plan now, without a step, and shows their effect (a site placed while paused stands on the
    /// map at once). The next step would take them first thing anyway, so the run is the same either way. atS (the moment the player gave
    /// them, between this tick and the next): crew orders are taken at that moment, not at the colonists' next think (Orders.cs).</summary>
    public void TakeOrdersNow(double atS = double.NaN)
    {
        _orderAtS = atS;
        try { TakeOrders(); }
        finally { _orderAtS = double.NaN; }
        Preview();
    }

    /// <summary>The picture without a step: the solver's answer to the state as it stands (generation, wants, cuts), so the first frame
    /// of a new colony and the frame after a layout change show real numbers. Takes no orders and moves nothing.</summary>
    void Preview()
    {
        Pose();
        _solver.Solve(_p, _r, M.CAge);
        _loadW = 0;
        for (int n = 0; n < M.NetCount; n++)
            if (M.ResKind[M.NetRes[n]] == ResourceKind.Energy) _loadW += (_r.FromFree[n] + _r.FromStore[n]) / M.Dt;
        _posed = true;
    }
}
