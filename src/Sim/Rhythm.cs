using MarsColony.Data;

namespace MarsColony.Sim;

/// <summary>
/// The crew's day (ARCHITECTURE.md section 6): bed at night, three meals a sol at the home's table, work and idle time between.
/// A meal is behaviour only: the food itself is the home's Eating demand through the solver, as before. Each colonist's meal
/// times are shifted by a few minutes of their own, so a crowd never queues in one tick. Cheap: a colonist checks the clock only
/// when they think (a leg's end, a stay's end, their staggered rethink).
/// </summary>
public sealed partial class Colony
{
    const byte JobEat = 7;
    const int MealPick = 1000;   // _cPick: their seat at the home's table

    // ---- state (copied by Clone)
    int[] _cMeal = Array.Empty<int>();   // the last meal they sat down to: local day x 3 + meal, -1 none yet

    bool[] _cNight = Array.Empty<bool>();   // on the night shift: their whole day runs shift_night_h later

    // ---- numbers (from crew.json)
    [NotSaved] double _nightShiftH;
    [NotSaved] double[] _mealH = Array.Empty<double>();
    [NotSaved] double _mealS, _mealSpreadH, _mealWindowH, _lunchHomeM, _wakeSpreadH, _handoverS;

    void InitRhythm(CrewDef crew)
    {
        _mealH = new[] { crew.Need("sleep_to_h"), crew.Need("lunch_h"), crew.Need("dinner_h") };   // breakfast is part of getting up
        _wakeSpreadH = crew.Need("wake_spread_min") / 60; _handoverS = crew.Need("handover_min") * 60;
        _mealS = crew.Need("meal_min") * 60;
        _mealSpreadH = crew.Need("meal_spread_min") / 60;
        _mealWindowH = crew.Need("meal_window_h");
        _lunchHomeM = crew.Need("lunch_home_m");
        _nightShiftH = crew.Need("shift_night_h");
        _cNight = new bool[_alive.Length];
        // the start counts as after any meal already past today: nobody walks to breakfast at 08:00 on landing day
        _cMeal = new int[_alive.Length];
        for (int i = 0; i < _cMeal.Length; i++) _cMeal[i] = LastMealBefore(i, _time);
    }

    void CopyRhythm(Colony o)
    {
        _cMeal = (int[])o._cMeal.Clone(); _cNight = (bool[])o._cNight.Clone(); _nightShiftH = o._nightShiftH;
        _mealH = o._mealH; _mealS = o._mealS; _mealSpreadH = o._mealSpreadH; _mealWindowH = o._mealWindowH; _lunchHomeM = o._lunchHomeM; _wakeSpreadH = o._wakeSpreadH; _handoverS = o._handoverS;
    }

    /// <summary>Colonist i's own shift on every meal time (h): spread over meal_spread_min, by their index.</summary>
    double MealShiftH(int i) => (i * 7 % 11) / 10.0 * _mealSpreadH;

    /// <summary>Colonist i's own clock at t: the local one, moved back for the night shift, so bed and meals read the same numbers for everyone.</summary>
    (double Day, double Hour) OwnClock(int i, double t)
    {
        double h = M.Data.Law("start_hour") + t / M.SolS * 24.0 - (_cNight[i] ? _nightShiftH : 0), day = Math.Floor(h / 24.0);
        return (day, h - 24.0 * day);
    }

    /// <summary>It is bedtime by colonist i's own clock: till they get up, a few minutes apart, so nobody queues at the table and the airlock.</summary>
    bool OwnNight(int i, double t) => OwnClock(i, t) is var (day, hour) && (IsNight(hour) || hour >= _sleepTo && hour < _sleepTo + WakeShiftH(i, day));

    /// <summary>The working day is over for colonist i, by their own clock: from dinner till they get up. (Work that is there they still do; this is for the words when there is none.)</summary>
    bool OwnTime(int i, double t) => OwnNight(i, t) || OwnClock(i, t) is var (day, hour) && hour >= MealAt(i, _mealH.Length - 1, day);

