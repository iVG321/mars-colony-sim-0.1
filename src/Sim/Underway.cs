using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// A start that opens part way through (the scenario's "underway", data/FORMAT.md): what a colony that old would have behind it is written into
/// the state once, when it is made. No rule reads the scenario afterwards, and nothing is kept that a save does not already hold. The clock itself
/// is set before the rest (the constructor's startS), so ships, storms and flares of the sols before it are simply over.
/// </summary>
public sealed partial class Colony
{
    const ulong DrawUnderway = 6;

    void OpenUnderway(ScenarioDef scen)
    {
        if (scen.Underway is not { } u) return;
        var m = M; var data = m.Data;
        int n = _alive.Length;
        double Between((double From, double To) r, int i, int k) => r.From + (r.To - r.From) * Draw(DrawUnderway, i, (ulong)k);
        int Building(string id) => Array.IndexOf(m.BId, id) is var b and >= 0 ? b : throw new DataException($"{scen.Name}: underway names '{id}', which is not one of its buildings");

        // the weather and the sun of the sols gone by: whatever was over is over, the next is drawn as in play
        if (data.Events.StormRepeat != null) while (_stStartS.Length == 0 || StormEndS(_stStartS.Length - 1) <= _time) AddStorm();
        if (data.Events.Flares != null) while (_flStartS.Length == 0 || FlareEndS(_flStartS.Length - 1) <= _time) AddFlare();

        // the tech map and what the lab has done
        foreach (var id in u.Researched) if (!Tk.Index.ContainsKey(id)) throw new DataException($"{scen.Name}: researched '{id}' is not a node of tech.json");
        foreach (var id in u.Experiments) if (Exp(id) == null) throw new DataException($"{scen.Name}: '{id}' is not an experiment of tech.json");
        if (!_techAll) _tDone = u.Researched.ToArray();
        _xDone = u.Experiments.ToArray(); _points = u.Experiments.Sum(id => Exp(id)!.Points);
        _samples += u.Samples;
        for (int b = 0; b < m.BuildingCount; b++) if (m.BState[b] == LayoutEntry.Standing) TechBuilt(m.BKind[b]);

        // the crew: landed over the years (the first few long ago, most of them lately), each in their own shape, with the dose their home let in
        for (int i = 0; i < n; i++)
        {
            _hereS[i] = _time * (1 - Math.Pow(1 - i / 4 * 4 / (double)n, u.LandedCurve)) * u.LandedUntil;
            _doseMsv[i] = m.BDoseMsvYr[HomeOf(i)] * (_time - _hereS[i]) / data.Law("earth_year");
            for (int k = 0; k < u.People.Count; k++)
            {
                var (need, range) = u.People[k];
                double at = Between(range, i, k);
                switch (need)
                {
                    case "food": _nFood[i] = at; break;
                    case "water": _nWater[i] = at; break;
                    case "rest": _nSleep[i] = at; break;
                    case "comfort": _nComfort[i] = at; break;
                    case "company": _nCompany[i] = at; break;
                    case "clean": _nClean[i] = at; break;
                    case "fit": _nFit[i] = at; break;
                    case "mood": _mood[i] = at; break;
                    default: throw new DataException($"{scen.Name}: underway people '{need}' is not a need");
                }
            }
        }
        (_logT, _logKind, _logWhat, _logN) = (Array.Empty<double>(), Array.Empty<byte>(), Array.Empty<string>(), Array.Empty<int>());
        Note(LogKind.Founded, "", _hereS.Count(t => t == 0), at: 0);
        _moodMean = n > 0 ? _mood.Average() : _moodMean;

        // the machines: each part somewhere on its way from new to worn, the panels under some dust
        if (u.Worn is { } worn) for (int k = 0; k < _wear.Length; k++) _wear[k] = Between(worn, k, 40);
        if (u.Dust is { } dust) for (int g = 0; g < _dust.Length; g++) if (m.GDustPerSol[g] > 0 && m.GLaw[g] == 0) _dust[g] = Between(dust, g, 41);
        foreach (var pb in scen.Sites.SelectMany(s => s.Buildings))
        {
            int b = Array.IndexOf(m.BId, pb.Id);
            if (pb.Condition is { } c) for (int k = 0; k < _wear.Length; k++) if (m.WpBuilding[k] == b) _wear[k] = c;
            if (pb.Built is not { } share || m.BWork[b] is var w && w < 0) continue;
            for (int k = m.WMatStart[w]; k < m.WMatEnd[w]; k++) if (m.MAir[k] < 0) _mHave[k] = share * m.MCap[k];
            _bDone[b] = share * m.WNeedS[w];
        }

        // Earth's checklist: what this colony has done is done, and was paid for long ago
        foreach (var (res, kg) in u.Made) _made[Array.IndexOf(m.ResId, res) is var r and >= 0 ? r : throw new DataException($"{scen.Name}: underway made '{res}' is not a resource")] = kg;
        foreach (var id in u.GoalsMet) if (_e.Goals.All(g => g.Id != id)) throw new DataException($"{scen.Name}: goals_met '{id}' is not a goal of earth.json");
        for (int k = 0; k < _exHomeSol.Length; k++) if (u.SitesDone.Contains(Ex.Sites[k].Id)) { _exHomeSol[k] = 0; _exWorkS[k] = Ex.Sites[k].WorkS; }
        for (int g = 0; g < _e.Goals.Count; g++)
            if (u.GoalsMet.Contains(_e.Goals[g].Id) || GoalMetNow(_e.Goals[g], _time)) { _goalState[g] = GoalMet; _goalSol[g] = 0; }

        // the ground they walked: so many times from the nearest lock to each building outside, and back
        if (u.Walked > 0 && n > 0 && data.VehicleRules != null)
            for (int b = 0; b < m.BuildingCount; b++) if (!m.BIndoor[b] && !m.BField[b]) WalkedTo(b, u.Walked);

        // the player's own standing orders, taken at the first tick like any other
        foreach (var (what, id) in u.Orders)
            Plan.Give(what switch
            {
                "lab" => new LabOrder(JobNeedS(id) > 0 ? id : throw new DataException($"{scen.Name}: underway lab: no job '{id}' for the lab")),
                "night" => new NightOrder(m.BId[Building(id)], true),
                "survey" => KeepSurveyOrder.For(data, Array.IndexOf(_vId, id) >= 0 ? id : throw new DataException($"{scen.Name}: underway survey: no vehicle '{id}'"), true, m.SolS),
                _ => throw new DataException($"{scen.Name}: underway order '{what}' is not one of night, survey, lab"),
            });

        // the ledgers open on what is there now
        _mass0 = MassNow();
    }

