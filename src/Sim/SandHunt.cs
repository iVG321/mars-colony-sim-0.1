using MarsColony.World;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The hunt for black sand (Ivo, 2027-01-01): the ice hunt's own code over the dark patches orbit sees (Scouting.DarkGround), one patch at a time. Fewer holes prove one
/// (carry.json sand_holes); a few with nothing in them (sand_rock_after) say it is only dark rock, and then orbit's next patch is on the map. Found, a digger there gives
/// the rich rate (Model.cs, the header's rich_on). It has its own standing word and aim in the plan and lets the ice go first, so the two hunts never get in each other's way.
/// </summary>
public sealed partial class Colony
{
    const string RockMark = "rock:";   // "rock:<deposit>" in _tMade

    bool DarkPatch(int k) => k >= 0 && k < Scout.Deposits.Count && Scout.Deposits[k].Family == Scouting.DarkGround;
    bool RockAt(int k) => Array.IndexOf(_tMade, RockMark + k) >= 0;
    /// <summary>What the holes on deposit k have to add up to.</summary>
    int HolesWanted(int k) => DarkPatch(k) ? CD.SandHoles : CD.IceHoles;

    /// <summary>The dark patch to look at now: the first nobody has settled, none once black sand is found.</summary>
    int DarkNow()
    {
        int now = -1;
        for (int k = 0; k < _depFound.Length; k++)
        {
            if (!DarkPatch(k)) continue;
            if (_depFound[k]) return -1;
            if (now < 0 && !RockAt(k)) now = k;
        }
        return now;
    }

    const string OrbitMark = "orbit:";   // "orbit:<when its first picture is down, s>" in _tMade

    /// <summary>How long till the first picture from orbit is down (s): NaN with none on its way, or there already.</summary>
    double PictureInS => OrbitAt is var at && at > _time ? at - _time : double.NaN;
    double OrbitAt { get { foreach (var x in _tMade) if (x.StartsWith(OrbitMark, StringComparison.Ordinal)) return double.Parse(x.AsSpan(OrbitMark.Length), System.Globalization.CultureInfo.InvariantCulture); return double.NaN; } }

    /// <summary>Has the picture from orbit come down? The mast asks for it, and it takes a sol (carry.json orbit_sols).</summary>
    bool OrbitSeen()
    {
        double at = OrbitAt;
        if (double.IsNaN(at) && BigDishUp) _tMade = [.. _tMade, OrbitMark + (_time + CD.Out("orbit_sols") * M.SolS).ToString("R", System.Globalization.CultureInfo.InvariantCulture)];
        return at <= _time;
    }

    /// <summary>Once a tick, after the survey: the next dark patch goes on the map.</summary>
    void DarkStep()
    {
        if (CD.SandHoles <= 0 || _depFound.Length == 0 || !DarkPatch(_depFound.Length - 1) || DarkNow() is not (var k and >= 0) || _depRadar[k] || !OrbitSeen()) return;
        _depRadar[k] = true; _depRadarSol[k] = _time / M.SolS;
        _fogVersion++;
    }

    /// <summary>A test hole at (x, y) in dark patch k, by who.</summary>
    void SandBored(int k, double x, double y, int who)
    {
        if (!_depRadar[k] || RockAt(k)) return;
        int worth = BoreWorth(k, x, y);
        Bored(k, x, y, worth);
        string head = HoleMark + k + ":"; int now = HolesAt(k) + worth;
        _tMade = [.. _tMade.Where(z => !z.StartsWith(head, StringComparison.Ordinal)), head + now];
        _fogVersion++;
        if (now >= CD.SandHoles)
        {
            _depFound[k] = true; _depFoundSol[k] = _time / M.SolS;
            NoteBy(LogKind.Found, "black sand", who);
        }
        else if (Scout.Deposits[k].Type == Scouting.DarkRock && Bores().Count(b => b.Dep == k) >= CD.SandRockAfter)
        {
            _tMade = [.. _tMade, RockMark + k];
            _depRadar[k] = false;
            NoteBy(LogKind.Found, "only dark rock", who);
            if (Plan.SandHunt is { Keep: true } && DarkNow() is var next and >= 0) Plan.Give(new MarsColony.Plan.IceHuntOrder(next, true, true) { Sand = true });   // going on by itself: the next patch
        }
    }
}