    /// <summary>How long after sleep_to_h colonist i gets up that day (h): another order every day, so it is not always the same one who is first at the work.</summary>
    double WakeShiftH(int i, double day) => (i * 7L + (long)day * 3) % 11 / 10.0 * _wakeSpreadH;

    /// <summary>When meal k is for colonist i that day (own clock, h): breakfast as they get up, the others spread over meal_spread_min.</summary>
    double MealAt(int i, int k, double day) => _mealH[k] + (k == 0 ? WakeShiftH(i, day) : MealShiftH(i));

    /// <summary>An hour of colonist i's own clock as the local hour the player reads.</summary>
    double LocalOf(int i, double ownHour) => (ownHour + (_cNight[i] ? _nightShiftH : 0)) % 24.0;

    /// <summary>Onto the night shift or off it: they start the other hours now, with no meal owed from the old ones.</summary>
    void SetShift(int i, bool night)
    {
        if (_cNight[i] == night) return;
        _cNight[i] = night;
        _cMeal[i] = LastMealBefore(i, _time);
        if (_alive[i] && _cPhase[i] == AtPlace) _cNext[i] = Math.Min(_cNext[i], _time);
    }

    /// <summary>The key of the latest meal whose time has come at t (local day x 3 + meal), -1 before the first.</summary>
    int LastMealBefore(int i, double t)
    {
        var (day, hour) = OwnClock(i, t);
        for (int k = _mealH.Length - 1; k >= 0; k--)
            if (hour >= MealAt(i, k, day)) return (int)day * 3 + k;
        return (int)day * 3 - 1;
    }

    /// <summary>A meal is due: its time has come, it is still within its window, and they have not sat down to it.</summary>
    int MealDue(int i, double t)
    {
        int key = LastMealBefore(i, t);
        if (key < 0 || key <= _cMeal[i]) return -1;
        var (day, hour) = OwnClock(i, t);
        int k = ((key % 3) + 3) % 3;
        return hour < MealAt(i, k, day) + _mealWindowH ? key : -1;
    }

    /// <summary>The midday meal comes along to a workplace this far from home: they eat it there and work on (at game pace a walk home for it took half the afternoon).</summary>
    bool LunchAtWork(int i, int key)
    {
        if (SitsTight(i)) return true;   // a flare is on: any meal comes out of the tins there
        if (key % 3 != 1 || _cJob[i] != JobOperate || _cPhase[i] != AtPlace || _cAt[i] != _cFor[i]) return false;
        int home = HomeOf(i), b = _cFor[i];
        return Math.Abs(M.BX[home] - M.BX[b]) + Math.Abs(M.BY[home] - M.BY[b]) > _lunchHomeM;
    }

    /// <summary>The hour of their next meal after t, by their own clock (for the card's "next" line).</summary>
    double NextMealH(int i, double t)
    {
        var (day, hour) = OwnClock(i, t);
        for (int k = 0; k < _mealH.Length; k++)
            if (MealAt(i, k, day) > hour) return MealAt(i, k, day);
        return MealAt(i, 0, day + 1);
    }

    /// <summary>Off to eat: whatever they were on is put down (nothing in hand: a load is delivered first), the table is the goal.</summary>
    void GoEat(int i, int key)
    {
        int home = TableOf(i);
        if (_cTask[i] >= 0) DropTask(i);
        else
        {
            if (_cJob[i] == JobOperate && _cFor[i] >= 0) _oCrew[M.BOperate[_cFor[i]]]--;
            _cMat[i] = -1;
        }
        LeavePost(i);
        _cJob[i] = JobEat; _cFor[i] = home; _cMeal[i] = key;
        _cGoal[i] = home; _cPick[i] = MealPick; _cStay[i] = double.PositiveInfinity;
    }
}
