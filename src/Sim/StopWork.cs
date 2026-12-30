using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The player's Stop (Plan's StopOrder and StopCleaningOrder). It works on whatever a colonist is doing, an order or their own pick, and they
/// do not walk straight back to it: the last few jobs the player stopped are not theirs to pick again till they have slept. Somebody else may
/// take them; a new order or a place there from the player takes the word back. Meals, bed and cover from a flare are not work: they stay.
/// Cost: four numbers per colonist, read when they pick a job.
/// </summary>
public sealed partial class Colony
{
    const int StopsKept = 4, StopNone = -1, StopDust = -2;   // dust is one job, whichever panel it lies on

    // per colonist, StopsKept jobs they were taken off since they last slept, the newest first: StopDust, or the building x 16 + the kind of job
    [SaveMayLack] int[] _cStopped = Array.Empty<int>();

    static int StopKey(byte job, int b) => b * 16 + (job == JobHaul ? JobBuild : job == JobSpares ? JobRepair : job);

    /// <summary>One row per colonist: made anew when the crew is another size (a landing, a save from before it).</summary>
    void SizeStops()
    {
        int had = _cStopped.Length, n = _alive.Length * StopsKept;
        if (had == n) return;
        Array.Resize(ref _cStopped, n);
        if (n > had) Array.Fill(_cStopped, StopNone, had, n - had);
    }

    bool StoppedOff(int i, int key)
    {
        int k = i * StopsKept;
        if (k + StopsKept > _cStopped.Length || _cStopped[k] == StopNone) return false;
        for (int e = k + StopsKept; k < e; k++) if (_cStopped[k] == key) return true;
        return false;
    }

    bool StoppedOff(int i, byte job, int b) => job is not (JobRepair or JobDrive) && SpentFor(i, job, b) || StoppedOff(i, StopKey(job, b));

    void KeepOff(int i, int key)
    {
        SizeStops();
        if (StoppedOff(i, key)) return;
        int k = i * StopsKept;
        Array.Copy(_cStopped, k, _cStopped, k + 1, StopsKept - 1);
        _cStopped[k] = key;
    }

    /// <summary>They have slept: every job is theirs to pick again.</summary>
    void ForgetStops(int i)
    {
        int k = i * StopsKept;
        if (k + StopsKept <= _cStopped.Length && _cStopped[k] != StopNone) Array.Fill(_cStopped, StopNone, k, StopsKept);
    }

    /// <summary>The player sends them to building b after all.</summary>
    void MayAgain(int i, int b)
    {
        int k = i * StopsKept, to = k;
        if (k + StopsKept > _cStopped.Length || _cStopped[k] == StopNone) return;
        for (int e = k; e < k + StopsKept; e++)
            if (_cStopped[e] is var key && key != StopNone && (key == StopDust ? !Dusty(b) : key / 16 != b)) _cStopped[to++] = key;
        while (to < k + StopsKept) _cStopped[to++] = StopNone;
    }

    bool Dusty(int b)
    {
        var m = M; int s = m.BSite[b];
        for (int k = m.SiteJobStart[s]; k < m.SiteJobStart[s + 1]; k++)
            if (m.SiteJobList[k] is var j && m.JBuilding[j] == b && m.JWear[j] < 0 && JobOpen(j)) return true;
        return false;
    }

    /// <summary>A Stop has come for colonist i: what they are on now is the job they keep off, even when a load in hand is put down first. The
    /// colony's own pick for a worker number goes to somebody else.</summary>
    void StopTaken(int i)
    {
        int b = _cFor[i];
        if (b < 0 || _cPhase[i] == Riding || _cJob[i] is JobNone or JobEat or JobRest or JobGo or JobPatch or JobShelter) return;
        KeepOff(i, _cTask[i] >= 0 && M.JWear[_cTask[i]] < 0 ? StopDust : StopKey(_cJob[i], b));
        if (PostOf(i) != b) return;
        _cPost[i] = -1; SetShift(i, false);
        _postVersion = -1;
    }

    /// <summary>All cleaning is called off: whoever is at it puts it down, and nobody takes it up again by themselves till they have slept.</summary>
    void CleaningStopped()
    {
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i]) continue;
            if (_cTask[i] >= 0 && M.JWear[_cTask[i]] < 0 || _cOrderFor[i] >= 0 && _cOrderJob[i] == JobRepair && Dusty(_cOrderFor[i])) CrewOrderTaken(new Plan.StopOrder(i));
            KeepOff(i, StopDust);
        }
    }

    /// <summary>The building's own keys after a relayout.</summary>
    void StopsRelayout(int[] bMap)
    {
        for (int k = 0; k < _cStopped.Length; k++)
            if (_cStopped[k] >= 0) _cStopped[k] = _cStopped[k] / 16 < bMap.Length && bMap[_cStopped[k] / 16] is var b and >= 0 ? b * 16 + _cStopped[k] % 16 : int.MaxValue;   // gone: matches nothing, and keeps the row in order
    }
}
