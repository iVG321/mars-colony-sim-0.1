using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Known sites (data/expeditions.json): a wreck, a meteorite, an outcrop. No trip of their own: a crewed vehicle is sent to one like to any
/// spot ("drive there", VehicleGoOrder), and while it stands there its driver works the site on foot. Done, or at their bedtime, it goes
/// home; work left over waits for the next trip. What they recovered rides aboard and counts when the vehicle is home (mass in through the
/// colony's door, as a ship's cargo). Each site is worked once. Cost: nothing but for a vehicle that stands out on the map.
/// </summary>
public sealed partial class Colony
{
    // ---- state (saved, copied by Clone), one row per site of the data
    double[] _exX = Array.Empty<double>(), _exY = Array.Empty<double>();
    double[] _exWorkS = Array.Empty<double>();         // suited work done there
    string[] _exAboard = Array.Empty<string>();        // the vehicle that carries what came of it home, "" none
    double[] _exHomeSol = Array.Empty<double>();       // when it was brought home, -1 not yet

    ExpeditionsDef Ex => M.Data.Expeditions;

    void InitExpeditions()
    {
        _exX = Array.Empty<double>(); _exY = Array.Empty<double>(); _exWorkS = Array.Empty<double>(); _exAboard = Array.Empty<string>(); _exHomeSol = Array.Empty<double>();
        ExpeditionsFit();
    }

    /// <summary>A row for every site of the data: a new game's, and those the data gained since a save.</summary>
    void ExpeditionsFit()
    {
        int n0 = _exX.Length, n = Ex.Sites.Count;
        if (n0 >= n || VehicleCount == 0) return;
        _exX = Grow(_exX, n - n0, 0.0); _exY = Grow(_exY, n - n0, 0.0); _exWorkS = Grow(_exWorkS, n - n0, 0.0); _exAboard = Grow(_exAboard, n - n0, ""); _exHomeSol = Grow(_exHomeSol, n - n0, -1.0);
        for (int k = n0; k < n; k++) (_exX[k], _exY[k]) = SiteSpot(Ex.Sites[k]);
    }

    /// <summary>Where a site lies: its bearing and distance from the first vehicle's home pad, or the nearest bearing round from it that
    /// every crewed vehicle here has a way to (asked of the route planner itself: the coarse grid alone says yes to ground the turns do not fit).</summary>
    (double X, double Y) SiteSpot(ExpeditionDef d)
    {
        var m = M;
        int b = Math.Max(0, Array.IndexOf(m.BId, _vHome[0]));
        double x0 = m.BX[b], y0 = m.BY[b];
        var kinds = Enumerable.Range(0, VehicleCount).Where(v => KindOf(v).Seat != null).DistinctBy(v => _vKind[v]).ToList();
        (double X, double Y) At(double deg) => (x0 + Math.Sin(deg * Math.PI / 180) * d.DistanceM, y0 + Math.Cos(deg * Math.PI / 180) * d.DistanceM);
        for (int turn = 0; turn < 36; turn++)
        {
            var (x, y) = At(d.BearingDeg + (turn % 2 == 0 ? turn / 2 : -(turn + 1) / 2) * 10);
            if (kinds.All(v => Reaches(v, x, y, d.DistanceM * 1.5))) return (x, y);
        }
        return At(d.BearingDeg);
    }

    /// <summary>Vehicle v's kind gets from its home to beside (x, y) in no more than maxM of driving.</summary>
    bool Reaches(int v, double x, double y, double maxM)
    {
        var m = M;
        var map = m.Drive(KindOf(v).Drive.Need("max_slope_deg"));
        int c = map.CoarseCell(x, y);
        if (c < 0 || !map.CoarseOpen(c)) return false;
        int b = Math.Max(0, Array.IndexOf(m.BId, _vHome[v]));
        var dk = RoutePlanner.DockOf(m.Data.Buildings[m.BKind[b]], m.BX[b], m.BY[b], m.BRot[b]);
        double dx = dk.Bay.X - x, dy = dk.Bay.Y - y, l = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        var pts = new List<(double X, double Y)> { (x + dx / l * Ex.StandOffM, y + dy / l * Ex.StandOffM) };
        // the leg as it will be driven (backing out of the bay, as StartLeg), and one from the lane's mouth: a way both find is no fluke
        var pd = m.Data.Buildings[m.BKind[b]];
        double rev = pd.FootprintD - (pd.Special?.Need("bay_m") ?? 0) / 2 + CarOf(v).R * 0.25;
        bool Through(Pose from, double back) => RoutePlanner.Plan(map, CarOf(v), from, back, pts, null) is { Through: true } p && p.Length <= maxM;
        return Through(dk.Bay, rev) && Through(new Pose(dk.MouthX, dk.MouthY, dk.Bay.H + Math.PI), 0);
    }

