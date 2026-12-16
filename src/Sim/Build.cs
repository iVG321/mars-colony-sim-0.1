using MarsColony.Data;
using MarsColony.Plan;

namespace MarsColony.Sim;

/// <summary>
/// Building (ARCHITECTURE.md section 2): a placed building is a site, a temporary store with a target (its kit) plus a work seat.
/// There is no build allocator. The kit crosses from the cargo pad to the site crate by crate in the crew's hands: a colonist waiting at
/// the pad asks for a crate through the solver, in the construction band like any other demand, so a short pad or a bumped site
/// decides who gets the last crate by band. The seat's tools draw power in the same band, and the work goes as fast as the crew at it
/// and the power they got. A finished site stands; a finished teardown is gone and its kit is back on the pad. Either way the layout
/// changes, so the model is compiled again and the state carried across by key (Relayout).
/// </summary>
public sealed partial class Colony
{
    const double KitEps = 1e-9;

    // ---- orders ------------------------------------------------------------------------------------------------------------------

    void BuildOrder(Order o, List<LayoutEntry> layout)
    {
        var m = M;
        var data = m.Data;
        switch (o)
        {
            case PlaceOrder p:
            {
                if (!data.Buildings.TryGetValue(p.Kind, out var def) || def.Menu == null || def.KitResource == null) return;
                double rot = ((Math.Round(p.Rot / 90.0) * 90) % 360 + 360) % 360;
                var check = Placement.Check(data, p.Kind, p.X, p.Y, rot, layout.Select(e => new Footprint(e.Id, e.Kind, e.X, e.Y, e.Rot)));
                if (!check.Ok) return;
                string id;
                do id = $"{p.Kind}-{++_placed}"; while (layout.Any(e => e.Id == id));
                layout.Add(new LayoutEntry(p.Kind, id, _sites.Nearest(p.X, p.Y), p.X, p.Y, rot, LayoutEntry.UnderWay, null));
                return;
            }
            case CancelOrder c:
            {
                int at = layout.FindIndex(e => e.Id == c.BuildingId && e.State == LayoutEntry.UnderWay);
                if (at < 0) return;
                int b = Array.IndexOf(m.BId, c.BuildingId);
                if (b >= 0 && m.BWork[b] >= 0) ReturnKit(b); // a site placed this same tick has no kit yet
                layout.RemoveAt(at);
                return;
            }
            case DeconstructOrder d:
            {
                int at = layout.FindIndex(e => e.Id == d.BuildingId && e.State == LayoutEntry.Standing);
                if (at < 0) return;
                var def = data.Buildings[layout[at].Kind];
                if (!CanTakeDown(def)) return;
                int b = Array.IndexOf(m.BId, d.BuildingId);
                if (b < 0) return;
                EmptyStores(b);
                layout[at] = layout[at] with { State = LayoutEntry.ComingDown };
                return;
            }
        }
    }

    /// <summary>Only what came as a kit comes down, and never a room people live or breathe in.</summary>
    public static bool CanTakeDown(BuildingDef def) => def.KitResource != null && !def.Pressurised && !def.IsHome;

