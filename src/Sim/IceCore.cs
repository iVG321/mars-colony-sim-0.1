using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The first ice core goes to the lab before anything drills there (Ivo, 2026-12-26: "i think they will want to take it straight to the lab in case space worms or
/// something"). Whoever pulled it carries it in; the lab's core check (data/tech.json, the experiment with "core": true) starts by itself as soon as there is a bench, and the
/// deposit is proven, its ground there for a drill, when it is done. A running experiment is finished first; research is put aside and goes on after. Later cores near the
/// base are clear when they come up. A colony that already has its first ice, or a lab with nothing left to find out, is asked nothing.
/// One look a tick at a short list while a core is under way, else at nothing.
/// </summary>
public sealed partial class Colony
{
    // How far a core has come is one word in _tMade, "icecore:<deposit>:<where>:<who>", and research put aside another, "aside:<seconds done>:<job>": the save needs nothing new
    const string IceCoreMark = "icecore:", AsideMark = "aside:";
    const char CoreHeld = 'h', CoreHome = 'i';

    [NotSaved] string[]? _coreRead;
    [NotSaved] readonly List<(int Dep, char At, int Who)> _coreList = new();

    /// <summary>The cores pulled and not cleared yet, read anew when _tMade is another array (it is never written in place).</summary>
    List<(int Dep, char At, int Who)> Cores()
    {
        if (ReferenceEquals(_coreRead, _tMade)) return _coreList;
        _coreRead = _tMade;
        _coreList.Clear();
        foreach (var x in _tMade)
            if (x.StartsWith(IceCoreMark, StringComparison.Ordinal) && x.Split(':') is { Length: 4 } p)
                _coreList.Add((int.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), p[2][0], int.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture)));
        return _coreList;
    }

    MarsColony.Data.ExperimentDef? CoreCheck => Tk.Experiments.FirstOrDefault(e => e.Core && !e.Hidden);

    bool NearIceProven { get { for (int k = 0; k < _depFound.Length; k++) if (_depFound[k] && Scout.Deposits[k].Family == MarsColony.World.Scouting.ShallowIce) return true; return false; } }

    /// <summary>Has a core pulled now to go to the lab first?</summary>
    bool CoreAsksLab => (CD.IceHoles == 0 || !M.Data.OldDiggers) && Tk.On && !_techAll && !NearIceProven && CoreCheck is { } e && !Known("exp:" + e.Id);

    /// <summary>Is there soil in the base already: a core comes up through it, so the soil test needs nobody to walk out.</summary>
    bool SoilIn { get { foreach (var c in Cores()) if (c.At == CoreHome) return true; return Scout.NearPatchW > 0 ? NearIceProven : Array.Exists(_tMade, x => x.StartsWith(CoreMark, StringComparison.Ordinal)); } }

    /// <summary>Is there nothing left to drill for at deposit k: it is proved, or its core is on its way through the lab?</summary>
    bool Drilled(int k) => _depFound[k] || Cores().Exists(c => c.Dep == k);

    void CoreSet(int dep, char at, int who)
    {
        string head = $"{IceCoreMark}{dep}:";
        _tMade = [.. _tMade.Where(x => !x.StartsWith(head, StringComparison.Ordinal)), $"{head}{at}:{who}"];
        _fogVersion++;
    }

    /// <summary>Colonist who has a core of deposit k in their hands: in with it, to the lab where there is one.</summary>
    void CorePulled(int k, int who)
    {
        if (Cores().Exists(c => c.Dep == k)) return;
        if (!_depRadar[k]) { _depRadar[k] = true; _depRadarSol[k] = _time / M.SolS; }   // on the map from now on, whether the radar had seen it or not
        CoreSet(k, CoreHeld, who);
        if (CD.IceHoles == 0 && M.LabBench.Length > 0) CrewOrderTaken(new CrewOrder(who, M.BId[M.CBuilding[M.LabBench[0]]]));
    }

    /// <summary>The apply phase, after the walks.</summary>
    void CoreStep()
    {
        if (Cores().Count == 0) return;
        bool home = false;
        foreach (var (dep, at, who) in Cores().ToArray())
        {
            if (at == CoreHome) { home = true; continue; }
            if (who < 0 || who >= _alive.Length || !_alive[who])
            {
                // it lies out there with them: somebody has to pull another
                string head = $"{IceCoreMark}{dep}:";
                _tMade = _tMade.Where(x => !x.StartsWith(head, StringComparison.Ordinal)).ToArray();
                _fogVersion++;
            }
            else if (!_cOut[who] && _cPhase[who] == AtPlace) { CoreSet(dep, CoreHome, who); SamplesFromSurvey(); home = true; }
        }
        if (!home) return;
        if (CoreCheck is not { } e) { CoresCleared(); return; }
        if (_labJob.StartsWith("exp:", StringComparison.Ordinal) && FetchWaits() == null) CoreSeat();   // the core, or the test it has to wait for
        if (M.LabBench.Length == 0 || _labJob == "exp:" + e.Id || _labJob.StartsWith("exp:", StringComparison.Ordinal)) return;
        if (_labJob.Length > 0) _tMade = [.. _tMade, AsideMark + _labDoneS.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ":" + _labJob];
        int used = Math.Min(e.Samples, _samples);
        _samples -= used; _samplesUsed += used;
        _labJob = "exp:" + e.Id; _labDoneS = _labDrawnKg = _labBurnedKg = 0;
        SetLabNote($"started:{_labJob}");
        // whoever brought it in looks first
        if (Cores().Find(c => c.At == CoreHome).Who is var i and >= 0 && i < _alive.Length && _alive[i] && !_cOut[i] && _cOrderKind[i] == OrderNone && _cByYou[i] < 0 && !NightFor(i, _time))
            CrewOrderTaken(new CrewOrder(i, M.BId[M.CBuilding[M.LabBench[0]]]));
    }

    /// <summary>Somebody sits down to the core as soon as there is a pair of hands: the base's water hangs on it, and the bench is the last thing anybody picks by themselves
    /// (one map built for ten sols with the core beside an empty chair, 1 Jan). One person, by day, never off a word of the player's, a load, a repair or a drive; indoors first.</summary>
    void CoreSeat()
    {
        if (CD.IceHoles == 0 || M.LabBench.Length == 0 || LocalHour is < 7 or > 17 || M.CBuilding[M.LabBench[0]] is var lab && (Resting(lab) || Stopped(lab))) return;
        int best = -1;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i]) continue;
            if (_cJob[i] == JobOperate && _cFor[i] == lab || _cOrder[i] == lab && _cOrderKind[i] != OrderNone || _cOrderFor[i] == lab) return;   // somebody has it
            if (Child(i) || Ordered(i) || Laden(i) || OffWork(i) || NightFor(i, _time) || _cJob[i] is not (JobNone or JobBuild or JobHaul or JobOperate or JobCarry)) continue;
            if (best < 0 || _cOut[best] && !_cOut[i]) best = i;
        }
        if (best >= 0) CrewOrderTaken(new CrewOrder(best, M.BId[lab]));
    }

    /// <summary>The lab has looked: every core in the base is ice and nothing else, and its ground is there for a drill.</summary>
    void CoresCleared()
    {
        foreach (var (dep, at, who) in Cores().ToArray())
        {
            _depFound[dep] = true; _depFoundSol[dep] = _time / M.SolS;
            NoteBy(LogKind.Found, Scout.Deposits[dep].Family + ", proved by a core", who);
            News(IceKey + dep);
        }
        _tMade = _tMade.Where(x => !x.StartsWith(IceCoreMark, StringComparison.Ordinal)).ToArray();
        _fogVersion++;
    }

    /// <summary>The research the core check had put aside goes on where it was.</summary>
    void LabTakesUp()
    {
        if (_labJob.Length > 0 || Array.Find(_tMade, x => x.StartsWith(AsideMark, StringComparison.Ordinal)) is not { } aside) return;
        int cut = aside.IndexOf(':', AsideMark.Length);
        _labDoneS = double.Parse(aside.AsSpan(AsideMark.Length, cut - AsideMark.Length), System.Globalization.CultureInfo.InvariantCulture);
        _labJob = aside[(cut + 1)..];
        _tMade = _tMade.Where(x => x != aside).ToArray();
    }

    IceCoreStage CoreStageOf(int k, out int who)
    {
        foreach (var c in Cores()) if (c.Dep == k) { who = c.Who; return c.At == CoreHeld ? IceCoreStage.Carried : IceCoreStage.Home; }
        who = -1;
        return IceCoreStage.None;
    }
}