    /// <summary>The way from the nearest lock's outer door to building b, walked so many times by people who each stand in their own spot there.</summary>
    void WalkedTo(int b, int times)
    {
        var m = M;
        int from = -1; double best = double.MaxValue;
        foreach (int a in m.ABuilding)
        {
            double dx = m.BX[a] - m.BX[b], dy = m.BY[a] - m.BY[b], d = dx * dx + dy * dy;
            if (m.BSite[a] == m.BSite[b] && d < best) (best, from) = (d, a);
        }
        if (from < 0) return;
        Span<double> via = stackalloc double[ViaMax * 2];
        const int spots = 12;   // as many different feet: the lines fan out at both ends and run together between
        for (int k = 0; k < spots; k++)
        {
            int i = k * _alive.Length / spots;
            var (x0, y0) = Spot(i, from, true); var (x1, y1) = Spot(i, b, true); var (sx, sy) = Spot(i, b, true, SeedSlot); var (ox, oy) = Spot(i, from, true, SeedSlot);
            for (int t = 0; t < times / spots; t++)   // each walk strays a little by itself
            {
                int nv = m.Nav.Outside(m.BSite[b], x0, y0, x1, y1, true, sx, sy, ox, oy, i, t * 3600, via);
                Trodden(x0, y0, x1, y1, via[..(2 * nv)], CrewMemberSnap.Length(x0, y0, x1, y1, via[..(2 * nv)]));
            }
        }
    }
}
