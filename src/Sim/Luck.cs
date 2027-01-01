using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// What an experiment turns out like (Ivo, 2027-01-01: bad news is allowed, "but the percentages must be right"): data/tech.json "luck". Drawn once, when a colony starts,
/// from its map's seed, and written into its save as marks, so nothing is ever drawn again or helped along. The ice is drawn for every spot that has some. A colony from
/// before has no marks, and everything in it is as it was. Studies never fail.
/// </summary>
public sealed partial class Colony
{
    // "luck|<job or ice:deposit>|<outcome>|<the share lost>" and, while the second go is on or done, "again|<job>": in _tMade, so the save needs nothing new
    const string LuckMark = "luck|", AgainMark = "again|", IceKey = "ice:", NewsMark = "news|";   // "news|<key>": a result nobody has read yet; AgainKey before a job: it went wrong
    const string AgainKey = "again:";

    [NotSaved] string[]? _luckRead;
    [NotSaved] readonly Dictionary<string, (LuckDef Def, double Lost)> _luck = new(StringComparer.Ordinal);
    [NotSaved] readonly HashSet<string> _again = new(StringComparer.Ordinal);
    [NotSaved] double _luckDust = 1, _luckWind = 1;

    /// <summary>A share of 0 to 1 for one draw of a map, the same every time it is asked.</summary>
    static double LuckShare(ulong seed, string what)
    {
        ulong z = seed;
        foreach (char ch in what) z = (z ^ ch) * 0x100000001B3UL;
        z += 0x9E3779B97F4A7C15UL; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; z ^= z >> 31;
        return (z >> 11) / (double)(1UL << 53);
    }

