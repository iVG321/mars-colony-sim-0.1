using MarsColony.World;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Scouting fog and the crew's EVA survey (vehicles design step 2). Two bit grids over the map, both saved: explored (what the ground looks
/// like, 50 m cells) and surveyed (whether there is ice under it, 20 m cells). Walking outside explores round a colonist; standing at one spot
/// outside for the survey time maps a disc for ice, and a deposit whose shape shows in a newly mapped cell is found. The deposits and the
/// orbital hints themselves are the map's (World/Scouting.cs, baked from the seed); only what the crew have seen is colony state.
/// Cost: one bool read per colonist per tick, and a few sums for the few who are outside; a disc only when a colonist crosses a cell edge.
/// </summary>
public sealed partial class Colony
{
    // ---- state (saved, copied by Clone)
    ulong[] _fogSeen = Array.Empty<ulong>();      // explored cells (Scouting.ExploredCell), a bit each
    ulong[] _fogMapped = Array.Empty<ulong>();    // surveyed cells (Scouting.SurveyedCell), a bit each
    bool[] _depFound = Array.Empty<bool>();       // per deposit (Scouting.Deposits): shown on the map
    double[] _depFoundSol = Array.Empty<double>();
    int _fogVersion;                              // grows on every change: the snapshot copies the bits only then
    int[] _cFogCell = Array.Empty<int>();         // per colonist: the explored cell they last revealed round (-1: none)
    double[] _cSurveyFrom = Array.Empty<double>(); // per colonist: when they began standing at their spot outside (NaN: not standing out; +inf: mapped)

    [NotSaved] ScoutSnap? _scoutSnap;

    Scouting Scout => M.World.Scout;

    void InitSurvey()
    {
        var sc = Scout;
        _fogSeen = new ulong[(sc.ExploredBits + 63) / 64];
        _fogMapped = new ulong[(sc.SurveyedBits + 63) / 64];
        _depFound = new bool[sc.Deposits.Count];
        _depFoundSol = new double[sc.Deposits.Count];
        sc.Disc(_fogSeen, false, sc.HubX, sc.HubY, sc.StartExploredM);
        sc.Disc(_fogMapped, true, sc.HubX, sc.HubY, sc.StartSurveyedM, c => FindIn(c));
        GrowSurvey(_alive.Length);
        _fogVersion = 1;
    }

    void GrowSurvey(int n)
    {
        int n0 = _cFogCell.Length;
        if (n0 >= n) return;
        Array.Resize(ref _cFogCell, n); Array.Resize(ref _cSurveyFrom, n);
        for (int i = n0; i < n; i++) { _cFogCell[i] = -1; _cSurveyFrom[i] = double.NaN; }
    }

    void CopySurvey(Colony o)
    {
        _fogSeen = (ulong[])o._fogSeen.Clone(); _fogMapped = (ulong[])o._fogMapped.Clone();
        _depFound = (bool[])o._depFound.Clone(); _depFoundSol = (double[])o._depFoundSol.Clone();
        _fogVersion = o._fogVersion;
        _cFogCell = (int[])o._cFogCell.Clone(); _cSurveyFrom = (double[])o._cSurveyFrom.Clone();
        _scoutSnap = o._scoutSnap;
    }