    /// <summary>A cancelled site: its kit, delivered and in the crew's hands, goes back into the pad's net.</summary>
    void ReturnKit(int b)
    {
        int w = M.BWork[b], net = M.WKitNet[w];
        if (net < 0) return;
        PutInNet(net, _bKit[b]);
        _bKit[b] = 0; _bDone[b] = 0;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (_cFor[i] != b) continue;
            if (_cCarry[i] > 0) { PutInNet(net, _cCarry[i]); _cCarry[i] = 0; }
            _cJob[i] = JobNone; _cFor[i] = -1;
        }
    }

    /// <summary>A building coming down gives up what it holds: mass to the other stores on its nets (outside if they are full), charge as loss.</summary>
    void EmptyStores(int b)
    {
        var m = M;
        for (int i = 0; i < m.StoreCount; i++)
        {
            if (m.SBuilding[i] != b || _level[i] == 0) continue;
            double amount = _level[i];
            _level[i] = 0;
            if (m.ResKind[m.SRes[i]] == ResourceKind.Energy) { _eLoss += amount; continue; }
            int n = m.SNet[i];
            double room = 0;
            for (int k = m.NetStoreStart[n]; k < m.NetStoreStart[n + 1]; k++) { int j = m.NetStoreList[k]; if (m.SBuilding[j] != b) room += Math.Max(0, m.SCap[j] - _level[j]); }
            double put = Math.Min(amount, room);
            if (room > 0)
                for (int k = m.NetStoreStart[n]; k < m.NetStoreStart[n + 1]; k++)
                {
                    int j = m.NetStoreList[k];
                    if (m.SBuilding[j] != b) _level[j] += put * Math.Max(0, m.SCap[j] - _level[j]) / room;
                }
            if (amount > put) _vented[_spillVent] += amount - put;
        }
    }

    // ---- the work, each tick -----------------------------------------------------------------------------------------------------

    /// <summary>Who is at each work this tick, from the colonists' own state: at the seat, on their way to it, waiting at the pad for a
    /// crate for it, walking to the pad for it, and the kit already in hands for it.</summary>
    void CountWork()
    {
        var m = M;
        Array.Clear(_wWorkers); Array.Clear(_wHaulers); Array.Clear(_wWaiting); Array.Clear(_wInflight); Array.Clear(_wBuilders);
        for (int i = 0; i < _alive.Length; i++)
        {
            int f = _cFor[i];
            if (f < 0 || !_alive[i]) continue;
            int w = m.BWork[f];
            if (w < 0) continue;
            if (_cJob[i] == JobBuild)
            {
                _wBuilders[w]++;
                if (_cPhase[i] == AtPlace && _cAt[i] == f && _cOut[i]) _wWorkers[w]++;
            }
            else if (_cJob[i] == JobHaul)
            {
                if (_cCarry[i] > 0) _wInflight[w] += _cCarry[i];
                else if (_cPhase[i] == AtPlace && _cOut[i] && _cAt[i] == m.SitePad[m.WSite[w]]) _wWaiting[w]++;
                else _wHaulers[w]++;
            }
        }
    }

    bool CanProgress(int w)
    {
        int b = M.WBuilding[w];
        double need = M.WNeedS[w];
        if (M.WDown[w]) return _bDone[b] < need;
        return _bDone[b] < need * Math.Min(1, _bKit[b] / M.WKitCap[w]) - 1e-9;
    }

    /// <summary>Room left in a site's kit store after what is already on its way.</summary>
    double KitRoom(int w) => M.WDown[w] ? 0 : Math.Max(0, M.WKitCap[w] - _bKit[M.WBuilding[w]] - _wInflight[w]);

    /// <summary>The apply phase's work step: crates into the hands of those waiting at the pad (what the solver granted), work done at the
    /// seats (as fast as the crew at them and the share of tool power they got). Returns the works that finished.</summary>
    List<int>? Work(double dt)
    {
        var m = M;
        bool anyPickup = false;
        for (int w = 0; w < m.WorkCount; w++)
        {
            int d = m.WPickupDemand[w];
            if (d >= 0 && _r.Grant[d] > 0) anyPickup = true;
        }
        if (anyPickup)
            for (int i = 0; i < _alive.Length; i++)
            {
                int f = _cFor[i];
                if (f < 0 || !_alive[i] || _cJob[i] != JobHaul || _cCarry[i] > 0) continue;
                int w = m.BWork[f];
                if (w < 0 || _wWaiting[w] == 0 || _cPhase[i] != AtPlace || !_cOut[i] || _cAt[i] != m.SitePad[m.WSite[w]]) continue;
                int d = m.WPickupDemand[w];
                if (d < 0) continue;
                _cCarry[i] = _r.Grant[d] / _wWaiting[w];
                _cNext[i] = _time + _loadS; // loading the cart, then off to the site
            }
        List<int>? done = null;
        for (int w = 0; w < m.WorkCount; w++)
        {
            int b = m.WBuilding[w];
            if (_wWorkers[w] > 0 && CanProgress(w))
            {
                double share = m.WToolsW[w] > 0 ? Share(m.WToolDemand[w]) : 1;
                double cap = m.WDown[w] ? m.WNeedS[w] : m.WNeedS[w] * Math.Min(1, _bKit[b] / m.WKitCap[w]);
                _bDone[b] = Math.Min(cap, _bDone[b] + _wWorkers[w] * dt * share);
            }
            if (_bDone[b] >= m.WNeedS[w] - 1e-6 && (m.WDown[w] || _bKit[b] >= m.WKitCap[w] - KitEps)) (done ??= new List<int>()).Add(b);
        }
        return done;
    }

    /// <summary>A colonist at a site with a crate puts it in the site's store (what does not fit goes back to the pad's net).</summary>
    void Drop(int i)
    {
        var m = M;
        int f = _cFor[i], w = f >= 0 ? m.BWork[f] : -1;
        double carry = _cCarry[i];
        _cCarry[i] = 0;
        if (w < 0 || m.WDown[w]) { if (w >= 0 && m.WKitNet[w] >= 0) PutInNet(m.WKitNet[w], carry); return; }
        double put = Math.Min(carry, Math.Max(0, m.WKitCap[w] - _bKit[f]));
        _bKit[f] += put;
        if (carry > put) PutInNet(m.WKitNet[w], carry - put);
    }

    /// <summary>Sites that finished stand; teardowns that finished are gone, their kit back on the pad.</summary>
    void Finish(List<int> finished)
    {
        var m = M;
        var layout = Entries();
        foreach (int b in finished)
        {
            int at = layout.FindIndex(e => e.Id == m.BId[b]);
            if (at < 0) continue;
            var def = m.Data.Buildings[m.BKind[b]];
            if (m.BState[b] == LayoutEntry.UnderWay)
            {
                _builtKg += _bKit[b];
                _bKit[b] = 0; _bDone[b] = 0;
                layout[at] = layout[at] with { State = LayoutEntry.Standing };
            }
            else
            {
                double kit = def.Cost.KitKg;
                _builtKg -= kit;
                _bDone[b] = 0;
                int r = Array.IndexOf(m.ResId, def.KitResource);
                PutInNet(m.SiteNet[m.BSite[b], r], kit);
                layout.RemoveAt(at);
            }
        }
        Relayout(layout);
    }

    // ---- relayout ----------------------------------------------------------------------------------------------------------------

    /// <summary>Compiles the model for a new layout and carries every piece of state across by key: stores and generators by their
    /// building's id and place among its parts, buildings and airlocks by id, vents by label, the colonists' places by building id.
    /// A store that disappears must be empty by now (the order that removed it moved its contents), else the ledger would break.</summary>
    void Relayout(List<LayoutEntry> layout)
    {
        var old = M;
        var m = new Model(old.Data, _sites, layout, old.VentLabels);

        var sOld = Index(old.SKey);
        var level = new double[m.StoreCount]; var before = new double[m.StoreCount];
        var kept = new bool[old.StoreCount];
        for (int i = 0; i < m.StoreCount; i++)
            if (sOld.TryGetValue(m.SKey[i], out int j)) { level[i] = _level[j]; before[i] = _levelBefore[j]; kept[j] = true; }
        for (int j = 0; j < old.StoreCount; j++)
            if (!kept[j] && _level[j] != 0) throw new LedgerException($"relayout lost {old.SKey[j]} holding {_level[j]}");

        var bOld = Index(old.BId);
        var kit = new double[m.BuildingCount]; var done = new double[m.BuildingCount];
        var bMap = new int[old.BuildingCount];
        Array.Fill(bMap, -1);
        for (int b = 0; b < m.BuildingCount; b++)
            if (bOld.TryGetValue(m.BId[b], out int j)) { kit[b] = _bKit[j]; done[b] = _bDone[j]; bMap[j] = b; }

        // heat: a volume keeps its temperature by its building; a new room starts at the outside air's (the heat ledger takes it in)
        var volT = new double[m.VolumeCount];
        var vPic = new double[10][];
        for (int k = 0; k < vPic.Length; k++) vPic[k] = new double[m.VolumeCount];
        var vOldPic = new[] { _volMachW, _volCrewW, _volLsW, _volCfW, _volLossW, _volRadW, _volLsAsk, _volCfAsk, _volRadWant, _volRadCap };
        var keptVol = new bool[old.VolumeCount];
        for (int v = 0; v < m.VolumeCount; v++)
        {
            int ov = bOld.TryGetValue(m.BId[m.VBuilding[v]], out int ob) ? old.BVolume[ob] : -1;
            if (ov >= 0) { volT[v] = _volT[ov]; keptVol[ov] = true; for (int k = 0; k < vPic.Length; k++) vPic[k][v] = vOldPic[k][ov]; }
            else { volT[v] = _outsideK; _heat0 += m.VCap[v] * volT[v]; }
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
        for (int j = 0; j < old.JobCount; j++) if (jMap[j] < 0 && _jSpares[j] > 0) lostSpares.Add((old.JSite[j], _jSpares[j]));
        for (int j = 0; j < old.BuildingCount; j++)
            if (bMap[j] < 0 && (_bKit[j] != 0)) throw new LedgerException($"relayout lost {old.BId[j]}'s kit ({_bKit[j]} kg)");

        var gOld = Index(old.GKey);
        var dust = new double[m.GBuilding.Length]; var age = new double[m.GBuilding.Length]; var genW = new double[m.GBuilding.Length];
        var waste = new double[m.GBuilding.Length]; var capped = new bool[m.GBuilding.Length];
        for (int g = 0; g < m.GBuilding.Length; g++)
        {
            if (gOld.TryGetValue(m.GKey[g], out int j)) { dust[g] = _dust[j]; age[g] = _genAge[j]; genW[g] = _genWBy[j]; waste[g] = _genWasteW[j]; capped[g] = _genCapped[j]; }
            else dust[g] = 1;
        }

        int A = m.ABuilding.Length;
        var lq = new int[A]; var lp = new double[A]; var ld = new long[A];
        for (int a = 0; a < A; a++)
            for (int j = 0; j < old.ABuilding.Length; j++)
                if (old.BId[old.ABuilding[j]] == m.BId[m.ABuilding[a]]) { lq[a] = _lockQueue[j]; lp[a] = _lockProgress[j]; ld[a] = _lockDone[j]; }

        var vented = new double[m.VentLabels.Length];
        for (int v = 0; v < old.VentLabels.Length; v++) vented[Array.IndexOf(m.VentLabels, old.VentLabels[v])] = _vented[v]; // kept first, in order

        // the colonists: where they are and where they head, by building id; a building gone sends them home (or to the lock, outside)
        for (int i = 0; i < _alive.Length; i++)
        {
            int site = _home[i];
            int fallback = _cOut[i] && m.SiteAirlock[site] >= 0 ? m.ABuilding[m.SiteAirlock[site]] : m.SiteHome[site];
            _cAt[i] = bMap[_cAt[i]] >= 0 ? bMap[_cAt[i]] : fallback;
            int goal = bMap[_cGoal[i]];
            if (goal < 0) { _cGoal[i] = m.SiteHome[site]; _cNext[i] = Math.Min(_cNext[i], _time); }
            else _cGoal[i] = goal;
            if (_cFor[i] >= 0)
            {
                int f = bMap[_cFor[i]];
                if (f < 0) { _cJob[i] = JobNone; _cFor[i] = -1; } else _cFor[i] = f;
            }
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

        M = m;
        _level = level; _levelBefore = before;
        _bKit = kit; _bDone = done;
        _dust = dust; _genAge = age; _genWBy = genW; _genWasteW = waste; _genCapped = capped;
        _volT = volT;
        (_volMachW, _volCrewW, _volLsW, _volCfW, _volLossW, _volRadW, _volLsAsk, _volCfAsk, _volRadWant, _volRadCap)
            = (vPic[0], vPic[1], vPic[2], vPic[3], vPic[4], vPic[5], vPic[6], vPic[7], vPic[8], vPic[9]);
        _wear = wear; _wearRun = wearRun; _jSpares = jSp; _jDone = jDone;
        _lockQueue = lq; _lockProgress = lp; _lockDone = ld;
        _vented = vented;
        foreach (var (site, kg) in lostSpares) PutInNet(m.SiteNet[site, m.ResSpares], kg);
        Scratch(m);
        _p.Size(m.NetCount, m.DemandCount, m.ConvCount, m.Bands);
        SetLayout(layout);
        _ventLabels = m.VentLabels;
        _layoutVersion++;
    }

    static Dictionary<string, int> Index(string[] keys)
    {
        var d = new Dictionary<string, int>(keys.Length, StringComparer.Ordinal);
        for (int i = 0; i < keys.Length; i++) d[keys[i]] = i;
        return d;
    }

    /// <summary>Takes the orders waiting in the plan now, without a step, and shows their effect (a site placed while paused stands on the
    /// map at once). The next step would take them first thing anyway, so the run is the same either way.</summary>
    public void TakeOrdersNow()
    {
        TakeOrders();
        Preview();
    }

    /// <summary>The picture without a step: the solver's answer to the state as it stands (generation, wants, cuts), so the first frame
    /// of a new colony and the frame after a layout change show real numbers. Takes no orders and moves nothing.</summary>
    void Preview()
    {
        Pose();
        _solver.Solve(_p, _r);
        _loadW = 0;
        for (int n = 0; n < M.NetCount; n++)
            if (M.ResKind[M.NetRes[n]] == ResourceKind.Energy) _loadW += (_r.FromFree[n] + _r.FromStore[n]) / M.Dt;
        _posed = true;
    }
}
