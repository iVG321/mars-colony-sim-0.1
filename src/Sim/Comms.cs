using MarsColony.Data;
using MarsColony.Laws;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The line to Earth (comms, 12-22; data/earth.json link, data/buildings/comms.json, journal docs/journal/comms.md).
/// - A dish is two converters: a receiver that has to run all the time, and a transmitter that turns power into airtime (GB), a resource like
///   any other with a store of under an hour. The solver powers and shares it; nothing here cuts.
/// - Two things use airtime: the lab's results (they pay when the last byte is home, one after another) and the crew's calls home (moods).
/// - A dish hears Earth while its receiver runs, the Sun is not between the planets and, for a laser, the dust is not too thick. With none,
///   the line is down: no orders to Earth, no depot, no results, no calls. What is already on its way still lands.
/// - Earth's own solar watch sees a flare hours before the station's detector does; with a good dish the colony hears of it then.
/// Per tick it costs one pass over the dishes. Nothing is per colonist but one mood term an hour (People.cs).
/// </summary>
public sealed partial class Colony
{
    internal const byte HeldSky = 14;   // Snapshot.HeldWhy.Sky: dust or the Sun in the beam's way

    // ---- state (saved, copied by Clone)
    bool[] _lkRan = Array.Empty<bool>();             // per dish: its receiver ran last tick
    double[] _lkPower = Array.Empty<double>();       // per dish: the share of the sending it wanted that it had the power for
    string[] _rsWhat = Array.Empty<string>();        // lab results on their way home, first in first out: the experiment's id
    double[] _rsLeft = Array.Empty<double>();        // GB still to send of each
    double _rsSentGb;                                // sent so far, all of them
    double _lkCalls = 1;                             // the share of its calls home the crew has got lately
    double _lkAskGb, _lkGotGb;                       // calls asked for and got since the last hour
    double _lkDownS;                                 // how long no dish has heard Earth (0: one does)
    bool _flTold;                                    // Earth's early word of the next flare is in

    // scratch of the pose
    [NotSaved] double[] _lkSiteGbS = Array.Empty<double>();   // what each site's dishes can send now
    [NotSaved] double _lkAllGbS, _lkWaitGb;                   // all of them, and the results still to go

    EarthLinkDef? Lk => _e.Link;

    void InitComms() { _lkRan = new bool[M.LkBuilding.Length]; Array.Fill(_lkRan, true); _lkPower = new double[_lkRan.Length]; Array.Fill(_lkPower, 1); }

    /// <summary>A new layout: a dish keeps its state by its building; a new one hears Earth from its first tick with power.</summary>
    void RelayoutComms(Model old, Model m, int[] bMap)
    {
        var ran = new bool[m.LkBuilding.Length]; var power = new double[ran.Length];
        Array.Fill(power, 1);
        for (int a = 0; a < old.LkBuilding.Length; a++)
            if (bMap[old.LkBuilding[a]] is var b and >= 0 && Array.IndexOf(m.LkBuilding, b) is var k and >= 0) (ran[k], power[k]) = (_lkRan[a], _lkPower[a]);
        _lkRan = ran; _lkPower = power;
    }

    void CopyComms(Colony o)
    {
        _lkRan = (bool[])o._lkRan.Clone(); _lkPower = (double[])o._lkPower.Clone();
        _rsWhat = o._rsWhat; _rsLeft = (double[])o._rsLeft.Clone(); _rsSentGb = o._rsSentGb;
        _lkCalls = o._lkCalls; _lkAskGb = o._lkAskGb; _lkGotGb = o._lkGotGb; _lkDownS = o._lkDownS; _flTold = o._flTold;
    }

    /// <summary>The Sun stands between the planets now.</summary>
    bool SunBetween => Lk is { } l && Math.Abs(_time - Link.BlackoutMiddle(_time, l.FirstSunS, _e.PeriodS, l.SunS)) <= l.SunS / 2;

    /// <summary>Dish k's beam gets through the sky (its own dust limit, a laser's; the Sun is SunBetween).</summary>
    bool SkyClear(int k) => _insolation >= M.LkBlindBelow[k];