    /// <summary>The apply phase, after the walks: everyone outside explores round them; anyone standing out long enough maps their spot.</summary>
    void Survey(double tEnd)
    {
        DarkStep();
        if (_cFogCell.Length < _alive.Length) GrowSurvey(_alive.Length);
        var sc = Scout;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i] || !_cOut[i] || _cPhase[i] == InLock) { _cSurveyFrom[i] = double.NaN; continue; }
            var (x, y) = PositionAt(i, tEnd);
            int cell = sc.ExploredCell(x, y);
            if (cell != _cFogCell[i])
            {
                _cFogCell[i] = cell;
                if (sc.Disc(_fogSeen, false, x, y, sc.ColonistExploreM) > 0) _fogVersion++;
            }
            if (_cPhase[i] != AtPlace) { _cSurveyFrom[i] = double.NaN; continue; }
            if (double.IsNaN(_cSurveyFrom[i])) { _cSurveyFrom[i] = tEnd; continue; }
            if (tEnd - _cSurveyFrom[i] < sc.SurveyTimeS) continue;
            _cSurveyFrom[i] = double.PositiveInfinity;
            int who = i;   // its own variable: the loop's would be kept on the heap for every tick
            if (sc.Disc(_fogMapped, true, x, y, sc.SurveyRadiusM, c => FindIn(c, who)) > 0) _fogVersion++;
            if (_cSpot[i] && _cJob[i] == JobGo) { CoreIn(x, y, who); CoreNear(x, y, who); }
        }
    }

    /// <summary>A newly surveyed cell: any deposit whose shape shows there is found.</summary>
    void FindIn(int c, int who = -1)
    {
        var sc = Scout;
        var (x, y) = sc.SurveyedCentre(c);
        for (int k = 0; k < _depFound.Length; k++)
        {
            if (_depFound[k] || sc.Deposits[k].Family is MarsColony.World.Scouting.ShallowIce or MarsColony.World.Scouting.DarkGround) continue;   // near the base only a core proves it (CoreIn), not boots passing by
            var d = sc.Deposits[k];
            if ((d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y) > d.RadiusM * d.RadiusM) continue;
            if (!sc.DepositInCell(k, c)) continue;
            _depFound[k] = true; _depFoundSol[k] = _time / M.SolS;
            if (_time > 0) { SamplesFromSurvey(); NoteBy(LogKind.Found, d.Family, who); }   // the crew bring its cores in (Tech.cs); the start's mapped disc is no find of theirs
        }
    }

    /// <summary>Somebody sent to look for ice near the base has stood their time: a core from any find in reach of the spot proves it, and its patch is there for a drill.
    /// So does one from anywhere in the circle orbit drew round it. A circle with nothing under it is crossed off, as if the radar had been round.</summary>
    int HolesAt(int k) { string head = HoleMark + k + ":"; return Array.Find(_tMade, z => z.StartsWith(head, StringComparison.Ordinal)) is { } h ? int.Parse(h.AsSpan(head.Length), System.Globalization.CultureInfo.InvariantCulture) : 0; }
    const string HoleMark = "hole:";
    void CoreNear(double x, double y, int who)
    {
        var sc = Scout;
        if (sc.NearPatchW <= 0) return;
        for (int k = 0; k < _depFound.Length; k++)
        {
            var d = sc.Deposits[k];
            if (!_depFound[k] && d.Family == MarsColony.World.Scouting.DarkGround && (d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y) <= d.RadiusM * d.RadiusM) { SandBored(k, x, y, who); continue; }
            if (CD.IceHoles > 0 ? Drilled(k) : _depFound[k]) continue;
            if (d.Family != MarsColony.World.Scouting.ShallowIce) continue;
            bool reached = (d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y) <= sc.SurveyRadiusM * sc.SurveyRadiusM;
            foreach (var h in sc.Hints) reached |= h.Near && h.DepositIndex == k && (h.X - x) * (h.X - x) + (h.Y - y) * (h.Y - y) <= h.RadiusM * h.RadiusM;
            if (!reached) continue;
            int worth = CD.IceHoles > 0 ? BoreWorth(k, x, y) : 1;
            if (CD.IceHoles > 0) Bored(k, x, y, worth);
            if (CD.IceHoles > 0 && HolesAt(k) + worth < CD.IceHoles)   // skeleton 18: a drill's patch is proved hole by hole
            {
                string head = HoleMark + k + ":"; int now = HolesAt(k) + worth;
                _tMade = [.. _tMade.Where(z => !z.StartsWith(head, StringComparison.Ordinal)), head + now];
                if (!_depRadar[k]) { _depRadar[k] = true; _depRadarSol[k] = _time / M.SolS; }
                _fogVersion++; continue;
            }
            if (CoreAsksLab) { CorePulled(k, who); continue; }   // the first one: in to the lab with it (IceCore.cs)
            _depFound[k] = true; _depFoundSol[k] = _time / M.SolS;
            _fogVersion++;
            SamplesFromSurvey();
            NoteBy(LogKind.Found, d.Family + ", proved by a core", who);
            News(IceKey + k);
        }
        foreach (var h in sc.Hints)
            if (h.Near && h.DepositIndex < 0 && (h.X - x) * (h.X - x) + (h.Y - y) * (h.Y - y) <= h.RadiusM * h.RadiusM && sc.Disc(_fogRadar, true, h.X, h.Y, h.RadiusM) > 0) _fogVersion++;
    }

    [NotSaved] MarsColony.Data.GroundPatch[]? _groundKnown;
    [NotSaved] int _groundKnownN = -1;

    /// <summary>The ground patches on the player's map: the scenario's, and those on finds a core has proved.</summary>
    MarsColony.Data.GroundPatch[] KnownGround()
    {
        int n = 0;
        foreach (int k in _sites.GroundOf) if (k < 0 || _depFound[k]) n++;
        if (_groundKnown == null || n != _groundKnownN) { _groundKnownN = n; _groundKnown = _sites.Ground.Where((_, p) => _sites.GroundOf[p] < 0 || _depFound[_sites.GroundOf[p]]).ToArray(); }
        return _groundKnown;
    }

    /// <summary>How far colonist i's survey of their spot has come: -1 not surveying, 0 to 1 under way, 1 mapped.</summary>
    double SurveyShare(int i, double t)
    {
        if (i >= _cSurveyFrom.Length) return -1;
        double from = _cSurveyFrom[i];
        if (double.IsNaN(from)) return -1;
        if (double.IsPositiveInfinity(from)) return 1;
        return Math.Clamp((t - from) / Scout.SurveyTimeS, 0, 0.999);
    }

    [NotSaved] double[] _hintReach = Array.Empty<double>();
    [NotSaved] int[] _hintSeen = Array.Empty<int>();   // the fog it was worked out on

    /// <summary>What a vehicle on its pad has to reach for the nearest orbital hint not yet settled (m): worked out anew when the survey map has changed.</summary>
    double OpenHintReach(int v)
    {
        if (_hintReach.Length != VehicleCount) { _hintReach = new double[VehicleCount]; _hintSeen = new int[VehicleCount]; Array.Fill(_hintSeen, -1); }
        var fog = ScoutPicture();
        if (_hintSeen[v] != fog.Version)
        {
            _hintSeen[v] = fog.Version;
            _hintReach[v] = Scout.OpenHintReach(fog.Surveyed, fog.Radar, new HashSet<int>(fog.Found.Select(f => f.Index)), _vX[v], _vY[v], M.Data.Hints.SurveyDoneShare, M.Data.Hints.SurveyRadarDoneShare);
        }
        return _hintReach[v];
    }

    ScoutSnap ScoutPicture()
    {
        if (_scoutSnap is { } s && s.Version == _fogVersion) return s;
        var found = new List<FoundDepositSnap>();
        var sc = Scout;
        for (int k = 0; k < _depFound.Length; k++)
        {
            if (!_depFound[k]) continue;
            var d = sc.Deposits[k];
            found.Add(new FoundDepositSnap(k, d.Family, d.X, d.Y, d.RadiusM, d.WaterFraction, d.DepthM, d.WaterKg) { AcrossM = sc.AcrossM(k), RidesBy = HoleRideWord(k, out bool farIce, out var soon), RidesSoon = soon, FarIce = farIce, Near = d.Family == MarsColony.World.Scouting.ShallowIce, Sand = DarkPatch(k), IceWords = IceWords(k), IceX = _sites.IceX.GetValueOrDefault(k, 1) });
        }
        for (int k = 0; k < _depRadar.Length; k++)
        {
            if (!_depRadar[k] || _depFound[k]) continue;
            var d = sc.Deposits[k];
            found.Add(new FoundDepositSnap(k, d.Family, d.X, d.Y, d.RadiusM, d.WaterFraction, d.DepthM, RadarGuessKg(k)) { AcrossM = sc.AcrossM(k), RidesBy = HoleRideWord(k, out bool farIce, out var soon), RidesSoon = soon, FarIce = farIce, Near = d.Family == MarsColony.World.Scouting.ShallowIce, Sand = DarkPatch(k), ByRadar = true, Confidence = DarkPatch(k) ? CD.SandOdds : VR.Need("radar_confidence"), Core = CoreStageOf(k, out int who), CoreWho = who, Holes = HolesAt(k), HolesWanted = HolesWanted(k), Bores = BoresOf(k) });
        }
        return _scoutSnap = new ScoutSnap(_fogVersion, (ulong[])_fogSeen.Clone(), (ulong[])_fogMapped.Clone(), found) {
            Radar = (ulong[])_fogRadar.Clone(), CoreReachM = sc.SurveyRadiusM, DarkRocks = _tMade.Count(x => x.StartsWith(RockMark, StringComparison.Ordinal)), NearHints = sc.Hints.Count(h => h.Near),
            NearLeft = sc.Hints.Count(h => h.Near && !sc.Settled(h, _fogMapped, _fogRadar, FoundSet(), M.Data.Hints.SurveyDoneShare, M.Data.Hints.SurveyRadarDoneShare)),
        };

        HashSet<int> FoundSet() => new(found.Select(f => f.Index));
    }
}