    void CopyExpeditions(Colony o)
    {
        _exX = o._exX; _exY = o._exY;   // set once, never written in place
        _exWorkS = (double[])o._exWorkS.Clone(); _exAboard = (string[])o._exAboard.Clone(); _exHomeSol = (double[])o._exHomeSol.Clone();
    }

    bool SiteKnown(int k) => _time >= Ex.Sites[k].FromSol * M.SolS;

    bool SiteOpen(int k) => _exHomeSol[k] < 0 && _exAboard[k].Length == 0 && SiteKnown(k);

    /// <summary>A "drive there" near an open site means the site: the spot beside it, on the side the vehicle comes from.</summary>
    (double X, double Y) SiteOrSpot(int v, double x, double y)
    {
        for (int k = 0; k < _exX.Length; k++)
        {
            if (!SiteOpen(k) || Away(k, x, y) > Ex.SnapM) continue;
            double dx = _vX[v] - _exX[k], dy = _vY[v] - _exY[k], l = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            return (_exX[k] + dx / l * Ex.StandOffM, _exY[k] + dy / l * Ex.StandOffM);
        }
        return (x, y);
    }

    double Away(int k, double x, double y) => Math.Sqrt((_exX[k] - x) * (_exX[k] - x) + (_exY[k] - y) * (_exY[k] - y));

    /// <summary>The open site vehicle v stands at with somebody to work it, or -1.</summary>
    int SiteAt(int v)
    {
        if (_vMode[v] != VOut || !_vAboard[v] || _vTrip[v] != TripNone) return -1;
        for (int k = 0; k < _exX.Length; k++) if (SiteOpen(k) && Away(k, _vX[v], _vY[v]) <= Ex.ReachM) return k;
        return -1;
    }

    /// <summary>One tick of the driver's work at the site their vehicle stands at. True: it is done, and what came of it is aboard.</summary>
    bool WorkSite(int v, double dt)
    {
        int k = SiteAt(v);
        if (k < 0) return false;
        _exWorkS[k] += dt * (1 + MatesAboard(v));   // everyone who came along
        if (_exWorkS[k] < Ex.Sites[k].WorkS) return false;
        _exAboard[k] = _vId[v];
        return true;
    }

    /// <summary>Vehicle v is home: what it carries from the sites goes to the stores and the lab, and Earth pays for the science.</summary>
    void SitesBroughtHome(int v)
    {
        var m = M;
        for (int k = 0; k < _exAboard.Length; k++)
        {
            if (_exAboard[k] != _vId[v]) continue;
            var d = Ex.Sites[k];
            _exAboard[k] = ""; _exHomeSol[k] = _time / m.SolS;
            foreach (var (res, kg) in d.Gives) { _landedKg += kg; PutInNet(m.SiteNet[_vSite[v], Array.IndexOf(m.ResId, res)], kg); }
            if (Tk.On) _samples += d.Samples;
            PayIn(d.Pays);
            NoteBy(LogKind.SiteHome, d.Label, _vDriver[v]);
        }
    }

    int SitesHome() { int n = 0; foreach (double s in _exHomeSol) if (s >= 0) n++; return n; }

    IReadOnlyList<ExpeditionSnap> ExpeditionSnaps()
    {
        if (_exX.Length == 0) return Array.Empty<ExpeditionSnap>();
        var list = new List<ExpeditionSnap>(_exX.Length);
        for (int k = 0; k < _exX.Length && k < Ex.Sites.Count; k++)
        {
            if (!SiteKnown(k)) continue;
            var d = Ex.Sites[k];
            int at = -1;
            for (int v = 0; v < VehicleCount && at < 0; v++)
                if (_exAboard[k] == _vId[v] || SiteAt(v) == k || SiteOpen(k) && _vTrip[v] == TripGo && _vRouteN[v] > 0 && Away(k, _vRoute[v * RouteMax * 2], _vRoute[v * RouteMax * 2 + 1]) <= Ex.ReachM) at = v;
            var st = _exHomeSol[k] >= 0 ? SiteState.Home : _exAboard[k].Length > 0 ? SiteState.Aboard : at < 0 ? SiteState.Open : SiteAt(at) == k ? SiteState.Working : SiteState.OnTheWay;
            list.Add(new ExpeditionSnap(d.Id, d.Label, d.Words, _exX[k], _exY[k], st, Math.Min(_exWorkS[k], d.WorkS), d.WorkS, _exHomeSol[k])
            { VehicleId = at >= 0 ? _vId[at] : null, Samples = d.Samples, Pays = d.Pays, Gives = d.Gives, Model = d.Model });
        }
        return list;
    }
}