    /// <summary>Dish k hears Earth: its receiver ran last tick and nothing is in the way.</summary>
    bool DishUp(int k) => !SunBetween && SkyClear(k) && _lkRan[k];

    /// <summary>No line to Earth: no order gets there. A dish that dims for a moment is not down yet.</summary>
    bool LinkDown => Lk is { } l && (SunBetween || _lkDownS > l.DownAfterS || M.LkBuilding.Length == 0);

    /// <summary>The pose: what a dish's converter may run (a receiver always; a transmitter only with a sky to send through).</summary>
    double LinkWant(int c, out byte held)
    {
        held = HeldNone;
        if (M.CLink[c] == 1 || !SunBetween && SkyClear(M.CDish[c])) return 1;
        held = HeldSky;
        return 0;
    }

    /// <summary>The pose, once a tick before the airtime demands: what the dishes that hear Earth can send, all of them and each site's.</summary>
    void PoseAirtime()
    {
        if (_lkSiteGbS.Length != M.LkResults.Length) _lkSiteGbS = new double[M.LkResults.Length];
        Array.Clear(_lkSiteGbS);
        _lkAllGbS = _lkWaitGb = 0;
        for (int a = 0; a < M.LkBuilding.Length; a++)
            if (DishUp(a)) { _lkAllGbS += M.LkGbS[a]; _lkSiteGbS[M.LkAsk[a]] += M.LkGbS[a]; }
        foreach (double gb in _rsLeft) _lkWaitGb += gb;
    }

    /// <summary>The pose: airtime demand k (its site's dishes), in GB this tick. The colony has one line: every site with a dish that hears Earth
    /// carries its share by what its dishes can send.</summary>
    double AirtimeAskGb(int k, bool calls, double dt)
    {
        double here = _lkSiteGbS[k];
        if (here <= 0) return 0;
        return calls ? AliveCount * Lk!.CallGbSol / M.SolS * dt * here / _lkAllGbS
            : Math.Min(_lkWaitGb * here / _lkAllGbS, here * dt);   // no faster than its dishes send
    }

    /// <summary>The apply phase: what went out this tick. Results pay as they arrive, calls count toward the moods, and the line is up or down.</summary>
    void CommsApply(double dt)
    {
        if (Lk is not { } l) return;
        var m = M;
        for (int a = 0; a < _lkRan.Length; a++)
        {
            _lkRan[a] = _r.ConvRun[m.LkReceiver[a]] > 0.5;
            double want = _p.ConvWant[m.LkSender[a]];
            _lkPower[a] = want > 1e-9 ? Math.Min(1, _r.ConvRun[m.LkSender[a]] / want) : 1;
        }
        double sent = 0;
        for (int k = 0; k < m.LkResults.Length; k++) { sent += _r.Grant[m.LkResults[k]]; _lkGotGb += _r.Grant[m.LkCalls[k]]; }
        _lkAskGb += AliveCount * l.CallGbSol / m.SolS * dt;
        bool up = false;
        for (int a = 0; a < m.LkBuilding.Length && !up; a++) up = DishUp(a);
        _lkDownS = up ? 0 : _lkDownS + dt;
        _rsSentGb += sent;
        while (_rsLeft.Length > 0 && sent > 0)
        {
            double part = Math.Min(sent, _rsLeft[0]);
            _rsLeft[0] -= part; sent -= part;
            if (_rsLeft[0] > 1e-9) break;
            if (Exp(_rsWhat[0]) is { } e) ResultHome(e);
            _rsWhat = _rsWhat[1..]; _rsLeft = _rsLeft[1..];
        }
    }

    /// <summary>The lab finished an experiment: its result waits for the line, or is home at once when it has no size.</summary>
    void ResultDone(ExperimentDef e)
    {
        if (e.ResultGb <= 0 || Lk == null) { ResultHome(e); return; }
        _rsWhat = [.. _rsWhat, e.Id]; _rsLeft = [.. _rsLeft, e.ResultGb];
    }

    void ResultHome(ExperimentDef e)
    {
        Note(LogKind.ResultSent, e.Label);
        _points += e.Points;
        PayIn(e.Points * Tk.PointsToMs);
    }

