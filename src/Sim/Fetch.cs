using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// An experiment that starts outside (data/tech.json fetch; Ivo, 2026-12-26: "the colonist takes a sample and analyzes it in the lab"). While it is the lab's job
/// and its sample is not here, the bench waits and somebody goes: the one the player named, else whoever is free, by day, with no storm or flare about.
/// They get the ordinary "go here" to open ground near the lab, stand there as long as a survey takes, carry the sample in, and sit down at the bench with it.
/// Whoever is turned back, ordered elsewhere or dies on the way is replaced: the errand lasts as long as the job. One look a tick while such a job waits, else nothing.
/// </summary>
public sealed partial class Colony
{
    // How far it has come is one word in _tMade, "fetch:E-1:<where>:<who>", replaced in place: the save needs nothing new
    const string FetchMark = "fetch:";
    const char FetchNone = '-', FetchGoing = 'g', FetchHas = 'h', FetchIn = 'i';

    char FetchAt(ExperimentDef e, out int who)
    {
        who = -1;
        string head = FetchMark + e.Id + ":";
        foreach (var x in _tMade)
        {
            if (!x.StartsWith(head, StringComparison.Ordinal)) continue;
            who = int.Parse(x.AsSpan(head.Length + 2), System.Globalization.CultureInfo.InvariantCulture);
            return x[head.Length];
        }
        return FetchNone;
    }

    void FetchSet(ExperimentDef e, char at, int who)
    {
        string head = FetchMark + e.Id + ":", now = head + at + ":" + who.ToString(System.Globalization.CultureInfo.InvariantCulture);
        int k = Array.FindIndex(_tMade, x => x.StartsWith(head, StringComparison.Ordinal));
        var made = k < 0 ? [.. _tMade, now] : (string[])_tMade.Clone();   // never written in place: a copy of the colony shares it
        if (k >= 0) made[k] = now;
        _tMade = made;
    }

    /// <summary>The lab's job when its sample has still to come in, else null. Bench hours done mean it had what it needed (a save from before this).</summary>
    ExperimentDef? FetchWaits()
        => _labDoneS <= 0 && _labJob.StartsWith("exp:", StringComparison.Ordinal) && Exp(_labJob[4..]) is { FetchKg: > 0 } e && FetchAt(e, out _) != FetchIn && !SoilIn ? e : null;

    FetchSnap? FetchSnapshot()
    {
        if (FetchWaits() is not { } e) return null;
        char at = FetchAt(e, out int who);
        return at switch
        {
            FetchHas => new FetchSnap(FetchStage.Carrying, who),
            FetchGoing => new FetchSnap(who < _alive.Length && _cSpot[who] && _cJob[who] == JobGo && _cPhase[who] == AtPlace && _cOut[who] ? FetchStage.Scooping : FetchStage.Walking, who),
            _ => new FetchSnap(FetchStage.Waits, -1),
        };
    }

    bool FetchHour => LocalHour >= Tk.FetchHours.From && LocalHour <= Tk.FetchHours.To && !_outsideHold && _flPhase == FlareNone;

    /// <summary>May colonist i be sent on it: grown up, well, up and about, on nothing the player gave them and with empty hands.</summary>
    bool FetchFree(int i) => i >= 0 && i < _alive.Length && _alive[i] && !Child(i) && !Sick(i) && !OffWork(i) && !Spent(i) && !Laden(i) && _cOrderKind[i] == OrderNone && _cByYou[i] < 0 && _cOrderFor[i] < 0
        && _cPhase[i] != Riding && _cJob[i] is not (JobDrive or JobPatch or JobShelter or JobRest) && !NightFor(i, _time);

    void FetchSend(int i)
    {
        if (FetchWaits() is not { } e || !FetchHour || !FetchFree(i) || FetchSpot(i) is not { } spot) return;
        CrewOrderTaken(new GoOrder(i, spot.X, spot.Y));
        FetchSet(e, FetchGoing, i);
    }

    /// <summary>The apply phase, after the walks.</summary>
    void FetchStep()
    {
        if (_labJob.Length == 0 || M.LabBench.Length == 0 || FetchWaits() is not { } e) return;
        char at = FetchAt(e, out int i);
        if (at == FetchNone)
        {
            if (!FetchHour || Cores().Count > 0) return;   // an ice core is on its way in, with the soil it came up through on it
            // whoever has nothing on, before somebody is taken off their work
            int best = -1;
            for (int k = 0; k < _alive.Length; k++)
                if (FetchFree(k) && (best < 0 || _cJob[best] != JobNone && _cJob[k] == JobNone)) { best = k; if (_cJob[k] == JobNone) break; }
            if (best >= 0) FetchSend(best);
            return;
        }
        if (i < 0 || i >= _alive.Length || !_alive[i]) { FetchSet(e, FetchNone, -1); return; }
        if (at == FetchGoing)
        {
            bool onIt = _cOrderKind[i] == OrderGo || _cSpot[i] && _cJob[i] == JobGo;
            if (onIt && _cPhase[i] == AtPlace && _cOut[i] && double.IsPositiveInfinity(_cSurveyFrom[i]))
            {
                // straight to the bench with it: left to themselves, they would pick up a crate for some site on the way in
                FetchSet(e, FetchHas, i);
                CrewOrderTaken(new CrewOrder(i, M.BId[M.CBuilding[M.LabBench[0]]]));
            }
            else if (!onIt) FetchSet(e, FetchNone, -1);   // called back, or told something else: somebody goes again
        }
        else if (!_cOut[i] && _cPhase[i] == AtPlace)
        {
            // in: the bench has it, and who brought it looks first
            FetchSet(e, FetchIn, i);
            if (_cOrderKind[i] == OrderNone && _cByYou[i] < 0) CrewOrderTaken(new CrewOrder(i, M.BId[M.CBuilding[M.LabBench[0]]]));
        }
    }

    /// <summary>Open ground to scoop from: round the lab, the first of sixteen ways that is clear of every wall and patch of ice and that feet can stand on, the way out of the lock first.</summary>
    (double X, double Y)? FetchSpot(int i)
    {
        var m = M;
        int lab = m.CBuilding[m.LabBench[0]], site = m.BSite[lab], a = m.SiteAirlock[site];
        double from = a >= 0 ? Math.Atan2(m.BY[m.ABuilding[a]] - m.BY[lab], m.BX[m.ABuilding[a]] - m.BX[lab]) : 0;
        for (int ring = 0; ring < 3; ring++)
            for (int k = 0; k < 16; k++)
            {
                double turn = from + (k % 2 == 0 ? k / 2 : -(k + 1) / 2) * Math.PI / 8, far = Tk.FetchWalkM * (1 + 0.35 * ring);
                double x = m.BX[lab] + far * Math.Cos(turn), y = m.BY[lab] + far * Math.Sin(turn);
                bool free = !m.Land.WalkBlocked(x, y);
                for (int b = 0; b < m.BuildingCount && free; b++) free = !m.BBox[b].Holds(x, y, Tk.FetchClearM);
                foreach (var g in _sites.Ground) free &= Math.Abs(x - g.X) > g.W / 2 + 1 || Math.Abs(y - g.Y) > g.D / 2 + 1;
                if (free) return (x, y);
            }
        return null;
    }
}
