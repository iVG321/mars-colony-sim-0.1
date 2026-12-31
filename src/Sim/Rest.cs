using MarsColony.Data;

namespace MarsColony.Sim;

/// <summary>
/// Rest (moved over from the old game's needs.sleep and schedule.need_net, 12-21; numbers in data/crew.json). Awake, a colonist's rest falls
/// towards nothing; in bed it comes back towards what the bed restores: all of it in a bunk of their own with its power on, no_bunk_level on
/// the floor or in a dark bunk. (Before, a bunk with no power counted as a night awake: every night at the battery's homes floor took rest off
/// everybody, and it never came back.) At tired_level they go to bed whatever the hour and get up once they have made up rested_share of the
/// way. Tired crew work slower: at a site, a repair, a plant's seat, the lab's bench. Rest never kills anyone.
/// Cheap per tick: two factors worked out once, one line per colonist.
/// </summary>
public sealed partial class Colony
{
    // ---- state (saved, copied by Clone)
    bool[] _cNap = Array.Empty<bool>(); // per colonist: gone to bed tired, whatever the hour, until rested

    // ---- numbers from data, and the tick's two factors
    [NotSaved] double _noBunkRest, _tiredLevel, _restedShare, _slowBelow, _slowestWork, _asleepK, _awakeK, _coldLeave, _warmedLevel;
    [NotSaved] double[] _placeRest = Array.Empty<double>(); // per place: what its bunks restore towards this tick

    void InitRest()
    {
        _cNap = new bool[_alive.Length];
        RestNumbers();
    }

    void RestNumbers()
    {
        var c = M.Data.Crew;
        _noBunkRest = c.Need("no_bunk_level"); _tiredLevel = c.Need("tired_level"); _restedShare = c.Need("rested_share");
        _slowBelow = c.Need("work_slow_below"); _slowestWork = c.Need("work_speed_low");
        _coldLeave = c.Need("cold_leave_level"); _warmedLevel = c.Need("warmed_level");
        _asleepK = 1 - Math.Exp(-M.Dt / c.Need("rest_time_s")); _awakeK = 1 - Math.Exp(-M.Dt / c.Need("tire_time_s"));
    }

    void CopyRest(Colony o) { _cNap = (bool[])o._cNap.Clone(); RestNumbers(); }

    void GrowRest(int k) => _cNap = Grow(_cNap, k, false);

    /// <summary>What each home's bunks restore towards this tick: a powered bunk each, 1; the share without (more sleepers than bunks, or the
    /// beds' power cut) gets a night on the floor.</summary>
    void PlacesRest()
    {
        var m = M;
        for (int p = 0; p < m.PBuilding.Length; p++)
        {
            double bed = Stopped(m.PBuilding[p]) ? 0 : (_placeTaken[p] > 0 ? Math.Min(1, m.PSeats[p] / _placeTaken[p]) : 1) * Share(m.PlaceDemand[p]);
            _placeRest[p] = _noBunkRest + (1 - _noBunkRest) * bed;
        }
    }

    /// <summary>In bed: at home, inside, off their feet, and it is night, a nap, or a rest the player ordered.</summary>
    bool InBed(int i, bool night) => _cPhase[i] == AtPlace && !_cOut[i] && _cAt[i] == HomeOf(i) && (night && _cByYou[i] < 0 || _cNap[i] || _cJob[i] == JobRest && !AtBench(i));

    void RestTick(int i, bool night)
    {
        double to = _bed[i] >= 0 && M.BPlace[_bed[i]] is var p and >= 0 ? _placeRest[p] : _noBunkRest;
        bool abed = InBed(i, night);
        double r = _nSleep[i];
        r += abed ? Math.Max(0, to - r) * _asleepK : -r * _awakeK; // a dark bunk never takes rest away from someone in it
        _nSleep[i] = Math.Clamp(r, 0, 1);
        bool chilled = Chilled(i);
        if (!_cNap[i]) { if ((r <= _tiredLevel || chilled) && !abed) { _cNap[i] = true; if (_cPhase[i] == AtPlace) _cNext[i] = Math.Min(_cNext[i], _time + M.Dt); } }
        else if (!chilled && _nWarm[i] >= _warmedLevel && r >= _tiredLevel + (Math.Max(to, _tiredLevel) - _tiredLevel) * _restedShare) _cNap[i] = false;
    }

    /// <summary>Freezing at their work (warmth down to cold_leave_level in a room under the cold harm line) with a warmer home to go to: they drop it
    /// and warm up in bed. They used to stay at the bench until it killed them.</summary>
    bool Chilled(int i)
    {
        if (_nWarm[i] > _coldLeave || _cOut[i]) return false;
        int at = VolumeAt(i), home = M.BVolume[HomeOf(i)];
        return at >= 0 && home >= 0 && at != home && _volT[at] < _coldHarmK && _volT[home] > _volT[at];
    }

    /// <summary>How fast a colonist works on their rest: full from work_slow_below up, down a straight line to work_speed_low with none.</summary>
    double WorkSpeed(int i) => PaySpeed(i) * RestSpeed(i);
    double RestSpeed(int i) => _nSleep[i] >= _slowBelow ? 1 : _slowestWork + (1 - _slowestWork) * _nSleep[i] / _slowBelow;
}
