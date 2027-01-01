using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Experiments that run by themselves (Ivo, 2027-01-01: "a few autocast ones that run longer without hands"): two at most at a time (tech.json self_most), each so many sols
/// (an experiment's "sols") after its hours at the bench, if it has any. Nobody has to come back to it: when its time is over it is done, and its result goes home like any other.
/// </summary>
public sealed partial class Colony
{
    const string SelfMark = "runs:";   // "runs:<experiment>:<since, s>" in _tMade: the save needs nothing new

    [NotSaved] string[]? _selfRead;
    [NotSaved] readonly List<(string Id, double StartS)> _selfs = new();

    List<(string Id, double StartS)> Selfs()
    {
        if (ReferenceEquals(_selfRead, _tMade)) return _selfs;
        _selfRead = _tMade; _selfs.Clear();
        foreach (var x in _tMade)
            if (x.StartsWith(SelfMark, StringComparison.Ordinal) && x.Split(':') is { Length: 3 } p) _selfs.Add((p[1], double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture)));
        return _selfs;
    }

    void SelfStart(ExperimentDef e) => _tMade = [.. _tMade, SelfMark + e.Id + ":" + _time.ToString("R", System.Globalization.CultureInfo.InvariantCulture)];

    /// <summary>The apply phase: one whose time is over is done.</summary>
    void SelfStep()
    {
        if (Selfs().Count == 0) return;
        foreach (var (id, start) in Selfs().ToArray())
        {
            var e = Exp(id);
            if (e != null && _time - start < e.Sols * M.SolS) continue;
            string head = SelfMark + id + ":";
            _tMade = _tMade.Where(x => !x.StartsWith(head, StringComparison.Ordinal)).ToArray();
            if (e == null) continue;
            if (GoesAgain("exp:" + id))
            {
                // the second go is at the bench: it starts by itself when that is free and there is the water for it, else it waits for a press
                if (StartWhy("exp:" + id, out _) == LabWhy.Ok) LabOrderTaken(new LabOrder("exp:" + id));
                continue;
            }
            _xDone = [.. _xDone, e.Id];
            News("exp:" + e.Id);
            NoteBy(LogKind.Experiment, e.Label, -1);
            ResultDone(e);
            SetLabNote($"done:exp:{e.Id}");
        }
    }
}
