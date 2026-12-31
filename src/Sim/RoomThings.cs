using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// SKELETON 18b: small things the crew make for themselves and fit into a room (data/upgrades.json, those with "people"): spring beds, a long table, a rack that
/// dries suits, hot stones, table football. One per room, through the upgrades like any other. What they do is worked out once per model, here.
/// </summary>
public sealed partial class Colony
{
    [NotSaved] Model? _rtModel;
    [NotSaved] Dictionary<string, double[]> _rtOf = new();

    /// <summary>What the things in building b add up to for this effect (0: nothing).</summary>
    double RoomThing(int b, string what)
    {
        if (b < 0) return 0;
        if (!ReferenceEquals(_rtModel, M))
        {
            _rtModel = M; _rtOf = new(StringComparer.Ordinal);
            for (int k = 0; k < M.BuildingCount; k++)
                foreach (string f in M.BFits[k])
                    foreach (var (key, x) in M.Data.Upgrades[f].People)
                    {
                        if (!_rtOf.TryGetValue(key, out var a)) _rtOf[key] = a = new double[M.BuildingCount];
                        a[k] += x;
                    }
        }
        return _rtOf.TryGetValue(what, out var all) ? all[b] : 0;
    }

    /// <summary>The factor the site's own things put on something (a dry suit): 1 with none.</summary>
    double SiteFactor(int site, string what)
    {
        RoomThing(0, what);
        double f = 1;
        if (_rtOf.TryGetValue(what, out var a)) for (int b = 0; b < a.Length; b++) if (a[b] > 0 && M.BSite[b] == site && !SwitchedOff(b)) f = Math.Min(f, a[b]);
        return f;
    }

    /// <summary>What nice things do to somebody's mood: those of the room they sleep in, and of every room they share.</summary>
    double NiceThings(int i)
    {
        RoomThing(0, "mood");
        if (!_rtOf.TryGetValue("mood", out var a)) return 0;
        double sum = 0;
        for (int b = 0; b < a.Length; b++)
            if (a[b] > 0 && M.BSite[b] == _home[i] && !SwitchedOff(b)) sum += a[b] - (_bed[i] != b ? RoomBedMood(b) : 0);
        return sum;
    }
    double RoomBedMood(int b) => M.BFits[b].Where(f => M.Data.Upgrades[f].People.ContainsKey("sleep")).Sum(f => M.Data.Upgrades[f].People.GetValueOrDefault("mood"));

    /// <summary>Where they eat: at the proper table of their site if there is one with a free seat near by, else at home.</summary>
    int TableOf(int i)
    {
        int home = HomeOf(i);
        RoomThing(0, "meal");
        if (_rtOf.TryGetValue("meal", out var a))
            for (int b = 0; b < a.Length; b++)
                if (a[b] > 0 && M.BSite[b] == _home[i] && b != home && !Holed(b) && !SwitchedOff(b) && Math.Abs(M.BX[b] - M.BX[home]) + Math.Abs(M.BY[b] - M.BY[home]) < 30
                    && M.BVolume[b] is var v && v >= 0 && M.BVolume[home] is var h && h >= 0 && _volT[v] > 283 && _alive.Length <= 8) return b;
        return home;
    }

    /// <summary>Something good took some of the tiredness off at once.</summary>
    void Eased(int i, double by)
    {
        if (by <= 0 || i >= _outPay.Length) return;
        _outPay[i] = Math.Max(0, _outPay[i] - by);
        if (_outPay[i] < CD.Out("back_out") && !(i < _fell.Length && _fell[i])) _outPush[i] = false;
    }

    /// <summary>A save from before MoodTerm.Nice holds fewer pulls a head: spread them out again.</summary>
    void MoodTermsJoined()
    {
        int n = _mood.Length;
        if (n == 0 || _moodPull.Length == n * MoodTerms || _moodPull.Length % n != 0) return;
        int had = _moodPull.Length / n; var p = new float[n * MoodTerms];
        for (int i = 0; i < n; i++) for (int k = 0; k < Math.Min(had, MoodTerms); k++) p[i * MoodTerms + k] = _moodPull[i * had + k];
        _moodPull = p;
        if (_moodCause == had) _moodCause = (byte)MoodTerm.Count;
    }
}