    /// <summary>A new colony's draws, as the marks its save keeps.</summary>
    static string[] DrawLuck(GameData data, ulong seed, SitePlan sites)
    {
        var marks = new List<string>();
        void Draw(string job, string key)
        {
            double u = LuckShare(seed, key);
            foreach (var o in data.Tech.Luck[job])
            {
                if ((u -= o.Share) >= 0) continue;
                double lost = o.LostFrom + (o.LostTo - o.LostFrom) * LuckShare(seed, key + "/lost");
                marks.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{LuckMark}{key}|{o.Id}|{Math.Round(lost, 2)}"));
                return;
            }
        }
        foreach (var job in data.Tech.Luck.Keys.Order(StringComparer.Ordinal))
            if (job != data.Tech.CoreJob) Draw(job, job);
            else foreach (int dep in sites.GroundOf) if (dep >= 0 && sites.World.Scout.Deposits[dep].Family == MarsColony.World.Scouting.ShallowIce) Draw(job, IceKey + dep.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return marks.ToArray();
    }

    static IEnumerable<(string Key, LuckDef Def, double Lost)> ReadLuck(GameData data, string[] made)
    {
        foreach (var x in made)
            if (x.StartsWith(LuckMark, StringComparison.Ordinal) && x.Split('|') is { Length: 4 } p
                && data.Tech.Luck.GetValueOrDefault(p[1].StartsWith(IceKey, StringComparison.Ordinal) ? data.Tech.CoreJob : p[1])?.FirstOrDefault(o => o.Id == p[2]) is { } def)
                yield return (p[1], def, double.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>Per deposit of ice: how much ice a drill there gets out of the same dirt, against ice with nothing wrong with it.</summary>
    static Dictionary<int, double> IceLuck(GameData data, string[] made)
        => ReadLuck(data, made).Where(x => x.Key.StartsWith(IceKey, StringComparison.Ordinal)).ToDictionary(x => int.Parse(x.Key[IceKey.Length..], System.Globalization.CultureInfo.InvariantCulture), x => x.Def.IceX * (1 - x.Lost));

    void LuckRefresh()
    {
        if (ReferenceEquals(_luckRead, _tMade)) return;
        _luckRead = _tMade; _luck.Clear(); _again.Clear(); _luckDust = _luckWind = 1;
        foreach (var (key, def, lost) in ReadLuck(M.Data, _tMade)) { _luck[key] = (def, lost); _luckDust *= def.DustX; _luckWind *= def.WindX; }
        foreach (var x in _tMade) if (x.StartsWith(AgainMark, StringComparison.Ordinal)) _again.Add(x[AgainMark.Length..]);
    }

    /// <summary>How many times faster dust settles on the panels here, and what share of its power a turbine gets.</summary>
    double LuckDust { get { LuckRefresh(); return _luckDust; } }
    double LuckWind { get { LuckRefresh(); return _luckWind; } }

    /// <summary>An experiment as it stands in this colony: a second go is shorter and asks for its own water, and what one found out can make another thirstier.</summary>
    ExperimentDef AsDrawn(ExperimentDef e)
    {
        LuckRefresh();
        if (_luck.Count == 0) return e;
        string job = "exp:" + e.Id;
        if (_again.Contains(job) && _luck.TryGetValue(job, out var own)) return e with { LabS = own.Def.MoreS, Sols = 0, WaterKg = own.Def.MoreWaterKg, LostKg = own.Def.MoreWaterKg / 2, FetchKg = 0, Samples = 0 };
        foreach (var (key, (def, _)) in _luck) if (def.ThirstOf == job && Known(key)) return e with { WaterKg = e.WaterKg * def.ThirstX, LostKg = e.LostKg * def.ThirstX };
        return e;
    }

    bool GoneWrong(string job) { LuckRefresh(); return _again.Contains(job); }

    /// <summary>It went wrong the first time, and nobody has done it again yet: the second go is on from now.</summary>
    bool GoesAgain(string job)
    {
        LuckRefresh();
        if (!_luck.TryGetValue(job, out var o) || o.Def.MoreS <= 0 || _again.Contains(job)) return false;
        _tMade = [.. _tMade, AgainMark + job];
        News(AgainKey + job);
        SetLabNote("again:" + job);
        return true;
    }

    /// <summary>A test that can turn out well or badly has a result: it waits to be read, in the save too. A colony from before the luck has none of this.</summary>
    void News(string key)
    {
        LuckRefresh();
        string job = key.StartsWith(AgainKey, StringComparison.Ordinal) ? key[AgainKey.Length..] : key;
        if (_luck.ContainsKey(job)) _tMade = [.. _tMade.Where(x => x != NewsMark + key && x != NewsMark + AgainKey + job), NewsMark + key];
    }

    void NewsHeard(string key) { if (Array.IndexOf(_tMade, NewsMark + key) >= 0) _tMade = _tMade.Where(x => x != NewsMark + key).ToArray(); }

    LabNewsSnap[] NewsPicture()
    {
        LuckRefresh();
        var all = new List<LabNewsSnap>();
        foreach (var x in _tMade)
        {
            if (!x.StartsWith(NewsMark, StringComparison.Ordinal)) continue;
            string key = x[NewsMark.Length..], on = key.StartsWith(AgainKey, StringComparison.Ordinal) ? key[AgainKey.Length..] : key;
            if (!_luck.TryGetValue(on, out var o)) continue;
            bool ice = on.StartsWith(IceKey, StringComparison.Ordinal);
            all.Add(new LabNewsSnap(key, ice ? Tk.CoreJob : on, o.Def.Id, o.Lost, ice ? int.Parse(on[IceKey.Length..], System.Globalization.CultureInfo.InvariantCulture) : -1, on != key));
        }
        return all.ToArray();
    }

    /// <summary>What the player knows of it: the outcomes of what is done, and what went wrong with what has to be done again.</summary>
    LuckSnap[] LuckPicture()
    {
        LuckRefresh();
        if (_luck.Count == 0) return Array.Empty<LuckSnap>();
        var all = new List<LuckSnap>();
        foreach (var (key, (def, lost)) in _luck)
        {
            if (key.StartsWith(IceKey, StringComparison.Ordinal)) continue;
            if (Known(key) || _again.Contains(key)) all.Add(new LuckSnap(key, Known(key) ? def.Found : def.Again, def.Note, !Known(key)) { Id = def.Id, Lost = lost });
        }
        // the ice: the first spot a core proved speaks for the box
        int first = -1;
        for (int k = 0; k < _depFound.Length; k++) if (_depFound[k] && _luck.ContainsKey(IceKey + k) && (first < 0 || _depFoundSol[k] < _depFoundSol[first])) first = k;
        if (first >= 0 && Known(Tk.CoreJob)) all.Add(new LuckSnap(Tk.CoreJob, IceWords(first), _luck[IceKey + first].Def.Note, false) { Id = _luck[IceKey + first].Def.Id, Lost = _luck[IceKey + first].Lost });
        return all.ToArray();
    }

    /// <summary>What the lab found in the ice of a spot, in a sentence or two; "" for a colony from before.</summary>
    string IceWords(int dep)
    {
        LuckRefresh();
        return _luck.TryGetValue(IceKey + dep, out var o) ? string.Format(System.Globalization.CultureInfo.InvariantCulture, o.Def.Found, o.Lost * 100) : "";
    }
}