    /// <summary>Nothing that hears Earth is big enough for video letters: text messages only (Ivo, 2027-01-01). A colony from before its landing brought a mast is never told so.</summary>
    bool TextsOnly => Lk != null && !M.Data.OldDiggers && !BigDishUp;
    bool BigDishUp { get { for (int a = 0; a < M.LkBuilding.Length; a++) if (DishUp(a) && M.LkGbS[a] * M.SolS >= M.Data.People.Num("home_video_gb_sol")) return true; return false; } }

    /// <summary>Once an hour: the crew get used to the calls they have been getting.</summary>
    void CallsSettle(double dt)
    {
        if (Lk is not { } l) return;
        double got = _lkAskGb > 0 ? Math.Min(1, _lkGotGb / _lkAskGb) : _lkCalls;
        if (TextsOnly) got = Math.Min(got, M.Data.People.Num("home_text"));
        _lkCalls += (got - _lkCalls) * (1 - Math.Exp(-dt / l.CallsSettleS));
        _lkAskGb = _lkGotGb = 0;
    }

    /// <summary>How long before a flare the colony hears of it: the station's own detector, or the best dish that hears Earth's solar watch.</summary>
    double FlareNoticeS()
    {
        double best = M.Data.Events.Flares!.WarnS;
        for (int a = 0; a < M.LkBuilding.Length; a++) if (M.LkWarnS[a] > best && DishUp(a)) best = M.LkWarnS[a];
        return best;
    }

    /// <summary>The picture; null when the data has no line to Earth.</summary>
    LinkSnap? LinkSnapshot()
    {
        if (Lk is not { } l) return null;
        var m = M;
        var dishes = new List<DishSnap>(m.LkBuilding.Length);
        double rate = 0;
        bool sun = SunBetween;
        for (int a = 0; a < m.LkBuilding.Length; a++)
        {
            int b = m.LkBuilding[a];
            bool up = DishUp(a);
            double now = up ? m.LkGbS[a] * _lkPower[a] : 0;
            var why = up ? _lkPower[a] < 0.5 ? DishWhy.Quiet : DishWhy.Up : _bOff[b] ? DishWhy.Off : Broken(m.CWear[m.LkReceiver[a]]) ? DishWhy.Broken : sun ? DishWhy.Sun : !SkyClear(a) ? DishWhy.Dust : DishWhy.NoPower;
            rate += now;
            dishes.Add(new DishSnap(m.BId[b], m.BKind[b], m.BName[b], m.LkGbS[a] * m.SolS, why, m.LkWarnS[a] / 3600) { NowGbSol = now * m.SolS });
        }
        double mid = Link.BlackoutMiddle(_time, l.FirstSunS, _e.PeriodS, l.SunS), ask = AliveCount * l.CallGbSol;
        double results = 0;
        for (int k = 0; k < m.LkResults.Length; k++) results += _posed ? _r.Grant[m.LkResults[k]] : 0;
        var wait = new List<ResultSnap>(_rsWhat.Length);
        for (int k = 0; k < _rsWhat.Length; k++) if (Exp(_rsWhat[k]) is { } e) wait.Add(new ResultSnap(e.Label, _rsLeft[k], e.ResultGb, e.Points * Tk.PointsToMs));
        return new LinkSnap
        {
            Down = LinkDown, DownSols = _lkDownS / m.SolS, SunBetween = sun, SunFromSol = (mid - l.SunS / 2) / m.SolS, SunToSol = (mid + l.SunS / 2) / m.SolS,
            SunWarnSols = l.SunWarnS / m.SolS, SunLoudSols = l.SunLoudS / m.SolS,
            GbSol = rate * m.SolS, CallsAskGbSol = ask, CallsShare = _lkCalls, TextsOnly = TextsOnly, PictureInSols = PictureInS / M.SolS, ResultsGbSol = results / m.Dt * m.SolS, Results = wait, SentGb = _rsSentGb, Dishes = dishes,
            DelayMin = Link.DistanceAu(_time - l.FirstSunS, _e.PeriodS, l.EarthAu, l.MarsAu) * l.LightSPerAu / 60,
            FlareNoticeH = m.Data.Events.Flares != null ? (_posed ? FlareNoticeS() : m.Data.Events.Flares.WarnS) / 3600 : 0,
        };
    }
}
